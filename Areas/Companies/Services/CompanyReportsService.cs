using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyReportsService(NexusDbContext db, CompanyBookingService accounts)
{
    private IQueryable<CompanyReportRow> Rows(int actor, string stamp, int companyId, CompanyReportsQuery filter, DateOnly from, DateOnly to)
    {
        // Pin the report to the primary company resolved for this request, and recheck it in every SQL query.
        var allowed = db.Companies.Where(company => company.Id == companyId && company.Status == "approved" &&
            db.Users.Any(user => user.Id == actor && user.Role == "company" && user.Status == "active" &&
                user.SecurityStamp == stamp && user.CompanyId == company.Id));

        var workspaces = from booking in db.Bookings.AsNoTracking()
                         join space in db.Spaces on booking.SpaceId equals space.Id
                         join representative in db.Users on booking.UserId equals representative.Id
                         where booking.Payer == "company" && allowed.Any(company => company.Id == booking.CompanyId)
                         select new CompanyReportRow
                         {
                             Id = booking.Id,
                             Kind = "spaces",
                             ProviderId = space.Id,
                             Name = space.Name,
                             RepresentativeId = representative.Id,
                             Representative = representative.Name,
                             Date = booking.BookingDate,
                             Status = booking.Status,
                             Payment = booking.PaymentStatus,
                             PayBy = booking.PayBy,
                             Total = booking.TotalFee,
                             Units = db.BookingUnits.Count(unit => unit.BookingId == booking.Id)
                         };
        var sessions = from session in db.Consultations.AsNoTracking()
                       join expert in db.Experts on session.ExpertId equals expert.Id
                       join expertUser in db.Users on expert.UserId equals expertUser.Id
                       join representative in db.Users on session.UserId equals representative.Id
                       where session.Payer == "company" && allowed.Any(company => company.Id == session.CompanyId)
                       select new CompanyReportRow
                       {
                           Id = session.Id,
                           Kind = "sessions",
                           ProviderId = expert.Id,
                           Name = expertUser.Name,
                           RepresentativeId = representative.Id,
                           Representative = representative.Name,
                           Date = session.SessionDate,
                           Status = session.Status,
                           Payment = session.PaymentStatus,
                           PayBy = session.PayBy,
                           Total = session.TotalFee,
                           Units = 0
                       };

        var rows = filter.Kind == "spaces" ? workspaces : filter.Kind == "sessions" ? sessions : workspaces.Concat(sessions);
        var utcNow = DateTime.UtcNow;
        rows = rows.Where(row => row.Date >= from && row.Date <= to && row.Status != "cancelled" &&
            row.Status != "declined" && row.Status != "expired" && row.Payment != "refunded" &&
            !(row.Status == "approved" && row.Payment != "paid" && row.PayBy != null && row.PayBy <= utcNow));
        if (filter.Payment == "paid") rows = rows.Where(row => row.Payment == "paid");
        if (filter.Payment == "unpaid") rows = rows.Where(row => row.Payment == "unpaid" || row.Payment == "invoiced");
        return rows;
    }

    public async Task<CompanyReportsPage?> LoadAsync(int actor, string stamp, CompanyReportsQuery filter, CancellationToken ct)
    {
        filter.Normalize();
        var account = await accounts.AccessAsync(actor, stamp, ct);
        if (account is null) return null;
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var page = new CompanyReportsPage { Account = account, Filters = filter, From = today.AddDays(1 - filter.Days), To = today };
        if (!account.CanBook) return page;
        var rows = Rows(actor, stamp, account.CompanyId!.Value, filter, page.From, page.To);

        // Aggregate in SQL. Invoice lines are deliberately not joined: they would multiply reservation values.
        page.Totals = await rows.GroupBy(row => 1).Select(group => new CompanyReportTotals
        {
            Count = group.Count(),
            WorkspaceCount = group.Count(row => row.Kind == "spaces"),
            SessionCount = group.Count(row => row.Kind == "sessions"),
            UnitCount = group.Sum(row => row.Units),
            Paid = group.Sum(row => row.Payment == "paid" ? row.Total : 0m),
            Unpaid = group.Sum(row => row.Payment == "unpaid" || row.Payment == "invoiced" ? row.Total : 0m)
        }).SingleOrDefaultAsync(ct) ?? new();

        var groups = await rows.GroupBy(row=>row.Kind)
            .Select(g=>new NEXUS_Masterpiece_Orange.Areas.Common.Services.BuyerReportKind(g.Key,g.Count(),
                g.Sum(r=>r.Payment=="paid"?r.Total:0m),g.Sum(r=>r.Payment=="unpaid"||r.Payment=="invoiced"?r.Total:0m))).ToListAsync(ct);
        page.Breakdown=(filter.Kind=="all"?new[]{"spaces","sessions"}:new[]{filter.Kind})
            .Select(k=>groups.SingleOrDefault(g=>g.Key==k)??new NEXUS_Masterpiece_Orange.Areas.Common.Services.BuyerReportKind(k,0,0,0)).ToArray();
        var months = await rows.GroupBy(row => new { row.Date.Year, row.Date.Month }).Select(group => new CompanyReportMonth
        {
            Year = group.Key.Year,
            Month = group.Key.Month,
            Count = group.Count(),
            Paid = group.Sum(row => row.Payment == "paid" ? row.Total : 0m),
            Unpaid = group.Sum(row => row.Payment == "unpaid" || row.Payment == "invoiced" ? row.Total : 0m)
        }).ToListAsync(ct);
        for (var month = new DateOnly(page.From.Year, page.From.Month, 1); month <= page.To; month = month.AddMonths(1))
            page.Months.Add(months.SingleOrDefault(item => item.Year == month.Year && item.Month == month.Month) ??
                new CompanyReportMonth { Year = month.Year, Month = month.Month });

        page.Spaces = await rows.Where(row => row.Kind == "spaces").GroupBy(row => new { row.ProviderId, row.Name })
            .Select(group => new CompanyReportGroup
            {
                Id = group.Key.ProviderId,
                Name = group.Key.Name,
                Count = group.Count(),
                Paid = group.Sum(row => row.Payment == "paid" ? row.Total : 0m),
                Unpaid = group.Sum(row => row.Payment == "unpaid" || row.Payment == "invoiced" ? row.Total : 0m)
            }).OrderByDescending(group => group.Paid).ThenByDescending(group => group.Count).ThenBy(group => group.Id).Take(6).ToListAsync(ct);
        // Group by account ID as well as name, so people with the same name stay separate.
        page.People = await rows.GroupBy(row => new { row.RepresentativeId, row.Representative })
            .Select(group => new CompanyReportGroup
            {
                Id = group.Key.RepresentativeId,
                Name = group.Key.Representative,
                Count = group.Count(),
                Paid = group.Sum(row => row.Payment == "paid" ? row.Total : 0m),
                Unpaid = group.Sum(row => row.Payment == "unpaid" || row.Payment == "invoiced" ? row.Total : 0m)
            }).OrderByDescending(group => group.Paid).ThenByDescending(group => group.Count).ThenBy(group => group.Id).Take(8).ToListAsync(ct);

        filter.Page = Math.Min(filter.Page, page.Pages);
        page.Rows = await rows.OrderByDescending(row => row.Date).ThenBy(row => row.Kind).ThenByDescending(row => row.Id)
            .Skip((filter.Page - 1) * 8).Take(8).ToListAsync(ct);
        return page;
    }

    public async Task<CompanyReportExport?> ExportAsync(int actor, string stamp, CompanyReportsQuery filter, CancellationToken ct)
    {
        filter.Normalize();
        var account = await accounts.AccessAsync(actor, stamp, ct);
        if (account?.CanBook != true) return null;
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var rows = await Rows(actor, stamp, account.CompanyId!.Value, filter, today.AddDays(1 - filter.Days), today)
            .OrderByDescending(row => row.Date).ThenBy(row => row.Kind).ThenByDescending(row => row.Id).Take(501).ToListAsync(ct);
        return new CompanyReportExport { Rows = rows.Take(500).ToList(), Truncated = rows.Count > 500 };
    }
}
