using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyDashboardService(NexusDbContext db, IUserProfileService profiles)
{
    // The SQL account link is authoritative. Never accept a company ID from a form or cookie claim.
    private Task<int?> CompanyIdAsync(int userId, CancellationToken ct) => db.Users.AsNoTracking()
        .Where(u => u.Id == userId && u.Role == "company" && u.Status == "active")
        .Select(u => u.CompanyId).SingleOrDefaultAsync(ct);

    public async Task<CompanyDashboardPage?> LoadAsync(int userId, CancellationToken ct)
    {
        var profile = await profiles.GetProfileAsync(userId, ct);
        if (profile?.Role != "company") return null;
        var page = new CompanyDashboardPage { Profile = profile };
        var companyId = await CompanyIdAsync(userId, ct);
        if (!companyId.HasValue) return page;
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(c => c.Id == companyId, ct);
        if (company is null) return page;
        page.CompanyName = company.Name; page.Status = company.Status;
        if (!page.Approved) return page;

        // Keep approval and ownership in every data query, including after an administrator changes the link.
        var allowed = db.Companies.Where(c => c.Id == companyId && c.Status == "approved" &&
            db.Users.Any(u => u.Id == userId && u.Role == "company" && u.Status == "active" && u.CompanyId == c.Id));
        var bookings = db.Bookings.AsNoTracking().Where(b => b.Payer == "company" && allowed.Any(c => c.Id == b.CompanyId));
        var sessions = db.Consultations.AsNoTracking().Where(s => s.Payer == "company" && allowed.Any(c => c.Id == s.CompanyId));
        var now = BookingTime.JordanNow;
        var today = DateOnly.FromDateTime(now); var time = TimeOnly.FromDateTime(now);
        var cutoff = now.AddHours(-1); var cutoffDate = DateOnly.FromDateTime(cutoff); var cutoffTime = TimeOnly.FromDateTime(cutoff);
        var monthStart = new DateOnly(now.Year, now.Month, 1); var nextMonth = monthStart.AddMonths(1);
        var firstMonth = monthStart.AddMonths(-5);
        page.Budget = company.MonthlyBudget;

        // Paid/invoiced confirmed services are commitments, not pending requests or invoice totals.
        var bookingSpend = await bookings.Where(b => b.BookingDate >= firstMonth && b.BookingDate < nextMonth &&
            (b.PaymentStatus == "paid" || b.PaymentStatus == "invoiced") &&
            (b.Status == "confirmed" || b.Status == "completed" || b.Status == "cancelled" && b.CancelPenalty > 0))
            .Select(b => new { Date = b.BookingDate, Amount = b.Status == "cancelled" ? b.CancelPenalty : b.TotalFee }).ToListAsync(ct);
        var sessionSpend = await sessions.Where(s => s.SessionDate >= firstMonth && s.SessionDate < nextMonth &&
            (s.PaymentStatus == "paid" || s.PaymentStatus == "invoiced") &&
            (s.Status == "confirmed" || s.Status == "completed" || s.Status == "cancelled" && s.CancelPenalty > 0))
            .Select(s => new { Date = s.SessionDate, Amount = s.Status == "cancelled" ? s.CancelPenalty : s.TotalFee }).ToListAsync(ct);
        var spend = bookingSpend.Concat(sessionSpend).ToList();
        page.Spend = spend.Where(x => x.Date >= monthStart).Sum(x => x.Amount);
        for (int offset = -5; offset <= 0; offset++)
        {
            var start = monthStart.AddMonths(offset); var end = start.AddMonths(1);
            page.Months.Add(new CompanyMonthSpend(start, start.ToString("MMM yyyy", CultureInfo.InvariantCulture), spend.Where(x => x.Date >= start && x.Date < end).Sum(x => x.Amount)));
        }
        page.AwaitingApproval = await bookings.CountAsync(b => b.Status == "pending", ct) + await sessions.CountAsync(s => s.Status == "requested", ct);
        page.AwaitingPayment = await bookings.CountAsync(b => b.Status == "approved" && (b.PaymentStatus == "unpaid" || b.PaymentStatus == "invoiced"), ct) + await sessions.CountAsync(s => s.Status == "approved" && (s.PaymentStatus == "unpaid" || s.PaymentStatus == "invoiced"), ct);
        var futureBookings = bookings.Where(b => b.Status == "confirmed" && (b.PaymentStatus == "paid" || b.PaymentStatus == "invoiced") &&
            (b.BookingDate > today || b.BookingDate == today && (b.DurationType == "daily" || b.EndTime > time)));
        var futureSessions = sessions.Where(s => s.Status == "confirmed" && (s.PaymentStatus == "paid" || s.PaymentStatus == "invoiced") &&
            (s.SessionDate > cutoffDate || s.SessionDate == cutoffDate && s.SessionTime > cutoffTime));
        page.UpcomingCount = await futureBookings.CountAsync(ct) + await futureSessions.CountAsync(ct);
        var nextBookings = await (from b in futureBookings join s in db.Spaces on b.SpaceId equals s.Id
            orderby b.BookingDate, b.StartTime, b.Id
            select new CompanyScheduleCard(b.Id, "booking", s.Name, b.BookingDate, b.StartTime, b.Status, b.PaymentStatus, b.TotalFee)).Take(6).ToListAsync(ct);
        var nextSessions = await (from s in futureSessions join e in db.Experts on s.ExpertId equals e.Id join u in db.Users on e.UserId equals u.Id
            orderby s.SessionDate, s.SessionTime, s.Id
            select new CompanyScheduleCard(s.Id, "session", u.Name, s.SessionDate, s.SessionTime, s.Status, s.PaymentStatus, s.TotalFee)).Take(6).ToListAsync(ct);
        page.Upcoming = nextBookings.Concat(nextSessions).OrderBy(x => x.Date).ThenBy(x => x.Time).ThenBy(x => x.Kind).ThenBy(x => x.Id).Take(6).ToList();
        var members = db.CompanyMembers.AsNoTracking().Where(m => allowed.Any(c => c.Id == m.CompanyId));
        page.TeamCount = await members.CountAsync(ct);
        page.Team = await members.OrderBy(m => m.Name).ThenBy(m => m.Id).Take(5).Select(m => new CompanyTeamCard(m.Name, m.JobTitle)).ToListAsync(ct);
        // Only the actual booking account can submit a review; the dashboard does not impersonate colleagues.
        page.ReviewsDue = await bookings.CountAsync(b => b.UserId == userId && (b.Status == "completed" || b.Status == "confirmed") &&
            (b.PaymentStatus == "paid" || b.PaymentStatus == "refunded") && (b.BookingDate < today || b.BookingDate == today && b.DurationType == "hourly" && b.EndTime <= time) && !db.Reviews.Any(r => r.BookingId == b.Id), ct)
            + await sessions.CountAsync(s => s.UserId == userId && (s.Status == "completed" || s.Status == "confirmed") && (s.PaymentStatus == "paid" || s.PaymentStatus == "refunded") &&
                (s.SessionDate < cutoffDate || s.SessionDate == cutoffDate && s.SessionTime <= cutoffTime) && !db.Reviews.Any(r => r.ConsultationId == s.Id), ct);
        var open = db.CompanyInvoices.AsNoTracking().Where(i => allowed.Any(c => c.Id == i.CompanyId) && (i.Status == "issued" || i.Status == "overdue") && i.Total > 0);
        page.OtherCurrencyInvoices = await open.CountAsync(i => i.Currency != "JOD", ct);
        var jod = open.Where(i => i.Currency == "JOD");
        page.OpenInvoices = await jod.CountAsync(ct);
        page.Outstanding = await jod.SumAsync(i => (decimal?)i.Total, ct) ?? 0;
        var utcNow = DateTime.UtcNow;
        page.OverdueInvoices = await jod.CountAsync(i => i.Status == "overdue" || i.DueAt.HasValue && i.DueAt < utcNow, ct);
        page.Invoices = await jod.OrderBy(i => i.DueAt == null).ThenBy(i => i.DueAt).ThenBy(i => i.Id).Take(4)
            .Select(i => new CompanyInvoiceCard(i.Id, i.InvoiceNumber, i.Total, i.Status == "issued" && i.DueAt.HasValue && i.DueAt < DateTime.UtcNow ? "overdue" : i.Status, i.DueAt)).ToListAsync(ct);
        return page;
    }

    public async Task<CompanyDashboardDetails?> DetailsAsync(int userId, int id, string kind, CancellationToken ct)
    {
        if (id < 1 || kind is not ("booking" or "session" or "invoice")) return null;
        var companyId = await CompanyIdAsync(userId, ct);
        if (!companyId.HasValue) return null;
        var allowed = db.Companies.Where(c => c.Id == companyId && c.Status == "approved" &&
            db.Users.Any(u => u.Id == userId && u.Status == "active" && u.Role == "company" && u.CompanyId == c.Id));
        var result = new CompanyDashboardDetails();
        if (kind == "booking") result.Reservation = await (from b in db.Bookings.AsNoTracking() join s in db.Spaces on b.SpaceId equals s.Id
            where b.Id == id && b.Payer == "company" && allowed.Any(c => c.Id == b.CompanyId)
            select new CompanyScheduleCard(b.Id, "booking", s.Name, b.BookingDate, b.StartTime, b.Status, b.PaymentStatus, b.TotalFee)).SingleOrDefaultAsync(ct);
        if (kind == "session") result.Reservation = await (from s in db.Consultations.AsNoTracking() join e in db.Experts on s.ExpertId equals e.Id join u in db.Users on e.UserId equals u.Id
            where s.Id == id && s.Payer == "company" && allowed.Any(c => c.Id == s.CompanyId)
            select new CompanyScheduleCard(s.Id, "session", u.Name, s.SessionDate, s.SessionTime, s.Status, s.PaymentStatus, s.TotalFee)).SingleOrDefaultAsync(ct);
        if (kind == "invoice") result.Invoice = await db.CompanyInvoices.AsNoTracking().Where(i => i.Id == id && allowed.Any(c => c.Id == i.CompanyId))
            .Where(i => i.Currency == "JOD").Select(i => new CompanyInvoiceCard(i.Id, i.InvoiceNumber, i.Total, i.Status == "issued" && i.DueAt.HasValue && i.DueAt < DateTime.UtcNow ? "overdue" : i.Status, i.DueAt)).SingleOrDefaultAsync(ct);
        if (result.Reservation is null && result.Invoice is null) return null;
        result.Page.Profile = await profiles.GetProfileAsync(userId, ct);
        return result;
    }
}
