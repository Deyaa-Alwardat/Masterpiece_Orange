using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

// Payment-date report. Booking, earnings and follow-up rows are restricted to this owner before use.
public sealed class OwnerReportService(NexusDbContext db, PayoutService payouts)
{
    public async Task<OwnerReport?> LoadAsync(int ownerId, string stamp, int days, int? spaceId, DateTime nowUtc, CancellationToken ct)
    {
        if (days is not (7 or 30 or 90)) throw new ArgumentOutOfRangeException(nameof(days));
        if (string.IsNullOrEmpty(stamp) || !await db.Users.AsNoTracking()
            .AnyAsync(u => u.Id == ownerId && u.Status == "active" && u.Role == "owner" && u.SecurityStamp == stamp, ct))
            throw new UnauthorizedAccessException();

        var zone = BookingTime.Jordan;
        var through = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date;
        var from = through.AddDays(1-days);
        var utcFrom = TimeZoneInfo.ConvertTimeToUtc(from, zone);
        var utcStop = TimeZoneInfo.ConvertTimeToUtc(through.AddDays(1), zone);
        var ownSpaces = db.Spaces.AsNoTracking().Where(s => s.OwnerId == ownerId);
        var spaces = await ownSpaces.OrderBy(s => s.Name).ThenBy(s => s.Id)
            .Select(s => new OwnerReportSpace(s.Id, s.Name)).ToListAsync(ct);
        if (spaceId.HasValue && !spaces.Any(s => s.Id == spaceId)) return null;
        var selected = ownSpaces.Where(s => !spaceId.HasValue || s.Id == spaceId);
        var owned = db.Bookings.AsNoTracking().Where(b => selected.Any(s => s.Id == b.SpaceId));
        // Filter by the recorded payment event and use one row per booking, not invoice or add-on lines.
        var paid = await (from b in owned join s in selected on b.SpaceId equals s.Id
            where b.PaymentStatus == "paid" && (b.Status == "confirmed" || b.Status == "completed") &&
                  b.PaidAt >= utcFrom && b.PaidAt < utcStop
            orderby b.PaidAt descending, b.Id descending
            select new { b.Id, s.Name, Paid = b.PaidAt!.Value, b.BookingDate, Company = b.Payer == "company", b.TotalFee })
            .ToListAsync(ct);
        var earnings = paid.Count == 0 ? new Dictionary<string, NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.EarningsItemResponse>(StringComparer.Ordinal) : (await payouts.ReadOwnerReportEarningsAsync(ownerId, paid.Select(b => b.Id).ToArray(), nowUtc, ct))
            .ToDictionary(i => i.Id, StringComparer.Ordinal);
        var payments = new List<OwnerReportPayment>(paid.Count);
        foreach(var b in paid)
        {
            // Reuse the owner ledger definition so funded discounts and commissions match Earnings & payouts.
            // A concurrent status change can remove an entry from the ledger between the two reads.
            if (!earnings.TryGetValue("booking-" + b.Id, out var item)) continue;
            payments.Add(new(b.Id, b.Name, TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(b.Paid, DateTimeKind.Utc), zone),
                b.BookingDate, b.Company, b.TotalFee, item.Net, item.Status == "completed"));
        }
        OwnerReportRow Rollup(bool company, string label)
        {
            var items = payments.Where(p => p.Company == company).ToArray();
            return new(label, items.Length, items.Sum(p => p.CustomerPaid),
                items.Where(p => p.Earned).Sum(p => p.Net), items.Where(p => !p.Earned).Sum(p => p.Net));
        }
        var approvals = await OwnerTodayOverviewService.DecisionRequests(owned.Where(b => selected.Any(s => s.Id == b.SpaceId && s.Status == "active")), nowUtc).CountAsync(ct);
        var pendingPayment = await owned.CountAsync(b => b.Status == "approved" && (b.PaymentStatus == "unpaid" || b.PaymentStatus == "invoiced") && b.PayBy > nowUtc, ct);
        var services = await (from request in db.ServiceRequests.AsNoTracking()
            join booking in owned on request.BookingId equals booking.Id
            join unit in db.Units.AsNoTracking() on request.UnitId equals unit.Id
            join service in db.Services.AsNoTracking() on request.ServiceId equals service.Id
            where (request.Status == "open" || request.Status == "progress") && booking.PaymentStatus == "paid" &&
                  (booking.Status == "confirmed" || booking.Status == "completed") && unit.SpaceId == booking.SpaceId &&
                  service.Kind == "desk_service" && db.BookingUnits.Any(bu => bu.BookingId == booking.Id && bu.UnitId == unit.Id)
            select request.Id).CountAsync(ct);
        return new(days, from, through, spaceId, spaces,
            [Rollup(false, "Member bookings"), Rollup(true, "Company bookings")], payments.Take(5).ToArray(), approvals, pendingPayment, services);
    }
}

