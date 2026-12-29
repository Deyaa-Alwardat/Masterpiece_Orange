using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class DayPlanService(NexusDbContext db, WorkspaceDirectoryService spaces, ExpertDirectoryService experts,
    OllamaDayPlanner ai, IUserProfileService profiles, OllamaExpertMatcher matcher)
{
    internal async Task<(bool HasPublishedSpace, int? LargestRoom)> RoomCapacityAsync(string city, CancellationToken ct)
    {
        var active = spaces.Active.Where(s => s.City == city);
        if (!await active.AnyAsync(ct)) return (false, null);
        var max = await (from unit in db.Units.AsNoTracking()
                         join space in active on unit.SpaceId equals space.Id
                         where !unit.IsBlocked && (unit.UnitType == "private" || unit.UnitType == "team")
                         select (int?)unit.Capacity).MaxAsync(ct);
        return (true, max);
    }

    public async Task<DayPlannerPage> LoadAsync(int userId, string stamp, CancellationToken ct)
    {
        await RequireMemberAsync(userId, stamp, ct);
        return new()
        {
            Profile = await profiles.GetProfileAsync(userId, ct), AiReady = await ai.IsReadyAsync(ct), ModelName = ai.Model, Window = (await WorkspaceBookingRules.RatesAsync(db, ct)).AdvanceDays,
            History = await db.AiQueries.AsNoTracking().Where(q => q.UserId == userId && q.Purpose == "day_plan" && q.Status == "completed")
                .OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id).Take(6).Select(q => new DayPlanHistory(q.Id, q.Prompt, q.CreatedAt)).ToListAsync(ct)
        };
    }

    public async Task<DayPlanCriteria> UnderstandAsync(int userId, string stamp, string prompt, CancellationToken ct)
    {
        await RequireMemberAsync(userId, stamp, ct);
        var criteria = await ai.UnderstandAsync(prompt, ct);
        await RequireMemberAsync(userId, stamp, ct);
        var query = new AiQuery { UserId = userId, Purpose = "day_plan_intent", Prompt = criteria.Prompt,
            Provider = "ollama", Model = ai.Model, Status = "completed", InputJson = JsonSerializer.Serialize(criteria), CompletedAt = DateTime.UtcNow };
        db.AiQueries.Add(query); await db.SaveChangesAsync(ct); criteria.AnalysisId = query.Id;
        return criteria;
    }

    public async Task<DayPlanBookedDetails?> ReadBookedAsync(int userId, string stamp, int planId, CancellationToken ct)
    {
        await RequireMemberAsync(userId,stamp,ct);
        var key=planId.ToString(CultureInfo.InvariantCulture);
        var json=await db.AiQueries.AsNoTracking().Where(q=>q.UserId==userId&&q.Purpose=="day_plan_booking"&&q.Prompt==key&&q.Status=="completed").OrderByDescending(q=>q.Id).Select(q=>q.InputJson).FirstOrDefaultAsync(ct);
        if(json is null)return null;
        DayPlanBookingRecord? record;
        try{record=JsonSerializer.Deserialize<DayPlanBookingRecord>(json);}catch(JsonException){return null;}
        if(record is null)return null;
        var booking=await db.Bookings.AsNoTracking().SingleOrDefaultAsync(b=>b.Id==record.BookingId&&b.UserId==userId&&b.CompanyId==null&&b.SpaceId==record.SpaceId,ct);
        if(booking is null)return null;
        var spaceName=await db.Spaces.AsNoTracking().Where(s=>s.Id==booking.SpaceId).Select(s=>s.Name).SingleOrDefaultAsync(ct)??"Workspace";
        var session=record.SessionId.HasValue?await db.Consultations.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==record.SessionId&&s.UserId==userId&&s.CompanyId==null,ct):null;
        return new(booking.SpaceId,booking.Id,spaceName,booking.Status,booking.PaymentStatus,booking.TotalFee,session?.Id,session?.Status,session?.PaymentStatus,session?.TotalFee);
    }

    public async Task<DayPlanCriteria?> ReadAsync(int userId, string stamp, int id, CancellationToken ct)
    {
        await RequireMemberAsync(userId, stamp, ct);
        var query = await db.AiQueries.AsNoTracking().SingleOrDefaultAsync(q => q.Id == id && q.UserId == userId && q.Purpose == "day_plan" && q.Status == "completed", ct);
        if (query is null) return null;
        try { return JsonSerializer.Deserialize<DayPlanCriteria>(query.InputJson ?? "{}"); }
        catch (JsonException) { return null; }
    }

    public async Task FindAsync(DayPlannerPage page, int userId, string stamp, bool save, CancellationToken ct, bool includeVisual = true, bool saveOnlyWithOptions = false, IReadOnlyList<DayPlanExpert>? preparedExperts = null)
    {
        await RequireMemberAsync(userId, stamp, ct);
        var form = page.Form;
        Validator.ValidateObject(form, new ValidationContext(form), true);
        var rates = await WorkspaceBookingRules.RatesAsync(db, ct);
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        if (form.Date < today || form.Date > today.AddDays(rates.AdvanceDays))
            throw new ValidationException("Choose a date within the workspace booking window.");
        if (form.DurationType=="hourly" && BookingTime.StartUtc(form.Date, form.StartTime) <= DateTime.UtcNow)
            throw new ValidationException("Choose a future start time. Daily visits use each workspace’s opening hours.");
        page.Searched = true;
        if (await NEXUS_Masterpiece_Orange.Areas.Common.Services.PlatformAvailability.ReservationsPausedAsync(db, ct))
        { page.Notice = "New reservations are paused. Try planning again when reservations reopen."; return; }

        var candidateIds = await db.Spaces.AsNoTracking().Where(s => s.Status == "active" &&
            (string.IsNullOrEmpty(form.City) || s.City == form.City) &&
            db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active" && (u.Role == "owner" || u.Role == "admin")))
            .OrderBy(s => s.DailyPrice).ThenBy(s => s.Id).Take(40).Select(s => s.Id).ToListAsync(ct);
        var expertChoices = form.NeedExpert ? (preparedExperts is null ? await ExpertChoicesAsync(form, userId, stamp, ct) : preparedExperts.Where(e => e.Date == form.Date).ToList()) : [];
        var candidates = new List<(DayPlanOption Option, WorkspaceDetailsPage Workspace)>();
        var missingLayout = false;
        foreach (var id in candidateIds)
        {
            var workspace = await spaces.DetailsAsync(id, form.Schedule(), ct);
            if (workspace?.ScheduleValid != true) continue;
            var availableIds = workspace.Units.Where(u => u.Available).Select(u => u.Id).ToArray();
            var units = await db.Units.AsNoTracking().Where(u => u.SpaceId == id && availableIds.Contains(u.Id)).ToListAsync(ct);
            // A quiet-area amenity describes the workspace; a unit-specific zone remains explicit.
            var quietArea = workspace.Amenities.Any(a => a.Contains("quiet", StringComparison.OrdinalIgnoreCase));
            units = units.Where(u => form.Zone == "any" || u.Zone == form.Zone ||
                form.Zone == "quiet" && quietArea && u.UnitType != "desk").ToList();
            if (form.UnitType != "any") units = units.Where(u => u.UnitType == form.UnitType).ToList();
            var floor = await db.SpaceFloorPlans.AsNoTracking().SingleOrDefaultAsync(p => p.SpaceId == id, ct);
            var groups = new List<(List<Unit> Units, bool Mapped)>();
            groups.AddRange(units.Where(u => u.UnitType != "desk" && (u.UnitType != "team" || form.People >= 2) && u.Capacity >= form.People)
                .Select(u => (new List<Unit> { u }, false)));
            var desks = units.Where(u => !form.RoomOnly && u.UnitType == "desk").ToList();
            if (form.People <= 20 && desks.Count >= form.People)
            {
                if (form.Adjacent && form.People > 1)
                {
                    if (floor is null || desks.Count(u => u.PlanX.HasValue && u.PlanY.HasValue) < form.People) missingLayout = true;
                    else
                    {
                        var cluster = NearbyDesks(desks, form.People, floor.Width, floor.Depth, form.DurationType == "hourly", workspace.Space.DailyPrice, workspace.Space.HourlyPrice);
                        if (cluster.Count == form.People) groups.Add((cluster, true));
                    }
                }
                else groups.Add((desks.OrderBy(u => Rate(u, workspace.Space, form.DurationType)).ThenBy(u => u.Id).Take(form.People).ToList(), false));
            }
            foreach (var group in groups)
            {
                var request = form.Schedule().Request(id); request.People = form.People; request.UnitIds = group.Units.Select(u => u.Id).ToList();
                var price = WorkspaceBookingRules.Calculate(workspace.Space, group.Units, request, 0, rates);
                var expert = form.NeedExpert ? ExpertForVisit(expertChoices, form, group.Units, workspace.Space.OpeningHours, form.MaxBudget.HasValue?form.MaxBudget-price.Total:null) : null;
                if (form.NeedExpert && expert is null) continue;
                var option = new DayPlanOption { SpaceId = id, Name = workspace.Space.Name,
                    CoverUrl = workspace.Images.Where(i => i.Kind == "photo").Select(i => "/Spaces/Spaces/Photo/" + i.Id).FirstOrDefault(),
                    Location = workspace.Space.Area + " · " + workspace.Space.City, Instant = workspace.Space.InstantApproval,
                    UnitIds = group.Units.Select(u => u.Id).ToList(), Units = group.Units.Select(u => u.Name ?? u.Code).ToList(),
                    UnitType = group.Units[0].UnitType, Capacity = group.Units.Sum(u => u.Capacity), MappedCluster = group.Mapped,
                    Price = price, Expert = expert };
                option.Reasons.Add(group.Units[0].UnitType == "desk" ? group.Mapped ? "Nearby desks checked against the owner's saved floor plan." : "Available desks in the same workspace; adjacency is not verified." : "One room with enough capacity for your whole group.");
                if (form.Zone == "quiet") option.Reasons.Add("Quiet preference checked against unit zones or the workspace's listed quiet area.");
                if (expert is not null) option.Reasons.Add("A relevant expert has an available one-hour online session on this date.");
                candidates.Add((option, workspace));
            }
        }
        page.LowestTotal = candidates.Count > 0 ? candidates.Min(c => c.Option.Total) : null;
        var selected = candidates.Where(c => !form.MaxBudget.HasValue || c.Option.Total <= form.MaxBudget)
            .OrderBy(c => c.Option.Total).ThenByDescending(c => c.Option.MappedCluster).ThenBy(c => c.Option.SpaceId)
            .GroupBy(c => c.Option.SpaceId).Select(g => g.First()).Take(3).ToList();
        foreach (var candidate in selected)
        {
            if (includeVisual) candidate.Option.Visual = await spaces.VisualAsync(candidate.Workspace, userId, ct);
            page.Options.Add(candidate.Option);
        }
        page.Notice = page.Options.Count > 0 ? "Availability is a snapshot. Space and expert requests are reviewed separately; nothing is reserved or paid by planning."
            : form.MaxBudget.HasValue && page.LowestTotal.HasValue ? "No complete plan fits this budget. Raise the budget or change your requirements."
            : form.NeedExpert && expertChoices.Count == 0 ? "No relevant expert has an available online hour on this date. Change the date or expertise."
            : missingLayout ? "Nearby desks cannot be verified without saved floor positions. Try a room, another workspace or turn off the adjacency requirement."
            : "No complete plan matches these requirements. Try another date, governorate, unit type or zone.";
        if (save && (!saveOnlyWithOptions || page.Options.Count > 0))
        {
            await RequireMemberAsync(userId, stamp, ct);
            var source = form.AnalysisId.HasValue ? await db.AiQueries.AsNoTracking().SingleOrDefaultAsync(q => q.Id == form.AnalysisId && q.UserId == userId && q.Purpose == "day_plan_intent" && q.Status == "completed", ct) : null;
            if (source?.Prompt != form.Prompt.Trim()) source = null;
            var savedPlan = new AiQuery { UserId = userId, Purpose = "day_plan", Prompt = string.IsNullOrWhiteSpace(form.Prompt) ? "My workday plan" : form.Prompt.Trim(),
                InputJson = JsonSerializer.Serialize(form), Provider = source?.Provider ?? "nexus-rules", Model = source?.Model ?? "day-plan-v1",
                Status = "completed", CompletedAt = DateTime.UtcNow };
            db.AiQueries.Add(savedPlan);
            await db.SaveChangesAsync(ct);
            page.PlanId = savedPlan.Id;
        }
    }

    // Connected nearby groups are verified only where the owner saved real floor coordinates.
    public static List<Unit> NearbyDesks(List<Unit> desks, int count, decimal width, decimal depth, bool hourly, decimal dailyDefault = 0, decimal hourlyDefault = 0)
    {
        var placed = desks.Where(u => u.PlanX.HasValue && u.PlanY.HasValue).ToList();
        double Distance(Unit a, Unit b) => Math.Sqrt(Math.Pow((double)((a.PlanX!.Value - b.PlanX!.Value) * width), 2) + Math.Pow((double)((a.PlanY!.Value - b.PlanY!.Value) * depth), 2));
        List<Unit> best = []; decimal bestCost = decimal.MaxValue;
        foreach (var seed in placed)
        {
            var group = new List<Unit> { seed };
            while (group.Count < count)
            {
                var next = placed.Where(u => !group.Contains(u) && group.Any(g => Distance(g, u) <= 4.2))
                    .OrderBy(u => group.Min(g => Distance(g, u))).ThenBy(u => u.Id).FirstOrDefault();
                if (next is null) break; group.Add(next);
            }
            var cost = group.Sum(u => hourly ? u.HourlyPrice ?? hourlyDefault : u.DailyPrice ?? dailyDefault);
            if (group.Count == count && cost < bestCost) { best = group; bestCost = cost; }
        }
        return best;
    }

    internal async Task<(DayPlannerPage Page, DateOnly CheckedThrough, bool RoomOnlyFallback)> FindChatAsync(
        DayPlanCriteria requested, int userId, string stamp, CancellationToken ct)
    {
        await RequireMemberAsync(userId, stamp, ct);
        Validator.ValidateObject(requested, new ValidationContext(requested), true);
        var exact = new DayPlannerPage { Form = requested };
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var limit = today.AddDays((await WorkspaceBookingRules.RatesAsync(db, ct)).AdvanceDays);
        if (requested.Date < today || requested.Date > limit ||
            requested.DurationType == "hourly" && BookingTime.StartUtc(requested.Date, requested.StartTime) <= DateTime.UtcNow)
            throw new ValidationException("Choose a future date and time within the booking window.");
        if (await NEXUS_Masterpiece_Orange.Areas.Common.Services.PlatformAvailability.ReservationsPausedAsync(db, ct))
        {
            exact.Notice = "New reservations are paused.";
            return (exact, requested.Date, false);
        }
        int days = Math.Min(31, limit.DayNumber - requested.Date.DayNumber + 1);
        var horizon = requested.Date.AddDays(days - 1);
        List<DayPlanExpert> slots = requested.NeedExpert ? await ExpertChoicesAsync(requested, userId, stamp, ct, days, true) : [];
        for (int offset = 0; offset < days; offset++)
        {
            var date = requested.Date.AddDays(offset);
            if (offset > 0 && requested.NeedExpert && !slots.Any(s => s.Date == date)) continue;
            var candidate = offset == 0 ? exact : new DayPlannerPage { Form = requested.Copy() };
            candidate.Form.Date = date;
            await FindAsync(candidate, userId, stamp, true, ct, includeVisual: false, saveOnlyWithOptions: true, preparedExperts: slots);
            if (candidate.Options.Count > 0 || candidate.Notice?.StartsWith("New reservations are paused", StringComparison.Ordinal) == true)
                return (candidate, date, false);
        }
        if (requested.NeedExpert)
        {
            // An explicitly labelled workspace-only alternative is never passed off as a complete plan.
            for(int offset=0;offset<days;offset++)
            {
                var roomOnly = new DayPlannerPage { Form = requested.Copy() };
                roomOnly.Form.Date=requested.Date.AddDays(offset);
                roomOnly.Form.NeedExpert = false;
                roomOnly.Form.ExpertTopic = null;
                await FindAsync(roomOnly, userId, stamp, true, ct, includeVisual: false, saveOnlyWithOptions: true);
                if (roomOnly.Options.Count > 0)
                    return (roomOnly, horizon, true);
            }
        }
        return (exact, horizon, false);
    }

    private static IEnumerable<string> PublicSkills(IEnumerable<ExpertResponse> profiles) =>
        profiles.SelectMany(e=>e.Skills.Count>0?e.Skills:[e.Title])
            .Select(s=>s.Trim()).Where(s=>s.Length is >=2 and <=70 && s.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length<=4)
            .Distinct(StringComparer.OrdinalIgnoreCase);

    internal async Task<IReadOnlyList<string>> PublishedSpecialtiesAsync(CancellationToken ct)
    {
        var profiles=await experts.GetPublicAsync(null,null,null,ct);
        // Represent different experts first instead of filling the chat with one profile's skills.
        var groups=profiles.Select(p=>PublicSkills([p]).ToArray()).Where(a=>a.Length>0).ToArray();
        return Enumerable.Range(0,groups.Select(a=>a.Length).DefaultIfEmpty(0).Max())
            .SelectMany(i=>groups.Where(a=>a.Length>i).Select(a=>a[i]))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
    }

    internal async Task<string?> FindPublishedSpecialtyAsync(IEnumerable<string> turns,CancellationToken ct)
    {
        var profiles=await experts.GetPublicAsync(null,null,null,ct);
        var fields=PublicSkills(profiles).Concat(profiles.Select(p=>p.Title)).Where(s=>s.Length>=2 && MemberCostJourney.FindCity(s) is null)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(s=>s.Length).ToArray();
        foreach(var turn in turns.Reverse())
            foreach(var field in fields)
                if(Regex.IsMatch(PlatformGuide.Clean(turn),@"(?<![\p{L}\d])"+Regex.Escape(PlatformGuide.Clean(field))+@"(?![\p{L}\d])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                    return field;
        return null;
    }

    private async Task<List<DayPlanExpert>> ExpertChoicesAsync(DayPlanCriteria form, int userId, string stamp, CancellationToken ct, int days = 1, bool chat = false)
    {
        var topic=(form.ExpertTopic??form.Prompt??"").Trim();
        IReadOnlyList<ExpertResponse> ranked;
        if(string.Equals(topic,MemberPlanChat.ComputerScienceTopic,StringComparison.OrdinalIgnoreCase))
            ranked=(await experts.GetPublicAsync(null,null,form.MaxBudget,ct))
                .Where(e=>new[]{"SQL",".NET / C#","Angular"}.Any(t=>MemberExpertJourney.SupportsKnownTopic(e,t)) ||
                    Regex.IsMatch(e.Title+" "+string.Join(' ',e.Skills),@"\b(?:software engineering|software development|computer science|programming|databases?)\b|هندسة البرمجيات|علوم الحاسوب|قواعد البيانات",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).ToArray();
        else if (MemberExpertJourney.KnownSpecialty(topic) is not null)
            ranked = (await experts.GetPublicAsync(null, null, form.MaxBudget, ct))
                .Where(e => MemberExpertJourney.SupportsKnownTopic(e, topic)).ToArray();
        else
        {
            var published=await experts.GetPublicAsync(null,null,form.MaxBudget,ct);
            var exact=published.Where(e=>string.Equals(PlatformGuide.Clean(e.Title),PlatformGuide.Clean(topic),StringComparison.OrdinalIgnoreCase)||e.Skills.Any(s=>string.Equals(PlatformGuide.Clean(s),PlatformGuide.Clean(topic),StringComparison.OrdinalIgnoreCase))).ToArray();
            if(exact.Length>0) ranked=exact;
            else {
            var matched=await matcher.MatchAsync(userId,stamp,new(){Prompt="Expert help for: "+topic,Language=Regex.IsMatch(topic,@"[\u0600-\u06ff]")?"ar":"en",MaxPrice=form.MaxBudget},ct,assistantOnly:true,availableDate:chat ? null : form.Date);
            ranked = matched.Matches.Select(entry => entry.Expert).ToArray();
            }
        }
        var feeValue = await db.Settings.Where(s => s.Name == "consultation_user_fee").Select(s => s.Value).SingleOrDefaultAsync(ct);
        var fee = decimal.TryParse(feeValue, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) && rate >= 0 ? rate : 6m;
        var result = new List<DayPlanExpert>();
        foreach (var e in ranked)
        {
            var slots = await experts.GetSlotsAsync(e.Id, form.Date, days, "online", null, false, ct);
            result.AddRange(slots.Select(s => new DayPlanExpert(e.Id, e.Name, e.Title, s.Date, s.Time, e.HourlyRate, WorkspaceBookingRules.Money(e.HourlyRate * fee / 100))));
        }
        return result;
    }

    private static DayPlanExpert? ExpertForVisit(List<DayPlanExpert> choices, DayPlanCriteria form, List<Unit> units, string? openingHours, decimal? remainingBudget)
    {
        if(!WorkspaceHours.TryRead(openingHours,out var hours))return null;
        var start = form.DurationType == "hourly" ? form.StartTime!.Value : hours.Opens;
        var end = form.DurationType == "hourly" ? form.EndTime!.Value : hours.DailyEnd;
        var callsAllowed = units.All(u => u.UnitType != "desk" || u.Zone != "quiet");
        return choices.Where(e=>!remainingBudget.HasValue||e.Total<=remainingBudget).Where(e => callsAllowed ? e.Time >= start && e.Time.ToTimeSpan() + TimeSpan.FromHours(1) <= end.ToTimeSpan()
                : e.Time.ToTimeSpan() + TimeSpan.FromHours(1) <= start.ToTimeSpan() || e.Time >= end)
            .FirstOrDefault(); // The shared matcher already ranked specialty evidence and review reliability.
    }
    private static decimal Rate(Unit u, Space space, string duration) => duration == "hourly" ? u.HourlyPrice ?? space.HourlyPrice : u.DailyPrice ?? space.DailyPrice;
    private async Task RequireMemberAsync(int userId, string stamp, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Role == "user" && u.Status == "active" && u.SecurityStamp == stamp, ct)) throw new UnauthorizedAccessException();
    }
}
