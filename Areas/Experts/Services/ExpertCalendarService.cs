using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Services;

public sealed class ExpertCalendarService(NexusDbContext db, IUserProfileService profiles, IDataProtectionProvider protection)
{
    private readonly IDataProtector edits = protection.CreateProtector("Nexus.ExpertCalendarEdit.v1");
    private sealed record Review(int UserId, string Stamp, string Snapshot, DateTime ExpiresAt);
    public async Task<ExpertCalendarPage> LoadAsync(int userId, string stamp, DateOnly? date, CancellationToken ct)
    {
        var localNow = BookingTime.JordanNow;
        var today = DateOnly.FromDateTime(localNow);
        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        var selected = date ?? today;
        if (selected < currentMonth.AddMonths(-12) || selected >= currentMonth.AddMonths(13)) selected = today;
        var page = new ExpertCalendarPage { Profile = await profiles.GetProfileAsync(userId, ct), Selected = selected, Today = today };
        page.HasPrevious = page.Month > currentMonth.AddMonths(-12);
        page.HasNext = page.Month < currentMonth.AddMonths(12);
        var expert = await db.Experts.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId, ct);
        if (expert is null || page.Profile is null) return page;
        page.Status = expert.Status;
        var periods = await db.ExpertAvailability.AsNoTracking().Where(a => a.ExpertId == expert.Id).OrderBy(a => a.Weekday).ThenBy(a => a.StartTime).ThenBy(a => a.Id).ToListAsync(ct);
        page.Edit.Periods = periods.Where(p=>p.SpecificDate==null).Select(p => new CalendarPeriod { Enabled = true, Weekday = p.Weekday, StartTime = p.StartTime, EndTime = p.EndTime, Mode = p.Mode, SpaceId = p.SpaceId }).ToList();
        page.DatePeriods = periods.Where(p=>p.SpecificDate!=null).Select(p => new CalendarPeriod { Id=p.Id, Enabled=true, SpecificDate=p.SpecificDate, Weekday=p.Weekday, StartTime=p.StartTime, EndTime=p.EndTime, Mode=p.Mode, SpaceId=p.SpaceId }).OrderBy(p=>p.SpecificDate).ThenBy(p=>p.StartTime).ToList();
        page.Edit.EditToken = edits.Protect(JsonSerializer.Serialize(new Review(userId, stamp, Snapshot(page.Profile.RowVersion, expert, periods), DateTime.UtcNow.AddHours(1))));
        page.Spaces = await (from s in db.Spaces.AsNoTracking() join u in db.Users on s.OwnerId equals u.Id where s.Status == "active" && u.Status == "active"
            orderby s.Name select new CalendarSpace(s.Id, s.Name, s.City)).Take(300).ToListAsync(ct);
        var monthEnd = page.Month.AddMonths(1);
        var sessions = db.Consultations.AsNoTracking().Where(c => c.ExpertId == expert.Id && c.Status != "cancelled" && c.Status != "declined");
        var now = TimeOnly.FromDateTime(localNow);
        var future = sessions.Where(c => c.SessionDate > today || c.SessionDate == today && c.SessionTime > now);
        page.Upcoming = await future.CountAsync(c => c.Status == "confirmed" && c.PaymentStatus == "paid", ct);
        page.Pending = await future.CountAsync(c => c.Status == "requested", ct);
        page.Sessions = await (from c in sessions join u in db.Users on c.UserId equals u.Id
            join s in db.Spaces on c.SpaceId equals s.Id into places from s in places.DefaultIfEmpty()
            where c.SessionDate >= page.Month && c.SessionDate < monthEnd
            orderby c.SessionDate, c.SessionTime, c.Id
            select new ExpertSessionCard(c.Id, u.Name, c.SessionDate, c.SessionTime, c.Mode, c.Topic, s == null ? null : s.Name, c.Status, c.RowVersion)).Take(1000).ToListAsync(ct);
        return page;
    }

    public async Task SaveAsync(int userId, string stamp, ExpertCalendarEdit form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        foreach (var period in form.Periods) Validator.ValidateObject(period, new ValidationContext(period), true);
        Review review;
        try { review = JsonSerializer.Deserialize<Review>(edits.Unprotect(form.EditToken))!; }
        catch (Exception ex) when (ex is CryptographicException or JsonException) { throw new DbUpdateConcurrencyException(); }
        if (review is null || review.UserId != userId || review.Stamp != stamp || review.ExpiresAt <= DateTime.UtcNow) throw new DbUpdateConcurrencyException();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.Role == "expert" && u.Status == "active", ct) ?? throw new ValidationException("Your expert account is unavailable.");
        var expert = await db.Experts.SingleOrDefaultAsync(e => e.UserId == userId, ct) ?? throw new ValidationException("Your expert profile is unavailable. Please contact support.");
        if (expert.Status == "suspended") throw new ValidationException("A suspended profile cannot change availability. Please contact support.");
        var existing = await db.ExpertAvailability.Where(a => a.ExpertId == expert.Id).OrderBy(a => a.Weekday).ThenBy(a => a.StartTime).ThenBy(a => a.Id).ToListAsync(ct);
        if (user.SecurityStamp != stamp || Snapshot(user.RowVersion, expert, existing) != review.Snapshot) throw new DbUpdateConcurrencyException();
        var selected = form.Periods.Where(p => p.Enabled).ToList();
        if(selected.Any(p=>p.SpecificDate!=null)) throw new ValidationException("Use date-specific availability for single dates.");
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        if(selected.Any(p=>existing.Any(d=>d.SpecificDate>=today && d.Weekday==p.Weekday && d.StartTime<p.EndTime && p.StartTime<d.EndTime)))
            throw new ValidationException("Weekly availability overlaps a date-specific period.");
        var locationIds = selected.Where(p => p.SpaceId != null).Select(p => p.SpaceId!.Value).Distinct().ToList();
        var availableLocations = await (from s in db.Spaces join u in db.Users on s.OwnerId equals u.Id
            where locationIds.Contains(s.Id) && s.Status == "active" && u.Status == "active"
            select new { s.Id, s.Name, s.OpeningHours }).ToDictionaryAsync(s => s.Id, ct);
        if (availableLocations.Count != locationIds.Count) throw new ValidationException("One of the selected workspaces is unavailable.");
        foreach (var period in selected.Where(p => p.Mode == "space" && p.SpaceId.HasValue))
        {
            var location = availableLocations[period.SpaceId!.Value];
            if (!WorkspaceHours.TryRead(location.OpeningHours, out var hours))
                throw new ValidationException($"{location.Name} has no valid published opening hours. Choose another workspace or an online period.");
            if (!hours.Contains(period.StartTime, period.EndTime))
                throw new ValidationException($"{ExpertCalendarPage.Days[period.Weekday]}: {location.Name} is open {hours.Canonical} (Amman time). Keep the entire in-person period within those hours.");
        }
        db.ExpertAvailability.RemoveRange(existing.Where(p=>p.SpecificDate==null));
        // Delete first so replacing an identical weekly period respects unique database indexes.
        await db.SaveChangesAsync(ct);
        db.ExpertAvailability.AddRange(selected.Select(p => new ExpertAvailability { ExpertId = expert.Id, Weekday = (byte)p.Weekday, StartTime = p.StartTime, EndTime = p.EndTime, Mode = p.Mode, SpaceId = p.SpaceId }));
        db.Entry(user).Property(u => u.Name).IsModified = true;
        db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "expert_availability_updated", Detail = $"Expert {expert.Id}: {selected.Count} weekly periods." });
        // Existing consultations are deliberately retained: schedule changes affect new bookings only.
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task SaveDateAsync(int userId,string stamp, CalendarPeriod period,string token,CancellationToken ct)
    {
        var now=BookingTime.JordanNow;
        var today=DateOnly.FromDateTime(now);
        if(period.SpecificDate is not {} date || date<today || date.ToDateTime(period.StartTime)<now.AddHours(1) || date>today.AddDays((await WorkspaceBookingRules.RatesAsync(db,ct)).AdvanceDays))
            throw new ValidationException("Choose a date within the booking window and at least one hour from now.");
        period.Weekday=(int)date.DayOfWeek;
        period.Enabled=true;
        Validator.ValidateObject(period,new ValidationContext(period),true);
        var check=new ExpertCalendarEdit{EditToken=token,Periods=[period]};
        Validator.ValidateObject(check,new ValidationContext(check),true);
        Review review;
        try { review=JsonSerializer.Deserialize<Review>(edits.Unprotect(token))!; }
        catch(Exception ex) when(ex is CryptographicException or JsonException){throw new DbUpdateConcurrencyException();}
        if(review is null || review.UserId!=userId || review.Stamp!=stamp || review.ExpiresAt<=DateTime.UtcNow)throw new DbUpdateConcurrencyException();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var user=await db.Users.SingleOrDefaultAsync(u=>u.Id==userId&&u.Role=="expert"&&u.Status=="active",ct)??throw new ValidationException("Active expert required.");
        var expert=await db.Experts.SingleOrDefaultAsync(e=>e.UserId==userId&&e.Status=="approved",ct)??throw new ValidationException("Approved expert required.");
        var existing=await db.ExpertAvailability.Where(a=>a.ExpertId==expert.Id).OrderBy(a=>a.Weekday).ThenBy(a=>a.StartTime).ThenBy(a=>a.Id).ToListAsync(ct);
        if(user.SecurityStamp!=stamp||Snapshot(user.RowVersion,expert,existing)!=review.Snapshot)throw new DbUpdateConcurrencyException();
        if(existing.Any(a=>(a.SpecificDate==null&&a.Weekday==period.Weekday||a.SpecificDate==date)&&a.StartTime<period.EndTime&&period.StartTime<a.EndTime))
            throw new ValidationException("This date-specific period overlaps saved availability.");
        if(period.Mode=="space")
        {
            var hours=await db.Spaces.Where(s=>s.Id==period.SpaceId&&s.Status=="active"&&db.Users.Any(u=>u.Id==s.OwnerId&&u.Status=="active")).Select(s=>s.OpeningHours).SingleOrDefaultAsync(ct);
            if(!WorkspaceHours.TryRead(hours,out var parsed)||!parsed.Contains(period.StartTime,period.EndTime))throw new ValidationException("Choose valid workspace opening hours.");
        }
        db.ExpertAvailability.Add(new(){ExpertId=expert.Id,Weekday=(byte)period.Weekday,SpecificDate=date,StartTime=period.StartTime,EndTime=period.EndTime,Mode=period.Mode,SpaceId=period.SpaceId});
        db.Entry(user).Property(u=>u.Name).IsModified=true;
        db.AuditLog.Add(new AuditLog{ActorId=userId,Action="expert_availability_updated",Detail=$"Expert {expert.Id}: specific availability {date:yyyy-MM-dd}."});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private static string Snapshot(byte[] version, Expert expert, IEnumerable<ExpertAvailability> periods) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { Version = Convert.ToBase64String(version), expert.Id, expert.Status,
            Periods = periods.Select(p => new { p.Id, p.Weekday, p.SpecificDate, p.StartTime, p.EndTime, p.Mode, p.SpaceId }).ToArray() }))));
}
