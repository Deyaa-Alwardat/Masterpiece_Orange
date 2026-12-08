using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

// Administration reads the original customer reviews; this service never edits a rating or reservation.
public sealed class AdminReviewsService(NexusDbContext db)
{
    private async Task<string> RequireAdminAsync(int actor, string stamp, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Id == actor && u.Role == "admin" && u.Status == "active" && u.SecurityStamp == stamp)
            .Select(u => u.Name).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();

    private IQueryable<AdminReviewItem> Rows(DateTime now)
    {
        var spaceReviews = SpaceReviewQuery.Eligible(db, now);
        var expertReviews = ExpertReviewQuery.EligibleAll(db, now);
        return from review in db.Reviews.AsNoTracking()
               join author in db.Users on review.AuthorId equals author.Id
               join booking in db.Bookings on review.BookingId equals booking.Id into bookings
               from booking in bookings.DefaultIfEmpty()
               join space in db.Spaces on booking.SpaceId equals space.Id into spaces
               from space in spaces.DefaultIfEmpty()
               join session in db.Consultations on review.ConsultationId equals session.Id into sessions
               from session in sessions.DefaultIfEmpty()
               join expert in db.Experts on session.ExpertId equals expert.Id into experts
               from expert in experts.DefaultIfEmpty()
               join expertUser in db.Users on expert.UserId equals expertUser.Id into expertUsers
               from expertUser in expertUsers.DefaultIfEmpty()
               select new AdminReviewItem
               {
                   Id = review.Id,
                   Kind = review.BookingId.HasValue ? "spaces" : "sessions",
                   AuthorId = review.AuthorId,
                   Author = author.Name,
                   AuthorRole = author.Role,
                   Rating = review.Rating,
                   Comment = review.Comment,
                   Tags = review.Tags,
                   CreatedAt = review.CreatedAt,
                   ReservationId = review.BookingId ?? review.ConsultationId!.Value,
                   ProviderId = booking != null ? booking.SpaceId : session.ExpertId,
                   Provider = booking != null ? space.Name : expertUser.Name,
                   ProviderStatus = booking != null ? space.Status : expert.Status,
                   CustomerId = booking != null ? booking.UserId : session.UserId,
                   Date = booking != null ? booking.BookingDate : session.SessionDate,
                   Start = booking != null ? booking.StartTime : session.SessionTime,
                   End = booking != null ? booking.EndTime : null,
                   Duration = booking != null ? booking.DurationType : "hourly",
                   Status = booking != null ? booking.Status : session.Status,
                   Payment = booking != null ? booking.PaymentStatus : session.PaymentStatus,
                   CompanyId = booking != null ? booking.CompanyId : session.CompanyId,
                   Included = spaceReviews.Any(r => r.Id == review.Id) || expertReviews.Any(r => r.Id == review.Id)
               };
    }

    public async Task<AdminReviewsPage> ListAsync(int actor, string stamp, AdminReviewsQuery query, CancellationToken ct)
    {
        var page = new AdminReviewsPage { Name = await RequireAdminAsync(actor, stamp, ct), Query = query };
        var rows = Rows(BookingTime.JordanNow);
        if (query.Kind != "all") rows = rows.Where(r => r.Kind == query.Kind);
        if (query.Rating.HasValue) rows = rows.Where(r => r.Rating == query.Rating.Value);
        if (!string.IsNullOrWhiteSpace(query.AuthorRole)) rows = rows.Where(r => r.AuthorRole == query.AuthorRole);
        if (query.Eligibility == "included") rows = rows.Where(r => r.Included);
        if (query.Eligibility == "excluded") rows = rows.Where(r => !r.Included);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            if (term.StartsWith("REV-", StringComparison.OrdinalIgnoreCase) && int.TryParse(term.AsSpan(4), out var reviewId)) rows = rows.Where(r => r.Id == reviewId);
            else if (term.StartsWith("BK-", StringComparison.OrdinalIgnoreCase) && int.TryParse(term.AsSpan(3), out var bookingId)) rows = rows.Where(r => r.Kind == "spaces" && r.ReservationId == bookingId);
            else if (term.StartsWith("EX-", StringComparison.OrdinalIgnoreCase) && int.TryParse(term.AsSpan(3), out var sessionId)) rows = rows.Where(r => r.Kind == "sessions" && r.ReservationId == sessionId);
            else { int.TryParse(term, out var id); rows = rows.Where(r => r.Id == id || r.ReservationId == id || r.Author.Contains(term) || r.Provider.Contains(term) || r.Comment != null && r.Comment.Contains(term)); }
        }
        page.Total = await rows.CountAsync(ct);
        var spread = await rows.Where(r => r.Included).GroupBy(r => r.Rating).Select(g => new { Rating = g.Key, Count = g.Count() }).ToListAsync(ct);
        page.Included = spread.Sum(r => r.Count);
        page.Average = page.Included == 0 ? null : spread.Sum(r => (decimal)r.Rating * r.Count) / page.Included;
        page.Spread = Enumerable.Range(1, 5).Reverse().Select(rating => new AdminReviewRating(rating, spread.Where(r => r.Rating == rating).Sum(r => r.Count))).ToList();
        query.Page = Math.Clamp(query.Page, 1, page.Pages);
        var ordered = query.Sort switch
        {
            "oldest" => rows.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id),
            "highest" => rows.OrderByDescending(r => r.Rating).ThenByDescending(r => r.Id),
            "lowest" => rows.OrderBy(r => r.Rating).ThenByDescending(r => r.Id),
            _ => rows.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
        };
        page.Items = await ordered.Skip((query.Page - 1) * 12).Take(12).ToListAsync(ct);
        return page;
    }

    public async Task<AdminReviewsPage?> DetailsAsync(int actor, string stamp, int id, CancellationToken ct)
    {
        var page = new AdminReviewsPage { Name = await RequireAdminAsync(actor, stamp, ct) };
        var now = BookingTime.JordanNow;
        page.Item = await Rows(now).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (page.Item is null) return null;
        page.EligibilityReason = AdminReviewsPage.Reason(page.Item);
        var provider = Rows(now).Where(r => r.Kind == page.Item.Kind && r.ProviderId == page.Item.ProviderId && r.Included);
        page.ProviderCount = await provider.CountAsync(ct);
        page.ProviderAverage = await provider.Select(r => (decimal?)r.Rating).AverageAsync(ct);
        return page;
    }
}
