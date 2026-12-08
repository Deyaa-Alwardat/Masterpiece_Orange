using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Services;

public sealed class ExpertFeedbackService(NexusDbContext db, IUserProfileService profiles)
{
    private async Task<ExpertFeedbackPage?> AccountAsync(int userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Role == "expert" && u.Status == "active", ct)) return null;
        return new ExpertFeedbackPage { Profile = await profiles.GetProfileAsync(userId, ct) };
    }

    private IQueryable<ExpertReviewItem> Cards(IQueryable<Review> reviews) =>
        from review in reviews.AsNoTracking()
        join session in db.Consultations on review.ConsultationId equals session.Id
        join client in db.Users on review.AuthorId equals client.Id
        select new ExpertReviewItem { Id = review.Id, SessionId = session.Id, Name = client.Name,
            Rating = review.Rating, Comment = review.Comment, Tags = review.Tags, CreatedAt = review.CreatedAt,
            SessionDate = session.SessionDate, SessionTime = session.SessionTime, Mode = session.Mode };

    public async Task<ExpertFeedbackPage?> ListAsync(int userId, int? rating, string? q, string? sort, int page, CancellationToken ct)
    {
        var model = await AccountAsync(userId, ct);
        if (model is null) return null;
        model.Q = (q ?? "").Trim(); if (model.Q.Length > 80) model.Q = model.Q[..80];
        model.Sort = ExpertFeedbackPage.NormalSort(sort);
        model.Rating = rating is >= 1 and <= 5 ? rating : null;
        var expert = await db.Experts.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId, ct);
        if (expert is null) return model;
        model.ExpertStatus = expert.Status;
        var reviews = ExpertReviewQuery.Eligible(db, expert.Id, BookingTime.JordanNow).AsNoTracking();
        var spread = await reviews.GroupBy(r => r.Rating).Select(g => new { Rating = g.Key, Count = g.Count() }).ToListAsync(ct);
        model.Distribution = Enumerable.Range(1, 5).Reverse().Select(n => new ExpertRatingCount(n, spread.Where(x => x.Rating == n).Sum(x => x.Count))).ToList();
        model.AllCount = spread.Sum(x => x.Count);
        model.Average = model.AllCount == 0 ? null : spread.Sum(x => (decimal)x.Rating * x.Count) / model.AllCount;
        model.FiveStarCount = spread.Where(x => x.Rating == 5).Sum(x => x.Count);
        var cards = Cards(reviews);
        if (model.Rating.HasValue) cards = cards.Where(r => r.Rating == model.Rating.Value);
        if (model.Q.Length > 0) cards = cards.Where(r => r.Name.Contains(model.Q) || (r.Comment != null && r.Comment.Contains(model.Q)));
        model.Total = await cards.CountAsync(ct);
        model.Pages = Math.Max(1, (model.Total + 11) / 12);
        model.Page = Math.Clamp(page, 1, Math.Min(1000, model.Pages));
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

    public async Task<ExpertFeedbackPage?> DetailsAsync(int userId, int reviewId, CancellationToken ct)
    {
        if (reviewId < 1) return null;
        var model = await AccountAsync(userId, ct);
        if (model is null) return null;
        var expert = await db.Experts.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId, ct);
        if (expert is null) return null;
        model.ExpertStatus = expert.Status;
        // The review ID is applied only after ownership and eligibility are established.
        model.Selected = await Cards(ExpertReviewQuery.Eligible(db, expert.Id, BookingTime.JordanNow)).SingleOrDefaultAsync(r => r.Id == reviewId, ct);
        return model.Selected is null ? null : model;
    }
}
