using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

public class ExpertDirectoryService(NexusDbContext db)
{
    // This count and the public directory use the same eligibility rule.
    internal IQueryable<Expert> VisibleProfiles() => db.Experts.AsNoTracking()
        .Where(expert => expert.Status == "approved" && db.Users.Any(user => user.Id == expert.UserId && user.Status == "active" && user.Role == "expert"));

    // Return only active profiles that have passed admin review.
    public async Task<IReadOnlyList<ExpertResponse>> GetPublicAsync(string? search, string? city, decimal? maxPrice, CancellationToken ct)
    {
        var query = from expert in VisibleProfiles()
                    join user in db.Users.AsNoTracking() on expert.UserId equals user.Id
                    select new { Expert = expert, User = user };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(item => item.User.Name.Contains(term) || item.Expert.Title.Contains(term) ||
                (item.Expert.Bio != null && item.Expert.Bio.Contains(term)) ||
                db.ExpertSkills.Any(link => link.ExpertId == item.Expert.Id && db.Skills.Any(skill => skill.Id == link.SkillId && skill.Name.Contains(term))));
        }
        if (!string.IsNullOrWhiteSpace(city)) query = query.Where(item => item.User.City == city.Trim());
        if (maxPrice.HasValue) query = query.Where(item => item.Expert.HourlyRate <= maxPrice.Value);
        var matches = await query.OrderBy(item => item.User.Name).Take(200).ToListAsync(ct);
        var rows = matches.Select(item => new ExpertRow(item.Expert, item.User)).ToArray();
        return await MapResponsesAsync(rows, ct);
    }

    // Show a public expert profile only after it is approved.
    public async Task<ExpertResponse?> GetPublicAsync(int expertId, CancellationToken ct)
    {
        var row = await (from expert in db.Experts.AsNoTracking()
                         join user in db.Users.AsNoTracking() on expert.UserId equals user.Id
                         where expert.Id == expertId && expert.Status == "approved" && user.Status == "active" && user.Role == "expert"
                         select new ExpertRow(expert, user)).SingleOrDefaultAsync(ct);
        if (row is null) return null;
        return (await MapResponsesAsync([row], ct)).Single();
    }

    // Return the signed-in expert's own application, including pending or suspended status.
    public async Task<ExpertResponse?> GetMineAsync(int userId, CancellationToken ct)
    {
        var row = await (from expert in db.Experts.AsNoTracking()
                         join user in db.Users.AsNoTracking() on expert.UserId equals user.Id
                         where expert.UserId == userId
                         select new ExpertRow(expert, user)).SingleOrDefaultAsync(ct);
        if (row is null) return null;
        return (await MapResponsesAsync([row], ct)).Single();
    }

    // Save an expert profile and queue new or revised applications for admin review.
    public async Task<ExpertResponse> SaveProfileAsync(int userId, SaveExpertProfileRequest request, CancellationToken ct)
    {
        var title = request.Title.Trim();
        var skills = request.Skills.Select(item => item.Trim()).Where(item => item.Length != 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (skills.Length > 20 || skills.Any(item => item.Length > 60))
            throw new InvalidOperationException("Enter up to 20 skills, each 60 characters or fewer.");
        if (request.HomeSpaceId.HasValue && !await db.Spaces.AnyAsync(item => item.Id == request.HomeSpaceId && item.Status == "active", ct))
            throw new InvalidOperationException("The selected workspace is unavailable.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active", ct)
            ?? throw new InvalidOperationException("An active account is required.");
        var expert = await db.Experts.SingleOrDefaultAsync(item => item.UserId == userId, ct);
        if (expert is null && user.Role != "user")
            throw new InvalidOperationException("This account cannot submit a new expert profile.");
        var isNew = expert is null;
        expert ??= new Expert { UserId = userId, Status = "pending" };
        expert.Title = title;
        expert.Bio = Clean(request.Bio);
        expert.HourlyRate = decimal.Round(request.HourlyRate, 2);
        expert.HomeSpaceId = request.HomeSpaceId;
        if (!isNew && expert.Status == "suspended") expert.Status = "pending";
        if (isNew) db.Experts.Add(expert);
        await db.SaveChangesAsync(ct);

        await SaveSkillsAsync(expert.Id, skills, ct);
        if (expert.Status == "pending")
        {
            var hasPendingApplication = await db.ApprovalRequests.AnyAsync(item => item.ExpertId == expert.Id &&
                item.Kind == "expert" && item.Status == "pending", ct);
            if (!hasPendingApplication)
            {
                var approval = new ApprovalRequest
                {
                    SubmittedBy = userId,
                    ExpertId = expert.Id,
                    Kind = "expert",
                    Status = "pending",
                    Note = "Expert profile application",
                    SubmittedAt = DateTime.UtcNow
                };
                db.ApprovalRequests.Add(approval);
                await db.SaveChangesAsync(ct);
                db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "expert_application_submitted", Detail = $"Expert profile {expert.Id} submitted for review." });
                var admins = await db.Users.Where(item => item.Role == "admin" && item.Status == "active").Select(item => item.Id).ToListAsync(ct);
                foreach (var adminId in admins)
                    db.Notifications.Add(new Notification { UserId = adminId, Type = "approval", Title = "Expert application to review", Href = $"/Common/Notifications/Approval/{approval.Id}", Body = $"{user.Name} submitted an expert profile." });
            }
        }
        else
        {
            db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "expert_profile_updated", Detail = $"Expert profile {expert.Id} updated." });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await GetMineAsync(userId, ct))!;
    }

    // Replace the expert's weekly schedule after checking locations and overlaps.
    public async Task<IReadOnlyList<ExpertAvailabilityResponse>> SaveAvailabilityAsync(
        int userId, SaveExpertAvailabilityRequest request, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(item => item.Id == userId && item.Status == "active", ct))
            throw new InvalidOperationException("An active account is required.");
        var expert = await db.Experts.SingleOrDefaultAsync(item => item.UserId == userId && item.Status != "suspended", ct)
            ?? throw new InvalidOperationException("Create an expert profile before adding availability.");
        var slots = request.Slots;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var locationIds = slots.Where(s => s.SpaceId.HasValue).Select(s => s.SpaceId!.Value).Distinct().ToArray();
        var locations = await db.Spaces.AsNoTracking().Where(s => locationIds.Contains(s.Id) && s.Status == "active" &&
                db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active"))
            .Select(s => new { s.Id, s.Name, s.OpeningHours }).ToDictionaryAsync(s => s.Id, ct);
        foreach (var slot in slots)
        {
            if (slot.StartTime >= slot.EndTime || slot.StartTime >= new TimeOnly(23, 0) || slot.EndTime > new TimeOnly(23, 0))
                throw new InvalidOperationException("Availability must contain at least one full-hour slot and end by 11 PM.");
            if (slot.Mode == "space" && !slot.SpaceId.HasValue || slot.Mode == "online" && slot.SpaceId.HasValue)
                throw new InvalidOperationException("Choose a workspace for in-person availability and no workspace for online availability.");
            if (slot.SpaceId is int locationId)
            {
                if (!locations.TryGetValue(locationId, out var location))
                    throw new InvalidOperationException("One of the selected workspaces is unavailable.");
                if (!WorkspaceHours.TryRead(location.OpeningHours, out var hours))
                    throw new InvalidOperationException($"{location.Name} has no valid published opening hours.");
                if (!hours.Contains(slot.StartTime, slot.EndTime))
                    throw new InvalidOperationException($"{location.Name} is open {hours.Canonical} (Amman time). Keep the entire in-person period within those hours.");
            }
        }
        var overlap = slots.GroupBy(item => new { item.Weekday, item.Mode, item.SpaceId })
            .Any(group => group.OrderBy(item => item.StartTime).Zip(group.OrderBy(item => item.StartTime).Skip(1),
                (first, next) => first.EndTime > next.StartTime).Any(item => item));
        if (overlap) throw new InvalidOperationException("Availability periods for the same day and location cannot overlap.");

        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var dated = await db.ExpertAvailability.AsNoTracking().Where(item => item.ExpertId == expert.Id && item.SpecificDate >= today).ToListAsync(ct);
        if(slots.Any(slot=>dated.Any(d=>d.Weekday==slot.Weekday && d.StartTime<slot.EndTime && slot.StartTime<d.EndTime)))
            throw new InvalidOperationException("Weekly availability overlaps an existing date-specific period.");
        var saved = await db.ExpertAvailability.Where(item => item.ExpertId == expert.Id && item.SpecificDate == null).ToListAsync(ct);
        db.ExpertAvailability.RemoveRange(saved);
        db.ExpertAvailability.AddRange(slots.Select(item => new ExpertAvailability
        {
            ExpertId = expert.Id,
            Weekday = item.Weekday,
            StartTime = item.StartTime,
            EndTime = item.EndTime,
            Mode = item.Mode,
            SpaceId = item.SpaceId
        }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAvailabilityAsync(userId, ct);
    }

    // Read the owner's weekly availability.
    public async Task<IReadOnlyList<ExpertAvailabilityResponse>> GetAvailabilityAsync(int userId, CancellationToken ct)
    {
        var expertId = await db.Experts.Where(item => item.UserId == userId).Select(item => (int?)item.Id).SingleOrDefaultAsync(ct);
        if (!expertId.HasValue) return [];
        return await db.ExpertAvailability.AsNoTracking().Where(item => item.ExpertId == expertId && item.SpecificDate == null)
            .OrderBy(item => item.Weekday).ThenBy(item => item.StartTime)
            .Select(item => new ExpertAvailabilityResponse(item.Id, item.Weekday, item.StartTime, item.EndTime, item.Mode, item.SpaceId))
            .ToListAsync(ct);
    }

    // List open and taken one-hour slots for the next several days.
    public async Task<IReadOnlyList<ExpertSlotResponse>> GetSlotsAsync(int expertId, DateOnly startDate, int days,
        string mode, int? spaceId, bool includeTaken, CancellationToken ct)
    {
        var expert = await db.Experts.AsNoTracking().Where(item => item.Id == expertId && item.Status == "approved")
            .Select(item => new { item.Id, item.UserId }).SingleOrDefaultAsync(ct);
        if (expert is null || !await db.Users.AnyAsync(item => item.Id == expert.UserId && item.Status == "active" && item.Role == "expert", ct)) return [];
        WorkspaceHours? workspaceHours = null;
        if (mode == "space")
        {
            if (spaceId is null) return [];
            var openingHours = await db.Spaces.AsNoTracking()
                .Where(s => s.Id == spaceId && s.Status == "active" && db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active"))
                .Select(s => s.OpeningHours).SingleOrDefaultAsync(ct);
            if (!WorkspaceHours.TryRead(openingHours, out workspaceHours)) return [];
        }
        var availability = await db.ExpertAvailability.AsNoTracking().Where(item => item.ExpertId == expertId && item.Mode == mode &&
                (mode == "online" ? item.SpaceId == null : item.SpaceId == spaceId))
            .ToListAsync(ct);
        var endDate = startDate.AddDays(days);
        var taken = await db.Consultations.AsNoTracking().Where(item => item.ExpertId == expertId &&
                item.SessionDate >= startDate && item.SessionDate < endDate &&
                item.Status != "cancelled" && item.Status != "declined")
            .Select(item => new { item.SessionDate, item.SessionTime }).ToListAsync(ct);
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        var result = new List<ExpertSlotResponse>();
        for (var offset = 0; offset < days; offset++)
        {
            var date = startDate.AddDays(offset);
            var weekday = (byte)date.DayOfWeek;
            foreach (var period in availability.Where(item => item.Weekday == weekday && (item.SpecificDate == null || item.SpecificDate == date)))
            {
                for (var ticks = period.StartTime.Ticks; ticks + TimeSpan.TicksPerHour <= period.EndTime.Ticks; ticks += TimeSpan.TicksPerHour)
                {
                    var time = TimeOnly.FromTimeSpan(TimeSpan.FromTicks(ticks));
                    if (date.ToDateTime(time) < now.AddHours(1) || workspaceHours is not null && !workspaceHours.Contains(time, time.AddHours(1))) continue;
                    var isTaken = taken.Any(item => item.SessionDate == date && item.SessionTime < time.AddHours(1) && item.SessionTime.AddHours(1) > time);
                    if (!isTaken || includeTaken) result.Add(new ExpertSlotResponse(date, time, isTaken));
                }
            }
        }
        return result;
    }

    private async Task SaveSkillsAsync(int expertId, string[] names, CancellationToken ct)
    {
        var existingLinks = await db.ExpertSkills.Where(item => item.ExpertId == expertId).ToListAsync(ct);
        db.ExpertSkills.RemoveRange(existingLinks);
        var normalized = names.Select(item => item.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var skills = (await db.Skills.Where(item => normalized.Contains(item.Name)).ToListAsync(ct))
            .ToDictionary(item => item.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var name in normalized.Where(name => !skills.ContainsKey(name)))
        {
            var skill = new Skill { Name = name };
            db.Skills.Add(skill);
            skills.Add(name, skill);
        }
        await db.SaveChangesAsync(ct);
        db.ExpertSkills.AddRange(normalized.Select(name => new ExpertSkill { ExpertId = expertId, SkillId = skills[name].Id }));
        await db.SaveChangesAsync(ct);
    }

    private async Task<IReadOnlyList<ExpertResponse>> MapResponsesAsync(IReadOnlyList<ExpertRow> items, CancellationToken ct)
    {
        var ids = items.Select(item => item.Expert.Id).ToArray();
        var skills = await (from link in db.ExpertSkills.AsNoTracking()
                            join skill in db.Skills.AsNoTracking() on link.SkillId equals skill.Id
                            where ids.Contains(link.ExpertId)
                            orderby skill.Name
                            select new { link.ExpertId, skill.Name }).ToListAsync(ct);
        var byExpert = skills.GroupBy(item => item.ExpertId).ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group.Select(item => item.Name).ToArray());
        return items.Select(item => new ExpertResponse(item.Expert.Id, item.User.Name, item.Expert.Title, item.Expert.Bio, item.User.City,
            item.Expert.HourlyRate, item.Expert.RatingAvg, item.Expert.SessionsCount, item.Expert.HomeSpaceId,
            byExpert.GetValueOrDefault(item.Expert.Id, Array.Empty<string>()), item.Expert.Status)).ToArray();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private record ExpertRow(Expert Expert, User User);
}
