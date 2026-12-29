using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public class SupportTicketManagementService(NexusDbContext db)
{
    public async Task<IReadOnlyList<SupportTicketResponse>> GetOpenAsync(CancellationToken ct) =>
        await db.SupportTickets.AsNoTracking().Where(item => item.Status != "closed")
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id).Take(200)
            .Select(item => new SupportTicketResponse(item.Id, item.Category, item.Subject, item.Message, item.Status, item.Reply, item.CreatedAt))
            .ToListAsync(ct);

    public async Task<bool> RespondAsync(int ticketId, int adminId, RespondSupportTicketRequest request, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.support_tickets WITH (UPDLOCK, HOLDLOCK) WHERE id = {ticketId}", ct);
        var ticket = await db.SupportTickets.SingleOrDefaultAsync(item => item.Id == ticketId, ct);
        if (ticket is null) return false;
        if (request.Status == "answered" && string.IsNullOrWhiteSpace(request.Reply))
            throw new InvalidOperationException("Add a reply before marking the ticket answered.");
        var reply = string.IsNullOrWhiteSpace(request.Reply) ? ticket.Reply : request.Reply.Trim();
        if (ticket.Status == request.Status && (ticket.Reply == reply || request.Status == "closed"))
            return true;
        if (ticket.Status == "closed") throw new InvalidOperationException("This support request is already closed.");
        ticket.Status = request.Status;
        ticket.Reply = reply;
        var isMember = await db.Users.AsNoTracking().AnyAsync(user => user.Id == ticket.UserId && user.Role == "user", ct);
        db.AuditLog.Add(new AuditLog { ActorId = adminId, Action = "support_ticket_updated", Detail = $"Ticket {ticket.Id} status set to {ticket.Status}." });
        db.Notifications.Add(new Notification
        {
            UserId = ticket.UserId,
            Type = ticket.Status == "closed" ? "cancelled" : "approved",
            Title = ticket.Status == "closed" ? "Support request closed" : "Support replied to your request",
            Body = ticket.Status == "closed" ? "Your support request was closed." : ticket.Reply!,
            Href = isMember ? $"/Users/Settings?section=support&request={ticket.Id}#request-{ticket.Id}" : null
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }
}
