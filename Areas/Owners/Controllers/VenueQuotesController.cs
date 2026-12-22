using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"),Authorize(Roles="owner"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class VenueQuotesController(CompanyVenueQuoteService quotes,ILogger<VenueQuotesController> log):Controller
{
    private int Actor=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
    [HttpGet]
    public async Task<IActionResult> Index(int? id,int? spaceId,CancellationToken ct)
    {
        try{var page=await quotes.OwnerPageAsync(Actor,Stamp,id,spaceId,ct);return page is null?NotFound():View(page);}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(SqlException ex){log.LogWarning(ex,"Owner event requests unavailable.");return StatusCode(503,"Event requests are temporarily unavailable.");}
    }
    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-booking"),RequestSizeLimit(12000),RequestFormLimits(ValueCountLimit=80)]
    public async Task<IActionResult> Submit(VenueOfferForm form,CancellationToken ct)
    {
        if(!ModelState.IsValid){TempData["VenueError"]="Check your price and offer details.";return RedirectToAction(nameof(Index),new{id=form.RequestId,spaceId=form.SpaceId});}
        try{await quotes.SubmitOfferAsync(Actor,Stamp,form,ct);TempData["VenueNotice"]="Offer sent. The company can compare it now; the rooms are not held.";}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(DbUpdateConcurrencyException)
        {
            TempData["VenueError"]="The company updated this event brief. Open the request again, if it still matches a workspace you own.";
            return RedirectToAction(nameof(Index));
        }
        catch(BookingRuleException ex){TempData["VenueError"]=ex.Message;}
        catch(ValidationException){TempData["VenueError"]="Check your offer details.";}
        catch(Exception ex) when(ex is SqlException or DbUpdateException){log.LogWarning(ex,"Owner event offer not saved.");TempData["VenueError"]="We could not confirm the offer. Check your submitted offers before trying again.";}
        return RedirectToAction(nameof(Index),new{id=form.RequestId,spaceId=form.SpaceId});
    }
}
