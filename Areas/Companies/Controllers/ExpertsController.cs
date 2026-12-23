using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;
[Area("Companies"),Authorize(Roles="company"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ExpertsController(NexusDbContext db,IAiMatchingService matching,ExpertDirectoryService directory,ConsultationWorkflowService sessions,IUserProfileService profiles,IDataProtectionProvider protection,ILogger<ExpertsController> logger,LoyaltyService loyalty):Controller
{
 private readonly IDataProtector tokens=protection.CreateProtector("Nexus.CompanyExpertSession.v1");
 [HttpGet]
 public async Task<IActionResult> Index(int? id,CancellationToken ct){try{var model=await LoadAsync(ct);if(id.HasValue){model.Results=await matching.GetQueryAsync(UserId,id.Value,ct);if(model.Results is null||model.Results.Kind!="expert")return NotFound();var saved=await db.AiQueries.AsNoTracking().SingleAsync(q=>q.Id==id&&q.UserId==UserId,ct);try{model.Form=JsonSerializer.Deserialize<AiMatchRequest>(saved.InputJson??"{}")??model.Form;}catch(JsonException){}}return View(model);}catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}}
 [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("member-match"),RequestSizeLimit(12288)]
 public async Task<IActionResult> Find(AiMatchRequest form,CancellationToken ct)
 {
  form.Kind="expert";form.Area=null;
  try{if(await CompanyId(ct) is null)return Forbid();if(!ModelState.IsValid||string.IsNullOrWhiteSpace(form.Prompt)){var model=await LoadAsync(ct);model.Form=form;model.Error="Describe what you need, using up to 2,000 characters, and check your budget.";Response.StatusCode=422;return View("Index",model);}var result=await matching.MatchAsync(UserId,form,ct);return RedirectToAction(nameof(Index),new{id=result.QueryId});}
  catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}
 }
 [HttpGet]
 public async Task<IActionResult> Expert(int id,CancellationToken ct,bool full=false,string? offer=null)
 {
  try{
   var companyId=await CompanyId(ct);if(companyId is null)return Forbid();
   var expert=await directory.GetPublicAsync(id,ct);if(expert is null)return NotFound();
   var value=await db.Settings.AsNoTracking().Where(s=>s.Name=="consultation_user_fee").Select(s=>s.Value).SingleOrDefaultAsync(ct);
   var rate=decimal.TryParse(value,NumberStyles.Number,CultureInfo.InvariantCulture,out var parsed)&&parsed>=0?parsed:6m;
   var fee=Math.Round(expert.HourlyRate*rate/100m,2);var total=expert.HourlyRate+fee;
   decimal discount=0;string? validatedCode=null;string? offerError=null;
   if(!string.IsNullOrWhiteSpace(offer)){
    var commissionValue=await db.Settings.AsNoTracking().Where(s=>s.Name=="consultation_commission").Select(s=>s.Value).SingleOrDefaultAsync(ct);
    var commissionRate=decimal.TryParse(commissionValue,NumberStyles.Number,CultureInfo.InvariantCulture,out var cr)&&cr>=0?cr:10m;
    try {var checkedOffer=await loyalty.PreviewCompanyAsync(UserId,companyId.Value,offer,"consultation",total,expert.HourlyRate-Math.Round(expert.HourlyRate*commissionRate/100m,2),null,id,ct);discount=checkedOffer.Discount;validatedCode=checkedOffer.Code;total=checkedOffer.PayableAmount;}
    catch(LoyaltyRuleException ex){offerError=ex.Message;}
   }
   var model=new MemberExpertPreview{Expert=expert,Fee=fee,Total=total,PromotionDiscount=discount,PromotionCode=validatedCode,PromotionError=offerError};
   var slots=await directory.GetSlotsAsync(id,DateOnly.FromDateTime(BookingTime.JordanNow),7,"online",null,false,ct);
   model.Slots=slots.Where(s=>!s.Taken).DistinctBy(s=>new{s.Date,s.Time}).Take(60).Select(s=>new MemberExpertSlot(s.Date,s.Time,tokens.Protect(JsonSerializer.Serialize(new CompanySessionToken(UserId,Stamp,companyId.Value,id,s.Date,s.Time,total,DateTime.UtcNow.AddMinutes(5),validatedCode,discount))))).ToList();
   if(!full)return PartialView("_Expert",model);
   ViewData["CompanyExpertPreview"]=model;
   return View("ReviewExpert", new MemberMatchingPage{Profile=await profiles.GetProfileAsync(UserId,ct)});
  }catch(Exception ex)when(DatabaseError(ex)){logger.LogWarning(ex,"Expert preview unavailable.");return StatusCode(503);}
 }
 [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("member-booking-actions"),RequestSizeLimit(8192)]
 public async Task<IActionResult> RequestSession(string? token,string? topic,CancellationToken ct)
 {
  CompanySessionToken? review;try{review=JsonSerializer.Deserialize<CompanySessionToken>(tokens.Unprotect(token??""));}catch(Exception ex)when(ex is CryptographicException or ArgumentException or JsonException){return BadRequest();}
  if(review is null||review.UserId!=UserId||review.Stamp!=Stamp)return BadRequest();
  if(review.ExpiresAt<=DateTime.UtcNow){TempData["MatchError"]="This session review expired. Reopen the expert details and choose an available time.";return RedirectToAction(nameof(Index));}
  topic=(topic??"").Trim();if(topic.Length is <3 or >300){TempData["MatchError"]="Enter a session topic between 3 and 300 characters.";return RedirectToAction(nameof(Index));}
  try{var result=await sessions.CreateAsync(UserId,new(){ExpertId=review.ExpertId,CompanyId=review.CompanyId,SessionDate=review.Date,SessionTime=review.Time,Mode="online",Topic=topic},ct,review.Total,false,new CompanySessionAuthorization(review.CompanyId,Stamp,review.ExpertId,review.Date,review.Time,review.Total,review.ExpiresAt,review.OfferCode,review.Discount));return RedirectToAction("Details","Bookings",new{area="Companies",id=result.Id,kind="sessions"});}
  catch(ConsultationRuleException ex){TempData["MatchError"]=ex.Message;}
  catch(Exception ex)when(DatabaseError(ex)){logger.LogWarning(ex,"Session request could not be confirmed.");TempData["MatchError"]="We couldn't confirm the request. Check My bookings before trying again.";}
  return RedirectToAction(nameof(Index));
 }
 private async Task<MemberMatchingPage> LoadAsync(CancellationToken ct)=>new(){LoadError=await CompanyId(ct) is null?"Your company must be approved before requesting expert sessions.":null,Profile=await profiles.GetProfileAsync(UserId,ct),History=await db.AiQueries.AsNoTracking().Where(q=>q.UserId==UserId&&q.Purpose=="experts"&&q.Status=="completed").OrderByDescending(q=>q.Id).Take(10).Select(q=>new MemberMatchHistory(q.Id,q.Prompt,q.CreatedAt)).ToListAsync(ct)};
 private IActionResult Unavailable(Exception ex){logger.LogWarning(ex,"Company matching unavailable.");Response.StatusCode=503;return View("Index",new MemberMatchingPage{LoadError="Expert matching is temporarily unavailable. Please try again."});}
 private Task<int?> CompanyId(CancellationToken ct)=>db.Users.AsNoTracking().Where(user=>user.Id==UserId&&user.Role=="company"&&user.Status=="active"&&user.SecurityStamp==Stamp&&db.Companies.Any(company=>company.Id==user.CompanyId&&company.Status=="approved")).Select(user=>user.CompanyId).SingleOrDefaultAsync(ct);
 private sealed record CompanySessionToken(int UserId,string Stamp,int CompanyId,int ExpertId,DateOnly Date,TimeOnly Time,decimal Total,DateTime ExpiresAt,string? OfferCode=null,decimal Discount=0);
 private int UserId=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
 private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
 private static bool DatabaseError(Exception ex)=>ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException;
}
