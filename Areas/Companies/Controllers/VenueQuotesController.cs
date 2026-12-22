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

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"),Authorize(Roles="company"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class VenueQuotesController(CompanyVenueQuoteService quotes,ILogger<VenueQuotesController> log):Controller
{
    private int Actor=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
    [HttpGet]
    public async Task<IActionResult> Index(int? id,CancellationToken ct)
    {
        try { var page=await quotes.CompanyPageAsync(Actor,Stamp,id,ct);return page is null?NotFound():View(page); }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(SqlException ex){log.LogWarning(ex,"Company event requests unavailable.");return StatusCode(503,"Event requests are temporarily unavailable.");}
    }
    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-booking"),RequestSizeLimit(12000)]
    public async Task<IActionResult> Publish(VenueRequestForm form,CancellationToken ct)
    {
        if(!ModelState.IsValid){TempData["VenueError"]="Check the title, date, group size and time, then try again.";return RedirectToAction(nameof(Index));}
        try{var id=await quotes.PublishAsync(Actor,Stamp,form,ct);TempData["VenueNotice"]="Request published. Matching workspace owners can now make offers.";return RedirectToAction(nameof(Index),new{id});}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(BookingRuleException ex){TempData["VenueError"]=ex.Message;}
        catch(ValidationException){TempData["VenueError"]="Check the request details before publishing.";}
        catch(Exception ex) when(ex is SqlException or DbUpdateException){log.LogWarning(ex,"Event request not saved.");TempData["VenueError"]="The request could not be confirmed. Check your list before publishing again.";}
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id,CancellationToken ct)
    {
        if(id<1)return BadRequest();
        try{return await RenderEditAsync(id,null,ct);}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex)when(ex is SqlException or DbUpdateException)
        {
            log.LogWarning(ex,"Event request could not be opened for editing.");
            return StatusCode(503,"Event requests are temporarily unavailable.");
        }
    }

    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-booking"),RequestSizeLimit(12000)]
    public async Task<IActionResult> Edit(int id,string? briefVersion,VenueRequestForm form,CancellationToken ct)
    {
        if(id<1||briefVersion is not {Length:64})return BadRequest();
        try
        {
            if(!ModelState.IsValid)
                return await RenderEditAsync(id,form,ct,422,briefVersion);
            await quotes.EditAsync(Actor,Stamp,id,briefVersion,form,ct);
            TempData["VenueNotice"]="Event request updated. The same request is still open for workspace offers.";
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(KeyNotFoundException){return NotFound();}
        catch(DbUpdateConcurrencyException){TempData["VenueError"]="The event brief changed. Review the latest details before editing again.";}
        catch(BookingRuleException ex){TempData["VenueError"]=ex.Message;return await RenderEditAsync(id,form,ct,422,briefVersion);}
        catch(ValidationException ex){ModelState.AddModelError("",ex.Message);return await RenderEditAsync(id,form,ct,422,briefVersion);}
        catch(SqlException ex)
        {
            log.LogWarning(ex,"Event request edit could not be confirmed.");
            TempData["VenueError"]="We could not confirm that your changes were saved. Review this request before trying again.";
        }
        return RedirectToAction(nameof(Index),new{id});
    }

    private async Task<IActionResult> RenderEditAsync(int id,VenueRequestForm? form,CancellationToken ct,int status=200,string? submittedVersion=null)
    {
        var page=await quotes.CompanyPageAsync(Actor,Stamp,id,ct);
        if(page?.Request is not {} req)return NotFound();
        if(page.EditBlockReason is string reason)
        {
            TempData["VenueError"]=reason;
            return RedirectToAction(nameof(Index),new{id});
        }
        var currentVersion=CompanyVenueQuoteService.BriefVersion(req);
        if(form is not null&&!string.Equals(submittedVersion,currentVersion,StringComparison.Ordinal))
        {
            TempData["VenueError"]="The event brief changed. Review the latest details before editing again.";
            return RedirectToAction(nameof(Index),new{id});
        }
        page.Editor=new VenueRequestEditor(form??new VenueRequestForm
        {
            Title=req.Title, City=req.City, VisitDate=req.VisitDate, EndDate=req.EndDate,
            Starts=req.Starts, Ends=req.Ends, SameHoursEachDay=req.Starts.HasValue,
            People=req.People, SingleRoom=req.SingleRoom, Needs=req.Needs
        },id,currentVersion);
        Response.StatusCode=status;
        return View("Index",page);
    }

    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-booking"),RequestSizeLimit(8192)]
    public async Task<IActionResult> Withdraw(int requestId,bool confirmWithdrawal,CancellationToken ct)
    {
        if(requestId<1||!ModelState.IsValid||!confirmWithdrawal)return BadRequest();
        try
        {
            await quotes.WithdrawAsync(Actor,Stamp,requestId,ct);
            TempData["VenueNotice"]="Request withdrawn. No booking, invoice or payment was created.";
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(KeyNotFoundException){return NotFound();}
        catch(BookingRuleException ex){TempData["VenueError"]=ex.Message;}
        catch(Exception ex)when(ex is SqlException or DbUpdateException)
        {
            log.LogWarning(ex,"Event request withdrawal could not be confirmed.");
            TempData["VenueError"]="We could not confirm withdrawal. Check the request status before trying again.";
        }
        return RedirectToAction(nameof(Index),new{id=requestId});
    }

    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-booking")]
    public async Task<IActionResult> Accept(int requestId,int offerId,CancellationToken ct)
    {
        if(requestId<1||offerId<1)return BadRequest();
        try{await quotes.AcceptAsync(Actor,Stamp,requestId,offerId,ct);TempData["VenueNotice"]="Offer accepted. Review the company invoices below; no payment has been taken.";}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(BookingRuleException ex){TempData["VenueError"]=ex.Message;}
        catch(DbUpdateConcurrencyException){TempData["VenueError"]="The price, opening hours or offer changed. No booking or invoice was created. Choose another active offer.";}
        catch(Exception ex) when(ex is SqlException or DbUpdateException){log.LogWarning(ex,"Company offer acceptance failed.");TempData["VenueError"]="We could not confirm acceptance. Check the request before trying again.";}
        return RedirectToAction(nameof(Index),new{id=requestId});
    }
}
