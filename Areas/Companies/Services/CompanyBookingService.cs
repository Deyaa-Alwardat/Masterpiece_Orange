using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyBookingService(NexusDbContext db, IUserProfileService profiles, WorkspaceDirectoryService directory)
{
    public async Task<CompanyBookingPage?> AccessAsync(int userId, string stamp, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.Role == "company" && u.Status == "active" && u.SecurityStamp == stamp, ct);
        if (user is null) return null;
        var page = new CompanyBookingPage { Profile = await profiles.GetProfileAsync(userId, ct) };
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(c => c.Id == user.CompanyId, ct);
        if (company is not null) { page.CompanyId = company.Id; page.CompanyName = company.Name; page.CompanyStatus = company.Status; }
        return page;
    }
    public async Task<CompanyBudgetImpact?> BudgetImpactAsync(int userId, string stamp, DateOnly visitDate, decimal quote, CancellationToken ct)
    {
        var own = db.Companies.AsNoTracking().Where(c => c.Status == "approved" &&
            db.Users.Any(u => u.Id == userId && u.Role == "company" && u.Status == "active" &&
                u.CompanyId == c.Id && u.SecurityStamp == stamp));
        var cap = await own.Select(c => (decimal?)c.MonthlyBudget).SingleOrDefaultAsync(ct);
        if (!cap.HasValue) return null;
        var first = new DateOnly(visitDate.Year,visitDate.Month,1); var next = first.AddMonths(1);
        // Match the company dashboard's monthly commitments, not cash receipts or invoice totals.
        var work = await db.Bookings.AsNoTracking().Where(x => x.Payer=="company" && own.Any(c=>c.Id==x.CompanyId) &&
            x.BookingDate>=first && x.BookingDate<next && (x.PaymentStatus=="paid"||x.PaymentStatus=="invoiced") &&
            (x.Status=="confirmed"||x.Status=="completed"||x.Status=="cancelled"&&x.CancelPenalty>0))
            .SumAsync(x=>(decimal?)(x.Status=="cancelled"?x.CancelPenalty:x.TotalFee),ct) ?? 0m;
        var expertise = await db.Consultations.AsNoTracking().Where(x => x.Payer=="company" && own.Any(c=>c.Id==x.CompanyId) &&
            x.SessionDate>=first && x.SessionDate<next && (x.PaymentStatus=="paid"||x.PaymentStatus=="invoiced") &&
            (x.Status=="confirmed"||x.Status=="completed"||x.Status=="cancelled"&&x.CancelPenalty>0))
            .SumAsync(x=>(decimal?)(x.Status=="cancelled"?x.CancelPenalty:x.TotalFee),ct) ?? 0m;
        return new CompanyBudgetImpact(first,cap.Value,work+expertise,quote);
    }
    public async Task<CompanyBookingPage?> LoadAsync(int userId, string stamp, int? space, WorkspaceFilters filter, WorkspaceSchedule schedule, CancellationToken ct)
    {
        var page = await AccessAsync(userId, stamp, ct); if (page is null || !page.CanBook) return page;
        // Directory and availability are shared with the member experience; no duplicate pricing rules.
        page.Directory = await directory.ListAsync(filter, ct);
        if (space.HasValue) {
            page.Workspace = await directory.DetailsAsync(space.Value, schedule, ct);
            if (page.Workspace is null) return null;
            page.WorkspaceVisual = await directory.VisualAsync(page.Workspace, userId, ct);
        }
        page.Recent = await (from b in db.Bookings.AsNoTracking()
                             join s in db.Spaces on b.SpaceId equals s.Id
                             where b.UserId == userId && b.CompanyId == page.CompanyId && b.Payer == "company"
                             orderby b.Id descending
                             select new CompanyRecentReservation(b.Id, s.Name, b.Status, b.CreatedAt)).Take(5).ToListAsync(ct);
        return page;
    }
    public async Task<CompanyBookingPage?> ReceiptAsync(int userId, string stamp, int id, CancellationToken ct)
    {
        var page = await AccessAsync(userId, stamp, ct); if (page is null || !page.CanBook) return null;
        var booking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id && b.CompanyId == page.CompanyId && b.Payer == "company", ct);
        if (booking is null) return null;
        page.Receipt = new BookingResponse(booking.Id, booking.SpaceId, booking.BookingDate, booking.Status, booking.PaymentStatus, booking.BaseFee, booking.ServiceFee, booking.AddonsFee, booking.TotalFee, booking.PayBy, booking.CancelPenalty, booking.CancellationReason);
        page.ReceiptSchedule = new WorkspaceSchedule { Date = booking.BookingDate, DurationType = booking.DurationType, StartTime = booking.StartTime, EndTime = booking.EndTime };
        page.ReceiptPeople = booking.People;
        page.ComplimentaryWaterIncluded = await (from link in db.BookingServices.AsNoTracking()
             join service in db.Services on link.ServiceId equals service.Id
             where link.BookingId == id && link.Price == 0m && service.Code == NEXUS_Masterpiece_Orange.Areas.Payments.Services.WorkspaceBookingRules.ComplimentaryWaterCode
             select link.BookingId).AnyAsync(ct);
        page.SpaceName = await db.Spaces.Where(s => s.Id == booking.SpaceId).Select(s => s.Name).SingleAsync(ct);
        page.ReceiptUnits = await (from link in db.BookingUnits join unit in db.Units on link.UnitId equals unit.Id where link.BookingId == booking.Id orderby unit.Code select unit.Name ?? unit.Code).ToListAsync(ct);
        var invoiceInfo = await (from line in db.CompanyInvoiceLines
                                    join invoice in db.CompanyInvoices on line.InvoiceId equals invoice.Id
                                    where line.BookingId == id && invoice.CompanyId == page.CompanyId && invoice.Status != "cancelled"
                                    orderby invoice.Id descending
                                    select new { invoice.Id, invoice.InvoiceNumber, invoice.Status }).FirstOrDefaultAsync(ct);
        page.InvoiceId = invoiceInfo?.Id;
        page.InvoiceNumber = invoiceInfo?.InvoiceNumber;
        page.InvoiceStatus = invoiceInfo?.Status;
        page.InvoicePaymentPending = invoiceInfo is not null && await db.PaymentAttempts.AsNoTracking().AnyAsync(p => p.InvoiceId == invoiceInfo.Id && p.Status == "pending", ct);
        return page;
    }
}
