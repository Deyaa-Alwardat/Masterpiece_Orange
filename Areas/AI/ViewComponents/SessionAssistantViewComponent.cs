using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
namespace NEXUS_Masterpiece_Orange.Areas.AI.ViewComponents;
public sealed class SessionAssistantViewComponent(SessionAssistantService service):ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int id)
    {
        if(!int.TryParse(HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Content("");
        try{
            var panel=await service.LoadAsync(actor,HttpContext.User.FindFirstValue("nexus_security_stamp")??"",id,HttpContext.RequestAborted);
            if(TempData["SessionAssistantMessage"] is string message)panel.Message=message;
            return View("~/Areas/AI/Views/SessionAssistant/_Panel.cshtml",panel);
        }
        catch(Exception ex)when(ex is KeyNotFoundException or UnauthorizedAccessException){return Content("");}
        catch(Exception ex)when(ex is SqlException or DbUpdateException){return Content("Session notes are temporarily unavailable. Please try again shortly.");}
    }
}
