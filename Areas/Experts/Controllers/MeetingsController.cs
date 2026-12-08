using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Controllers;

[Area("Experts"),Authorize(Roles="expert"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class MeetingsController(ExpertMeetingsService pages,ConsultationWorkflowService sessions,ILogger<MeetingsController> logger):Controller
{
    private int UserId=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
    [HttpGet]
    public async Task<IActionResult> Index(ExpertMeetingsQuery query,CancellationToken ct)
    {
        try{return View(await pages.ListAsync(UserId,query,ct));}
        catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id,string? intent,string? tab,bool partial=false,CancellationToken ct=default)
    {
        try{var page=await pages.DetailsAsync(UserId,Stamp,id,intent,tab,ct);if(page is null)return NotFound();return partial?PartialView("_Details",page):View(page);}
        catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex,partial);}
    }
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(8192),EnableRateLimiting("expert-meeting-actions")]
    public async Task<IActionResult> Confirm(ConfirmExpertMeeting form,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        try{
            var review=pages.ReadReview(UserId,Stamp,form);
            var current=await pages.DetailsAsync(UserId,Stamp,form.Id,null,form.ReturnTab,ct);
            if(current?.Selected is null)return NotFound();
            if(!current.Selected.Allows(form.Action))throw new DbUpdateConcurrencyException();
            var changed=form.Action=="cancel"?await sessions.CancelAsync(form.Id,UserId,"expert",ct,review):
                await sessions.DecideAsync(form.Id,UserId,false,form.Action=="approve",ct,review.RowVersion)is not null;
            if(!changed)throw new DbUpdateConcurrencyException();
            TempData["MeetingsMessage"]=form.Action switch{"approve"=>"Request approved. Awaiting member payment.","decline"=>"Request declined. The member has been notified.",_=>"Session cancelled. Any eligible refund has been returned to the member."};
        }
        catch(DbUpdateConcurrencyException){TempData["MeetingsError"]="This session changed or the confirmation expired. Review the latest details before trying again.";}
        catch(ConsultationRuleException ex){TempData["MeetingsError"]=ex.Message;}
        catch(Exception ex)when(DatabaseError(ex)){logger.LogWarning(ex,"Expert session action unavailable.");TempData["MeetingsError"]="We could not confirm the result. Refresh your sessions before trying again.";}
        return RedirectToAction(nameof(Index),new{tab=form.ReturnTab});
    }
    [HttpGet]
    public async Task<IActionResult> Join(int id,CancellationToken ct)
    {
        try{
            if(await pages.DetailsAsync(UserId,Stamp,id,null,null,ct)is null)return NotFound();
            var url=await pages.JoinUrlAsync(UserId,id,ct);
            if(url is null){TempData["MeetingsError"]="The meeting link is unavailable in NEXUS. Check payment, confirmation and the scheduled access window.";return RedirectToAction(nameof(Details),new{id});}
            Response.Headers["Referrer-Policy"]="no-referrer";return Redirect(url);
        }catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}
    }
    private IActionResult Unavailable(Exception ex,bool partial=false)
    {
        logger.LogWarning(ex,"Expert meetings unavailable.");Response.StatusCode=503;
        var model=new ExpertMeetingsPage{LoadError="Your sessions are temporarily unavailable. Please try again in a moment."};
        return partial?PartialView("_Details",model):View("Index",model);
    }
    private static bool DatabaseError(Exception ex)=>ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException;
}
