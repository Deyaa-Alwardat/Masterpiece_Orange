using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public class SupportTicketManagementService(NexusDbContext db)
{
    public async Task<IReadOnlyList<SupportTicketResponse>> GetOpenAsync(CancellationToken ct) =>
        await db.SupportTickets.AsNoTracking().Where(item => item.Status != "closed")
            .OrderBy(item => item.CreatedAt).Take(200)
            .Select(item => new SupportTicketResponse(item.Id, item.Category, item.Subject, item.Message, item.Status, item.Reply, item.CreatedAt))
            .ToListAsync(ct);

    public async Task<bool> RespondAsync(int ticketId, int adminId, RespondSupportTicketRequest request, CancellationToken ct)
    {
        var ticket = await db.SupportTickets.SingleOrDefaultAsync(item => item.Id == ticketId, ct);
        if (ticket is null) return false;
        if (request.Status == "answered" && string.IsNullOrWhiteSpace(request.Reply))
            throw new InvalidOperationException("Add a reply before marking the ticket answered.");
        ticket.Status = request.Status;
        ticket.Reply = string.IsNullOrWhiteSpace(request.Reply) ? ticket.Reply : request.Reply.Trim();
        db.AuditLog.Add(new AuditLog { ActorId = adminId, Action = "support_ticket_updated", Detail = $"Ticket {ticket.Id} status set to {ticket.Status}." });
        db.Notifications.Add(new Notification
        {
            UserId = ticket.UserId,
            Type = ticket.Status == "closed" ? "cancelled" : "approved",
            Title = ticket.Status == "closed" ? "Support request closed" : "Support replied to your request",
            Body = ticket.Reply ?? "Your support request was closed."
        });
        await db.SaveChangesAsync(ct);
        return true;
    }
}
