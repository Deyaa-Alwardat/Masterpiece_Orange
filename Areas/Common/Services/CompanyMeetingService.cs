using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public class CompanyMeetingService(NexusDbContext db)
{
    // Return company meetings and approved or awaiting-payment online consultations.
    public async Task<IReadOnlyList<CompanyMeetingResponse>> GetMineAsync(int userId, CancellationToken ct)
    {
        var companyId = await GetCompanyIdAsync(userId, requireAdmin: false, ct)
            ?? throw new InvalidOperationException("An approved company account is required.");
        var meetings = await db.Meetings.Where(item => item.CompanyId == companyId).ToListAsync(ct);
        var meetingIds = meetings.Select(item => item.Id).ToArray();
        var attendeeRows = await db.MeetingAttendees.AsNoTracking().Where(item => meetingIds.Contains(item.MeetingId))
            .ToListAsync(ct);
        var attendees = attendeeRows.GroupBy(item => item.MeetingId).ToDictionary(group => group.Key,
            group => (IReadOnlyList<string>)group.Select(item => item.Email).ToArray());
        var result = meetings.Select(item =>
        {
            item.RoomCode ??= CreateRoomCode("nexus-team-");
            return ToResponse(item, attendees.GetValueOrDefault(item.Id, Array.Empty<string>()));
        }).ToList();

        var sessions = await (from consultation in db.Consultations
                              join expert in db.Experts on consultation.ExpertId equals expert.Id
                              join user in db.Users on expert.UserId equals user.Id
                              where consultation.CompanyId == companyId && consultation.Mode == "online" &&
                                    (consultation.Status == "approved" || consultation.Status == "confirmed")
                              select new { Consultation = consultation, Expert = expert, User = user }).ToListAsync(ct);
        foreach (var row in sessions)
        {
            row.Consultation.MeetingRoomCode ??= CreateRoomCode("nexus-session-");
            result.Add(new CompanyMeetingResponse("S-" + row.Consultation.Id, "expert",
                "Session with " + row.User.Name, row.Consultation.SessionDate, row.Consultation.SessionTime, 60, [],
                row.Consultation.Topic, row.Consultation.Status == "approved" ? "awaiting payment" : "scheduled",
                row.Consultation.Id, row.Consultation.MeetingRoomCode,
                "https://meet.jit.si/" + row.Consultation.MeetingRoomCode));
        }
        if (meetings.Any(item => item.RoomCode is not null) || sessions.Any(item => item.Consultation.MeetingRoomCode is not null))
            await db.SaveChangesAsync(ct);
        return result.OrderBy(item => item.Date).ThenBy(item => item.Time).ToArray();
    }

    // Create a company-hosted meeting with a private, reusable room code.
    public async Task<CompanyMeetingResponse> CreateAsync(int userId, CreateMeetingRequest request, CancellationToken ct)
    {
        var companyId = await GetCompanyIdAsync(userId, requireAdmin: true, ct)
            ?? throw new InvalidOperationException("A company administrator account is required to schedule meetings.");
        var emails = request.Attendees.Select(item => item.Trim().ToLowerInvariant()).Where(item => item.Length != 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (emails.Length > 20) throw new InvalidOperationException("Invite up to 20 people.");
        if (emails.Any(item => item.Length > 150 || !MailAddress.TryCreate(item, out _)))
            throw new InvalidOperationException("Enter valid attendee email addresses.");
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        if (request.Date.ToDateTime(request.Time) < localNow.AddMinutes(5))
            throw new InvalidOperationException("Choose a meeting time at least five minutes in the future.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var meeting = new Meeting
        {
            CompanyId = companyId,
            CreatedBy = userId,
            Title = request.Title.Trim(),
            MeetingDate = request.Date,
            MeetingTime = request.Time,
            DurationMinutes = request.DurationMinutes,
            Agenda = Clean(request.Agenda),
            Status = "scheduled",
            RoomCode = CreateRoomCode("nexus-team-")
        };
        db.Meetings.Add(meeting);
        await db.SaveChangesAsync(ct);
        db.MeetingAttendees.AddRange(emails.Select(email => new MeetingAttendee { MeetingId = meeting.Id, Email = email }));
        db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "company_meeting_created", Detail = $"Meeting {meeting.Id} was scheduled." });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResponse(meeting, emails);
    }

    // Cancel a meeting only for its creator or a company administrator.
    public async Task<bool> CancelAsync(int userId, int meetingId, CancellationToken ct)
    {
        var companyId = await GetCompanyIdAsync(userId, requireAdmin: false, ct);
        if (!companyId.HasValue) return false;
        var meeting = await db.Meetings.SingleOrDefaultAsync(item => item.Id == meetingId && item.CompanyId == companyId && item.Status == "scheduled", ct);
        if (meeting is null) return false;
        var isCompanyAdmin = await GetCompanyIdAsync(userId, requireAdmin: true, ct) == companyId;
        if (meeting.CreatedBy != userId && !isCompanyAdmin) throw new InvalidOperationException("Only the meeting creator or a company administrator can cancel it.");
        meeting.Status = "cancelled";
        db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "company_meeting_cancelled", Detail = $"Meeting {meeting.Id} was cancelled." });
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<int?> GetCompanyIdAsync(int userId, bool requireAdmin, CancellationToken ct)
    {
        var account = await db.Users.Where(item => item.Id == userId && item.Status == "active")
            .Select(item => new { item.CompanyId, item.Role }).SingleOrDefaultAsync(ct);
        if (account is null) return null;
        if (account?.CompanyId is int companyId && (!requireAdmin || account.Role == "company") &&
            await db.Companies.AnyAsync(item => item.Id == companyId && item.Status == "approved", ct)) return companyId;
        return await (from member in db.CompanyMembers
                      join company in db.Companies on member.CompanyId equals company.Id
                      where member.UserId == userId && company.Status == "approved" && (!requireAdmin || member.IsAdmin)
                      select (int?)company.Id).FirstOrDefaultAsync(ct);
    }

    private static CompanyMeetingResponse ToResponse(Meeting item, IReadOnlyList<string> attendees) =>
        new(item.Id.ToString(), "team", item.Title, item.MeetingDate, item.MeetingTime, item.DurationMinutes,
            attendees, item.Agenda, item.Status, item.Id, item.RoomCode!, "https://meet.jit.si/" + item.RoomCode);

    private static string CreateRoomCode(string prefix) => prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
