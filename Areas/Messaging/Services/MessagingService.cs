using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Messaging.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Messaging.Services;

public class MessagingService(NexusDbContext db)
{
    public async Task<IReadOnlyList<MessagingThreadResponse>> GetThreadsAsync(int userId, CancellationToken ct)
    {
        // Only conversations with an explicit participant row are visible to this account.
        var threadIds = await db.ThreadParticipants.AsNoTracking().Where(item => item.UserId == userId)
            .Select(item => item.ThreadId).ToArrayAsync(ct);
        if (threadIds.Length == 0) return [];

        var rows = await db.Threads.AsNoTracking().Where(item => threadIds.Contains(item.Id))
            .OrderByDescending(thread => db.Messages.Where(message => message.ThreadId == thread.Id)
                .Select(message => (DateTime?)message.SentAt).Max() ?? thread.CreatedAt)
            .Take(100)
            .Select(thread => new
            {
                thread.Id,
                thread.SpaceId,
                thread.Subject,
                thread.CreatedAt,
                LastMessage = db.Messages.Where(message => message.ThreadId == thread.Id)
                    .OrderByDescending(message => message.SentAt).Select(message => message.Body).FirstOrDefault(),
                LastMessageAt = db.Messages.Where(message => message.ThreadId == thread.Id)
                    .Select(message => (DateTime?)message.SentAt).Max(),
                UnreadCount = db.Messages.Count(message => message.ThreadId == thread.Id && message.SenderId != userId &&
                    db.ThreadParticipants.Any(participant => participant.ThreadId == thread.Id && participant.UserId == userId &&
                        (!participant.LastReadAt.HasValue || message.SentAt > participant.LastReadAt.Value)))
            }).ToListAsync(ct);

        return rows.Select(item => new MessagingThreadResponse(item.Id, item.SpaceId, item.Subject,
            item.CreatedAt, item.LastMessage, item.LastMessageAt, item.UnreadCount)).ToArray();
    }

    public async Task<StartedConversationResponse> StartAsync(int userId, StartConversationRequest request, CancellationToken ct)
    {
        if (request.OtherUserId == userId) throw new InvalidOperationException("A conversation needs another participant.");
        var space = await db.Spaces.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.SpaceId && item.Status == "active", ct)
            ?? throw new InvalidOperationException("This workspace is unavailable.");
        var other = await db.Users.AsNoTracking().AnyAsync(item => item.Id == request.OtherUserId && item.Status == "active", ct);
        if (!other) throw new InvalidOperationException("The other account is unavailable.");

        // Conversations can only be opened between a workspace owner and someone who booked that workspace.
        var relatedBookingExists = await db.Bookings.AnyAsync(booking => booking.SpaceId == request.SpaceId &&
            booking.Status != "cancelled" &&
            ((booking.UserId == userId && space.OwnerId == request.OtherUserId) ||
             (booking.UserId == request.OtherUserId && space.OwnerId == userId)), ct);
        if (!relatedBookingExists) throw new InvalidOperationException("A booking with this workspace is required to contact its owner.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var thread = new Conversation { SpaceId = space.Id, Subject = request.Subject.Trim(), CreatedAt = DateTime.UtcNow };
        db.Threads.Add(thread);
        await db.SaveChangesAsync(ct);
        db.ThreadParticipants.AddRange(
            new ThreadParticipant { ThreadId = thread.Id, UserId = userId },
            new ThreadParticipant { ThreadId = thread.Id, UserId = request.OtherUserId });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new StartedConversationResponse(thread.Id, space.Id, thread.Subject, thread.CreatedAt);
    }

    public async Task<IReadOnlyList<ThreadMessageResponse>?> GetMessagesAsync(int threadId, int userId, CancellationToken ct)
    {
        var isParticipant = await db.ThreadParticipants.AnyAsync(item => item.ThreadId == threadId && item.UserId == userId, ct);
        if (!isParticipant) return null;
        var messages = await (from message in db.Messages.AsNoTracking()
                              join sender in db.Users.AsNoTracking() on message.SenderId equals sender.Id
                              where message.ThreadId == threadId
                              orderby message.SentAt descending
                              select new ThreadMessageResponse(message.Id, message.SenderId, sender.Name, message.Body, message.SentAt))
            .Take(100).ToListAsync(ct);
        messages.Reverse();
        return messages;
    }

    public async Task<bool> SendAsync(int threadId, int senderId, string body, CancellationToken ct)
    {
        body = body.Trim();
        if (body.Length is < 1 or > 2000) throw new InvalidOperationException("Message must contain 1 to 2000 characters.");
        var participants = await db.ThreadParticipants.Where(item => item.ThreadId == threadId).ToListAsync(ct);
        var sender = participants.SingleOrDefault(item => item.UserId == senderId);
        if (sender is null) return false;

        var now = DateTime.UtcNow;
        db.Messages.Add(new Message { ThreadId = threadId, SenderId = senderId, Body = body, SentAt = now });
        sender.LastReadAt = now;
        foreach (var participant in participants.Where(item => item.UserId != senderId))
        {
            db.Notifications.Add(new Notification
            {
                UserId = participant.UserId,
                Type = "request",
                Title = "New message",
                Body = "Open Messages to read this conversation."
            });
        }
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> MarkReadAsync(int threadId, int userId, CancellationToken ct)
    {
        var participant = await db.ThreadParticipants.SingleOrDefaultAsync(
            item => item.ThreadId == threadId && item.UserId == userId, ct);
        if (participant is null) return false;
        participant.LastReadAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
