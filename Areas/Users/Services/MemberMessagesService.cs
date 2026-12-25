using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class MemberMessagesService(NexusDbContext db)
{
    // Every read starts with the signed-in account's participant rows.
    private IQueryable<Conversation> Owned(int userId) => db.Threads.AsNoTracking().Where(thread => db.ThreadParticipants.Any(p => p.ThreadId == thread.Id && p.UserId == userId));
    private IQueryable<MemberThread> Threads(int userId) => Owned(userId).Select(thread => new MemberThread
    {
        Id = thread.Id,
        Subject = thread.Subject,
        OtherName = (
        from p in db.ThreadParticipants
        join u in db.Users on p.UserId equals u.Id
        where p.ThreadId == thread.Id && p.UserId != userId
        orderby u.Id
        select u.Name).FirstOrDefault() ?? "Conversation",
        OtherRole = (
        from p in db.ThreadParticipants
        join u in db.Users on p.UserId equals u.Id
        where p.ThreadId == thread.Id && p.UserId != userId
        orderby u.Id
        select u.Role).FirstOrDefault() ?? "",
        Workspace = db.Spaces.Where(s => s.Id == thread.SpaceId).Select(s => s.Name).FirstOrDefault(),
        LastMessageId = db.Messages.Where(m => m.ThreadId == thread.Id).Select(m => (int?)m.Id).Max() ?? 0,
        Preview = db.Messages.Where(m => m.ThreadId == thread.Id).OrderByDescending(m => m.Id).Select(m => m.Body).FirstOrDefault(),
        UpdatedAt = db.Messages.Where(m => m.ThreadId == thread.Id).Select(m => (DateTime?)m.SentAt).Max() ?? thread.CreatedAt,
        Unread = db.Messages.Count(m => m.ThreadId == thread.Id && m.SenderId != userId && db.ThreadParticipants.Any(p => p.ThreadId == thread.Id && p.UserId == userId && (!p.LastReadAt.HasValue || m.SentAt > p.LastReadAt.Value)))
    });
    public async Task<MemberMessagesPage?> LoadAsync(int userId, int? threadId, string? q, bool unread, int page, int? before, CancellationToken ct, string role = "user")
    {
        if (!await AccountMatchesAsync(userId, role, null, ct))
            return null;
        q = (q ?? "").Trim();
        if (q.Length > 80)
            q = q[..80];
        page = Math.Clamp(page, 1, 1000);
        var model = new MemberMessagesPage
        {
            PortalRole = role,
            UserId = userId,
            Q = q,
            UnreadOnly = unread,
            Page = page
        };
        var threads = Threads(userId);
        model.UnreadCount = await threads.SumAsync(t => (int?)t.Unread, ct) ?? 0;
        if (q.Length > 0)
            threads = threads.Where(t => t.Subject.Contains(q) || t.OtherName.Contains(q) || (t.Workspace != null && t.Workspace.Contains(q)));
        if (unread)
            threads = threads.Where(t => t.Unread > 0);
        var total = await threads.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / 20d)));
        model.Page = page;
        var rows = await threads.OrderByDescending(t => t.UpdatedAt).ThenByDescending(t => t.Id).Skip((page - 1) * 20).Take(21).ToListAsync(ct);
        model.HasNext = rows.Count > 20;
        model.Threads = rows.Take(20).ToList();
        if (threadId.HasValue)
        {
            model.Selected = await Threads(userId).SingleOrDefaultAsync(t => t.Id == threadId, ct);
            if (model.Selected is null)
                return null;
            model.Selected.Writable = await CanReplyAsync(userId, threadId.Value, role, ct);
            var messages = db.Messages.AsNoTracking().Where(m => m.ThreadId == threadId);
            if (before is > 0)
            {
                messages = messages.Where(m => m.Id < before);
                model.BrowsingEarlier = true;
            }

            var batch = await (
                from m in messages
                join sender in db.Users on m.SenderId equals sender.Id
                orderby m.Id descending
                select new MemberMessage(m.Id, m.SenderId, sender.Name, m.Body, m.SentAt)).Take(51).ToListAsync(ct);
            model.HasEarlier = batch.Count > 50;
            model.Messages = batch.Take(50).Reverse().ToList();
        }

        model.CanSend = role != "expert" || await db.Experts.AnyAsync(e => e.UserId == userId && e.Status == "approved", ct);
        model.Contacts = model.CanSend ? await ContactsAsync(userId, ct, role) : [];
        return model;
    }

    public async Task<List<MemberMessageContact>> ContactsAsync(int userId, CancellationToken ct, string role = "user")
    {
        if (!await AccountMatchesAsync(userId, role, null, ct))
            return [];
        if (role == "owner")
        {
            // A booking authorises contact with its booker, including cancellations needing follow-up.
            var guests = await (
                from booking in db.Bookings.AsNoTracking()
                join space in db.Spaces on booking.SpaceId equals space.Id
                join guest in db.Users on booking.UserId equals guest.Id
                where space.OwnerId == userId && guest.Id != userId && guest.Status == "active" && (guest.Role == "user" || guest.Role == "company")
                group booking by new
                {
                    GuestId = guest.Id,
                    guest.Name,
                    SpaceId = space.Id,
                    SpaceName = space.Name
                }

                    into g
                orderby g.Max(b => b.Id) descending
                select new
                {
                    BookingId = g.Max(b => b.Id),
                    g.Key.Name,
                    g.Key.SpaceName
                }

            ).Take(100).ToListAsync(ct);
            return guests.Select(g => new MemberMessageContact("guests:" + g.BookingId, g.Name, g.SpaceName + " · B-" + g.BookingId)).ToList();
        }

        if (role == "expert")
        {
            var clients = await (
                from session in db.Consultations.AsNoTracking()
                join expert in db.Experts on session.ExpertId equals expert.Id
                join client in db.Users on session.UserId equals client.Id
                where expert.UserId == userId && expert.Status == "approved" && client.Status == "active" && client.Id != userId && (session.Status == "requested" || session.Status == "approved" || session.Status == "confirmed" || session.Status == "completed")
                orderby session.Id descending
                select new
                {
                    session.Id,
                    client.Name
                }

            ).Take(100).ToListAsync(ct);
            return clients.Select(c => new MemberMessageContact("clients:" + c.Id, c.Name, "Session · S-" + c.Id)).ToList();
        }

        var spaces = await (
            from booking in db.Bookings.AsNoTracking()
            join space in db.Spaces on booking.SpaceId equals space.Id
            join owner in db.Users on space.OwnerId equals owner.Id
            where booking.UserId == userId && (role == "company" ? booking.Payer == "company" && booking.CompanyId != null && db.Users.Any(actor => actor.Id == userId && actor.CompanyId == booking.CompanyId) : booking.CompanyId == null) && booking.Status != "cancelled" && booking.Status != "declined" && booking.Status != "expired" && space.Status == "active" && owner.Status == "active" && owner.Id != userId
            orderby booking.Id descending
            select new
            {
                booking.Id,
                owner.Name,
                Context = space.Name
            }

        ).Take(50).ToListAsync(ct);
        var experts = await (
            from session in db.Consultations.AsNoTracking()
            join expert in db.Experts on session.ExpertId equals expert.Id
            join person in db.Users on expert.UserId equals person.Id
            where session.UserId == userId && (role == "company" ? session.Payer == "company" && session.CompanyId != null && db.Users.Any(actor => actor.Id == userId && actor.CompanyId == session.CompanyId) : session.CompanyId == null) && session.Status != "cancelled" && session.Status != "declined" && session.Status != "expired" && expert.Status == "approved" && person.Status == "active" && person.Id != userId
            orderby session.Id descending
            select new
            {
                session.Id,
                person.Name,
                Context = expert.Title
            }

        ).Take(50).ToListAsync(ct);
        return spaces.Select(x => new MemberMessageContact("spaces:" + x.Id, x.Name, x.Context + " · B-" + x.Id)).Concat(experts.Select(x => new MemberMessageContact("sessions:" + x.Id, x.Name, x.Context + " · S-" + x.Id))).ToList();
    }

    public async Task<MemberMessageContact?> OwnerBookingContactAsync(int ownerId, int bookingId, CancellationToken ct)
    {
        if (!await AccountMatchesAsync(ownerId, "owner", null, ct))
            return null;
        return await (
            from b in db.Bookings.AsNoTracking()
            join space in db.Spaces on b.SpaceId equals space.Id
            join guest in db.Users on b.UserId equals guest.Id
            where b.Id == bookingId && space.OwnerId == ownerId && guest.Id != ownerId && guest.Status == "active" && (guest.Role == "user" || guest.Role == "company")
            select new MemberMessageContact("guests:" + b.Id, guest.Name, space.Name + " · B-" + b.Id)).SingleOrDefaultAsync(ct);
    }

    public async Task<int> StartAsync(int userId, MemberStartMessage form, CancellationToken ct, string role = "user", string? expectedStamp = null)
    {
        var subject = (form.Subject ?? "").Trim();
        var body = ValidateBody(form.Body, form.RequestId);
        if (subject.Length is < 3 or > 150)
            throw new MemberMessageException("Enter a subject between 3 and 150 characters.");
        var parts = (form.Contact ?? "").Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var id) || id < 1)
            throw new MemberMessageException("Choose a contact from your bookings.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireAccountAsync(userId, role, ct, expectedStamp);
        int otherId;
        int? spaceId = null;
        if (role == "owner" && parts[0] == "guests")
        {
            var contact = await (
                from b in db.Bookings
                join space in db.Spaces on b.SpaceId equals space.Id
                join guest in db.Users on b.UserId equals guest.Id
                where b.Id == id && space.OwnerId == userId && guest.Status == "active" && (guest.Role == "user" || guest.Role == "company")
                select new
                {
                    space.Id,
                    GuestId = guest.Id
                }

            ).SingleOrDefaultAsync(ct) ?? throw new MemberMessageException("This guest is not available from your workspace bookings.");
            otherId = contact.GuestId;
            spaceId = contact.Id;
        }
        else if (role == "expert" && parts[0] == "clients")
        {
            // Recheck the assigned session inside the transaction; a posted contact ID is not authority.
            otherId = await (
                from c in db.Consultations
                join e in db.Experts on c.ExpertId equals e.Id
                join u in db.Users on c.UserId equals u.Id
                where c.Id == id && e.UserId == userId && e.Status == "approved" && u.Status == "active" && (c.Status == "requested" || c.Status == "approved" || c.Status == "confirmed" || c.Status == "completed")
                select (int?)u.Id).SingleOrDefaultAsync(ct) ?? throw new MemberMessageException("This session's contact is unavailable.");
        }
        else if ((role == "user" || role == "company") && parts[0] == "spaces")
        {
            var contact = await (
                from b in db.Bookings
                join s in db.Spaces on b.SpaceId equals s.Id
                join u in db.Users on s.OwnerId equals u.Id
                where b.Id == id && b.UserId == userId && (role == "company" ? b.Payer == "company" && b.CompanyId != null && db.Users.Any(actor => actor.Id == userId && actor.CompanyId == b.CompanyId) : b.CompanyId == null) && b.Status != "cancelled" && b.Status != "declined" && b.Status != "expired" && s.Status == "active" && u.Status == "active"
                select new
                {
                    s.Id,
                    s.OwnerId
                }

            ).SingleOrDefaultAsync(ct) ?? throw new MemberMessageException("This booking's contact is unavailable.");
            otherId = contact.OwnerId;
            spaceId = contact.Id;
        }
        else if ((role == "user" || role == "company") && parts[0] == "sessions")
        {
            otherId = await (
                from c in db.Consultations
                join e in db.Experts on c.ExpertId equals e.Id
                join u in db.Users on e.UserId equals u.Id
                where c.Id == id && c.UserId == userId && (role == "company" ? c.Payer == "company" && c.CompanyId != null && db.Users.Any(actor => actor.Id == userId && actor.CompanyId == c.CompanyId) : c.CompanyId == null) && c.Status != "cancelled" && c.Status != "declined" && c.Status != "expired" && e.Status == "approved" && u.Status == "active"
                select (int?)u.Id).SingleOrDefaultAsync(ct) ?? throw new MemberMessageException("This session's contact is unavailable.");
        }
        else
            throw new MemberMessageException("Choose a contact from your bookings.");
        if (otherId == userId)
            throw new MemberMessageException("Choose another participant.");
        await LockPairAsync(userId, otherId, ct);
        var previous = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m => m.SenderId == userId && m.ClientRequestId == form.RequestId, ct);
        if (previous is not null)
        {
            if (previous.Body != body || !await Owned(userId).AnyAsync(t => t.Id == previous.ThreadId && t.SpaceId == spaceId && db.ThreadParticipants.Any(p => p.ThreadId == t.Id && p.UserId == otherId), ct))
                throw new MemberMessageException("This request was already used. Refresh before sending again.");
            await tx.CommitAsync(ct);
            return previous.ThreadId;
        }

        // Reuse an existing private conversation with this contact and workspace.
        var thread = await Owned(userId).Where(t => t.SpaceId == spaceId && db.ThreadParticipants.Count(p => p.ThreadId == t.Id) == 2 && db.ThreadParticipants.Any(p => p.ThreadId == t.Id && p.UserId == otherId)).OrderBy(t => t.Id).FirstOrDefaultAsync(ct);
        if (thread is null)
        {
            thread = new Conversation
            {
                SpaceId = spaceId,
                Subject = subject,
                CreatedAt = DateTime.UtcNow
            };
            db.Threads.Add(thread);
            await db.SaveChangesAsync(ct);
            db.ThreadParticipants.AddRange(new ThreadParticipant { ThreadId = thread.Id, UserId = userId }, new ThreadParticipant { ThreadId = thread.Id, UserId = otherId });
            await db.SaveChangesAsync(ct);
        }

        await AddMessageAsync(userId, thread.Id, body, form.RequestId, ct);
        await tx.CommitAsync(ct);
        return thread.Id;
    }

    public async Task<bool> SendAsync(int userId, MemberSendMessage form, CancellationToken ct, string role = "user", string? expectedStamp = null)
    {
        var body = ValidateBody(form.Body, form.RequestId);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireAccountAsync(userId, role, ct, expectedStamp);
        if (!await Owned(userId).AnyAsync(t => t.Id == form.ThreadId, ct))
            return false;
        var participants = await db.ThreadParticipants.Where(p => p.ThreadId == form.ThreadId).Select(p => p.UserId).ToArrayAsync(ct);
        if (participants.Length != 2)
            throw new MemberMessageException("This conversation is available to read only. Start a private conversation from your bookings.");
        await LockPairAsync(userId, participants.Single(id => id != userId), ct);
        var previous = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m => m.SenderId == userId && m.ClientRequestId == form.RequestId, ct);
        if (previous is not null)
        {
            if (previous.ThreadId != form.ThreadId || previous.Body != body)
                throw new MemberMessageException("This request was already used. Refresh before sending again.");
            await tx.CommitAsync(ct);
            return true;
        }

        if (!await CanReplyAsync(userId, form.ThreadId, role, ct))
            throw new MemberMessageException("This contact is currently unavailable. Your conversation is still available to read.");
        await AddMessageAsync(userId, form.ThreadId, body, form.RequestId, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task AddMessageAsync(int userId, int threadId, string body, Guid requestId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        db.Messages.Add(new Message { ThreadId = threadId, SenderId = userId, Body = body, SentAt = now, ClientRequestId = requestId });
        var recipients = await (
            from p in db.ThreadParticipants
            join u in db.Users on p.UserId equals u.Id
            where p.ThreadId == threadId && p.UserId != userId && u.Status == "active"
            select new
            {
                u.Id,
                u.Role
            }

        ).ToListAsync(ct);
        foreach (var recipient in recipients)
        {
            var href = recipient.Role switch
            {
                "user" => "/Users/Messages?t=" + threadId,
                "expert" => "/Experts/Messages?t=" + threadId,
                "owner" => "/Owners/Messages?t=" + threadId,
                "company" => "/Companies/Messages?t=" + threadId,
                _ => null
            };
            db.Notifications.Add(new Notification { UserId = recipient.Id, Type = "request", Title = "New message", Body = "Open Messages to read this conversation.", Href = href });
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> MarkReadAsync(int userId, int threadId, int lastMessageId, CancellationToken ct, string role = "user", string? expectedStamp = null)
    {
        if (!await AccountMatchesAsync(userId, role, expectedStamp, ct) || !await Owned(userId).AnyAsync(t => t.Id == threadId, ct))
            return false;
        // A posted ID cannot mark a different conversation or a later, unseen message as read.
        var at = await db.Messages.Where(m => m.Id == lastMessageId && m.ThreadId == threadId).Select(m => (DateTime?)m.SentAt).SingleOrDefaultAsync(ct);
        if (!at.HasValue)
            return false;
        await db.ThreadParticipants.Where(p => p.ThreadId == threadId && p.UserId == userId && (!p.LastReadAt.HasValue || p.LastReadAt < at) && db.Users.Any(u => u.Id == userId && u.Role == role && u.Status == "active" && (expectedStamp == null || u.SecurityStamp == expectedStamp))).ExecuteUpdateAsync(s => s.SetProperty(p => p.LastReadAt, at), ct);
        return true;
    }

    private async Task RequireAccountAsync(int userId, string role, CancellationToken ct, string? expectedStamp)
    {
        if (!await AccountMatchesAsync(userId, role, expectedStamp, ct))
            throw new MemberMessageException("Sign in with an active account.");
        if (role == "expert" && !await db.Experts.AnyAsync(e => e.UserId == userId && e.Status == "approved", ct))
            throw new MemberMessageException("Your expert profile must be approved before sending messages. Your history is still available to read.");
    }

    private Task<bool> AccountMatchesAsync(int userId, string role, string? stamp, CancellationToken ct) => role is "user" or "expert" or "owner" or "company" ? db.Users.AnyAsync(u => u.Id == userId && u.Role == role && u.Status == "active" && (stamp == null || u.SecurityStamp == stamp) && (role != "company" || db.Companies.Any(co => co.Id == u.CompanyId && co.Status == "approved")), ct) : Task.FromResult(false);
    private async Task<bool> CanReplyAsync(int userId, int threadId, string role, CancellationToken ct)
    {
        if (!await Owned(userId).AnyAsync(t => t.Id == threadId, ct) || await db.ThreadParticipants.CountAsync(p => p.ThreadId == threadId, ct) != 2)
            return false;
        return await (
            from thread in db.Threads
            join participant in db.ThreadParticipants on thread.Id equals participant.ThreadId
            join recipient in db.Users on participant.UserId equals recipient.Id
            where thread.Id == threadId && recipient.Id != userId && recipient.Status == "active" && (role != "company" || db.Bookings.Any(b => b.UserId == userId && b.Payer == "company" && b.SpaceId == thread.SpaceId && db.Users.Any(actor => actor.Id == userId && actor.CompanyId == b.CompanyId) && db.Spaces.Any(space => space.Id == b.SpaceId && space.OwnerId == recipient.Id)) || db.Consultations.Any(c => c.UserId == userId && c.Payer == "company" && db.Users.Any(actor => actor.Id == userId && actor.CompanyId == c.CompanyId) && db.Experts.Any(e => e.Id == c.ExpertId && e.UserId == recipient.Id && e.Status == "approved"))) && (role != "owner" || (recipient.Role == "user" || recipient.Role == "company") && db.Spaces.Any(space => space.Id == thread.SpaceId && space.OwnerId == userId && db.Bookings.Any(b => b.SpaceId == space.Id && b.UserId == recipient.Id)))
            select recipient.Id).AnyAsync(ct);
    }

    private async Task LockPairAsync(int firstUserId, int secondUserId, CancellationToken ct)
    {
        // Always lock the same two account rows in ID order before creating/reusing a conversation.
        // This also serializes retries from either side without adding browser-stored state.
        var lower = Math.Min(firstUserId, secondUserId);
        var upper = Math.Max(firstUserId, secondUserId);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id={lower}", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id={upper}", ct);
    }

    private static string ValidateBody(string? value, Guid requestId)
    {
        var body = (value ?? "").Trim();
        if (body.Length is < 1 or > 2000 || requestId == Guid.Empty)
            throw new MemberMessageException("Write a message between 1 and 2,000 characters, then try again.");
        return body;
    }
}
