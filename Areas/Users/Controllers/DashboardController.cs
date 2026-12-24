using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;
[Area("Users"),Authorize(Roles="user"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class DashboardController(NexusDbContext db,IUserProfileService profiles,ILogger<DashboardController> logger):Controller
{
 [HttpGet]
 public async Task<IActionResult> Index(CancellationToken ct)
 {
  var model=new MemberDashboardPage();
  var userId=int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
  try {
   model.Profile=await profiles.GetProfileAsync(userId,ct);
   var now=BookingTime.JordanNow;var today=DateOnly.FromDateTime(now);var time=TimeOnly.FromDateTime(now);var utc=DateTime.UtcNow;var dailyStart=new TimeOnly(9,0);
   // Apply ownership and valid upcoming status before counting or selecting any rows.
   var spaces=from b in db.Bookings.AsNoTracking() join s in db.Spaces on b.SpaceId equals s.Id
    where b.UserId==userId&&(b.Status=="pending"||b.Status=="approved"||b.Status=="confirmed")&&
    (b.BookingDate>today||b.BookingDate==today&&((b.StartTime??dailyStart)>time))&&
    !(b.Status=="pending"&&b.ReviewBy!=null&&b.ReviewBy<=utc)&&!(b.Status=="approved"&&b.PayBy!=null&&b.PayBy<=utc)
    select new MemberBookingItem{Id=b.Id,Kind="spaces",Name=s.Name,Date=b.BookingDate,StartTime=b.StartTime,Duration=b.DurationType,Status=b.Status,PaymentStatus=b.PaymentStatus,ReviewBy=b.ReviewBy,PayBy=b.PayBy,CompanyBooking=b.CompanyId!=null,Total=b.TotalFee};
   var sessions=from c in db.Consultations.AsNoTracking() join e in db.Experts on c.ExpertId equals e.Id join u in db.Users on e.UserId equals u.Id
    where c.UserId==userId&&(c.Status=="requested"||c.Status=="approved"||c.Status=="confirmed")&&
    (c.SessionDate>today||c.SessionDate==today&&c.SessionTime>time)&&!(c.Status=="approved"&&c.PayBy!=null&&c.PayBy<=utc)
    select new MemberBookingItem{Id=c.Id,Kind="sessions",Name=u.Name,Date=c.SessionDate,StartTime=c.SessionTime,Duration="hourly",Status=c.Status,PaymentStatus=c.PaymentStatus,PayBy=c.PayBy,CompanyBooking=c.CompanyId!=null,Total=c.TotalFee};
   model.Upcoming=await spaces.CountAsync(ct)+await sessions.CountAsync(ct);
   var spacePayments=await spaces.CountAsync(x=>x.Status=="approved"&&x.PaymentStatus=="unpaid"&&!x.CompanyBooking,ct);
   var sessionPayments=await sessions.CountAsync(x=>x.Status=="approved"&&x.PaymentStatus=="unpaid"&&!x.CompanyBooking,ct);
   model.AwaitingPayment=spacePayments+sessionPayments;model.PaymentTab=spacePayments==0&&sessionPayments>0?"sessions":"spaces";
   var nextSpaces=await spaces.OrderBy(x=>x.Date).ThenBy(x=>x.StartTime).ThenBy(x=>x.Id).Take(4).ToListAsync(ct);
   var nextSessions=await sessions.OrderBy(x=>x.Date).ThenBy(x=>x.StartTime).ThenBy(x=>x.Id).Take(4).ToListAsync(ct);
   model.Next=nextSpaces.Concat(nextSessions).OrderBy(x=>x.StartsAt).ThenBy(x=>x.Kind).ThenBy(x=>x.Id).Take(4).ToList();
   model.Balance=await db.WalletTransactions.Where(x=>x.UserId==userId).SumAsync(x=>(decimal?)x.Amount,ct)??0;
   model.UnreadMessages=await db.Messages.CountAsync(m=>m.SenderId!=userId&&db.ThreadParticipants.Any(p=>p.ThreadId==m.ThreadId&&p.UserId==userId&&(!p.LastReadAt.HasValue||m.SentAt>p.LastReadAt)),ct);
   model.Saved=await db.FavoriteSpaces.CountAsync(x=>x.UserId==userId,ct)+await db.FavoriteExperts.CountAsync(x=>x.UserId==userId,ct);
   model.Reviews=await db.Reviews.CountAsync(x=>x.AuthorId==userId,ct);
   model.Activity=await db.WalletTransactions.AsNoTracking().Where(x=>x.UserId==userId).OrderByDescending(x=>x.Id).Take(5).ToListAsync(ct);
  }
  catch(Exception ex)when(ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException){logger.LogWarning(ex,"Member dashboard unavailable.");Response.StatusCode=503;model=new(){LoadError="Your dashboard is temporarily unavailable. Please refresh in a moment."};}
  return View(model);
 }

 // A six-month, personal-only view by scheduled service date. No new records or migration.
 [HttpGet]
 public async Task<IActionResult> MonthlyActivity(CancellationToken ct)
 {
  if(!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var userId))return Forbid();
  var stamp=User.FindFirstValue("nexus_security_stamp");
  if(string.IsNullOrEmpty(stamp)||!await db.Users.AsNoTracking().AnyAsync(u=>u.Id==userId&&u.Role=="user"&&u.Status=="active"&&u.SecurityStamp==stamp,ct))return Forbid();
  var today=DateOnly.FromDateTime(BookingTime.JordanNow);
  var currentMonth=new DateOnly(today.Year,today.Month,1);
  var first=currentMonth.AddMonths(-5);var end=currentMonth.AddMonths(1);var utc=DateTime.UtcNow;
  try
  {
   var workspace=await db.Bookings.AsNoTracking()
    .Where(b=>b.UserId==userId&&b.Payer=="user"&&b.CompanyId==null&&b.BookingDate>=first&&b.BookingDate<end
      &&(b.Status=="pending"||b.Status=="approved"||b.Status=="confirmed"||b.Status=="completed")
      &&(b.PaymentStatus=="paid"||b.PaymentStatus=="unpaid"||b.PaymentStatus=="invoiced")
      &&!(b.Status=="pending"&&b.ReviewBy!=null&&b.ReviewBy<=utc)
      &&!(b.Status=="approved"&&b.PaymentStatus!="paid"&&b.PayBy!=null&&b.PayBy<=utc))
    .GroupBy(b=>new {b.BookingDate.Year,b.BookingDate.Month})
    .Select(g=>new {g.Key.Year,g.Key.Month,Count=g.Count()}).ToListAsync(ct);
   var experts=await db.Consultations.AsNoTracking()
    .Where(c=>c.UserId==userId&&c.Payer=="user"&&c.CompanyId==null&&c.SessionDate>=first&&c.SessionDate<end
      &&(c.Status=="requested"||c.Status=="approved"||c.Status=="confirmed"||c.Status=="completed")
      &&(c.PaymentStatus=="paid"||c.PaymentStatus=="unpaid"||c.PaymentStatus=="invoiced")
      &&!(c.Status=="approved"&&c.PaymentStatus!="paid"&&c.PayBy!=null&&c.PayBy<=utc))
    .GroupBy(c=>new {c.SessionDate.Year,c.SessionDate.Month})
    .Select(g=>new {g.Key.Year,g.Key.Month,Count=g.Count()}).ToListAsync(ct);
   var months=Enumerable.Range(0,6).Select(i=>first.AddMonths(i)).Select(m=>new {
    Month=m.ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture),
    Spaces=workspace.FirstOrDefault(x=>x.Year==m.Year&&x.Month==m.Month)?.Count??0,
    Sessions=experts.FirstOrDefault(x=>x.Year==m.Year&&x.Month==m.Month)?.Count??0
   }).ToArray();
   return Json(new {Months=months});
  }
  catch(Exception ex)when(ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException)
  {logger.LogWarning(ex,"Member monthly activity unavailable.");return StatusCode(503);}
 }
}
