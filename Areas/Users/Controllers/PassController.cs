using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;
[Area("Users"),Authorize(Roles="user"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PassController(NexusDbContext db,LoyaltyService loyalty,IUserProfileService profiles,IDataProtectionProvider protection,ILogger<PassController> logger):Controller
{
 private readonly IDataProtector tokens=protection.CreateProtector("Nexus.MemberPass.Redemption.v1");
 [HttpGet]
 public async Task<IActionResult> Index(string tab="rewards",int page=1,CancellationToken ct=default)
 {
  var model=new MemberPassPage{Tab=new[]{"rewards","offers","coupons","history"}.Contains(tab)?tab:"rewards",Page=Math.Clamp(page,1,10000)};
  try{
   model.Profile=await profiles.GetProfileAsync(UserId,ct);
   var snapshot=await loyalty.GetSnapshotAsync(UserId,ct);model.Snapshot=snapshot;
   var source=snapshot.Offers.Where(o=>o.IsActive&&(model.Tab=="offers"?o.Audience!="reward":o.Audience=="reward")).OrderBy(o=>o.State=="available"?0:1).ThenBy(o=>o.Id).ToList();
   var count=model.Tab=="history"?snapshot.Ledger.Count:model.Tab=="coupons"?snapshot.Coupons.Count:source.Count;
   model.Pages=Math.Max(1,(count+11)/12);model.Page=Math.Min(model.Page,model.Pages);var skip=(model.Page-1)*12;
   model.Offers=source.Skip(skip).Take(12).ToList();model.Coupons=snapshot.Coupons.Skip(skip).Take(12).ToList();model.Ledger=snapshot.Ledger.Skip(skip).Take(12).ToList();
   if(model.Tab=="rewards") foreach(var card in model.Offers){
    var offer=await db.Offers.AsNoTracking().SingleAsync(o=>o.Id==card.Id,ct);
    var claimed=await db.Coupons.CountAsync(c=>c.OfferId==offer.Id&&c.Status!="void",ct);
    if(offer.TotalLimit>0&&claimed>=offer.TotalLimit||snapshot.Completed<offer.MinCompletedBookings||offer.PointsCost is null or <=0)continue;
    if(card.State!="available")continue;
    var review=new PassRedemptionReview(UserId,Stamp,offer.Id,await db.Coupons.CountAsync(c=>c.OfferId==offer.Id&&c.UserId==UserId,ct),LoyaltyService.RedemptionTerms(offer),DateTime.UtcNow.AddMinutes(5));
    model.Tokens[offer.Id]=tokens.Protect(JsonSerializer.Serialize(review));
   }
  }catch(Exception ex)when(DatabaseError(ex)){logger.LogWarning(ex,"Member Pass unavailable.");Response.StatusCode=503;model=new(){LoadError="Your Pass is temporarily unavailable. Please try again."};}
  return View(model);
 }
 [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("member-saved"),RequestSizeLimit(8192)]
 public async Task<IActionResult> Redeem(string? token,CancellationToken ct)
 {
  PassRedemptionReview? review;
  try{review=JsonSerializer.Deserialize<PassRedemptionReview>(tokens.Unprotect(token??""));}
  catch(Exception ex)when(ex is CryptographicException or JsonException or ArgumentException){return BadRequest();}
  if(review is null||review.UserId!=UserId||review.Stamp!=Stamp||review.ExpiresAt<=DateTime.UtcNow){TempData["PassError"]="This confirmation expired or is no longer valid. Refresh your Pass and try again.";return RedirectToAction(nameof(Index));}
  try{
   await loyalty.RedeemAsync(UserId,review.OfferId,ct,review.CouponCount,review.Terms);
   TempData["PassNotice"]="Your reward is ready. Find its personal code in My coupons.";
   return RedirectToAction(nameof(Index),new{tab="coupons"});
  }catch(LoyaltyRuleException ex){TempData["PassError"]=ex.Message;}
  catch(Exception ex)when(DatabaseError(ex)){logger.LogWarning(ex,"Reward confirmation failed.");TempData["PassError"]="We couldn't confirm the result. Check your coupons and points before trying again.";}
  return RedirectToAction(nameof(Index));
 }
 private int UserId=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
 private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
 private static bool DatabaseError(Exception ex)=>ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException;
}
