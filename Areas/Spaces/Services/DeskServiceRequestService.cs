using Microsoft.EntityFrameworkCore;
using System.Data;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public class DeskServiceRequestService(NexusDbContext db)
{
    public async Task<IReadOnlyList<ServiceRequestResponse>> GetMineAsync(int userId, CancellationToken ct)
    {
        return await Query().Where(item => item.Booking.UserId == userId)
            .OrderByDescending(item => item.Request.CreatedAt).Take(100)
            .Select(item => new ServiceRequestResponse(item.Request.Id, item.Request.BookingId,
                item.Request.UnitId, item.Unit.Name ?? item.Unit.Code, item.Request.ServiceId, item.Service.Name,
                item.Request.Note, item.Request.Status, item.Request.CreatedAt)).ToListAsync(ct);
    }

    public async Task<ServiceRequestResponse> CreateAsync(int userId, CreateServiceRequest request, CancellationToken ct)
    {
        var booking = await db.Bookings.SingleOrDefaultAsync(item => item.Id == request.BookingId && item.UserId == userId &&
            (item.Status == "confirmed" || item.Status == "completed") && item.PaymentStatus == "paid", ct)
            ?? throw new InvalidOperationException("A paid, confirmed booking is required for desk services.");
        var unitIsBooked = await db.BookingUnits.AnyAsync(item => item.BookingId == booking.Id && item.UnitId == request.UnitId, ct);
        if (!unitIsBooked) throw new InvalidOperationException("This unit is not part of your booking.");
        var service = await db.Services.SingleOrDefaultAsync(item => item.Id == request.ServiceId && item.Kind == "desk_service", ct)
            ?? throw new InvalidOperationException("This desk service is unavailable.");
        var item = new ServiceRequest
        {
            BookingId = booking.Id,
            UnitId = request.UnitId,
            ServiceId = service.Id,
            Note = Clean(request.Note),
            Status = "open",
            CreatedAt = DateTime.UtcNow
        };
        db.ServiceRequests.Add(item);
        var ownerId = await db.Spaces.Where(space => space.Id == booking.SpaceId).Select(space => space.OwnerId).SingleAsync(ct);
        db.Notifications.Add(new Notification
        {
            UserId = ownerId,
            BookingId = booking.Id,
            Type = "request",
            Title = "New desk service request",
            Body = $"A guest requested {service.Name}."
        });
        await db.SaveChangesAsync(ct);
        var unitLabel = await db.Units.Where(unit => unit.Id == item.UnitId).Select(unit => unit.Name ?? unit.Code).SingleAsync(ct);
        return new ServiceRequestResponse(item.Id, item.BookingId, item.UnitId, unitLabel,
            item.ServiceId, service.Name, item.Note, item.Status, item.CreatedAt);
    }

    public async Task<IReadOnlyList<ServiceRequestResponse>> GetOwnerQueueAsync(int ownerId, bool isAdmin, CancellationToken ct)
    {
        return await Query().Where(item => item.Request.Status != "done" && (isAdmin || item.Space.OwnerId == ownerId))
            .OrderBy(item => item.Request.CreatedAt).Take(200)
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
        select new RequestRow(request, booking, space, unit, service);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private record RequestRow(ServiceRequest Request, Core.Entities.Payments.Booking Booking,
        Core.Entities.Spaces.Space Space, Unit Unit, Service Service);
}

public sealed class DeskServiceRuleException(string message) : InvalidOperationException(message);
