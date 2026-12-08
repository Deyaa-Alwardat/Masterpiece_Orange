using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public class AdminOverviewService(NexusDbContext db)
{
    // Summarize account, booking, approval, payout and support activity for the admin home.
    public async Task<AdminDashboardResponse> GetDashboardAsync(CancellationToken ct)
    {
        var bookings = await db.Bookings.AsNoTracking().ToListAsync(ct);
        var consultations = await db.Consultations.AsNoTracking().ToListAsync(ct);
        var financials = AdminRevenueQuery.All(db);
        var gross = await financials.SumAsync(r => (decimal?)r.Gross, ct) ?? 0;
        var share = await financials.SumAsync(r => (decimal?)r.Cut, ct) ?? 0;
        var roleCounts = await db.Users.AsNoTracking().GroupBy(item => item.Role)
            .Select(group => new { Role = group.Key, Count = group.Count() }).ToListAsync(ct);
        var bookingCounts = bookings.GroupBy(item => item.Status).ToDictionary(group => group.Key, group => group.Count());
        var consultationCounts = consultations.GroupBy(item => item.Status).ToDictionary(group => group.Key, group => group.Count());
        var audit = await db.AuditLog.AsNoTracking().OrderByDescending(item => item.CreatedAt).Take(8)
            .Select(item => new AdminAuditResponse(item.Id, item.Action, item.Detail, item.CreatedAt)).ToListAsync(ct);
        var pendingApprovals = await db.ApprovalRequests.CountAsync(item => item.Status == "pending", ct);
        var pendingPayouts = await db.Payouts.CountAsync(item => item.Status == "requested" || item.Status == "approved", ct);
        var openSupport = await db.SupportTickets.CountAsync(item => item.Status == "open", ct);
        var counts = roleCounts.ToDictionary(item => item.Role, item => item.Count);
        return new AdminDashboardResponse(gross, share,
            bookings.Count, consultations.Count, counts.GetValueOrDefault("user"), counts.GetValueOrDefault("owner"),
            await db.Experts.CountAsync(ct), await db.Companies.CountAsync(ct), await db.Spaces.CountAsync(item => item.Status == "active", ct),
            pendingApprovals, pendingPayouts, openSupport, audit, bookingCounts, consultationCounts);
    }

    // Return paid transaction rows for admin financial review.
    public async Task<IReadOnlyList<AdminFinanceRow>> GetFinancialsAsync(CancellationToken ct)
    {
        var rows = await AdminRevenueQuery.All(db).OrderByDescending(r => r.Date).ThenBy(r => r.Kind).ThenByDescending(r => r.Id).Take(2000).ToListAsync(ct);
        return rows.Select(r => new AdminFinanceRow((r.Kind == "spaces" ? "booking-" : "consultation-") + r.Id,
            r.Kind == "spaces" ? "Workspace booking" : "Expert session", r.Date, r.Gross, r.Cut, r.Name, r.Status)).ToArray();
    }
}
