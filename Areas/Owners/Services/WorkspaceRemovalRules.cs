using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

// Approved removal records are immutable archive markers. Keep the existing paused
// database state for public visibility, without permitting ordinary pause/resume.
public static class WorkspaceRemovalRules
{
    public const string DocumentType = "workspace-removal";
    public static IQueryable<ApprovalRequest> Requests(NexusDbContext db) =>
        db.ApprovalRequests.Where(a => a.Kind == "space" && a.DocType == DocumentType);
    public static async Task EnsureEditableAsync(NexusDbContext db, int spaceId, CancellationToken ct)
    {
        if (await Requests(db).AnyAsync(a => a.SpaceId == spaceId && (a.Status == "pending" || a.Status == "approved"), ct))
            throw new ValidationException("This workspace is archived or awaiting removal review. Its setup cannot be changed.");
    }
    public static async Task<string?> BlockingIssueAsync(NexusDbContext db, int spaceId, int ownerId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var bookings = db.Bookings.Where(b => b.SpaceId == spaceId);
        var sessions = db.Consultations.Where(c => c.SpaceId == spaceId);
        if (await bookings.AnyAsync(b => b.Status == "pending" || b.Status == "approved" || b.Status == "no_show_grace" || b.Status == "confirmed" && b.BookingDate >= today, ct)
            || await sessions.AnyAsync(c => c.Status == "requested" || c.Status == "approved" || c.Status == "confirmed" && c.SessionDate >= today, ct))
            return "Resolve all pending, upcoming or ongoing reservations before removing this workspace.";
        if (await db.ServiceRequests.AnyAsync(r => r.Status != "done" && db.Units.Any(u => u.SpaceId == spaceId && r.UnitId == u.Id), ct))
            return "Resolve open service requests before removal.";
        var invoiceIds = db.CompanyInvoiceLines.Where(l => bookings.Any(b => b.Id == l.BookingId) || sessions.Any(c => c.Id == l.ConsultationId)).Select(l => l.InvoiceId);
        if (await db.CompanyInvoices.AnyAsync(i => invoiceIds.Contains(i.Id) && i.Status != "paid" && i.Status != "cancelled", ct)
            || await db.PaymentAttempts.AnyAsync(p => p.Status == "pending" && (bookings.Any(b => b.Id == p.BookingId) || sessions.Any(c => c.Id == p.ConsultationId) || invoiceIds.Any(i => i == p.InvoiceId)), ct)
            || await db.SimulatedPayments.AnyAsync(p => p.Status == "pending" && (bookings.Any(b => b.Id == p.BookingId) || sessions.Any(c => c.Id == p.ConsultationId)), ct)
            || await db.Set<NEXUS_Masterpiece_Orange.Core.Entities.Payments.JoPaccTransaction>().AnyAsync(p => p.Status == "pending" && (bookings.Any(b => b.Id == p.BookingId) || sessions.Any(c => c.Id == p.ConsultationId) || invoiceIds.Any(i => i == p.InvoiceId)), ct)
            || await db.Set<NEXUS_Masterpiece_Orange.Core.Entities.Payments.PayPalPayment>().AnyAsync(p => p.Status == "pending" && (bookings.Any(b => b.Id == p.BookingId) || sessions.Any(c => c.Id == p.ConsultationId) || invoiceIds.Any(i => i == p.CompanyInvoiceId)), ct)
            || await db.Payouts.AnyAsync(p => p.UserId == ownerId && (p.Status == "requested" || p.Status == "approved"), ct))
            return "Resolve all pending related payments, invoices and owner payouts before removal.";
        return null;
    }
}
