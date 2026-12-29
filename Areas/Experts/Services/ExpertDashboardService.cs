using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Services;

public sealed class ExpertDashboardService(NexusDbContext db, IUserProfileService profiles, PayoutService payouts)
{
    public async Task<ExpertDashboardPage> LoadAsync(int userId, CancellationToken ct)
    {
        var page = new ExpertDashboardPage { Profile = await profiles.GetProfileAsync(userId, ct) };
        var expert = await db.Experts.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId, ct);
        if (expert is null) return page;
        page.Status = expert.Status;
        var now = BookingTime.JordanNow;
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        // Start with the signed-in expert's ID; never accept an expert ID from the browser.
        var sessions = db.Consultations.AsNoTracking().Where(c => c.ExpertId == expert.Id);
        var future = sessions.Where(c => c.SessionDate > today || c.SessionDate == today && c.SessionTime > time);
        var requests = future.Where(c => c.Status == "requested");
        var upcoming = future.Where(c => c.Status == "confirmed" && c.PaymentStatus == "paid");
        page.RequestsCount = await requests.CountAsync(ct);
        page.UpcomingCount = await upcoming.CountAsync(ct);
        async Task<List<ExpertSessionCard>> Cards(IQueryable<Consultation> query, int limit, bool newest = false) =>
            await (from c in query join u in db.Users on c.UserId equals u.Id
                   join s in db.Spaces on c.SpaceId equals s.Id into places from s in places.DefaultIfEmpty()
                   orderby (newest ? (DateTime?)c.CreatedAt : null) descending, (newest ? c.Id : 0) descending, c.SessionDate, c.SessionTime, c.Id
                   select new ExpertSessionCard(c.Id, u.Name, c.SessionDate, c.SessionTime, c.Mode,
                       c.Topic, s == null ? null : s.Name, c.Status, c.RowVersion)).Take(limit).ToListAsync(ct);
        page.Requests = await Cards(requests, 20, true);
        page.Upcoming = await Cards(upcoming, 6);
        var reviews = NEXUS_Masterpiece_Orange.Areas.Common.Services.ExpertReviewQuery.Eligible(db, expert.Id, now).AsNoTracking();
        page.ReviewsCount = await reviews.CountAsync(ct);
        page.Rating = page.ReviewsCount == 0 ? null : await reviews.AverageAsync(r => (decimal)r.Rating, ct);
        page.Feedback = await reviews.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(3).Select(r => new ExpertFeedbackCard(r.Rating, r.Comment, r.CreatedAt)).ToListAsync(ct);
        var counts = await reviews.GroupBy(r => r.Rating).Select(g => new { Rating = g.Key, Count = g.Count() }).ToListAsync(ct);
        page.Stars = Enumerable.Range(1, 5).Reverse().Select(n => new ExpertChartPoint(n + " ★", counts.Where(x => x.Rating == n).Sum(x => x.Count))).ToList();
        var formats = await sessions.Where(c => c.Status != "declined" && c.Status != "cancelled")
            .GroupBy(c => c.Mode).Select(g => new { Mode = g.Key, Count = g.Count() }).ToListAsync(ct);
        page.Formats = formats.Select(f => new ExpertChartPoint(f.Mode == "online" ? "Online" : "In person", f.Count)).ToList();
        // Use the existing SQL earnings rules, including commissions, discounts and reserved payouts.
        var earnings = await payouts.GetMineAsync(userId, "expert", ct);
        page.Available = earnings.Available;
        var monthKey = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        page.UpcomingEarnings = earnings.Items.Where(i => i.Status == "confirmed" && i.Date.StartsWith(monthKey, StringComparison.Ordinal)).Sum(i => i.Net);
        page.EarnedThisMonth = earnings.Items.Where(i => i.Status == "completed" && i.Date.StartsWith(monthKey, StringComparison.Ordinal)).Sum(i => i.Net);
        for (var offset = -5; offset <= 0; offset++)
        {
            var month = new DateTime(now.Year, now.Month, 1).AddMonths(offset);
            var key = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            page.Earnings.Add(new(month.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                earnings.Items.Where(i => i.Status == "completed" && i.Date.StartsWith(key, StringComparison.Ordinal)).Sum(i => i.Net)));
        }
        return page;
    }
}
