using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public class PayoutService(NexusDbContext db, PayPalPayoutSettings paypal)
{
    public async Task<EarningsResponse> GetMineAsync(int userId, string role, CancellationToken ct)
    {
        var items = await GetEarningsItemsAsync(userId, role, ct);
        var payouts = await db.Payouts.AsNoTracking().Where(item => item.UserId == userId)
            .OrderByDescending(item => item.RequestedAt)
            .Select(item => new PayoutResponse(item.Id, item.UserId, "", role, item.Amount, item.Method, item.Status, item.RequestedAt, item.ResolvedAt, item.Note))
            .ToListAsync(ct);
        var gross = items.Sum(item => item.Gross);
        var fees = items.Sum(item => item.Cut);
        var earned = items.Where(item => item.Status == "completed").Sum(item => item.Net);
        var upcoming = items.Where(item => item.Status == "confirmed").Sum(item => item.Net);
        var requested = payouts.Where(item => item.Status is "requested" or "approved").Sum(item => item.Amount);
        var paid = payouts.Where(item => item.Status == "paid").Sum(item => item.Amount);
        var payoutHistory = payouts.Select(item => item with { Name = "", Role = role }).ToArray();
        return new EarningsResponse(Math.Max(0, earned - requested - paid), upcoming, requested, paid,
            gross, fees, items, payoutHistory);
    }

    public async Task<PayoutResponse> RequestAsync(int userId, string role, RequestPayoutRequest request, CancellationToken ct, string? expectedStamp = null)
    {
        if (role is not ("owner" or "expert")) throw new InvalidOperationException("Only owners and experts can request payouts.");
        var method = (request.Method ?? "").Trim();
        var isPayPal = method == "PayPal payout";
        string? recipient = null;
        if (isPayPal)
        {
            if (!paypal.Available(db)) throw new InvalidOperationException("PayPal payouts are not available on this account.");
            recipient = PayPalPayoutSettings.ValidateRecipient(request.PayPalRecipient);
            if (request.PayPalAmountUsd != paypal.Quote(request.Amount)) throw new InvalidOperationException("The payout exchange rate changed. Review your request again.");
        }
        if (method.StartsWith("Orange Money", StringComparison.OrdinalIgnoreCase) || method.Length is < 8 or > 60) throw new InvalidOperationException("Choose a valid payout method.");
        if (request.Amount < 1 || request.Amount > 1_000_000 || decimal.Round(request.Amount, 2) != request.Amount)
            throw new InvalidOperationException("Enter an amount between 1 and 1,000,000 JOD with at most two decimal places.");
        if (request.ClientRequestId is null || request.ClientRequestId == Guid.Empty) throw new InvalidOperationException("Refresh the payout form before trying again.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAccountAsync(userId, ct);
        await RequireProviderAsync(userId, role, ct, expectedStamp);
        if (request.ClientRequestId.HasValue)
        {
            var previous = await db.Payouts.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == userId && p.ClientRequestId == request.ClientRequestId, ct);
            if (previous is not null)
            {
                if (previous.Amount != request.Amount || previous.Method != method || previous.PayPalRecipient != recipient || (isPayPal && previous.PayPalAmountUsd != request.PayPalAmountUsd))
                    throw new InvalidOperationException("This payout form was already used. Refresh before requesting another payout.");
                await tx.CommitAsync(ct);
                return new PayoutResponse(previous.Id, userId, "", role, previous.Amount, previous.Method, previous.Status, previous.RequestedAt, previous.ResolvedAt, previous.Note);
            }
        }
        var minimum = Math.Max(1m, await GetRateAsync("min_payout", 1m, ct));
        if (request.Amount < minimum) throw new InvalidOperationException($"The minimum payout is {minimum.ToString("0.00", CultureInfo.InvariantCulture)} JOD.");
        var items = await GetEarningsItemsAsync(userId, role, ct);
        // Upcoming sessions are estimates, never money available for withdrawal.
        var earned = items.Where(item => item.Status == "completed").Sum(item => item.Net);
        var reserved = await db.Payouts.Where(item => item.UserId == userId &&
                (item.Status == "requested" || item.Status == "approved" || item.Status == "paid"))
            .SumAsync(item => (decimal?)item.Amount, ct) ?? 0m;
        var available = Math.Max(0, earned - reserved);
        var amount = request.Amount;
        if (amount > available) throw new InvalidOperationException($"You can withdraw up to {available.ToString("0.00", CultureInfo.InvariantCulture)} JOD.");

        var item = new Payout
        {
            UserId = userId,
            ClientRequestId = request.ClientRequestId,
            Amount = amount,
            Method = method,
            PayPalRecipient = recipient,
            PayPalRequestKey = isPayPal ? Guid.NewGuid() : null,
            PayPalAmountUsd = isPayPal ? request.PayPalAmountUsd : null,
            PayPalMerchantId = isPayPal ? paypal.MerchantId : null,
            PayPalState = isPayPal ? "REQUESTED" : null,
            Status = "requested",
            RequestedAt = DateTime.UtcNow
        };
        db.Payouts.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new PayoutResponse(item.Id, userId, "", role, item.Amount, item.Method, item.Status, item.RequestedAt, null, null);
    }

    public async Task<IReadOnlyList<PayoutResponse>> GetAllAsync(CancellationToken ct) =>
        await (from payout in db.Payouts.AsNoTracking()
               join user in db.Users.AsNoTracking() on payout.UserId equals user.Id
               orderby payout.RequestedAt descending
               select new PayoutResponse(payout.Id, payout.UserId, user.Name, user.Role, payout.Amount,
                   payout.Method, payout.Status, payout.RequestedAt, payout.ResolvedAt, payout.Note))
            .ToListAsync(ct);

    public async Task<bool> DecideAsync(int payoutId, int adminId, DecidePayoutRequest request, CancellationToken ct)
    {
        if (request.Decision is not ("paid" or "rejected") || (request.Note?.Length ?? 0) > 200)
            throw new InvalidOperationException("Choose paid or rejected, with a note of at most 200 characters.");
        if (request.Decision == "rejected" && (request.Note?.Trim().Length ?? 0) < 5)
            throw new InvalidOperationException("Add a short reason for rejecting the payout.");
        if (!await db.Users.AnyAsync(u => u.Id == adminId && u.Role == "admin" && u.Status == "active", ct))
            throw new InvalidOperationException("An active administrator must review payout requests.");
        var userId = await db.Payouts.AsNoTracking().Where(p => p.Id == payoutId).Select(p => (int?)p.UserId).SingleOrDefaultAsync(ct);
        if (!userId.HasValue) return false;
        // Native administration supplies the outer transaction; standalone callers own theirs.
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        // Always acquire locks in account-then-payout order, including administrator decisions.
        await LockAccountAsync(userId.Value, ct);
        var payout = await db.Payouts.SingleOrDefaultAsync(item => item.Id == payoutId && (item.Status == "requested" || item.Status == "approved"), ct);
        if (payout is null) return false;
        var isPayPal = payout.Method == "PayPal payout";
        // An approved provider transfer is reserved until PayPal reports a final outcome.
        if (isPayPal && payout.Status != "requested") return false;
        if (isPayPal && request.Decision == "paid" && (!paypal.Available(db) || payout.PayPalMerchantId != paypal.MerchantId || payout.PayPalRequestKey is null || payout.PayPalAmountUsd is null || payout.PayPalRecipient is null))
            throw new InvalidOperationException("PayPal payout configuration has changed. The request cannot be sent.");
        if (request.Decision == "paid")
        {
            var user = await db.Users.SingleAsync(item => item.Id == payout.UserId, ct);
            await RequireProviderAsync(user.Id, user.Role, ct);
            var earned = (await GetEarningsItemsAsync(user.Id, user.Role, ct))
                .Where(item => item.Status == "completed").Sum(item => item.Net);
            var alreadyReserved = await db.Payouts.Where(item => item.UserId == user.Id && item.Id != payout.Id &&
                    (item.Status == "requested" || item.Status == "approved" || item.Status == "paid"))
                .SumAsync(item => (decimal?)item.Amount, ct) ?? 0m;
            if (payout.Amount > Math.Max(0, earned - alreadyReserved))
                throw new InvalidOperationException("Completed earnings have changed; review the payout amount before paying it.");
        }
        var queued = isPayPal && request.Decision == "paid";
        payout.Status = queued ? "approved" : request.Decision;
        if (queued) { payout.PayPalApprovedAt = DateTime.UtcNow; payout.PayPalNextCheckAt = DateTime.UtcNow; payout.PayPalState = "QUEUED"; }
        else if (isPayPal) payout.PayPalState = "REJECTED";
        payout.Note = Clean(request.Note);
        payout.ResolvedAt = queued ? null : DateTime.UtcNow;
        db.AuditLog.Add(new AuditLog
        {
            ActorId = adminId,
            Action = queued ? "paypal_payout_approved" : request.Decision == "paid" ? "payout_marked_paid" : "payout_rejected",
            Detail = $"Payout {payout.Id} for {payout.Amount:0.00} JOD was {payout.Status}."
        });
        db.Notifications.Add(new Notification
        {
            UserId = payout.UserId,
            Type = queued ? "approved" : request.Decision == "paid" ? "paid" : "declined",
            Title = queued ? "Payout approved; awaiting PayPal" : request.Decision == "paid" ? "Payout marked as sent" : "Payout request rejected",
            Body = payout.Note ?? "Your payout request was updated.",
            Href = (await db.Users.Where(u => u.Id == payout.UserId).Select(u => u.Role).SingleAsync(ct)) == "owner"
                ? "/Owners/Financials?tab=payouts" : "/Experts/Wallet?tab=payouts"
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }

    internal Task<List<EarningsItemResponse>> ReadOwnerReportEarningsAsync(int ownerId, int[] bookingIds, DateTime utcNow, CancellationToken ct) =>
        GetEarningsItemsAsync(ownerId, "owner", ct, utcNow, bookingIds);

    internal Task<List<EarningsItemResponse>> ReadExpertReportEarningsAsync(int expertId, int[] sessionIds, DateTime utcNow, CancellationToken ct) =>
        GetEarningsItemsAsync(expertId, "expert", ct, utcNow, sessionIds);

    private async Task<List<EarningsItemResponse>> GetEarningsItemsAsync(int userId, string role, CancellationToken ct, DateTime? utcNow = null, int[]? reportIds = null)
    {
        var jordanNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow ?? DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        var today = DateOnly.FromDateTime(jordanNow);
        if (role == "owner")
        {
            var rows = await (from booking in db.Bookings.AsNoTracking()
                              join space in db.Spaces.AsNoTracking() on booking.SpaceId equals space.Id
                              where space.OwnerId == userId && booking.PaymentStatus == "paid" && (reportIds == null || reportIds.Contains(booking.Id)) &&
                                    (booking.Status == "confirmed" || booking.Status == "completed" || booking.Status == "cancelled" && booking.CancelPenalty > 0)
                              orderby booking.BookingDate descending
                              select new { Booking = booking, SpaceName = space.Name }).ToListAsync(ct);
            var bookingIds = rows.Select(row => row.Booking.Id).ToArray();
            var ownerDiscounts = await (from use in db.OfferUses.AsNoTracking()
                                        join offer in db.Offers.AsNoTracking() on use.OfferId equals offer.Id
                                        where use.Status == "used" && offer.ProviderType == "owner" &&
                                              use.BookingId.HasValue && bookingIds.Contains(use.BookingId.Value)
                                        select new { BookingId = use.BookingId!.Value, use.DiscountAmount })
                .GroupBy(item => item.BookingId)
                .Select(g => new { Id = g.Key, Discount = g.Sum(x => x.DiscountAmount) })
                .ToDictionaryAsync(item => item.Id, item => item.Discount, ct);
            return rows.Select(row =>
            {
                var booking = row.Booking;
                // A prematurely completed status must not make a future booking withdrawable.
                var ended = booking.BookingDate < today || booking.DurationType == "hourly" &&
                    booking.BookingDate == today && booking.EndTime.HasValue && booking.EndTime.Value <= TimeOnly.FromDateTime(jordanNow);
                if (booking.NoShowRecoveryEligible && booking.PaymentMethod == "wallet" && booking.CompanyId == null)
                    ended = BookingTime.EndLocal(booking).AddHours(24) <= jordanNow;
                var retainedRatio = booking.Status == "cancelled" && booking.TotalFee > 0
                    ? Math.Min(1m, booking.CancelPenalty / booking.TotalFee) : 1m;
                var ownerDiscount = ownerDiscounts.GetValueOrDefault(booking.Id);
                var gross = decimal.Round((booking.BaseFee + booking.AddonsFee) * retainedRatio, 2, MidpointRounding.AwayFromZero);
                var commission = booking.OwnerCommission * retainedRatio;
                var discount = ownerDiscount * retainedRatio;
                var cut = decimal.Round(commission + discount, 2, MidpointRounding.AwayFromZero);
                var net = Math.Max(0, gross - cut);
                var label = booking.CancellationReason == "noshow" ? "No-show fee" :
                    booking.CancellationReason == "late" ? "Late-cancel fee" : "Workspace booking";
                return new EarningsItemResponse("booking-" + booking.Id, label, booking.BookingDate.ToString("yyyy-MM-dd"),
                    row.SpaceName, booking.Status == "cancelled" ? "completed" : ended ? "completed" : "confirmed", gross, cut, net);
            }).ToList();
        }
        if (role == "expert")
        {
            var rows = await (from consultation in db.Consultations.AsNoTracking()
                              join expert in db.Experts.AsNoTracking() on consultation.ExpertId equals expert.Id
                              where expert.UserId == userId && consultation.PaymentStatus == "paid" && (reportIds == null || reportIds.Contains(consultation.Id)) &&
                                    (consultation.Status == "confirmed" || consultation.Status == "completed" || consultation.Status == "cancelled" && consultation.CancelPenalty > 0)
                              orderby consultation.SessionDate descending
                              select consultation).ToListAsync(ct);
            var consultationIds = rows.Select(row => row.Id).ToArray();
            var expertDiscounts = await (from use in db.OfferUses.AsNoTracking()
                                         join offer in db.Offers.AsNoTracking() on use.OfferId equals offer.Id
                                         where use.Status == "used" && offer.ProviderType == "owner" &&
                                               use.ConsultationId.HasValue && consultationIds.Contains(use.ConsultationId.Value)
                                         select new { ConsultationId = use.ConsultationId!.Value, use.DiscountAmount })
                .GroupBy(item => item.ConsultationId)
                .Select(g => new { Id = g.Key, Discount = g.Sum(x => x.DiscountAmount) })
                .ToDictionaryAsync(item => item.Id, item => item.Discount, ct);
            return rows.Select(consultation =>
            {
                var ended = consultation.SessionDate.ToDateTime(consultation.SessionTime).AddHours(1) <= jordanNow;
                var retainedRatio = consultation.Status == "cancelled" && consultation.TotalFee > 0
                    ? Math.Min(1m, consultation.CancelPenalty / consultation.TotalFee) : 1m;
                var expertDiscount = expertDiscounts.GetValueOrDefault(consultation.Id);
                var gross = decimal.Round(consultation.BaseFee * retainedRatio, 2, MidpointRounding.AwayFromZero);
                var commission = consultation.ExpertCommission * retainedRatio;
                var discount = expertDiscount * retainedRatio;
                var cut = decimal.Round(commission + discount, 2, MidpointRounding.AwayFromZero);
                var net = Math.Max(0, gross - cut);
                var label = consultation.CancellationReason == "noshow" ? "No-show fee" :
                    consultation.CancellationReason == "late" ? "Late-cancel fee" : "Expert consultation";
                return new EarningsItemResponse("consultation-" + consultation.Id, label,
                    consultation.SessionDate.ToString("yyyy-MM-dd"), consultation.Topic,
                    consultation.Status == "cancelled" ? "completed" : ended ? "completed" : "confirmed", gross, cut, net);
            }).ToList();
        }
        return [];
    }

    private Task<int> LockAccountAsync(int userId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id = {userId}", ct);

    private async Task RequireProviderAsync(int userId, string role, CancellationToken ct, string? expectedStamp = null)
    {
        if (role is not ("owner" or "expert") || !await db.Users.AnyAsync(u => u.Id == userId && u.Role == role && u.Status == "active" && (expectedStamp == null || u.SecurityStamp == expectedStamp), ct))
            throw new InvalidOperationException("Your payout account is unavailable.");
        if (role == "expert" && !await db.Experts.AnyAsync(e => e.UserId == userId && e.Status == "approved", ct))
            throw new InvalidOperationException("Your expert profile must be approved before requesting a payout.");
    }

    private async Task<decimal> GetRateAsync(string key, decimal fallback, CancellationToken ct)
    {
        var value = await db.Settings.AsNoTracking().Where(item => item.Name == key).Select(item => item.Value).SingleOrDefaultAsync(ct);
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) && amount >= 0 ? amount : fallback;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
