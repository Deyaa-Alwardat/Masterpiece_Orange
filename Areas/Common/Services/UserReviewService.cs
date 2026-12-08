using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public class UserReviewService(NexusDbContext db)
{
    public async Task<bool> CreateAsync(int userId, CreateReviewRequest request, CancellationToken ct, CompanyReviewAuthorization? companyReview = null)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(request, new System.ComponentModel.DataAnnotations.ValidationContext(request), true);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // Recheck SQL roles and company approval inside the write transaction. Legacy calls cannot bypass this review.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={userId}", ct);
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId && user.Status == "active", ct);
        if (actor is null) throw new ReviewRuleException("An active account is required to publish a review.");
        if (actor.Role == "company" || companyReview is not null)
        {
            if (companyReview is null || actor.Role != "company" || actor.CompanyId != companyReview.CompanyId ||
                actor.SecurityStamp != companyReview.SecurityStamp || companyReview.ExpiresAt <= DateTime.UtcNow)
                throw new ReviewRuleException("Open the company review form again and check your account permissions.");
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={companyReview.CompanyId}", ct);
            if (!await db.Companies.AnyAsync(company => company.Id == companyReview.CompanyId && company.Status == "approved", ct))
                throw new ReviewRuleException("An approved linked company is required to publish a review.");
        }
        if (request.BookingId.HasValue)
        {
            var spaceId = await db.Bookings.AsNoTracking().Where(item => item.Id == request.BookingId && item.UserId == userId)
                .Select(item => (int?)item.SpaceId).SingleOrDefaultAsync(ct);
            if (spaceId is null) return false;
            // Lock the provider before upgrading a reservation lock: average queries read other reservations too.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.spaces WITH (UPDLOCK,HOLDLOCK) WHERE id={spaceId.Value}", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK,HOLDLOCK) WHERE id={request.BookingId.Value}", ct);
            var booking = await db.Bookings.SingleOrDefaultAsync(item => item.Id == request.BookingId && item.UserId == userId, ct);
            if (booking is null) return false;
            if (companyReview is not null && (booking.Payer != "company" || booking.CompanyId != companyReview.CompanyId ||
                companyReview.Kind != "spaces" || companyReview.TargetId != booking.Id))
                throw new ReviewRuleException("This reservation is not available for your company review.");
            if (booking.PaymentStatus is not ("paid" or "refunded") || booking.Status is not ("confirmed" or "completed") || !HasEnded(booking.BookingDate, booking.EndTime, booking.DurationType))
                throw new ReviewRuleException("Only completed, paid bookings can be reviewed.");
            var existing = await db.Reviews.AsNoTracking().SingleOrDefaultAsync(item => item.BookingId == booking.Id, ct);
            if (existing is not null)
            {
                if (companyReview is not null && SameReview(existing, userId, request)) { await tx.CommitAsync(ct); return true; }
                throw new ReviewRuleException("This booking has already been reviewed.");
            }
            if (companyReview is not null && (!booking.RowVersion.SequenceEqual(companyReview.Version) || companyReview.ExpiresAt <= DateTime.UtcNow))
                throw new DbUpdateConcurrencyException("The reservation changed or your review form expired. Open it again.");

            // Store completion once the booked service date has passed so ratings and owner reports agree.
            var previousStatus = booking.Status;
            booking.Status = "completed";
            if (previousStatus != booking.Status)
                db.AuditLog.Add(new AuditLog
                {
                    ActorId = userId,
                    Action = "Booking status changed",
                    Detail = $"Booking {booking.Id}: {previousStatus} -> {booking.Status}"
                });
            db.Reviews.Add(new Review
            {
                AuthorId = userId,
                BookingId = booking.Id,
                Rating = request.Rating,
                Tags = Clean(request.Tags),
                Comment = Clean(request.Comment),
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
            var average = await (from review in SpaceReviewQuery.Eligible(db, NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.JordanNow)
                                 join item in db.Bookings on review.BookingId equals item.Id
                                 where item.SpaceId == booking.SpaceId
                                 select (double?)review.Rating).AverageAsync(ct);
            var space = await db.Spaces.SingleAsync(item => item.Id == booking.SpaceId, ct);
            space.RatingAvg = (decimal?)average;
        }
        else
        {
            var expertId = await db.Consultations.AsNoTracking().Where(item => item.Id == request.ConsultationId && item.UserId == userId)
                .Select(item => (int?)item.ExpertId).SingleOrDefaultAsync(ct);
            if (expertId is null) return false;
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.experts WITH (UPDLOCK,HOLDLOCK) WHERE id={expertId.Value}", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.consultations WITH (UPDLOCK,HOLDLOCK) WHERE id={request.ConsultationId!.Value}", ct);
            var consultation = await db.Consultations.SingleOrDefaultAsync(item => item.Id == request.ConsultationId && item.UserId == userId, ct);
            if (consultation is null) return false;
            if (companyReview is not null && (consultation.Payer != "company" || consultation.CompanyId != companyReview.CompanyId ||
                companyReview.Kind != "sessions" || companyReview.TargetId != consultation.Id))
                throw new ReviewRuleException("This reservation is not available for your company review.");
            if (consultation.PaymentStatus is not ("paid" or "refunded") || consultation.Status is not ("confirmed" or "completed") || !HasEnded(consultation.SessionDate, consultation.SessionTime))
                throw new ReviewRuleException("Only completed, paid consultations can be reviewed.");
            var existing = await db.Reviews.AsNoTracking().SingleOrDefaultAsync(item => item.ConsultationId == consultation.Id, ct);
            if (existing is not null)
            {
                if (companyReview is not null && SameReview(existing, userId, request)) { await tx.CommitAsync(ct); return true; }
                throw new ReviewRuleException("This consultation has already been reviewed.");
            }
            if (companyReview is not null && (!consultation.RowVersion.SequenceEqual(companyReview.Version) || companyReview.ExpiresAt <= DateTime.UtcNow))
                throw new DbUpdateConcurrencyException("The reservation changed or your review form expired. Open it again.");

            consultation.Status = "completed";
            db.Reviews.Add(new Review
            {
                AuthorId = userId,
                ConsultationId = consultation.Id,
                Rating = request.Rating,
                Tags = Clean(request.Tags),
                Comment = Clean(request.Comment),
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
            var average = await ExpertReviewQuery.Eligible(db, consultation.ExpertId,
                NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.JordanNow)
                .Select(r => (double?)r.Rating).AverageAsync(ct);
            var expert = await db.Experts.SingleAsync(item => item.Id == consultation.ExpertId, ct);
            expert.RatingAvg = (decimal?)average;
        }
        if (companyReview is not null)
            db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "company_review_published", Detail = $"Review published for {companyReview.Kind} {companyReview.TargetId}." });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<ReviewResponse>> ForSpaceAsync(int spaceId, CancellationToken ct) =>
        await (from review in SpaceReviewQuery.Eligible(db, NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.JordanNow).AsNoTracking()
               join booking in db.Bookings.AsNoTracking() on review.BookingId equals booking.Id
               join author in db.Users.AsNoTracking() on review.AuthorId equals author.Id
               where booking.SpaceId == spaceId && booking.Status == "completed"
               orderby review.CreatedAt descending
               select new ReviewResponse(review.Id, review.AuthorId, author.Name, review.Rating, review.Tags, review.Comment, review.CreatedAt))
            .Take(100).ToListAsync(ct);

    public async Task<IReadOnlyList<ReviewResponse>> ForExpertAsync(int expertId, CancellationToken ct) =>
        await (from review in ExpertReviewQuery.Eligible(db, expertId,
                   NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.JordanNow).AsNoTracking()
               join author in db.Users.AsNoTracking() on review.AuthorId equals author.Id
               where db.Experts.Any(e => e.Id == expertId && e.Status == "approved" &&
                   db.Users.Any(u => u.Id == e.UserId && u.Role == "expert" && u.Status == "active"))
               orderby review.CreatedAt descending, review.Id descending
               select new ReviewResponse(review.Id, review.AuthorId, author.Name, review.Rating, review.Tags, review.Comment, review.CreatedAt))
            .Take(100).ToListAsync(ct);

    private static bool HasEnded(DateOnly date, TimeOnly? endTime, string durationType)
    {
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        var today = DateOnly.FromDateTime(now);
        return date < today || durationType == "hourly" && date == today && (endTime.HasValue && endTime.Value <= TimeOnly.FromDateTime(now));
    }

    private static bool HasEnded(DateOnly date, TimeOnly time)
    {
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        return date.ToDateTime(time).AddHours(1) <= now;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool SameReview(Review review, int author, CreateReviewRequest request) => review.AuthorId == author &&
        review.Rating == request.Rating && review.Tags == Clean(request.Tags) && review.Comment == Clean(request.Comment);
}

public sealed class ReviewRuleException(string message) : InvalidOperationException(message);
