using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;
[Area("Users"),Authorize(Roles="user"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ReviewsController(NexusDbContext db,UserReviewService reviews,IUserProfileService profiles,ILogger<ReviewsController> logger):Controller
{
 [HttpGet]
 public async Task<IActionResult> Index(int page=1,CancellationToken ct=default)
 {
  try { return View(await LoadAsync(page,ct)); }
  catch(Exception ex) when(DatabaseError(ex)) { return Unavailable(ex); }
 }
 [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("member-saved"),RequestSizeLimit(8192)]
 public async Task<IActionResult> Create(CreateReviewRequest form,CancellationToken ct)
 {
  try {
   if(!ModelState.IsValid) return await InvalidAsync(form,"Choose a completed reservation and a rating from 1 to 5. Comments can contain up to 1,000 characters.",ct);
   if(!await reviews.CreateAsync(UserId,form,ct))return NotFound();
   TempData["ReviewNotice"]="Your review has been published.";
   return RedirectToAction(nameof(Index));
  }
  catch(ReviewRuleException ex) { return await InvalidAsync(form,ex.Message,ct); }
  catch(DbUpdateException ex) when(ex.InnerException is SqlException { Number:2601 or 2627 }) { return await InvalidAsync(form,"This reservation has already been reviewed.",ct); }
  catch(Exception ex) when(DatabaseError(ex)) { return Unavailable(ex); }
 }
 private async Task<MemberReviewsPage> LoadAsync(int page,CancellationToken ct)
 {
  var model=new MemberReviewsPage { Page=Math.Clamp(page,1,1000),Profile=await profiles.GetProfileAsync(UserId,ct) };
  var rows=await db.Reviews.AsNoTracking().Where(r=>r.AuthorId==UserId).OrderByDescending(r=>r.CreatedAt).ThenByDescending(r=>r.Id).Skip((model.Page-1)*12).Take(13)
   .Select(r=>new MemberReviewRow(r.Id,r.BookingId.HasValue ? db.Spaces.Where(s=>db.Bookings.Any(b=>b.Id==r.BookingId&&b.SpaceId==s.Id)).Select(s=>s.Name).FirstOrDefault()??"Workspace" : db.Users.Where(u=>db.Experts.Any(e=>e.UserId==u.Id&&db.Consultations.Any(c=>c.Id==r.ConsultationId&&c.ExpertId==e.Id))).Select(u=>u.Name).FirstOrDefault()??"Expert",r.BookingId.HasValue?"spaces":"sessions",r.BookingId??r.ConsultationId??0,r.Rating,r.Comment,r.CreatedAt)).ToListAsync(ct);
  model.HasNext=rows.Count>12;model.Reviews=rows.Take(12).ToList();
  var now=TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));var today=DateOnly.FromDateTime(now);var time=TimeOnly.FromDateTime(now);
  var bookings=await (from b in db.Bookings.AsNoTracking() join s in db.Spaces on b.SpaceId equals s.Id
   where b.UserId==UserId&&(b.Status=="confirmed"||b.Status=="completed")&&(b.PaymentStatus=="paid"||b.PaymentStatus=="refunded")&&
   (b.BookingDate<today||b.BookingDate==today&&b.EndTime!=null&&b.EndTime<=time)&&!db.Reviews.Any(r=>r.BookingId==b.Id)
   orderby b.BookingDate descending select new { b.Id,s.Name }).Take(100).ToListAsync(ct);
  var sessions=await (from c in db.Consultations.AsNoTracking() join e in db.Experts on c.ExpertId equals e.Id join u in db.Users on e.UserId equals u.Id
   where c.UserId==UserId&&(c.Status=="confirmed"||c.Status=="completed")&&(c.PaymentStatus=="paid"||c.PaymentStatus=="refunded")&&c.SessionDate<=today&&!db.Reviews.Any(r=>r.ConsultationId==c.Id)
   orderby c.SessionDate descending select new {c.Id,u.Name,c.SessionDate,c.SessionTime}).Take(100).ToListAsync(ct);
  model.Targets=bookings.Select(b=>new MemberReviewTarget("spaces:"+b.Id,b.Name,"B-"+b.Id)).Concat(sessions.Where(c=>c.SessionDate.ToDateTime(c.SessionTime).AddHours(1)<=now).Select(c=>new MemberReviewTarget("sessions:"+c.Id,c.Name,"S-"+c.Id))).ToList();
  return model;
 }
 private async Task<IActionResult> InvalidAsync(CreateReviewRequest form,string error,CancellationToken ct) {
  try {var model=await LoadAsync(1,ct);model.Form=form;model.Error=error;Response.StatusCode=422;return View("Index",model);}
  catch(Exception ex) when(DatabaseError(ex)){return Unavailable(ex);}
 }
 private IActionResult Unavailable(Exception ex){logger.LogWarning(ex,"Member reviews unavailable.");Response.StatusCode=503;return View("Index",new MemberReviewsPage{LoadError="Reviews are temporarily unavailable. Please try again."});}
 private int UserId=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
 private static bool DatabaseError(Exception ex)=>ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException;
}
