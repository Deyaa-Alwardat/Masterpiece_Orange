using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyMeetingsPageService(NexusDbContext db, CompanyBookingService accounts, IDataProtectionProvider protection)
{
    private readonly IDataProtector createTokens = protection.CreateProtector("Nexus.CompanyMeeting.Create.v1");
    private readonly IDataProtector cancelTokens = protection.CreateProtector("Nexus.CompanyMeeting.Cancel.v1");
    // Resolve company access from SQL, never from posted company IDs or secondary memberships.
    private IQueryable<int> Allowed(int actor, string stamp) => db.Users.Where(u => u.Id == actor && u.Role == "company" && u.Status == "active" && u.SecurityStamp == stamp && db.Companies.Any(c => c.Id == u.CompanyId && c.Status == "approved")).Select(u => u.CompanyId!.Value);
    private IQueryable<CompanyMeetingCard> Rows(int actor, string stamp, string kind)
    {
        var allowed = Allowed(actor, stamp);
        var team = db.Meetings.AsNoTracking().Where(m => allowed.Contains(m.CompanyId)).Select(m => new CompanyMeetingCard
        {
            Id = m.Id,
            Kind = "team",
            Title = m.Title,
            Agenda = m.Agenda,
            CreatedAt = m.CreatedAt, Date = m.MeetingDate,
            Time = m.MeetingTime,
            Duration = m.DurationMinutes,
            Status = m.Status,
            Payment = "",
            BookerId = m.CreatedBy,
            HasRoom = m.RoomCode != null,
            AttendeeCount = db.MeetingAttendees.Count(a => a.MeetingId == m.Id)
        });
        var expert = from c in db.Consultations.AsNoTracking()
                     join e in db.Experts on c.ExpertId equals e.Id
                     join u in db.Users on e.UserId equals u.Id
                     where c.Payer == "company" && c.CompanyId != null && allowed.Contains(c.CompanyId.Value) && c.Mode == "online"
                     select new CompanyMeetingCard
                     {
                         Id = c.Id,
                         Kind = "expert",
                         Title = u.Name,
                         Agenda = c.Topic,
                         CreatedAt = c.CreatedAt, Date = c.SessionDate,
                         Time = c.SessionTime,
                         Duration = 60,
                         Status = c.Status,
                         Payment = c.PaymentStatus,
                         BookerId = c.UserId,
                         HasRoom = c.MeetingRoomCode != null && e.Status == "approved" && u.Role == "expert" && u.Status == "active",
                         AttendeeCount = 0
                     };
        return kind == "team" ? team : kind == "expert" ? expert : team.Concat(expert);
    }
    public async Task<CompanyMeetingsPage?> ListAsync(int actor, string stamp, CompanyMeetingsQuery filter, CancellationToken ct)
    {
        var account = await accounts.AccessAsync(actor, stamp, ct);
        if (account is null) return null;
        filter.Normalize();
        var page = new CompanyMeetingsPage
        {
            Account = account,
            ActorId = actor,
            Filters = filter
        };
        if (!account.CanBook) return page;
        var rows = Rows(actor, stamp, filter.Kind);
        var now = BookingTime.JordanNow;
        var today = DateOnly.FromDateTime(now);
        var yesterday = today.AddDays(-1);
        var minute = now.TimeOfDay.TotalMinutes;
        // Comparing end minutes also handles meetings that cross midnight, without loading all records.
        if (filter.Group == "cancelled") rows = rows.Where(r => r.Status == "cancelled" || r.Status == "declined");
        else if (filter.Group == "upcoming") rows = rows.Where(r => r.Status != "cancelled" && r.Status != "declined" && r.Status != "done" && r.Status != "completed" && (r.Date > today || r.Date == today && r.Time.Hour * 60 + r.Time.Minute + r.Time.Second / 60.0 + r.Duration > minute || r.Date == yesterday && r.Time.Hour * 60 + r.Time.Minute + r.Time.Second / 60.0 + r.Duration > 1440 + minute));
        else if (filter.Group == "past") rows = rows.Where(r => r.Status != "cancelled" && r.Status != "declined" && (r.Status == "done" || r.Status == "completed" || r.Date < yesterday || r.Date == today && r.Time.Hour * 60 + r.Time.Minute + r.Time.Second / 60.0 + r.Duration <= minute || r.Date == yesterday && r.Time.Hour * 60 + r.Time.Minute + r.Time.Second / 60.0 + r.Duration <= 1440 + minute));
        if (filter.Q.Length > 0)
        {
            var text = filter.Q;
            rows = rows.Where(r => r.Title.Contains(text) || r.Agenda != null && r.Agenda.Contains(text));
        }
        page.Matches = await rows.CountAsync(ct);
        filter.Page = Math.Min(filter.Page, page.Pages);
        var ordered = filter.Group == "upcoming" ? rows.OrderBy(r => r.Date).ThenBy(r => r.Time).ThenBy(r => r.Kind).ThenBy(r => r.Id) : rows.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Kind).ThenByDescending(r => r.Id);
        page.Items = await ordered.Skip((filter.Page - 1) * 8).Take(8).ToListAsync(ct);
        return page;
    }
    public async Task<CompanyMeetingsPage?> NewAsync(int actor, string stamp, CancellationToken ct)
    {
        var account = await accounts.AccessAsync(actor, stamp, ct);
        if (account?.CanBook != true) return null;
        var soon = BookingTime.JordanNow.AddHours(1);
        soon = soon.AddSeconds(-soon.Second).AddTicks(-(soon.Ticks % TimeSpan.TicksPerSecond));
        return new CompanyMeetingsPage
        {
            Account = account,
            ActorId = actor,
            Form = new MeetingEdit
            {
                Date = DateOnly.FromDateTime(soon),
                Time = TimeOnly.FromDateTime(soon),
                Token = createTokens.Protect(JsonSerializer.Serialize(new CreateSnapshot(actor, stamp, account.CompanyId!.Value, "nexus-team-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(), DateTime.UtcNow.AddHours(2))))
            }
        };
    }
    public async Task<int> CreateAsync(int actor, string stamp, MeetingEdit form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        var snapshot = Read<CreateSnapshot>(createTokens, form.Token);
        if (snapshot.Actor != actor || snapshot.Stamp != stamp || snapshot.Expires <= DateTime.UtcNow || !ValidRoom(snapshot.Room, "team")) throw Changed();
        var emails = form.Emails();
        var meeting = new Meeting
        {
            CompanyId = snapshot.Company,
            CreatedBy = actor,
            Title = form.Title.Trim(),
            MeetingDate = form.Date,
            MeetingTime = form.Time,
            DurationMinutes = form.Duration,
            Agenda = string.IsNullOrWhiteSpace(form.Agenda) ? null : form.Agenda.Trim(),
            RoomCode = snapshot.Room
        };
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireAsync(actor, stamp, snapshot.Company, ct);
        // The protected room identifier doubles as an idempotency key for repeated submissions.
        var existing = await db.Meetings.AsNoTracking().SingleOrDefaultAsync(m => m.RoomCode == snapshot.Room, ct);
        if (existing is not null)
        {
            var savedEmails = await EmailsAsync(existing.Id, ct);
            if (existing.CompanyId != snapshot.Company || existing.CreatedBy != actor || PayloadHash(existing, savedEmails) != PayloadHash(meeting, emails)) throw Changed();
            await tx.CommitAsync(ct);
            return existing.Id;
        }
        var now = BookingTime.JordanNow;
        if (form.Date < DateOnly.FromDateTime(now) || form.Date > DateOnly.FromDateTime(now).AddDays(90) || form.Date.ToDateTime(form.Time) < now.AddMinutes(5)) throw new BookingRuleException("Choose a meeting at least 5 minutes ahead and within the next 90 days.");
        if (snapshot.Expires <= DateTime.UtcNow) throw Changed();
        db.Meetings.Add(meeting);
        await db.SaveChangesAsync(ct);
        db.MeetingAttendees.AddRange(emails.Select(email => new MeetingAttendee
        {
            MeetingId = meeting.Id,
            Email = email
        }));
        db.AuditLog.Add(new AuditLog
        {
            ActorId = actor,
            Action = "company_meeting_created",
            Detail = $"Meeting {meeting.Id} was scheduled."
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return meeting.Id;
    }
    public async Task<CompanyMeetingsPage?> DetailsAsync(int actor, string stamp, int id, string kind, CancellationToken ct)
    {
        if (id < 1 || kind is not ("team" or "expert")) return null;
        var account = await accounts.AccessAsync(actor, stamp, ct);
        if (account?.CanBook != true) return null;
        var card = await Rows(actor, stamp, kind).SingleOrDefaultAsync(m => m.Id == id, ct);
        if (card is null) return null;
        var page = new CompanyMeetingsPage
        {
            Account = account,
            ActorId = actor,
            Selected = card
        };
        if (kind == "team")
        {
            var meeting = await db.Meetings.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id && Allowed(actor, stamp).Contains(m.CompanyId), ct);
            if (meeting is null) return null;
            page.Attendees = await EmailsAsync(id, ct);
            if (meeting.Status == "scheduled" && card.EndUtc > DateTime.UtcNow)
            {
                page.CancelToken = cancelTokens.Protect(JsonSerializer.Serialize(new CancelSnapshot(actor, stamp, meeting.CompanyId, id, StateHash(meeting, page.Attendees), DateTime.UtcNow.AddMinutes(5))));
                if (ValidRoom(meeting.RoomCode, "team")) page.InviteUrl = "https://meet.jit.si/" + meeting.RoomCode;
            }
        }
        return page;
    }
    public async Task<bool> CancelAsync(int actor, string stamp, ConfirmMeetingCancel form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        var s = Read<CancelSnapshot>(cancelTokens, form.Token);
        if (s.Actor != actor || s.Stamp != stamp || s.Id != form.Id || s.Expires <= DateTime.UtcNow) throw Changed();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireAsync(actor, stamp, s.Company, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.meetings WITH (UPDLOCK,HOLDLOCK) WHERE id={form.Id}", ct);
        var meeting = await db.Meetings.SingleOrDefaultAsync(m => m.Id == form.Id && m.CompanyId == s.Company, ct);
        if (meeting is null) return false;
        if (meeting.Status == "cancelled")
        {
            await tx.CommitAsync(ct);
            return false;
        }
        var emails = await EmailsAsync(meeting.Id, ct);
        if (s.Expires <= DateTime.UtcNow || meeting.Status != "scheduled" || BookingTime.StartUtc(meeting.MeetingDate, meeting.MeetingTime).AddMinutes(meeting.DurationMinutes) <= DateTime.UtcNow || StateHash(meeting, emails) != s.Hash) throw Changed();
        meeting.Status = "cancelled";
        db.AuditLog.Add(new AuditLog
        {
            ActorId = actor,
            Action = "company_meeting_cancelled",
            Detail = $"Meeting {meeting.Id} was cancelled."
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
    public async Task<string?> JoinUrlAsync(int actor, string stamp, int id, string kind, CancellationToken ct)
    {
        var allowed = Allowed(actor, stamp);
        DateTime start;
        int duration;
        string? code;
        if (kind == "team")
        {
            var m = await db.Meetings.AsNoTracking().Where(m => m.Id == id && m.Status == "scheduled" && allowed.Contains(m.CompanyId)).Select(m => new
            {
                m.MeetingDate,
                m.MeetingTime,
                m.DurationMinutes,
                m.RoomCode
            }).SingleOrDefaultAsync(ct);
            if (m is null) return null;
            start = BookingTime.StartUtc(m.MeetingDate, m.MeetingTime);
            duration = m.DurationMinutes;
            code = m.RoomCode;
        }
        else if (kind == "expert")
        {
            var c = await db.Consultations.AsNoTracking().Where(c => c.Id == id && c.UserId == actor && c.CompanyId != null && allowed.Contains(c.CompanyId.Value) && c.Payer == "company" && c.Mode == "online" && c.Status == "confirmed" && c.PaymentStatus == "paid" && db.Experts.Any(e => e.Id == c.ExpertId && e.Status == "approved" && db.Users.Any(u => u.Id == e.UserId && u.Role == "expert" && u.Status == "active"))).Select(c => new
            {
                c.SessionDate,
                c.SessionTime,
                c.MeetingRoomCode
            }).SingleOrDefaultAsync(ct);
            if (c is null) return null;
            start = BookingTime.StartUtc(c.SessionDate, c.SessionTime);
            duration = 60;
            code = c.MeetingRoomCode;
        }
        else return null;
        return DateTime.UtcNow >= start.AddMinutes(-15) && DateTime.UtcNow < start.AddMinutes(duration) && ValidRoom(code, kind) ? "https://meet.jit.si/" + code : null;
    }
    private async Task RequireAsync(int actor, string stamp, int company, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={company}", ct);
        if (!await Allowed(actor, stamp).AnyAsync(id => id == company, ct)) throw new BookingRuleException("An approved linked company and an active account are required.");
    }
    private Task<List<string>> EmailsAsync(int id, CancellationToken ct) => db.MeetingAttendees.AsNoTracking().Where(a => a.MeetingId == id).OrderBy(a => a.Email).Select(a => a.Email).ToListAsync(ct);
    private static bool ValidRoom(string? code, string kind) => code is not null && Regex.IsMatch(code, kind == "team" ? "^nexus-team-[a-zA-Z0-9-]{20,39}$" : "^nexus-session-[a-zA-Z0-9-]{20,40}$");
    private static string PayloadHash(Meeting m, IEnumerable<string> emails) => Hash(new
    {
        m.CompanyId,
        m.CreatedBy,
        m.Title,
        m.MeetingDate,
        m.MeetingTime,
        m.DurationMinutes,
        m.Agenda,
        Emails = emails.OrderBy(x => x, StringComparer.Ordinal).ToArray()
    });
    // Meetings have no row-version column; bind cancellation to the exact reviewed state.
    private static string StateHash(Meeting m, IEnumerable<string> emails) => Hash(new
    {
        Payload = PayloadHash(m, emails),
        m.Status,
        m.RoomCode,
        m.CreatedAt
    });
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static T Read<T>(IDataProtector protector, string token)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(token)) ?? throw Changed();
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException)
        {
            throw Changed();
        }
    }
    private static DbUpdateConcurrencyException Changed() => new("This meeting changed or the confirmation expired. Review the latest details.");
    private sealed record CreateSnapshot(int Actor, string Stamp, int Company, string Room, DateTime Expires);
    private sealed record CancelSnapshot(int Actor, string Stamp, int Company, int Id, string Hash, DateTime Expires);
}
