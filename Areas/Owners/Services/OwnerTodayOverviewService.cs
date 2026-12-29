using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

// Read-only projection. No expiry worker, assistant model or workflow action runs here.
public sealed class OwnerTodayOverviewService(NexusDbContext db)
{
    public Task<OwnerTodayOverviewPage> LoadAsync(int ownerId, CancellationToken ct) =>
        LoadAsync(ownerId, DateTime.UtcNow, ct);

    // One clock value is shared by every cutoff and timestamp, including tests at Amman midnight.
    public static IQueryable<Booking> DecisionRequests(IQueryable<Booking> bookings, DateTime utcNow)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), BookingTime.Jordan);
        var date = DateOnly.FromDateTime(local);
        var time = TimeOnly.FromDateTime(local);
        return bookings.Where(b => b.Status == "pending" && b.PaymentStatus == "unpaid" &&
            (b.ReviewBy == null || b.ReviewBy > utcNow) &&
            (b.BookingDate > date || b.BookingDate == date && (b.StartTime ?? new TimeOnly(9, 0)) > time));
    }

    public async Task<OwnerTodayOverviewPage> LoadAsync(int ownerId, DateTime utcNow, CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == ownerId && u.Role == "owner" && u.Status == "active", ct))
            throw new UnauthorizedAccessException();
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), BookingTime.Jordan);
        var today = DateOnly.FromDateTime(local);
        var page = new OwnerTodayOverviewPage { AsOfAmman = local };
        var spaces = db.Spaces.AsNoTracking().Where(s => s.OwnerId == ownerId);
        var owned = db.Bookings.AsNoTracking().Where(b => spaces.Any(s => s.Id == b.SpaceId));
        var decisions = DecisionRequests(owned.Where(b => spaces.Any(s => s.Id == b.SpaceId && s.Status == "active")), utcNow);
        var visits = owned.Where(b => b.BookingDate == today && b.Status == "confirmed" && b.PaymentStatus == "paid");
        async Task<List<OwnerTodayBooking>> Cards(IQueryable<Booking> query, bool byDeadline) {
            var rows = from b in query
                       join space in spaces on b.SpaceId equals space.Id
                       join guest in db.Users.AsNoTracking() on b.UserId equals guest.Id
                       orderby (byDeadline ? (DateTime?)b.CreatedAt : null) descending, (byDeadline ? b.Id : 0) descending, b.BookingDate, b.StartTime, b.Id
                       select new OwnerTodayBooking(b.Id, b.BookedBy ?? guest.Name, space.Name,
                           b.BookingDate, b.StartTime, b.EndTime, b.DurationType, b.ReviewBy);
            return await rows.Take(OwnerTodayOverviewPage.Limit).ToListAsync(ct);
        }
        page.DecisionCount = await decisions.CountAsync(ct);
        page.VisitCount = await visits.CountAsync(ct);
        page.Decisions = await Cards(decisions, true);
        page.Visits = await Cards(visits, false);
        // Match the ownership and booking-unit relationship required by the existing service details page.
        var services = from request in db.ServiceRequests.AsNoTracking()
                       join booking in owned on request.BookingId equals booking.Id
                       join space in spaces on booking.SpaceId equals space.Id
                       join unit in db.Units.AsNoTracking() on request.UnitId equals unit.Id
                       join service in db.Services.AsNoTracking() on request.ServiceId equals service.Id
                       where (request.Status == "open" || request.Status == "progress") &&
                             booking.PaymentStatus == "paid" && (booking.Status == "confirmed" || booking.Status == "completed") &&
                             unit.SpaceId == space.Id && service.Kind == "desk_service" &&
                             db.BookingUnits.Any(link => link.BookingId == booking.Id && link.UnitId == unit.Id)
                       orderby request.CreatedAt descending, request.Id descending
                       select new OwnerTodayService(request.Id, booking.Id, space.Name, service.Name,
                           unit.Name ?? unit.Code, request.Status);
        page.ServiceCount = await services.CountAsync(ct);
        page.Services = await services.Take(OwnerTodayOverviewPage.Limit).ToListAsync(ct);
        return page;
    }
}
