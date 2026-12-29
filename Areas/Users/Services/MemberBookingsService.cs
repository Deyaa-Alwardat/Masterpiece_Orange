using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class MemberBookingsService(NexusDbContext db, IDataProtectionProvider protection)
{
    private readonly IDataProtector reviews = protection.CreateProtector("Nexus.MemberBookingReview.v1");

    // Ownership is part of the SQL query, before filtering, counting, exporting or loading details.
    private IQueryable<MemberBookingItem> Query(int userId, string kind)
    {
        if (kind == "sessions") return from c in db.Consultations.AsNoTracking()
            join e in db.Experts on c.ExpertId equals e.Id
            join expert in db.Users on e.UserId equals expert.Id
            join place in db.Spaces on c.SpaceId equals place.Id into places
            from place in places.DefaultIfEmpty()
            where c.UserId == userId
            select new MemberBookingItem
            {
                Id = c.Id, Kind = "sessions", Name = expert.Name, Location = place == null ? "Online session" : place.Name,
                City = place == null ? "" : place.City, Address = place == null ? null : place.Address, SpaceId = c.SpaceId, ExpertId = e.Id, Commission = c.ExpertCommission,
                HasSessionSummary = db.ConsultationNotes.Any(n=>n.ConsultationId==c.Id&&n.PublishedJson!=null),
                CompanyBooking = c.CompanyId != null, Date = c.SessionDate, StartTime = c.SessionTime, Duration = "hourly",
                Mode = c.Mode, Topic = c.Topic, Status = c.Status, PaymentStatus = c.PaymentStatus, PaymentMethod = c.PaymentMethod,
                BaseFee = c.BaseFee, ServiceFee = c.ServiceFee, Total = c.TotalFee, Discount = c.DiscountAmount,
                Penalty = c.CancelPenalty, RecordedWalletRefund = c.Status == "cancelled" && c.CompanyId == null ? (db.WalletTransactions.Where(w => w.UserId == userId && w.ConsultationId == c.Id && w.Type == "refund" && w.Method == "wallet" && w.Amount > 0).Sum(w => (decimal?)w.Amount) ?? 0m) : 0m, CancelReason = c.CancellationReason, PayBy = c.PayBy, PaidAt = c.PaidAt, CreatedAt = c.CreatedAt, RowVersion = c.RowVersion
            };
        return from b in db.Bookings.AsNoTracking()
            join s in db.Spaces on b.SpaceId equals s.Id
            where b.UserId == userId
            select new MemberBookingItem
            {
                Id = b.Id, Kind = "spaces", Name = s.Name, Location = s.Area, City = s.City, Address = s.Address, SpaceId = s.Id,
                CompanyBooking = b.CompanyId != null, Date = b.BookingDate, StartTime = b.StartTime, EndTime = b.EndTime, Duration = b.DurationType,
                Topic = null, Status = b.Status, PaymentStatus = b.PaymentStatus, PaymentMethod = b.PaymentMethod, BaseFee = b.BaseFee,
                ServiceFee = b.ServiceFee, AddonsFee = b.AddonsFee, Commission = b.OwnerCommission, Total = b.TotalFee, Discount = b.DiscountAmount,
                Penalty = b.CancelPenalty, RecordedWalletRefund = b.Status == "cancelled" && b.CompanyId == null ? (db.WalletTransactions.Where(w => w.UserId == userId && w.BookingId == b.Id && w.Type == "refund" && w.Method == "wallet" && w.Amount > 0).Sum(w => (decimal?)w.Amount) ?? 0m) : 0m, CancelReason = b.CancellationReason, ReviewBy=b.ReviewBy, NoShowDeadline=b.NoShowDeadline, NoShowRecoveredAt=b.NoShowRecoveredAt, PayBy = b.PayBy, PaidAt = b.PaidAt, CreatedAt = b.CreatedAt, RowVersion = b.RowVersion
            };
    }

    private IQueryable<MemberBookingItem> Filter(int userId, MemberBookingsQuery filter)
    {
        var rows = Query(userId, filter.Tab);
        var now = BookingTime.JordanNow;
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        var sessionEndedBefore = TimeOnly.FromDateTime(now.AddHours(-1));
        var canEndToday = now.Hour >= 1;
        if (filter.Group == "cancelled") rows = rows.Where(x => x.Status == "cancelled" || x.Status == "declined");
        if (filter.Group is "upcoming" or "past")
        {
            if (filter.Group == "past") rows = rows.Where(x => x.Status != "cancelled" && x.Status != "declined" &&
                (x.Status == "completed" || x.Date < today || x.Date == today && (filter.Tab == "sessions" ? canEndToday && x.StartTime <= sessionEndedBefore : x.EndTime != null && x.EndTime <= time)));
            else rows = rows.Where(x => x.Status != "cancelled" && x.Status != "declined" && x.Status != "completed" &&
                (x.Date > today || x.Date == today && (filter.Tab == "sessions" ? !canEndToday || x.StartTime > sessionEndedBefore : x.EndTime == null || x.EndTime > time)));
        }
        var utc = DateTime.UtcNow;
        if(filter.Status=="summary")rows=rows.Where(x=>x.HasSessionSummary);
        else if (filter.Status == "expired") rows = rows.Where(x => x.Status == "approved" && x.PayBy != null && x.PayBy <= utc);
        else if (filter.Status == "approved") rows = rows.Where(x => x.Status == "approved" && x.PaymentStatus == "unpaid" && !x.CompanyBooking && (x.PayBy == null || x.PayBy > utc) &&
            (x.Date > today || x.Date == today && ((x.StartTime??new TimeOnly(9,0))>time)));
        else if (filter.Status.Length > 0) rows = rows.Where(x => x.Status == filter.Status);
        if (filter.Q.Length > 0)
        {
            var text = filter.Q;
            var reference = text.StartsWith("B-", StringComparison.OrdinalIgnoreCase) || text.StartsWith("S-", StringComparison.OrdinalIgnoreCase) ? text[2..] : text.TrimStart('#');
            _ = int.TryParse(reference, out var id);
            rows = rows.Where(x => x.Name.Contains(text) || x.Location.Contains(text) || x.City.Contains(text) || x.Topic != null && x.Topic.Contains(text) || x.Id == id);
        }
        return rows;
    }

    public async Task<MemberBookingsIndex> ListAsync(int userId, MemberBookingsQuery filter, CancellationToken ct)
    {
        filter.Normalize();
        var result = new MemberBookingsIndex { Filters = filter };
        result.SpaceCount = await Query(userId, "spaces").CountAsync(ct);
        result.SessionCount = await Query(userId, "sessions").CountAsync(ct);
        result.SessionSummaryCount = await Query(userId,"sessions").CountAsync(x=>x.HasSessionSummary,ct);
        result.UpcomingCount = await Filter(userId, new() { Tab = filter.Tab }).CountAsync(ct);
        var utc = DateTime.UtcNow;
        result.RecoveryCount = await Query(userId, "spaces").CountAsync(x => x.Status == "no_show_grace" && x.NoShowDeadline > utc, ct);
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var time = TimeOnly.FromDateTime(BookingTime.JordanNow);
        result.PaymentCount = await Query(userId, filter.Tab).CountAsync(x => x.Status == "approved" && x.PaymentStatus == "unpaid" && !x.CompanyBooking &&
            (x.PayBy == null || x.PayBy > utc) && (x.Date > today || x.Date == today && ((x.StartTime??new TimeOnly(9,0))>time)), ct);
        var rows = Filter(userId, filter);
        result.MatchCount = await rows.CountAsync(ct);
        filter.Page = Math.Min(filter.Page, result.Pages);
        var ordered = rows.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);
        result.Items = await ordered.Skip((filter.Page - 1) * 8).Take(8).ToListAsync(ct);
        return result;
    }

    // Match the Dashboard's future start, active status, and review/payment deadlines.
    // A failed/expired payment remains visible in history, not as a new upcoming reservation.
    public Task<List<MemberBookingItem>> AssistantUpcomingAsync(int userId, string tab, CancellationToken ct)
    {
        var now=BookingTime.JordanNow;var today=DateOnly.FromDateTime(now);
        var time=TimeOnly.FromDateTime(now);var utc=DateTime.UtcNow;var dailyStart=new TimeOnly(9,0);
        var rows=Query(userId,tab).Where(x=>!x.CompanyBooking &&
            (x.Date>today || x.Date==today && (x.StartTime??dailyStart)>time) &&
            !(x.Status=="approved" && x.PayBy!=null && x.PayBy<=utc) &&
            x.PaymentStatus!="refunded");
        if(tab=="sessions")
            rows=rows.Where(x=>x.Status=="requested" || x.Status=="approved" || x.Status=="confirmed");
        else
            rows=rows.Where(x=>(x.Status=="pending" || x.Status=="approved" || x.Status=="confirmed") &&
                !(x.Status=="pending" && x.ReviewBy!=null && x.ReviewBy<=utc));
        return rows.OrderBy(x=>x.Date).ThenBy(x=>x.StartTime).ThenBy(x=>x.Id).Take(500).ToListAsync(ct);
    }

    public Task<List<MemberBookingItem>> ExportAsync(int userId, MemberBookingsQuery filter, CancellationToken ct)
    {
        filter.Normalize();
        return Filter(userId, filter).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(500).ToListAsync(ct);
    }

    public async Task<MemberBookingDetails?> DetailsAsync(int userId, string stamp, int id, string kind, string? intent, CancellationToken ct)
    {
        if (kind is not ("spaces" or "sessions") || id < 1) return null;
        var item = await Query(userId, kind).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return null;
        var result = new MemberBookingDetails { Item = item, Title = kind == "spaces" ? "Booking details" : "Session details", Subtitle = "Your reservation, payment and next steps." };
        result.CancellationHours = await BookingTime.CancellationHoursAsync(db, ct);
        result.CancellationPenalty = BookingTime.Penalty(item.Total, item.PaymentStatus, item.StartsAt, result.CancellationHours);
        result.Refund = item.PaymentStatus == "paid" ? item.Total - result.CancellationPenalty : 0;
        result.WalletBalance = await db.WalletTransactions.AsNoTracking().Where(x => x.UserId == userId).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (kind == "spaces")
        {
            result.Units = await (from link in db.BookingUnits join unit in db.Units on link.UnitId equals unit.Id
                where link.BookingId == id select (unit.Name ?? unit.Code) + (unit.Zone == null ? "" : " · " + unit.Zone)).ToListAsync(ct);
            result.Services = await (from link in db.BookingServices join service in db.Services on link.ServiceId equals service.Id
                where link.BookingId == id select service.Name).ToListAsync(ct);
        }
        result.Intent = intent == "cancel" && item.CanCancel ? "cancel" : intent == "pay" && item.CanPay ? "pay" : "";
        if (result.Intent.Length > 0)
            result.ReviewToken = ProtectReview(result, userId, stamp, null);
        if (!string.IsNullOrEmpty(intent) && result.Intent.Length == 0) result.ActionError = "This action is no longer available. Check the latest booking details below.";
        return result;
    }

    public async Task<(List<MemberBookingItem> Items, bool HasMore)> CouponCandidatesAsync(int userId,
        NEXUS_Masterpiece_Orange.Core.Entities.Payments.Offer offer, int page, CancellationToken ct)
    {
        const int pageSize = 8;
        var at = DateTime.UtcNow;
        var now = BookingTime.JordanNow;
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        IQueryable<MemberBookingItem> Eligible(string kind) => Query(userId, kind)
            .Where(b => !b.CompanyBooking && b.Status == "approved" && b.PaymentStatus == "unpaid" &&
                (b.PayBy == null || b.PayBy > at) && (b.Date > today || b.Date == today && (b.StartTime ?? new TimeOnly(9, 0)) > time) &&
                b.Total >= offer.MinSpend && (!offer.SpaceId.HasValue || b.SpaceId == offer.SpaceId) &&
                (!offer.ExpertId.HasValue || b.ExpertId == offer.ExpertId));
        static IOrderedQueryable<MemberBookingItem> Order(IQueryable<MemberBookingItem> rows) =>
            rows.OrderBy(b => b.PayBy == null).ThenBy(b => b.PayBy)
                .ThenBy(b => b.Date).ThenBy(b => b.StartTime).ThenBy(b => b.Id);
        var skip = (page - 1) * pageSize;
        var limit = pageSize + 1;
        List<MemberBookingItem> rows;
        if (offer.AppliesTo == "space")
            rows = await Order(Eligible("spaces")).Skip(skip).Take(limit).ToListAsync(ct);
        else if (offer.AppliesTo == "consultation")
            rows = await Order(Eligible("sessions")).Skip(skip).Take(limit).ToListAsync(ct);
        else
        {
            // Give workspaces and sessions stable groups, without loading either entire history.
            var workspaces = Eligible("spaces");
            var numSpaces = await workspaces.CountAsync(ct);
            rows = skip >= numSpaces ? [] : await Order(workspaces).Skip(skip).Take(limit).ToListAsync(ct);
            if (rows.Count < limit)
                rows.AddRange(await Order(Eligible("sessions")).Skip(Math.Max(0, skip - numSpaces))
                    .Take(limit - rows.Count).ToListAsync(ct));
        }
        return (rows.Take(pageSize).ToList(), rows.Count > pageSize);
    }


    public void ApplyCouponReview(MemberBookingDetails page, int userId, string stamp, OfferValidationResponse offer)
    {
        if (page.Item?.CanPay != true || page.Intent != "pay") throw new InvalidOperationException("Wallet review is unavailable.");
        page.CouponPreview = offer;
        page.ReviewToken = ProtectReview(page, userId, stamp, offer);
    }

    private string ProtectReview(MemberBookingDetails page, int userId, string stamp, OfferValidationResponse? offer)
    {
        var item = page.Item!;
        return reviews.Protect(JsonSerializer.Serialize(new Review(userId, stamp, item.Id, item.Kind, page.Intent,
            Convert.ToBase64String(item.RowVersion), item.Total, page.Intent == "cancel" ? page.CancellationPenalty : 0m,
            DateTime.UtcNow.AddMinutes(5), offer)));
    }


    public BookingActionReview ReadReview(ConfirmMemberBookingAction form, int userId, string stamp, string action)
    {
        try
        {
            var review = JsonSerializer.Deserialize<Review>(reviews.Unprotect(form.ReviewToken));
            if (review is null || review.UserId != userId || review.Stamp != stamp || review.Id != form.Id || review.Kind != form.Kind || review.Action != action || review.ExpiresAt <= DateTime.UtcNow)
                throw new CryptographicException();
            return new(Convert.FromBase64String(review.Version), review.Total, review.Penalty) { ExpectedOffer = action == "pay" ? review.Offer : null, ExpiresAt = review.ExpiresAt };
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException or ArgumentException)
        { throw new DbUpdateConcurrencyException("Your confirmation expired or changed. Review the latest details before trying again."); }
    }

    private sealed record Review(int UserId, string Stamp, int Id, string Kind, string Action, string Version, decimal Total, decimal Penalty, DateTime ExpiresAt, OfferValidationResponse? Offer = null);
}
