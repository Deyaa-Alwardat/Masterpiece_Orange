using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

public sealed class OwnerFeedbackService(NexusDbContext db, IUserProfileService profiles)
{
    private async Task<OwnerFeedbackPage?> AccountAsync(int userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Role == "owner" && u.Status == "active", ct)) return null;
        return new OwnerFeedbackPage { Profile = await profiles.GetProfileAsync(userId, ct) };
    }

    // Ownership is applied before filtering, counting, paging or selecting a review ID.
    private IQueryable<OwnerReviewItem> Cards(int ownerId) =>
        from review in SpaceReviewQuery.Eligible(db, BookingTime.JordanNow).AsNoTracking()
        join booking in db.Bookings on review.BookingId equals booking.Id
        join space in db.Spaces on booking.SpaceId equals space.Id
        join guest in db.Users on review.AuthorId equals guest.Id
        where space.OwnerId == ownerId
        select new OwnerReviewItem
        {
            Id = review.Id,
            BookingId = booking.Id,
            SpaceId = space.Id,
            Name = guest.Name,
            Rating = review.Rating,
            Comment = review.Comment,
            Tags = review.Tags,
            CreatedAt = review.CreatedAt,
            BookingDate = booking.BookingDate,
            StartTime = booking.StartTime,
            DurationType = booking.DurationType,
            SpaceName = space.Name,
            CanContact = guest.Id != ownerId && guest.Status == "active" &&
                (guest.Role == "user" || guest.Role == "company")
        };

    public async Task<OwnerFeedbackPage?> ListAsync(int userId, int? rating, string? q, string? sort, int page, CancellationToken ct, int? spaceId = null)
    {
        var model = await AccountAsync(userId, ct);
        if (model is null) return null;
        model.Q = (q ?? "").Trim(); if (model.Q.Length > 80) model.Q = model.Q[..80];
        model.Sort = OwnerFeedbackPage.NormalSort(sort);
        model.Rating = rating is >= 1 and <= 5 ? rating : null;
        model.Spaces = await db.Spaces.AsNoTracking().Where(s => s.OwnerId == userId)
            .OrderBy(s => s.Name).ThenBy(s => s.Id).Select(s => new OwnerReviewSpace(s.Id, s.Name)).ToListAsync(ct);
        if (spaceId.HasValue && !model.Spaces.Any(s => s.Id == spaceId.Value)) return null;
        model.SpaceId = spaceId;
        var cards = Cards(userId);
        // The summary covers the selected workspace, before rating and text filters.
        if (spaceId.HasValue) cards = cards.Where(r => r.SpaceId == spaceId.Value);
        var reviews = cards;
        var spread = await reviews.GroupBy(r => r.Rating).Select(g => new { Rating = g.Key, Count = g.Count() }).ToListAsync(ct);
        model.Distribution = Enumerable.Range(1, 5).Reverse().Select(n => new OwnerRatingCount(n, spread.Where(x => x.Rating == n).Sum(x => x.Count))).ToList();
        model.AllCount = spread.Sum(x => x.Count);
        model.Average = model.AllCount == 0 ? null : spread.Sum(x => (decimal)x.Rating * x.Count) / model.AllCount;
        model.FiveStarCount = spread.Where(x => x.Rating == 5).Sum(x => x.Count);
        if (model.Rating.HasValue) cards = cards.Where(r => r.Rating == model.Rating.Value);
        if (model.Q.Length > 0) cards = cards.Where(r => r.Name.Contains(model.Q) || (r.Comment != null && r.Comment.Contains(model.Q)));
        model.Total = await cards.CountAsync(ct);
        model.Pages = Math.Max(1, (model.Total + 11) / 12);
        model.Page = Math.Clamp(page, 1, model.Pages);
        var ordered = model.Sort switch
        {
            "oldest" => cards.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id),
            "highest" => cards.OrderByDescending(r => r.Rating).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id),
            "lowest" => cards.OrderBy(r => r.Rating).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id),
            _ => cards.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
        };
        model.Items = await ordered.Skip((model.Page - 1) * 12).Take(12).ToListAsync(ct);
        return model;
    }

    public async Task<OwnerFeedbackPage?> DetailsAsync(int userId, int reviewId, CancellationToken ct)
    {
        if (reviewId < 1) return null;
        var model = await AccountAsync(userId, ct);
        if (model is null) return null;
        model.Selected = await Cards(userId).SingleOrDefaultAsync(r => r.Id == reviewId, ct);
        return model.Selected is null ? null : model;
    }
}
