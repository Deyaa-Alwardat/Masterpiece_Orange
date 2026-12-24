using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed record MemberReport(int Days,string Kind,string Payment,DateOnly From,DateOnly Through,
    IReadOnlyList<BuyerReportKind> Breakdown,IReadOnlyList<MemberReportRow> Rows,bool Truncated)
{
    public decimal Paid=>Breakdown.Sum(x=>x.Paid);
    public decimal Unpaid=>Breakdown.Sum(x=>x.Unpaid);
    public int Count=>Breakdown.Sum(x=>x.Count);
    public int Page { get; init; } = 1;
    public int Pages => Math.Max(1,(int)Math.Ceiling(Count/8d));
}
public sealed record MemberReportRow(int Id,string Kind,DateOnly Date,string Name,string Status,string Payment,DateTime? PayBy,decimal Total)
{
    public string Reference=>(Kind=="spaces"?"B-":"S-")+Id;
    public string PaymentLabel=>Payment=="paid"?"Paid":Payment=="invoiced"?"Invoiced":"Not paid";
    public string StatusLabel=>Status switch {"pending" or "requested"=>"Awaiting approval","approved"=>"Approved","confirmed"=>"Confirmed","completed"=>"Completed",_=>"Other"};
}

public sealed class MemberReportsService(NexusDbContext db)
{
    public async Task<MemberReport> LoadAsync(int userId,string stamp,int days,string kind,string payment,DateTime now,bool export,CancellationToken ct,int page=1)
    {
        if(days is not (7 or 30 or 90 or 365)||kind is not ("all" or "spaces" or "sessions")||payment is not ("all" or "paid" or "unpaid"))
            throw new ArgumentOutOfRangeException();
        var allowed=db.Users.AsNoTracking().Where(u=>u.Id==userId&&u.Role=="user"&&u.Status=="active"&&u.SecurityStamp==stamp);
        if(string.IsNullOrEmpty(stamp)||!await allowed.AnyAsync(ct)) throw new UnauthorizedAccessException();
        var through=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now,BookingTime.Jordan));
        var from=through.AddDays(1-days);
        // Only personally paid/owed reservations. Corporate records can share the same representative ID.
        var spaces=from b in db.Bookings.AsNoTracking()
            join u in allowed on b.UserId equals u.Id join s in db.Spaces.AsNoTracking() on b.SpaceId equals s.Id
            where b.Payer=="user" && b.CompanyId==null
            select new {b.Id,Kind="spaces",Date=b.BookingDate,s.Name,b.Status,Payment=b.PaymentStatus,b.PayBy,Total=b.TotalFee};
        var sessions=from c in db.Consultations.AsNoTracking()
            join u in allowed on c.UserId equals u.Id join e in db.Experts.AsNoTracking() on c.ExpertId equals e.Id join provider in db.Users.AsNoTracking() on e.UserId equals provider.Id
            where c.Payer=="user" && c.CompanyId==null
            select new {c.Id,Kind="sessions",Date=c.SessionDate,provider.Name,c.Status,Payment=c.PaymentStatus,c.PayBy,Total=c.TotalFee};
        var rows=kind=="spaces"?spaces:kind=="sessions"?sessions:spaces.Concat(sessions);
        rows=rows.Where(r=>r.Date>=from&&r.Date<=through && (r.Payment=="paid"||r.Payment=="unpaid"||r.Payment=="invoiced")&&
            (r.Status=="pending"||r.Status=="requested"||r.Status=="approved"||r.Status=="confirmed"||r.Status=="completed")&&
            !(r.Status=="approved"&&r.Payment!="paid"&&r.PayBy!=null&&r.PayBy<=now));
        if(payment=="paid")rows=rows.Where(r=>r.Payment=="paid");
        if(payment=="unpaid")rows=rows.Where(r=>r.Payment=="unpaid"||r.Payment=="invoiced");
        var breakdown=await rows.GroupBy(r=>r.Kind).Select(g=>new BuyerReportKind(g.Key,g.Count(),
            g.Sum(r=>r.Payment=="paid"?r.Total:0m),g.Sum(r=>r.Payment=="unpaid"||r.Payment=="invoiced"?r.Total:0m))).ToListAsync(ct);
        var groups=(kind=="all"?new[]{"spaces","sessions"}:new[]{kind})
            .Select(k=>breakdown.SingleOrDefault(x=>x.Key==k)??new BuyerReportKind(k,0,0,0)).ToArray();
        page=Math.Clamp(page,1,Math.Max(1,(int)Math.Ceiling(groups.Sum(x=>x.Count)/8d)));
        var ordered=rows.OrderByDescending(r=>r.Date).ThenBy(r=>r.Kind).ThenByDescending(r=>r.Id);
        var window=export?ordered.Take(501):ordered.Skip((page-1)*8).Take(8);
        var items=await window.Select(r=>new MemberReportRow(r.Id,r.Kind,r.Date,r.Name,r.Status,r.Payment,r.PayBy,r.Total)).ToListAsync(ct);
        return new(days,kind,payment,from,through,groups,items.Take(export?500:8).ToArray(),export&&items.Count>500){Page=page};
    }
}

