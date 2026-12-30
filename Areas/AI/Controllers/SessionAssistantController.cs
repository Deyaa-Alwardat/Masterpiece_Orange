using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Controllers;

[Area("AI"),Authorize(Roles="user,expert,company"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class SessionAssistantController(SessionAssistantService service,ILogger<SessionAssistantController> logger):Controller
{
    private int Actor=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
    [HttpGet]
    public async Task<IActionResult> Panel(int id,CancellationToken ct)
    {
        try{return PartialView("_Panel",await service.LoadAsync(Actor,Stamp,id,ct));}
        catch(KeyNotFoundException){return NotFound();}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex)when(ex is SqlException or DbUpdateException){return StatusCode(503,"Session notes are temporarily unavailable. Please try again shortly.");}
    }
    [HttpGet,EnableRateLimiting("session-notes")]
    public async Task<IActionResult> Download(int id,CancellationToken ct,string? format=null)
    {
        try{Response.Headers["X-Content-Type-Options"]="nosniff";var document=await service.ExportDocumentAsync(Actor,Stamp,id,ct);var pdf=await SessionReportPdf.RenderAsync(document,ct);return File(pdf,"application/pdf","NEXUS-session-"+id+"-report.pdf");}
        catch(KeyNotFoundException){return NotFound();}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex)when(ex is SqlException or DbUpdateException or InvalidOperationException){logger.LogWarning(ex,"Session report generation failed for session {SessionId}",id);return StatusCode(503,"The session report is temporarily unavailable. Please try again shortly.");}
    }
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(32768),EnableRateLimiting("session-assistant-ai")]
    public Task<IActionResult> Prepare(SessionNoteForm form,CancellationToken ct)=>Execute(form,()=>service.PrepareAsync(Actor,Stamp,form,ct),"Your preparation questions are ready.",ct);
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(32768),EnableRateLimiting("session-notes")]
    public Task<IActionResult> SaveNotes(SessionNoteForm form,CancellationToken ct)=>Execute(form,()=>service.SaveNotesAsync(Actor,Stamp,form,ct),"Private notes saved. They have not been shared.",ct);
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(32768),EnableRateLimiting("session-assistant-ai")]
    public Task<IActionResult> Summarize(SessionNoteForm form,CancellationToken ct)=>Execute(form,()=>service.SummarizeAsync(Actor,Stamp,form,ct),"AI draft ready. Review every point before sharing.",ct);
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(32768),EnableRateLimiting("session-notes")]
    public Task<IActionResult> Publish(SessionNoteForm form,CancellationToken ct)=>Execute(form,()=>service.PublishAsync(Actor,Stamp,form,ct),"Reviewed notes shared with the booking member.",ct);
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(32768),EnableRateLimiting("session-notes")]
    public Task<IActionResult> Complete(SessionNoteForm form,CancellationToken ct)=>Execute(form,()=>service.CompleteAsync(Actor,Stamp,form,ct),"Task progress updated.",ct);
    private async Task<IActionResult> Execute(SessionNoteForm form,Func<Task> action,string message,CancellationToken ct)
    {
        try{
            if(!ModelState.IsValid)throw new ValidationException("Check the text length and try again.");
            await action();
            if(Request.Headers["X-Requested-With"]!="XMLHttpRequest")return Back(form.Id,message);
            var panel=await service.LoadAsync(Actor,Stamp,form.Id,ct);panel.Message=message;return PartialView("_Panel",panel);
        }
        catch(KeyNotFoundException){return NotFound();}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(ValidationException ex){return Failure(422,ex.Message,form.Id);}
        catch(PlannerAiException ex){return Failure(503,ex.Message,form.Id);}
        catch(JsonException){return Failure(503,"The AI draft could not be verified. Your saved notes are safe; try again.",form.Id);}
        catch(DbUpdateConcurrencyException){return Failure(409,"This session changed. Copy any unsaved text, then refresh the session before trying again.",form.Id);}
        catch(DbUpdateException ex)when(ex.InnerException is SqlException {Number:2601 or 2627}){return Failure(409,"Notes were updated in another window. Refresh the session before trying again.",form.Id);}
        catch(Exception ex)when(ex is SqlException or DbUpdateException){logger.LogWarning("Session notes database unavailable for session {SessionId}.",form.Id);return Failure(503,"Notes are temporarily unavailable. Keep your text and try again.",form.Id);}
    }
    private IActionResult Failure(int status,string error,int id)
    {
        if(Request.Headers["X-Requested-With"]=="XMLHttpRequest")return StatusCode(status,new{error});
        return Back(id,error);
    }
    private IActionResult Back(int id,string message)
    {
        var role=User.FindFirstValue(ClaimTypes.Role);var area=role=="expert"?"Experts":role=="company"?"Companies":"Users";
        TempData["SessionAssistantMessage"]=message;
        return LocalRedirect("/"+area+"/"+(role=="expert"?"Meetings":"Bookings")+"/Details/"+id+"?kind=sessions#session-assistant-"+id);
    }
}
