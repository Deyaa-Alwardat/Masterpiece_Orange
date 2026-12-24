using System.ComponentModel.DataAnnotations;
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
namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;
[Area("Users"),Authorize(Roles="user"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class MatchingController(NexusDbContext db,IAiMatchingService matching,OllamaExpertMatcher ai,AssistantHandoff handoffs,ExpertDirectoryService directory,ConsultationWorkflowService sessions,IUserProfileService profiles,IDataProtectionProvider protection,ILogger<MatchingController> logger):Controller
{
 private readonly IDataProtector tokens=protection.CreateProtector("Nexus.MemberExpertSession.v1");
 [HttpGet]
 public async Task<IActionResult> Index(int? id,string? handoff,CancellationToken ct){if(!id.HasValue)return LocalRedirect("/Home/Experts"+(string.IsNullOrEmpty(handoff)?"":"?handoff="+Uri.EscapeDataString(handoff)));try{var model=await LoadAsync(ct);if(!id.HasValue)model.Form.Prompt=handoffs.Read(UserId,Stamp,"match",handoff)??model.Form.Prompt;if(id.HasValue){model.Results=await matching.GetQueryAsync(UserId,id.Value,ct);if(model.Results is null||model.Results.Kind!="expert")return NotFound();var saved=await db.AiQueries.AsNoTracking().SingleAsync(q=>q.Id==id&&q.UserId==UserId,ct);if(saved.Purpose is not ("experts" or "expert_ai"))return NotFound();model.IsAi=saved.Provider=="ollama";model.Profiles=(await directory.GetPublicAsync(null,null,null,ct)).ToDictionary(e=>e.Id);try{model.Form=JsonSerializer.Deserialize<AiMatchRequest>(saved.InputJson??"{}")??model.Form;using var context=JsonDocument.Parse(saved.InputJson??"{}");if(context.RootElement.TryGetProperty("Policy",out var policy)&&policy.ValueKind==JsonValueKind.String)model.RankingPolicy=policy.GetString();if(context.RootElement.TryGetProperty("Outcome",out var outcome)&&outcome.ValueKind==JsonValueKind.String)model.MatchOutcome=outcome.GetString();}catch(JsonException){}}return View(model);}catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}}
 [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("expert-match-ai"),RequestSizeLimit(12288)]
 public async Task<IActionResult> Find(AiMatchRequest form,string? language,CancellationToken ct)
 {
  form.Kind="expert";form.Area=null;
  try
  {
   if(!ModelState.IsValid||string.IsNullOrWhiteSpace(form.Prompt))throw new ValidationException("Describe what you need using 12–1,200 characters, and check your budget.");
   var result=await ai.MatchAsync(UserId,Stamp,new(){Prompt=form.Prompt!,City=form.City,MaxPrice=form.MaxPrice,Language=language=="ar"?"ar":"en"},ct);
   return RedirectToAction(nameof(Index),new{id=result.QueryId});
  }
  catch(UnauthorizedAccessException){return Forbid();}
  catch(Exception ex)when(ex is PlannerAiException or ValidationException){var model=await LoadAsync(ct);model.Form=form;model.Error=ex.Message;Response.StatusCode=422;return View("Index",model);}
  catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}
 }
 [HttpGet]
 public async Task<IActionResult> Expert(int id,CancellationToken ct)
 {
  try{
   var expert=await directory.GetPublicAsync(id,ct);if(expert is null)return NotFound();
   var value=await db.Settings.AsNoTracking().Where(s=>s.Name=="consultation_user_fee").Select(s=>s.Value).SingleOrDefaultAsync(ct);
   var rate=decimal.TryParse(value,NumberStyles.Number,CultureInfo.InvariantCulture,out var parsed)&&parsed>=0?parsed:6m;
   var fee=Math.Round(expert.HourlyRate*rate/100m,2);var total=expert.HourlyRate+fee;
   var model=new MemberExpertPreview{Expert=expert,Fee=fee,Total=total};
   var slots=await directory.GetSlotsAsync(id,DateOnly.FromDateTime(BookingTime.JordanNow),7,"online",null,false,ct);
   model.Slots=slots.Where(s=>!s.Taken).DistinctBy(s=>new{s.Date,s.Time}).Take(60).Select(s=>new MemberExpertSlot(s.Date,s.Time,tokens.Protect(JsonSerializer.Serialize(new MemberSessionReview(UserId,Stamp,id,s.Date,s.Time,total,DateTime.UtcNow.AddMinutes(5)))))).ToList();
   return PartialView("_Expert",model);
  }catch(Exception ex)when(DatabaseError(ex)){logger.LogWarning(ex,"Expert preview unavailable.");return StatusCode(503);}
 }
 [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("member-booking-actions"),RequestSizeLimit(8192)]
 public async Task<IActionResult> RequestSession(string? token,string? topic,CancellationToken ct)
 {
  MemberSessionReview? review;try{review=JsonSerializer.Deserialize<MemberSessionReview>(tokens.Unprotect(token??""));}catch(Exception ex)when(ex is CryptographicException or ArgumentException or JsonException){return BadRequest();}
  if(review is null||review.UserId!=UserId||review.Stamp!=Stamp)return BadRequest();
  if(review.ExpiresAt<=DateTime.UtcNow){TempData["MatchError"]="This session review expired. Reopen the expert details and choose an available time.";return RedirectToAction(nameof(Index));}
  topic=(topic??"").Trim();if(topic.Length is <3 or >300){TempData["MatchError"]="Enter a session topic between 3 and 300 characters.";return RedirectToAction(nameof(Index));}
  try{var result=await sessions.CreateAsync(UserId,new(){ExpertId=review.ExpertId,SessionDate=review.Date,SessionTime=review.Time,Mode="online",Topic=topic},ct,review.Total,true);return RedirectToAction("Details","Bookings",new{area="Users",id=result.Id,kind="sessions"});}
  catch(ConsultationRuleException ex){TempData["MatchError"]=ex.Message;}
  catch(Exception ex)when(DatabaseError(ex)){logger.LogWarning(ex,"Session request could not be confirmed.");TempData["MatchError"]="We couldn't confirm the request. Check My bookings before trying again.";}
  return RedirectToAction(nameof(Index));
 }
 private async Task<MemberMatchingPage> LoadAsync(CancellationToken ct)=>new(){Profile=await profiles.GetProfileAsync(UserId,ct),History=await db.AiQueries.AsNoTracking().Where(q=>q.UserId==UserId&&(q.Purpose=="experts"||q.Purpose=="expert_ai")&&q.Status=="completed").OrderByDescending(q=>q.CreatedAt).ThenByDescending(q=>q.Id).Take(10).Select(q=>new MemberMatchHistory(q.Id,q.Prompt,q.CreatedAt)).ToListAsync(ct)};
 private IActionResult Unavailable(Exception ex){logger.LogWarning(ex,"Member matching unavailable.");Response.StatusCode=503;return View("Index",new MemberMatchingPage{LoadError="Expert matching is temporarily unavailable. Please try again."});}
 private int UserId=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
 private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
 private static bool DatabaseError(Exception ex)=>ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException;
}
