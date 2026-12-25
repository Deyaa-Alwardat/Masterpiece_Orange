using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

public sealed class OwnerBookingsService(NexusDbContext db, IUserProfileService profiles, IBookingWorkflowService workflow, DeskServiceRequestService deskServices, IDataProtectionProvider protection)
{
    private readonly IDataProtector reviews = protection.CreateProtector("Nexus.OwnerBookingReview.v1");
    private sealed record Review(int UserId, string Stamp, int Id, string Kind, string Action, string Version, decimal Total, decimal Penalty, string? ServiceState, string? ServiceHash, DateTime Expires);
    private IQueryable<OwnerReservation> OwnedBookings(int owner) =>
        from b in db.Bookings.AsNoTracking()
        join s in db.Spaces on b.SpaceId equals s.Id
        join guest in db.Users on b.UserId equals guest.Id
        where s.OwnerId == owner
        select new OwnerReservation
        {
            Id = b.Id,
            Guest = b.BookedBy ?? guest.Name,
            Space = s.Name,
            SpaceId = s.Id,
            SpaceStatus = s.Status,
            Date = b.BookingDate,
            CreatedAt = b.CreatedAt,
            Start = b.StartTime,
            End = b.EndTime,
            Duration = b.DurationType,
            Status = b.Status,
            Payment = b.PaymentStatus,
            PaymentMethod = b.PaymentMethod,
            CompanyBooking = b.CompanyId != null,
            HasReview = db.Reviews.Any(r => r.BookingId == b.Id && r.AuthorId == b.UserId),
            People = b.People,
            Base = b.BaseFee,
            Addons = b.AddonsFee,
            PlatformFee = b.ServiceFee,
            Discount = b.DiscountAmount,
            Total = b.TotalFee,
            Retained = b.CancelPenalty,
            CancelReason = b.CancellationReason,
            ReviewBy=b.ReviewBy, PayBy = b.PayBy,
            NoShowRecoveryEligible=b.NoShowRecoveryEligible, NoShowDeadline=b.NoShowDeadline, NoShowRecoveredAt=b.NoShowRecoveredAt,
            Version = b.RowVersion
        };
    private IQueryable<OwnerDeskRequest> OwnedServices(int owner) =>
        from r in db.ServiceRequests.AsNoTracking()
        join b in db.Bookings on r.BookingId equals b.Id
        join s in db.Spaces on b.SpaceId equals s.Id
        join guest in db.Users on b.UserId equals guest.Id
        join u in db.Units on r.UnitId equals u.Id
        join service in db.Services on r.ServiceId equals service.Id
        where s.OwnerId == owner && u.SpaceId == s.Id && service.Kind == "desk_service" && db.BookingUnits.Any(bu => bu.BookingId == b.Id && bu.UnitId == u.Id)
        select new OwnerDeskRequest
        {
            Id = r.Id,
            BookingId = b.Id,
            SpaceId = s.Id,
            Space = s.Name,
            Guest = b.BookedBy ?? guest.Name,
            Unit = u.Name ?? u.Code,
            Service = service.Name,
            Note = r.Note,
            Status = r.Status,
            BookingStatus = b.Status,
            Payment = b.PaymentStatus,
            BookingVersion = b.RowVersion,
            BookingDate = b.BookingDate,
            CreatedAt = r.CreatedAt
        };
    private IQueryable<OwnerReservation> FilterBookings(int owner, OwnerBookingsQuery q)
    {
        var rows = OwnedBookings(owner);
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var time = TimeOnly.FromDateTime(BookingTime.JordanNow);
        if (q.Status != "")
            rows = rows.Where(b => b.Status == q.Status);
        if (q.SpaceId.HasValue)
            rows = rows.Where(b => b.SpaceId == q.SpaceId);
        if (q.When == "today")
            rows = rows.Where(b => b.Date == today);
        if (q.When == "upcoming")
            rows = rows.Where(b => b.Date > today || b.Date == today && (b.Duration == "daily" || b.End == null || b.End > time));
        if (q.When == "past")
            rows = rows.Where(b => b.Date < today || b.Date == today && b.Duration == "hourly" && b.End <= time);
        if (q.Q != "")
        {
            int.TryParse(q.Q.StartsWith("B-", StringComparison.OrdinalIgnoreCase) ? q.Q[2..] : q.Q, out var id);
            rows = rows.Where(b => b.Id == id || b.Guest.Contains(q.Q) || b.Space.Contains(q.Q));
        }

        return rows;
    }

    private IQueryable<OwnerDeskRequest> FilterServices(int owner, OwnerBookingsQuery q)
    {
        var rows = OwnedServices(owner);
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        if (q.Status != "")
            rows = rows.Where(r => r.Status == q.Status);
        if (q.SpaceId.HasValue)
            rows = rows.Where(r => r.SpaceId == q.SpaceId);
        if (q.When == "today")
            rows = rows.Where(r => r.BookingDate == today);
        if (q.When == "upcoming")
            rows = rows.Where(r => r.BookingDate >= today);
        if (q.When == "past")
            rows = rows.Where(r => r.BookingDate < today);
        if (q.Q != "")
        {
            int.TryParse(q.Q.StartsWith("R-", StringComparison.OrdinalIgnoreCase) ? q.Q[2..] : q.Q, out var id);
            rows = rows.Where(r => r.Id == id || r.Space.Contains(q.Q) || r.Guest.Contains(q.Q) || r.Service.Contains(q.Q));
        }

        return rows;
    }

    public async Task<OwnerBookingsPage> ListAsync(int owner, OwnerBookingsQuery q, CancellationToken ct)
    {
        q.Normalize();
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var utc = DateTime.UtcNow;
        var page = new OwnerBookingsPage
        {
            Profile = await profiles.GetProfileAsync(owner, ct),
            Query = q
        };
        var all = OwnedBookings(owner);
        page.Requests = await all.CountAsync(b => b.Status == "pending", ct);
        page.AwaitingPayment = await all.CountAsync(b => b.Status == "approved" && (b.PayBy == null || b.PayBy > utc), ct);
        page.Today = await all.CountAsync(b => b.Date == today && b.Status == "confirmed" && b.Payment == "paid", ct);
        page.OpenServices = await OwnedServices(owner).CountAsync(r => r.Status == "open", ct);
        page.Spaces = await db.Spaces.AsNoTracking().Where(s => s.OwnerId == owner).OrderBy(s => s.Name).Select(s => new OwnerSpaceChoice(s.Id, s.Name)).ToListAsync(ct);
        if (q.Tab == "services")
        {
            var rows = FilterServices(owner, q);
            page.Count = await rows.CountAsync(ct);
            q.Page = Math.Clamp(q.Page, 1, page.Pages);
            page.Services = await rows.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Skip((q.Page - 1) * 6).Take(6).ToListAsync(ct);
        }
        else
        {
            var rows = FilterBookings(owner, q);
            page.Count = await rows.CountAsync(ct);
            q.Page = Math.Clamp(q.Page, 1, page.Pages);
            var ordered = q.When is "upcoming" or "today" ? rows.OrderBy(b => b.Date).ThenBy(b => b.Start).ThenBy(b => b.Id) : rows.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id);
            page.Bookings = await ordered.Skip((q.Page - 1) * 6).Take(6).ToListAsync(ct);
        }

        return page;
    }

    public async Task<OwnerBookingDetails?> DetailsAsync(int owner, string stamp, int id, string kind, string? intent, CancellationToken ct)
    {
        var page = new OwnerBookingDetails
        {
            Profile = await profiles.GetProfileAsync(owner, ct)
        };
        if (kind == "service")
        {
            page.Service = await OwnedServices(owner).SingleOrDefaultAsync(r => r.Id == id, ct);
            if (page.Service is null)
                return null;
        }
        else if (kind == "booking")
        {
            page.Booking = await OwnedBookings(owner).SingleOrDefaultAsync(b => b.Id == id, ct);
            if (page.Booking is null)
                return null;
            page.Units = await (
                from link in db.BookingUnits.AsNoTracking()
                join unit in db.Units on link.UnitId equals unit.Id
                where link.BookingId == id && unit.SpaceId == page.Booking.SpaceId
                orderby unit.Code
                select unit.Name == null ? unit.Code : unit.Code + " · " + unit.Name).ToListAsync(ct);
            page.Extras = await (
                from link in db.BookingServices.AsNoTracking()
                join service in db.Services on link.ServiceId equals service.Id
                where link.BookingId == id
                orderby service.Name
                select new OwnerBookingExtra(service.Name, link.Price)).ToListAsync(ct);
        }
        else
            return null;
        // The details page already shows the full reservation for personal bookings.
        // Issue the same guarded approval token there, without a second review page.
        var directApproval = (intent is null or "approve") &&
            page.Booking is { CompanyBooking: false } personal && personal.Allows("approve");
        if (directApproval)
            intent = "approve";
        if (intent is not null)
        {
            var allowed = kind == "booking" ? page.Booking!.Allows(intent) : page.Service!.Allows(intent);
            if (!allowed)
                page.ActionError = "This action is no longer available. Review the latest details.";
            else
            {
                page.Intent = directApproval ? null : intent;
                var total = page.Booking?.Total ?? 0;
                var penalty = intent == "noshow" ? Math.Round(total * .5m, 2) : 0;
                page.ReviewToken = reviews.Protect(JsonSerializer.Serialize(new Review(owner, stamp, id, kind, intent, Convert.ToBase64String(page.Booking?.Version ?? page.Service!.BookingVersion), total, penalty, page.Service?.Status, page.Service is null ? null : Hash(page.Service), DateTime.UtcNow.AddMinutes(5))));
            }
        }

        return page;
    }

    public async Task<string> ConfirmAsync(int owner, string stamp, ConfirmOwnerBooking form, CancellationToken ct)
    {
        Review? review;
        try
        {
            review = JsonSerializer.Deserialize<Review>(reviews.Unprotect(form.ReviewToken));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            throw new DbUpdateConcurrencyException();
        }

        if (review is null || review.UserId != owner || review.Stamp != stamp || review.Id != form.Id || review.Kind != form.Kind || review.Action != form.Action || review.Expires <= DateTime.UtcNow)
            throw new DbUpdateConcurrencyException();
        var current = await DetailsAsync(owner, stamp, form.Id, form.Kind, null, ct) ?? throw new KeyNotFoundException();
        var booking = current.Booking;
        var service = current.Service;
        var version = Convert.FromBase64String(review.Version);
        if (booking is not null)
        {
            if (!booking.Allows(form.Action) || !booking.Version.SequenceEqual(version) || booking.Total != review.Total)
                throw new DbUpdateConcurrencyException();
            var snapshot = new BookingActionReview(version, review.Total, review.Penalty);
            bool changed;
            if (form.Action == "approve")
                changed = await workflow.ApproveAsync(form.Id, owner, false, ct, version, stamp) is not null;
            else if (form.Action == "decline")
                changed = await workflow.DeclineAsync(form.Id, owner, false, ct, version, stamp) is not null;
            else if (form.Action == "cancel")
                changed = await workflow.CancelAsync(form.Id, owner, false, true, ct, snapshot, stamp);
            else if (form.Action == "noshow")
            {
                if (!form.AttestNoShow)
                    throw new BookingRuleException("Confirm that the booking ended and the guest did not attend before recording a no-show.");
                changed = await workflow.MarkNoShowAsync(form.Id, owner, false, ct, snapshot, stamp);
            }
            else
                throw new DbUpdateConcurrencyException();
            if (!changed)
                throw new DbUpdateConcurrencyException();
        }
        else
        {
            if (service is null || !service.Allows(form.Action) || service.Status != review.ServiceState || Hash(service) != review.ServiceHash || !service.BookingVersion.SequenceEqual(version))
                throw new DbUpdateConcurrencyException();
            if (!await deskServices.UpdateStatusAsync(form.Id, owner, false, form.Action, ct, review.ServiceState, stamp))
                throw new DbUpdateConcurrencyException();
        }

        return form.Action switch
        {
            "approve" when booking?.CompanyBooking == true => "Booking approved. The company can settle its invoice.",
            "approve" => "Booking approved. The guest can now pay.",
            "decline" => "Booking declined. The customer has been notified.",
            "cancel" => "Booking cancelled. Any eligible member payment has been refunded to their wallet.",
            "noshow" => booking?.CompanyBooking == true
                ? "No-show recorded. The company has 24 hours to choose a replacement; if the deadline expires, a 50% refund request is sent to Admin."
                : "No-show recorded. The member has 24 hours to choose a replacement; no refund has been made yet.",
            "progress" => "Desk service is now in progress.",
            _ => "Desk service completed. The customer has been notified."
        };
    }

    public async Task<List<OwnerReservation>> ExportAsync(int owner, OwnerBookingsQuery q, CancellationToken ct)
    {
        q.Normalize();
        return await FilterBookings(owner, q).OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id).Take(2000).ToListAsync(ct);
    }

    private static string Hash(OwnerDeskRequest service) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { service.Id, service.BookingId, service.Service, service.Unit, service.Note, service.Status, service.CreatedAt }))));
}
