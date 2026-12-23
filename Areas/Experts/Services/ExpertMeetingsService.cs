using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Services;

public sealed class ExpertMeetingsService(NexusDbContext db, IUserProfileService profiles, PayoutService payouts, IDataProtectionProvider protection)
{
    private readonly IDataProtector reviews = protection.CreateProtector("Nexus.ExpertMeetingReview.v1");
    private sealed record Review(int UserId, string Stamp, int Id, string Action, string Version, decimal Total, DateTime ExpiresAt);

    private IQueryable<ExpertMeetingItem> Owned(int userId) =>
        from c in db.Consultations.AsNoTracking() join e in db.Experts on c.ExpertId equals e.Id
        join u in db.Users on c.UserId equals u.Id
        join s in db.Spaces on c.SpaceId equals s.Id into places from s in places.DefaultIfEmpty()
        where e.UserId == userId
        select new ExpertMeetingItem { Id=c.Id, Name=c.BookedBy??u.Name, Topic=c.Topic, Date=c.SessionDate, Time=c.SessionTime,
            Mode=c.Mode, Location=s==null?null:s.Name, Status=c.Status, PaymentStatus=c.PaymentStatus, PaymentMethod=c.PaymentMethod,
            ExpertStatus=e.Status, CompanyBooking=c.CompanyId!=null, PayBy=c.PayBy, Total=c.TotalFee, BaseFee=c.BaseFee,
            Commission=c.ExpertCommission, RetainedFee=c.CancelPenalty, CancellationReason=c.CancellationReason, Version=c.RowVersion };

    public async Task<ExpertMeetingsPage> ListAsync(int userId, ExpertMeetingsQuery query, CancellationToken ct)
    {
        var page = new ExpertMeetingsPage { Profile=await profiles.GetProfileAsync(userId,ct), Q=(query.Q??"").Trim() };
        if(page.Q.Length>80) page.Q=page.Q[..80];
        page.ExpertStatus = await db.Experts.AsNoTracking().Where(e=>e.UserId==userId).Select(e=>e.Status).SingleOrDefaultAsync(ct)??"missing";
        if(page.ExpertStatus=="missing") return page;
        var all=Owned(userId);
        var now=BookingTime.JordanNow;var today=DateOnly.FromDateTime(now);var time=TimeOnly.FromDateTime(now);
        var cutoff=now.AddHours(-1);var cutoffDate=DateOnly.FromDateTime(cutoff);var cutoffTime=TimeOnly.FromDateTime(cutoff);var utc=DateTime.UtcNow;
        var upcoming=all.Where(c=>c.Status=="confirmed"&&c.PaymentStatus=="paid"&&(c.Date>cutoffDate||c.Date==cutoffDate&&c.Time>cutoffTime));
        var awaitingPayment=all.Where(c=>c.Status=="approved"&&(c.PaymentStatus=="unpaid"||c.PaymentStatus=="invoiced")&&
            (c.Date>today||c.Date==today&&c.Time>time)&&(c.PayBy==null||c.PayBy>utc));
        page.Requests=await all.CountAsync(c=>c.Status=="requested",ct);page.Upcoming=await upcoming.CountAsync(ct);
        page.AwaitingPayment=await awaitingPayment.CountAsync(ct);
        page.Completed=await all.CountAsync(c=>c.Status=="completed"&&c.PaymentStatus=="paid",ct);page.All=await all.CountAsync(ct);page.Closed=await all.CountAsync(c=>c.Status=="declined"||c.Status=="cancelled",ct);
        page.Tab=query.Tab is null?(page.Requests>0?"requests":page.Upcoming>0?"upcoming":page.AwaitingPayment>0?"payment":"upcoming"):ExpertMeetingsPage.NormalTab(query.Tab);
        var filtered=page.Tab switch {"requests"=>all.Where(c=>c.Status=="requested"),"upcoming"=>upcoming,"payment"=>awaitingPayment,"completed"=>all.Where(c=>c.Status=="completed"&&c.PaymentStatus=="paid"),"closed"=>all.Where(c=>c.Status=="declined"||c.Status=="cancelled"),_=>all};
        if(page.Q.Length>0){var reference=page.Q.StartsWith("S-",StringComparison.OrdinalIgnoreCase)?page.Q[2..]:page.Q;int.TryParse(reference,out var id);filtered=filtered.Where(c=>c.Id==id||c.Name.Contains(page.Q)||c.Topic.Contains(page.Q));}
        page.Total=await filtered.CountAsync(ct);page.Pages=Math.Max(1,(int)Math.Ceiling(page.Total/12d));page.Page=Math.Clamp(query.Page,1,page.Pages);
        filtered=page.Tab is "requests" or "upcoming" or "payment"?filtered.OrderBy(c=>c.Date).ThenBy(c=>c.Time).ThenBy(c=>c.Id):filtered.OrderByDescending(c=>c.Date).ThenByDescending(c=>c.Time).ThenByDescending(c=>c.Id);
        page.Items=await filtered.Skip((page.Page-1)*12).Take(12).ToListAsync(ct);
        var earnings=await payouts.GetMineAsync(userId,"expert",ct);page.EarnedNet=earnings.Items.Where(i=>i.Status=="completed").Sum(i=>i.Net);
        foreach(var item in page.Items)item.Net=earnings.Items.FirstOrDefault(e=>e.Id=="consultation-"+item.Id)?.Net;
        return page;
    }

    public async Task<ExpertMeetingsPage?> DetailsAsync(int userId,string stamp,int id,string? intent,string? tab,CancellationToken ct)
    {
        var item=await Owned(userId).SingleOrDefaultAsync(c=>c.Id==id,ct);if(item is null)return null;
        var page=new ExpertMeetingsPage{Profile=await profiles.GetProfileAsync(userId,ct),ExpertStatus=item.ExpertStatus,Selected=item,Tab=tab is null?"all":ExpertMeetingsPage.NormalTab(tab)};
        var earnings=await payouts.GetMineAsync(userId,"expert",ct);item.Net=earnings.Items.FirstOrDefault(e=>e.Id=="consultation-"+id)?.Net;
        if(intent is not null){
            if(!item.Allows(intent))page.ActionError="This action is no longer available. Review the latest session details.";
            else {page.Intent=intent;page.ReviewToken=reviews.Protect(JsonSerializer.Serialize(new Review(userId,stamp,id,intent,Convert.ToBase64String(item.Version),item.Total,DateTime.UtcNow.AddMinutes(5))));}
        }
        return page;
    }

    public BookingActionReview ReadReview(int userId,string stamp,ConfirmExpertMeeting form)
    {
        try{
            var review=JsonSerializer.Deserialize<Review>(reviews.Unprotect(form.ReviewToken));
            if(review is null||review.UserId!=userId||review.Stamp!=stamp||review.Id!=form.Id||review.Action!=form.Action||review.ExpiresAt<=DateTime.UtcNow)throw new CryptographicException();
            return new(Convert.FromBase64String(review.Version),review.Total);
        }catch(Exception ex)when(ex is CryptographicException or JsonException or FormatException or ArgumentException){throw new DbUpdateConcurrencyException("Review the latest session details before confirming again.");}
    }
    public async Task<string?> JoinUrlAsync(int userId,int id,CancellationToken ct)
    {
        // One current database read binds payment, ownership, schedule and room together.
        var item=await db.Consultations.AsNoTracking().Where(c=>c.Id==id&&c.Mode=="online"&&c.Status=="confirmed"&&c.PaymentStatus=="paid"&&
            db.Experts.Any(e=>e.Id==c.ExpertId&&e.UserId==userId&&e.Status=="approved")&&
            db.Users.Any(u=>u.Id==userId&&u.Role=="expert"&&u.Status=="active"))
            .Select(c=>new{c.SessionDate,c.SessionTime,c.MeetingRoomCode}).SingleOrDefaultAsync(ct);
        if(item is null)return null;
        var start=BookingTime.StartUtc(item.SessionDate,item.SessionTime);var now=DateTime.UtcNow;
        if(now<start.AddMinutes(-15)||now>=start.AddHours(1))return null;
        var code=item.MeetingRoomCode;
        return code is not null&&Regex.IsMatch(code,"^nexus-session-[a-zA-Z0-9-]{20,40}$")?"https://meet.jit.si/"+code:null;
    }
}
