using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles="owner"), ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class FloorPlanController(OwnerFloorPlanService plans, ILogger<FloorPlanController> logger) : Controller
{
    private int Owner => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet]
    public async Task<IActionResult> Index(int space, CancellationToken ct)
    {
        try { var page=await plans.LoadAsync(Owner,Stamp,space,ct);return page is null?NotFound():View(page); }
        catch(Exception ex) when(DatabaseError(ex)){return Unavailable(ex);}
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory"), RequestSizeLimit(65536), RequestFormLimits(ValueCountLimit=2048)]
    public async Task<IActionResult> Save(OwnerFloorPlanEdit form, CancellationToken ct)
    {
        try
        {
            if(!ModelState.IsValid)throw new ValidationException("Check the dimensions and place every unit on the floor.");
            await plans.SaveAsync(Owner,Stamp,form,ct);
            TempData["InventoryMessage"]="Floor layout saved to your draft. Review the complete listing before submitting.";
            return RedirectToAction("Index","Inventory",new{area="Owners",space=form.SpaceId,step=3});
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(KeyNotFoundException){return NotFound();}
        catch(DbUpdateConcurrencyException){return await InvalidAsync(form,"The workspace changed. Reload its latest units before saving again.",409,ct);}
        catch(ValidationException ex){return await InvalidAsync(form,ex.Message,422,ct);}
        catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}
    }
    private async Task<IActionResult> InvalidAsync(OwnerFloorPlanEdit draft,string error,int status,CancellationToken ct)
    {
        try
        {
        var page=await plans.LoadAsync(Owner,Stamp,draft.SpaceId,ct);
        if(page is null)return NotFound();
        // A stale form cannot be silently retried using a freshly issued version.
        if(status!=409 && draft.Positions.Count<=200 && draft.Width is >=10 and <=100 && draft.Depth is >=8 and <=100)
        {
            var allowed=page.Units.Select(u=>u.Id).ToHashSet();
            if(draft.Positions.All(p=>allowed.Contains(p.UnitId)))page.Edit=draft;
        }
        page.Error=error;page.Conflict=status==409;Response.StatusCode=status;
        return View("Index",page);
        }
        catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}
    }
    private IActionResult Unavailable(Exception ex){logger.LogWarning(ex,"Owner floor plan unavailable.");Response.StatusCode=503;return View("Index",new OwnerFloorPlanPage{Error="Floor layout is temporarily unavailable. Please try again."});}
    private static bool DatabaseError(Exception ex)=>ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
