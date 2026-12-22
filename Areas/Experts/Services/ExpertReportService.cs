using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Services;

public sealed class ExpertReportService(NexusDbContext db, PayoutService payouts)
{
    public async Task<ExpertReport?> LoadAsync(int expertUserId, string stamp, int days, string? mode, DateTime nowUtc, CancellationToken ct)
    {
        if (days is not (7 or 30 or 90) || mode is not (null or "online" or "inperson")) throw new ArgumentOutOfRangeException();
        if (string.IsNullOrEmpty(stamp) || !await db.Users.AsNoTracking().AnyAsync(u =>
            u.Id == expertUserId && u.Role == "expert" && u.Status == "active" && u.SecurityStamp == stamp, ct))
            throw new UnauthorizedAccessException();
        var profiles = db.Experts.AsNoTracking().Where(e => e.UserId == expertUserId);
        if (!await profiles.AnyAsync(ct)) return null;

        var zone = BookingTime.Jordan;
        var local = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone);
        var from = local.Date.AddDays(1-days);
        var utcFrom = TimeZoneInfo.ConvertTimeToUtc(from, zone);
        var utcEnd = TimeZoneInfo.ConvertTimeToUtc(local.Date.AddDays(1), zone);
        var nowDate = DateOnly.FromDateTime(local);
        var nowTime = TimeOnly.FromDateTime(local);
        var sessions = db.Consultations.AsNoTracking().Where(c => profiles.Any(e => e.Id == c.ExpertId) &&
            (mode == null || mode == "online" && c.Mode == "online" || mode == "inperson" && c.Mode != "online"));
        var paid = await sessions.Where(c => c.PaymentStatus == "paid" && (c.Status == "confirmed" || c.Status == "completed") &&
                c.PaidAt >= utcFrom && c.PaidAt < utcEnd).OrderByDescending(c=>c.PaidAt).ThenByDescending(c=>c.Id)
            .Select(c=>new { c.Id, c.PaidAt, c.SessionDate, c.TotalFee, Online = c.Mode == "online" }).ToListAsync(ct);
        var ledger = paid.Count == 0 ? new Dictionary<string, NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.EarningsItemResponse>() :
            (await payouts.ReadExpertReportEarningsAsync(expertUserId, paid.Select(c=>c.Id).ToArray(), nowUtc, ct)).ToDictionary(i=>i.Id);
        var rows = new List<ExpertReportPayment>(paid.Count);
        foreach(var session in paid)
        {
            if (!ledger.TryGetValue("consultation-" + session.Id, out var item)) continue;
            rows.Add(new(session.Id, session.Online, TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(session.PaidAt!.Value, DateTimeKind.Utc), zone),
                session.SessionDate, session.TotalFee, item.Net, item.Status=="completed"));
        }

        ExpertReportRow Group(bool online, string label)
        {
            var group = rows.Where(x=>x.Online==online).ToArray();
            return new(label, group.Length, group.Sum(x=>x.CustomerPaid), group.Where(x=>x.Earned).Sum(x=>x.Net),
                group.Where(x=>!x.Earned).Sum(x=>x.Net));
        }
        ExpertReportRow[] groups = mode switch {
            "online" => [Group(true,"Online sessions")],
            "inperson" => [Group(false,"In-person sessions")],
            _ => [Group(true,"Online sessions"), Group(false,"In-person sessions")]
        };
        var future = sessions.Where(c=> c.SessionDate>nowDate || c.SessionDate==nowDate && c.SessionTime>=nowTime);
        var review = await future.CountAsync(c=>c.Status=="requested",ct);
        var waiting = await future.CountAsync(c=>c.Status=="approved" && (c.PaymentStatus=="unpaid"||c.PaymentStatus=="invoiced") && c.PayBy>nowUtc,ct);
        return new(days, from, local.Date, mode, groups, rows.Take(5).ToArray(), review, waiting);
    }
}

