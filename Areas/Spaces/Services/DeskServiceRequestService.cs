using Microsoft.EntityFrameworkCore;
using System.Data;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public class DeskServiceRequestService(NexusDbContext db)
{
    public async Task<IReadOnlyList<ServiceRequestResponse>> GetMineAsync(int userId, CancellationToken ct, bool memberOnly = false, int? bookingId = null)
    {
        return await Query().Where(item => item.Booking.UserId == userId && (!memberOnly || item.Booking.CompanyId == null) && (!bookingId.HasValue || item.Booking.Id == bookingId.Value))
            .OrderByDescending(item => item.Request.CreatedAt).ThenByDescending(item => item.Request.Id).Take(100)
            .Select(item => new ServiceRequestResponse(item.Request.Id, item.Request.BookingId,
                item.Request.UnitId, item.Unit.Name ?? item.Unit.Code, item.Request.ServiceId, item.Service.Name,
                item.Request.Note, item.Request.Status, item.Request.CreatedAt)).ToListAsync(ct);
    }

    public async Task<ServiceRequestResponse> CreateAsync(int userId, CreateServiceRequest request, CancellationToken ct, bool memberActiveOnly = false)
    {
        var created = await CreateBatchAsync(userId, request.BookingId, request.UnitId, [request.ServiceId], request.Note, ct, memberActiveOnly);
        return created[0];
    }

    public async Task<IReadOnlyList<ServiceRequestResponse>> CreateBatchAsync(int userId, int bookingId, int unitId,
        IReadOnlyCollection<int> serviceIds, string? note, CancellationToken ct, bool memberActiveOnly = false)
    {
        var selected = serviceIds.Distinct().ToArray();
        if (selected.Length == 0 || selected.Any(id => id <= 0))
            throw new DeskServiceRuleException("Select at least one desk service.");

        var eligibleBookings = memberActiveOnly ? ActiveMemberBookings(userId) : db.Bookings.AsQueryable();
        var booking = await eligibleBookings.SingleOrDefaultAsync(item => item.Id == bookingId && item.UserId == userId &&
            (item.Status == "confirmed" || item.Status == "completed") && item.PaymentStatus == "paid", ct)
            ?? throw new InvalidOperationException(memberActiveOnly ? "An active paid workspace booking is required for desk services." : "A paid, confirmed booking is required for desk services.");
        var unit = await (from link in db.BookingUnits
            join reserved in db.Units on link.UnitId equals reserved.Id
            where link.BookingId == booking.Id && link.UnitId == unitId && reserved.SpaceId == booking.SpaceId
            select new { Label = reserved.Name ?? reserved.Code }).SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("This unit is not part of your booking.");
        var services = await db.Services.Where(item => selected.Contains(item.Id) && item.Kind == "desk_service")
            .ToDictionaryAsync(item => item.Id, item => item.Name, ct);
        if (services.Count != selected.Length)
            throw new InvalidOperationException("This desk service is unavailable.");

        var ownerId = await db.Spaces.Where(space => space.Id == booking.SpaceId).Select(space => space.OwnerId).SingleAsync(ct);
        var createdAt = DateTime.UtcNow;
        var cleanedNote = Clean(note);
        var items = selected.Select(serviceId => new ServiceRequest
        {
            BookingId = booking.Id,
            UnitId = unitId,
            ServiceId = serviceId,
            Note = cleanedNote,
            Status = "open",
            CreatedAt = createdAt
        }).ToArray();
        db.ServiceRequests.AddRange(items);
        db.Notifications.Add(new Notification
        {
            UserId = ownerId,
            BookingId = booking.Id,
            Type = "request",
            Title = items.Length == 1 ? "New desk service request" : "New desk service requests",
            Body = items.Length == 1 ? $"A guest requested {services[items[0].ServiceId]}." : "A guest requested multiple desk services."
        });
        // Persist the whole selection and owner notification together.
        await db.SaveChangesAsync(ct);
        return items.Select(item => new ServiceRequestResponse(item.Id, item.BookingId, item.UnitId, unit.Label,
            item.ServiceId, services[item.ServiceId], item.Note, item.Status, item.CreatedAt)).ToArray();
    }

    private IQueryable<Core.Entities.Payments.Booking> ActiveMemberBookings(int userId)
    {
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        var date = DateOnly.FromDateTime(localNow);
        var time = TimeOnly.FromDateTime(localNow);
        return db.Bookings.Where(b => b.UserId == userId && b.CompanyId == null && b.Status == "confirmed" && b.PaymentStatus == "paid" && b.BookingDate == date && (b.DurationType != "hourly" || (b.StartTime <= time && b.EndTime > time)));
    }

    public async Task<IReadOnlyList<MemberDeskChoice>> MemberChoicesAsync(int userId, CancellationToken ct, int? bookingId = null) =>
        await (from booking in ActiveMemberBookings(userId).AsNoTracking()
               join link in db.BookingUnits.AsNoTracking() on booking.Id equals link.BookingId
               join unit in db.Units.AsNoTracking() on link.UnitId equals unit.Id
               join space in db.Spaces.AsNoTracking() on booking.SpaceId equals space.Id
               where unit.SpaceId == space.Id && (!bookingId.HasValue || booking.Id == bookingId.Value)
               orderby booking.BookingDate, booking.Id, unit.Id
               select new MemberDeskChoice(booking.Id, unit.Id, space.Name, unit.Name ?? unit.Code, booking.BookingDate, booking.StartTime, booking.EndTime)).ToListAsync(ct);

    public async Task<IReadOnlyList<DeskCatalogItem>> CatalogAsync(CancellationToken ct) =>
        await db.Services.AsNoTracking().Where(s => s.Kind == "desk_service").OrderBy(s => s.Id).Select(s => new DeskCatalogItem(s.Id, s.Code, s.Name)).ToListAsync(ct);

    public async Task<IReadOnlyList<ServiceRequestResponse>> GetOwnerQueueAsync(int ownerId, bool isAdmin, CancellationToken ct)
    {
        return await Query().Where(item => item.Request.Status != "done" && (isAdmin || item.Space.OwnerId == ownerId))
            .OrderByDescending(item => item.Request.CreatedAt).ThenByDescending(item => item.Request.Id).Take(200)
            .Select(item => new ServiceRequestResponse(item.Request.Id, item.Request.BookingId,
                item.Request.UnitId, item.Unit.Name ?? item.Unit.Code, item.Request.ServiceId, item.Service.Name,
                item.Request.Note, item.Request.Status, item.Request.CreatedAt)).ToListAsync(ct);
    }

    public async Task<bool> UpdateStatusAsync(int requestId, int actorId, bool isAdmin, string status, CancellationToken ct,
        string? expectedStatus = null, string? expectedStamp = null)
    {
        if (status is not ("progress" or "done")) throw new DeskServiceRuleException("Choose progress or done.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id={actorId}", ct);
        var role = isAdmin ? "admin" : "owner";
        if (!await db.Users.AnyAsync(u => u.Id == actorId && u.Role == role && u.Status == "active" && (expectedStamp == null || u.SecurityStamp == expectedStamp), ct))
            throw new DeskServiceRuleException("Your account is no longer authorised for this action. Sign in again.");
        var result = await (from request in db.ServiceRequests
            join booking in db.Bookings on request.BookingId equals booking.Id
            join space in db.Spaces on booking.SpaceId equals space.Id
            join unit in db.Units on request.UnitId equals unit.Id
            join service in db.Services on request.ServiceId equals service.Id
            where request.Id == requestId && (isAdmin || space.OwnerId == actorId) && unit.SpaceId == space.Id && service.Kind == "desk_service" &&
                db.BookingUnits.Any(bu => bu.BookingId == booking.Id && bu.UnitId == unit.Id)
            select new { Request = request, Space = space, Booking = booking }).SingleOrDefaultAsync(ct);
        if (result is null) return false;
        if (expectedStatus is not null && result.Request.Status != expectedStatus) throw new DbUpdateConcurrencyException();
        if (result.Request.Status != (status == "progress" ? "open" : "progress"))
            throw new DeskServiceRuleException("Service requests must move from open to in progress, then completed.");
        if (result.Booking.Status is not ("confirmed" or "completed") || result.Booking.PaymentStatus != "paid")
            throw new DeskServiceRuleException("This service request belongs to a booking that is no longer paid and confirmed.");
        result.Request.Status = status;
        db.Notifications.Add(new Notification { UserId = result.Booking.UserId, BookingId = result.Booking.Id,
            Type = status == "done" ? "approved" : "request", Title = status == "done" ? "Desk service completed" : "Desk service in progress",
            Body = status == "done" ? "Your requested desk service has been completed." : "Your requested desk service is in progress." });
        db.AuditLog.Add(new AuditLog { ActorId = actorId, Action = "desk_service_status_updated", Detail = $"Service request {requestId}: {status}." });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private IQueryable<RequestRow> Query() =>
        from request in db.ServiceRequests.AsNoTracking()
        join booking in db.Bookings.AsNoTracking() on request.BookingId equals booking.Id
        join space in db.Spaces.AsNoTracking() on booking.SpaceId equals space.Id
        join unit in db.Units.AsNoTracking() on request.UnitId equals unit.Id
        join service in db.Services.AsNoTracking() on request.ServiceId equals service.Id
        select new RequestRow { Request = request, Booking = booking, Space = space, Unit = unit, Service = service };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class RequestRow
    {
        public ServiceRequest Request { get; init; } = null!;
        public Core.Entities.Payments.Booking Booking { get; init; } = null!;
        public Core.Entities.Spaces.Space Space { get; init; } = null!;
        public Unit Unit { get; init; } = null!;
        public Service Service { get; init; } = null!;
    }
}

public sealed class DeskServiceRuleException(string message) : InvalidOperationException(message);
