using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

internal static class AdminFinanceReportQuery
{
    internal static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    public static async Task<AdminFinanceReport> LoadAsync(NexusDbContext db, int days, DateTime now, bool includeFollowUp, CancellationToken ct)
    {
        var today = TimeZoneInfo.ConvertTimeFromUtc(now, Amman).Date;
        var from = today.AddDays(1 - days);
        var start = TimeZoneInfo.ConvertTimeToUtc(from, Amman);
        var stop = TimeZoneInfo.ConvertTimeToUtc(today.AddDays(1), Amman);
        // Use settled service records, not invoice lines, so a company invoice never counts twice.
        var groups = await AdminRevenueQuery.All(db)
            .Where(r => r.Status != "cancelled" && r.PaidAt >= start && r.PaidAt < stop)
            .GroupBy(r => r.Kind == "sessions" ? "expert" : r.Payer == "company" ? "company" : "member")
            .Select(g => new { Key = g.Key, Count = g.Count(), Gross = g.Sum(r => r.Gross), Provider = g.Sum(r => r.Net), Platform = g.Sum(r => r.Cut) })
            .ToDictionaryAsync(r => r.Key, ct);
        AdminFinanceCycle Cycle(string key, string label) => groups.TryGetValue(key, out var value)
            ? new(key, label, value.Count, value.Gross, value.Provider, value.Platform) : new(key, label, 0, 0, 0, 0);

        var cutoff = now.AddHours(24);
        var deadlineRows = db.Bookings.AsNoTracking()
            .Where(b => b.Status == "approved" && (b.PaymentStatus == "unpaid" || b.PaymentStatus == "invoiced") && b.PayBy > now && b.PayBy <= cutoff)
            .Select(b => new { b.Id, Kind = "bookings", b.Payer, b.PayBy, Amount = b.TotalFee })
            .Concat(db.Consultations.AsNoTracking()
                .Where(c => c.Status == "approved" && (c.PaymentStatus == "unpaid" || c.PaymentStatus == "invoiced") && c.PayBy > now && c.PayBy <= cutoff)
                .Select(c => new { c.Id, Kind = "sessions", c.Payer, c.PayBy, Amount = c.TotalFee }));
        var expiring = includeFollowUp
            ? await deadlineRows.OrderBy(r => r.PayBy).ThenBy(r => r.Kind).ThenBy(r => r.Id).Take(6).ToListAsync(ct)
            : [];
        return new()
        {
            Days = days, From = from, Through = today,
            Cycles = [Cycle("member", "Member workspace bookings"), Cycle("company", "Company workspace bookings"), Cycle("expert", "Expert sessions")],
            Expiring = expiring.Select(r => new AdminFinanceDeadline(r.Id, r.Kind, r.Payer, r.PayBy!.Value, r.Amount)).ToArray(),
            ExpiringCount = includeFollowUp ? await deadlineRows.CountAsync(ct) : 0,
            InvoiceReviews = includeFollowUp ? await db.PaymentAttempts.CountAsync(p => p.Provider == "bank_transfer" && p.InvoiceId != null && p.Status == "pending", ct) : 0,
            PayoutReviews = includeFollowUp ? await db.Payouts.CountAsync(p => p.Status == "requested" || p.Status == "approved", ct) : 0
        };
    }
}
