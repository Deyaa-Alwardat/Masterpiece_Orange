using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

public sealed class OwnerDashboardService(NexusDbContext db, IUserProfileService profiles, PayoutService payouts)
{
    public async Task<OwnerDashboardPage> LoadAsync(int ownerId, CancellationToken ct)
    {
        var page = new OwnerDashboardPage { Profile = await profiles.GetProfileAsync(ownerId, ct) };
        var now = BookingTime.JordanNow;
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        // All queries start with the authenticated owner's spaces, never a posted owner ID.
        var spaces = db.Spaces.AsNoTracking().Where(s => s.OwnerId == ownerId);
        var removalRequests = WorkspaceRemovalRules.Requests(db);
        var inventory = spaces.Where(s => !removalRequests.Any(a => a.SpaceId == s.Id && a.Status == "approved"));
        var bookings = db.Bookings.AsNoTracking().Where(b => spaces.Any(s => s.Id == b.SpaceId));
        var pending = OwnerTodayOverviewService.DecisionRequests(bookings.Where(b => spaces.Any(s => s.Id == b.SpaceId && s.Status == "active")), DateTime.UtcNow);
        page.TotalSpaces = await inventory.CountAsync(ct);
        page.ActiveSpaces = await spaces.CountAsync(s => s.Status == "active", ct);
        page.PendingSpaces = await spaces.CountAsync(s => s.Status == "pending", ct);
        page.PendingRequests = await pending.CountAsync(ct);
        var todayBookings = bookings.Where(b => b.BookingDate == today && b.Status == "confirmed" && b.PaymentStatus == "paid");
        page.TodayCount = await todayBookings.CountAsync(ct);
        var units = db.Units.AsNoTracking().Where(u => !u.IsBlocked && spaces.Any(s => s.Id == u.SpaceId && s.Status == "active"));
        page.BookableUnits = await units.CountAsync(ct);
        // Count each unit once, including overlapping legacy records. Unpaid reservations are not occupied.
        page.OccupiedUnits = await units.CountAsync(u => db.BookingUnits.Any(bu => bu.UnitId == u.Id &&
            todayBookings.Any(b => b.Id == bu.BookingId &&
                ((b.StartTime??new TimeOnly(9,0))<=time && (b.EndTime==null||b.EndTime>time)))), ct);
        async Task<List<OwnerBookingCard>> Cards(IQueryable<Core.Entities.Payments.Booking> query, int limit, bool newest = false) =>
            await (from b in query join s in spaces on b.SpaceId equals s.Id
                   join u in db.Users.AsNoTracking() on b.UserId equals u.Id
                   orderby (newest ? (DateTime?)b.CreatedAt : null) descending, (newest ? b.Id : 0) descending, b.BookingDate, b.StartTime, b.Id
                   select new OwnerBookingCard(b.Id, u.Name, s.Name, b.BookingDate, b.StartTime, b.EndTime,
                       b.DurationType, b.Status, b.PaymentStatus, b.TotalFee, b.RowVersion)).Take(limit).ToListAsync(ct);
        page.Requests = await Cards(pending, 20, true);
        page.Today = await Cards(todayBookings, 12);
        page.Spaces = await inventory.OrderBy(s => s.Name).ThenBy(s => s.Id).Take(6)
            .Select(s => new OwnerSpaceCard(s.Id, s.Name, s.City, s.Status, db.Units.Count(u => u.SpaceId == s.Id && !u.IsBlocked))).ToListAsync(ct);
        var services = from r in db.ServiceRequests.AsNoTracking()
                       join b in bookings on r.BookingId equals b.Id
                       join s in spaces on b.SpaceId equals s.Id
                       join service in db.Services.AsNoTracking() on r.ServiceId equals service.Id
                       join unit in db.Units.AsNoTracking() on r.UnitId equals unit.Id
                       where (r.Status == "open" || r.Status == "progress") && b.PaymentStatus == "paid" &&
                             (b.Status == "confirmed" || b.Status == "completed") && unit.SpaceId == b.SpaceId &&
                             service.Kind == "desk_service" && db.BookingUnits.Any(link => link.BookingId == b.Id && link.UnitId == unit.Id)
                       orderby r.CreatedAt descending, r.Id descending
                       select new OwnerServiceCard(r.Id, s.Name, service.Name, unit.Name ?? unit.Code, r.Status);
        page.OpenServices = await services.CountAsync(ct);
        page.Services = await services.Take(6).ToListAsync(ct);
        var earnings = await payouts.GetMineAsync(ownerId, "owner", ct);
        page.Available = earnings.Available;
        page.Upcoming = earnings.Upcoming;
        var monthKey = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        page.EarnedThisMonth = earnings.Items.Where(i => i.Status == "completed" && i.Date.StartsWith(monthKey, StringComparison.Ordinal)).Sum(i => i.Net);
        for (int offset = -5; offset <= 0; offset++)
        {
            var month = new DateTime(now.Year, now.Month, 1).AddMonths(offset);
            var key = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            page.Earnings.Add(new OwnerChartPoint(month.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                earnings.Items.Where(i => i.Status == "completed" && i.Date.StartsWith(key, StringComparison.Ordinal)).Sum(i => i.Net)));
        }
        return page;
    }
}
