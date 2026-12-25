using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyBookingsService(NexusDbContext db, CompanyBookingService accounts, IDataProtectionProvider protection)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Nexus.CompanyCancellation.v1");

    // Keep primary company, role, stamp and approval in every row query, not just in navigation.
    private IQueryable<CompanyReservationItem> Rows(int actorId, string stamp, string kind)
    {
        var allowed = db.Companies.Where(c => c.Status == "approved" && db.Users.Any(u => u.Id == actorId && u.Role == "company" && u.Status == "active" && u.SecurityStamp == stamp && u.CompanyId == c.Id));
        if (kind == "sessions") return from c in db.Consultations.AsNoTracking()
                                       join e in db.Experts on c.ExpertId equals e.Id
                                       join person in db.Users on e.UserId equals person.Id
                                       where c.Payer == "company" && allowed.Any(co => co.Id == c.CompanyId)
                                       select new CompanyReservationItem { Id = c.Id, Kind = "sessions", Name = person.Name, Location = c.Mode == "online" ? "Online session" : "In-person session", BookedBy = c.BookedBy ?? "Company representative", CreatedAt = c.CreatedAt, Date = c.SessionDate, Start = c.SessionTime, Duration = "hourly", Mode = c.Mode, Topic = c.Topic, Status = c.Status, PaymentStatus = c.PaymentStatus, Base = c.BaseFee, Fee = c.ServiceFee, Total = c.TotalFee, Discount=c.DiscountAmount, PayBy = c.PayBy, Version = c.RowVersion };
        return from b in db.Bookings.AsNoTracking()
               join s in db.Spaces on b.SpaceId equals s.Id
               where b.Payer == "company" && allowed.Any(co => co.Id == b.CompanyId)
               select new CompanyReservationItem { Id = b.Id, Kind = "spaces", Name = s.Name, Location = s.Area + " · " + s.City, BookedBy = b.BookedBy ?? "Company representative", CreatedAt = b.CreatedAt, Date = b.BookingDate, Start = b.StartTime, End = b.EndTime, Duration = b.DurationType, People = b.People, Topic = null, Status = b.Status, PaymentStatus = b.PaymentStatus, Base = b.BaseFee, Fee = b.ServiceFee, Addons = b.AddonsFee, Total = b.TotalFee, Discount=b.DiscountAmount, Penalty=b.CancelPenalty, CancelReason=b.CancellationReason, ReviewBy=b.ReviewBy, NoShowRecoveryEligible=b.NoShowRecoveryEligible, NoShowDeadline=b.NoShowDeadline, NoShowRecoveredAt=b.NoShowRecoveredAt, PayBy = b.PayBy, Version = b.RowVersion };
    }

    private IQueryable<CompanyReservationItem> Filter(int actorId, string stamp, MemberBookingsQuery filter)
    {
        var rows = Rows(actorId, stamp, filter.Tab); var now = BookingTime.JordanNow; var today = DateOnly.FromDateTime(now); var time = TimeOnly.FromDateTime(now);
        var cutoff = now.AddHours(-1); var cutoffDate = DateOnly.FromDateTime(cutoff); var cutoffTime = TimeOnly.FromDateTime(cutoff);
        if (filter.Group == "cancelled") rows = rows.Where(r => r.Status == "cancelled" || r.Status == "declined");
        else if (filter.Group == "past") rows = rows.Where(r => r.Status != "cancelled" && r.Status != "declined" && (r.Status == "completed" || (filter.Tab == "sessions" ? r.Date < cutoffDate || r.Date == cutoffDate && r.Start <= cutoffTime : r.Date < today || r.Date == today && r.End != null && r.End <= time)));
        else if (filter.Group == "upcoming") rows = rows.Where(r => r.Status != "cancelled" && r.Status != "declined" && r.Status != "completed" && (filter.Tab == "sessions" ? r.Date > cutoffDate || r.Date == cutoffDate && r.Start > cutoffTime : r.Date > today || r.Date == today && (r.End == null || r.End > time)));
        if (filter.Status == "expired") rows = rows.Where(r => r.Status == "approved" && r.PayBy != null && r.PayBy <= DateTime.UtcNow);
        else if (filter.Status == "approved") rows = rows.Where(r => r.Status == "approved" && (r.PayBy == null || r.PayBy > DateTime.UtcNow));
        else if (filter.Status.Length > 0) rows = rows.Where(r => r.Status == filter.Status);
        if (filter.Q.Length > 0) { var text = filter.Q; var reference = text.StartsWith("B-", StringComparison.OrdinalIgnoreCase) || text.StartsWith("S-", StringComparison.OrdinalIgnoreCase) ? text[2..] : text; _ = int.TryParse(reference, out var id); rows = rows.Where(r => r.Name.Contains(text) || r.Location.Contains(text) || r.BookedBy.Contains(text) || r.Id == id || r.Topic != null && r.Topic.Contains(text)); }
        return rows;
    }

    public async Task<CompanyBookingsPage?> ListAsync(int actorId, string stamp, MemberBookingsQuery filter, CancellationToken ct)
    {
        var account = await accounts.AccessAsync(actorId, stamp, ct); if (account is null) return null;
        filter.Normalize(); var page = new CompanyBookingsPage { Account = account, Filters = filter }; if (!account.CanBook) return page;
        page.SpaceCount = await Rows(actorId, stamp, "spaces").CountAsync(ct); page.SessionCount = await Rows(actorId, stamp, "sessions").CountAsync(ct);
        var rows = Filter(actorId, stamp, filter); page.Matches = await rows.CountAsync(ct); filter.Page = Math.Min(filter.Page, page.Pages);
        var ordered = filter.Group == "upcoming" ? rows.OrderBy(r => r.Date).ThenBy(r => r.Start).ThenBy(r => r.Id)
            : rows.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id);
        page.Items = await ordered.Skip((filter.Page - 1) * 8).Take(8).ToListAsync(ct);
        return page;
    }

    public async Task<CompanyBookingsPage?> DetailsAsync(int actorId, string stamp, int id, string kind, CancellationToken ct)
    {
        if (id < 1 || kind is not ("spaces" or "sessions")) return null;
        var account = await accounts.AccessAsync(actorId, stamp, ct); if (account?.CanBook != true) return null;
        var item = await Rows(actorId, stamp, kind).SingleOrDefaultAsync(r => r.Id == id, ct); if (item is null) return null;
        var page = new CompanyBookingsPage { Account = account, Detail = item };
        if (kind == "spaces")
        {
            page.Units = await (from link in db.BookingUnits join unit in db.Units on link.UnitId equals unit.Id where link.BookingId == id select unit.Name ?? unit.Code).ToListAsync(ct);
            page.Services = await (from link in db.BookingServices join service in db.Services on link.ServiceId equals service.Id where link.BookingId == id select service.Name).ToListAsync(ct);
            if (item.CancelReason == "noshow")
            {
                var subjectPrefix = $"Company no-show refund: B-{id} ";
                var ticket = await db.SupportTickets.AsNoTracking()
                    .Where(t => t.Category == "No-show refund" && t.Subject.StartsWith(subjectPrefix) && db.Users.Any(u => u.Id == t.UserId && u.CompanyId == account.CompanyId))
                    .OrderByDescending(t => t.Id)
                    .Select(t => new { t.Id, t.Status, t.Reply, t.CreatedAt })
                    .FirstOrDefaultAsync(ct);
                if (ticket is not null)
                {
                    page.RefundTicketId = ticket.Id;
                    page.RefundTicketStatus = ticket.Status;
                    page.RefundTicketReply = ticket.Reply;
                    page.RefundTicketCreatedAt = ticket.CreatedAt;
                }
            }
        }
        var invoice = await (from line in db.CompanyInvoiceLines join i in db.CompanyInvoices on line.InvoiceId equals i.Id where i.CompanyId == account.CompanyId && (kind == "spaces" ? line.BookingId == id : line.ConsultationId == id) orderby i.Id descending select new { i.Id, i.InvoiceNumber, i.Status }).FirstOrDefaultAsync(ct);
        page.InvoiceId = invoice?.Id;
        page.InvoiceNumber = invoice?.InvoiceNumber;
        page.InvoiceStatus = invoice?.Status;
        page.TransferPending = invoice != null && await db.PaymentAttempts.AnyAsync(p => p.InvoiceId == invoice.Id && p.Status == "pending", ct);
        if (item.CanCancel && !page.TransferPending && invoice?.Status != "paid") page.CancelToken = tokens.Protect(JsonSerializer.Serialize(new Snapshot(actorId, stamp, account.CompanyId!.Value, id, kind, item.Version, item.Total, DateTime.UtcNow.AddMinutes(5))));
        return page;
    }

    public BookingActionReview Read(ConfirmCompanyCancellation form, int actorId, string stamp)
    {
        try
        {
            var s = JsonSerializer.Deserialize<Snapshot>(tokens.Unprotect(form.Token));
            if (s is null || s.ActorId != actorId || s.Stamp != stamp || s.Id != form.Id || s.Kind != form.Kind || s.Expires <= DateTime.UtcNow) throw new CryptographicException();
            return new BookingActionReview(s.Version, s.Total) { CompanyId = s.CompanyId, CompanyActorStamp = stamp, ExpiresAt = s.Expires };
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { throw new DbUpdateConcurrencyException("This reservation changed or the confirmation expired. Review its latest details."); }
    }

    public Task<List<CompanyReservationItem>> ExportAsync(int actorId, string stamp, MemberBookingsQuery filter, CancellationToken ct) { filter.Normalize(); return Filter(actorId, stamp, filter).OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(500).ToListAsync(ct); }
    private sealed record Snapshot(int ActorId, string Stamp, int CompanyId, int Id, string Kind, byte[] Version, decimal Total, DateTime Expires);
}

