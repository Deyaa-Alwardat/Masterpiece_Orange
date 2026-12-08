using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyFeedbackService(NexusDbContext db, CompanyBookingService accounts,
    UserReviewService reviews, IDataProtectionProvider protection)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Nexus.CompanyReview.v1");

    private IQueryable<CompanyFeedbackTarget> Targets(int actor, string stamp, int companyId)
    {
        var allowed = db.Companies.Where(company => company.Id == companyId && company.Status == "approved" &&
            db.Users.Any(user => user.Id == actor && user.CompanyId == company.Id && user.Role == "company" && user.Status == "active" && user.SecurityStamp == stamp));
        var spaces = from booking in db.Bookings.AsNoTracking()
                     join space in db.Spaces on booking.SpaceId equals space.Id
                     where booking.UserId == actor && booking.Payer == "company" && allowed.Any(company => company.Id == booking.CompanyId)
                     select new CompanyFeedbackTarget
                     {
                         Id = booking.Id,
                         Kind = "spaces",
                         Title = space.Name,
                         Date = booking.BookingDate,
                         Time = booking.EndTime,
                         Duration = booking.DurationType,
                         Status = booking.Status,
                         Payment = booking.PaymentStatus,
                         Version = booking.RowVersion
                     };
        var sessions = from session in db.Consultations.AsNoTracking()
                       join expert in db.Experts on session.ExpertId equals expert.Id
                       join user in db.Users on expert.UserId equals user.Id
                       where session.UserId == actor && session.Payer == "company" && allowed.Any(company => company.Id == session.CompanyId)
                       select new CompanyFeedbackTarget
                       {
                           Id = session.Id,
                           Kind = "sessions",
                           Title = user.Name,
                           Date = session.SessionDate,
                           Time = session.SessionTime,
                           Duration = "session",
                           Status = session.Status,
                           Payment = session.PaymentStatus,
                           Version = session.RowVersion
                       };
        return spaces.Concat(sessions);
    }

    private IQueryable<CompanyFeedbackTarget> Pending(IQueryable<CompanyFeedbackTarget> targets)
    {
        var now = BookingTime.JordanNow; var today = DateOnly.FromDateTime(now); var time = TimeOnly.FromDateTime(now);
        var cutoff = now.AddHours(-1); var cutoffDate = DateOnly.FromDateTime(cutoff); var cutoffTime = TimeOnly.FromDateTime(cutoff);
        return targets.Where(target => (target.Status == "confirmed" || target.Status == "completed") &&
            (target.Payment == "paid" || target.Payment == "refunded") &&
            (target.Kind == "spaces" ? target.Date < today || target.Date == today && target.Duration == "hourly" && target.Time != null && target.Time <= time
                : target.Date < cutoffDate || target.Date == cutoffDate && target.Time <= cutoffTime) &&
            !db.Reviews.Any(review => target.Kind == "spaces" ? review.BookingId == target.Id : review.ConsultationId == target.Id));
    }

    private IQueryable<CompanyFeedbackEntry> Given(IQueryable<CompanyFeedbackTarget> targets, int actor) =>
        from target in targets
        from review in db.Reviews.AsNoTracking()
        where review.AuthorId == actor && (target.Kind == "spaces" && review.BookingId == target.Id || target.Kind == "sessions" && review.ConsultationId == target.Id)
        select new CompanyFeedbackEntry
        {
            Id = target.Id,
            Kind = target.Kind,
            Title = target.Title,
            Date = target.Date,
            ReviewId = review.Id,
            Rating = review.Rating,
            Comment = review.Comment,
            Tags = review.Tags,
            SubmittedAt = review.CreatedAt
        };

    public async Task<CompanyFeedbackPage?> ListAsync(int actor, string stamp, CompanyFeedbackQuery filter, CancellationToken ct)
    {
        filter.Normalize(); var account = await accounts.AccessAsync(actor, stamp, ct); if (account is null) return null;
        var page = new CompanyFeedbackPage { Account = account, Filters = filter }; if (!account.CanBook) return page;
        var targets = Targets(actor, stamp, account.CompanyId!.Value); var pending = Pending(targets); var given = Given(targets, actor);
        page.PendingCount = await pending.CountAsync(ct); page.SubmittedCount = await given.CountAsync(ct);
        page.Average = await given.Select(review => (double?)review.Rating).AverageAsync(ct);
        var rows = filter.Tab == "given" ? given : pending.Select(target => new CompanyFeedbackEntry
        {
            Id = target.Id,
            Kind = target.Kind,
            Title = target.Title,
            Date = target.Date,
            Comment = null,
            Tags = null,
            Rating = null,
            ReviewId = null,
            SubmittedAt = null
        });
        if (filter.Kind != "all") rows = rows.Where(row => row.Kind == filter.Kind);
        if (filter.Q.Length > 0) rows = rows.Where(row => row.Title.Contains(filter.Q) || row.Comment != null && row.Comment.Contains(filter.Q));
        page.Matches = await rows.CountAsync(ct); filter.Page = Math.Min(filter.Page, page.Pages);
        var ordered = filter.Tab == "given" ? rows.OrderByDescending(row => row.SubmittedAt).ThenByDescending(row => row.ReviewId)
            : rows.OrderByDescending(row => row.Date).ThenBy(row => row.Kind).ThenByDescending(row => row.Id);
        page.Items = await ordered.Skip((filter.Page - 1) * 8).Take(8).ToListAsync(ct); return page;
    }

    public async Task<CompanyFeedbackPage?> FormAsync(int actor, string stamp, int id, string kind, CancellationToken ct, bool recover = false)
    {
        if (id < 1 || kind is not ("spaces" or "sessions")) return null;
        var account = await accounts.AccessAsync(actor, stamp, ct); if (account?.CanBook != true) return null;
        var targets = Targets(actor, stamp, account.CompanyId!.Value);
        var target = await (recover ? targets : Pending(targets)).SingleOrDefaultAsync(item => item.Id == id && item.Kind == kind, ct);
        if (target is null) return null;
        var page = new CompanyFeedbackPage { Account = account, Target = target, CanSubmit = !recover || await Pending(targets).AnyAsync(item => item.Id == id && item.Kind == kind, ct) };
        page.Form = new CompanyReviewDraft
        {
            Id = id,
            Kind = kind,
            Token = recover ? "" : tokens.Protect(JsonSerializer.Serialize(
            new Snapshot(actor, stamp, account.CompanyId.Value, id, kind, target.Version, DateTime.UtcNow.AddMinutes(5))))
        };
        return page;
    }

    public async Task<bool> PublishAsync(int actor, string stamp, CompanyReviewDraft form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        Snapshot snapshot;
        try { snapshot = JsonSerializer.Deserialize<Snapshot>(tokens.Unprotect(form.Token)) ?? throw new CryptographicException(); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { throw Changed(); }
        if (snapshot.Actor != actor || snapshot.Stamp != stamp || snapshot.Id != form.Id || snapshot.Kind != form.Kind || snapshot.Expires <= DateTime.UtcNow) throw Changed();
        var tags = form.Tags.Distinct().OrderBy(tag => tag, StringComparer.Ordinal).ToArray();
        return await reviews.CreateAsync(actor, new CreateReviewRequest
        {
            BookingId = form.Kind == "spaces" ? form.Id : null,
            ConsultationId = form.Kind == "sessions" ? form.Id : null,
            Rating = form.Rating,
            Comment = form.Comment,
            Tags = tags.Length == 0 ? null : string.Join(", ", tags)
        }, ct,
            new CompanyReviewAuthorization(snapshot.Company, stamp, snapshot.Id, snapshot.Kind, snapshot.Version, snapshot.Expires));
    }

    private static DbUpdateConcurrencyException Changed() => new("The reservation changed or your review form expired. Open it again.");
    private sealed record Snapshot(int Actor, string Stamp, int Company, int Id, string Kind, byte[] Version, DateTime Expires);
}
