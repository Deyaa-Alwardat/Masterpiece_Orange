using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
namespace NEXUS_Masterpiece_Orange.Controllers;

[Authorize(Roles="user,company,owner,expert"),Route("Promotions"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PromotionsController(PromotionService service):Controller
{
    private int Id => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;
    private string Stamp => User.FindFirstValue("nexus_security_stamp")??"";
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try{return View(await service.LoadAsync(Id,Role,Stamp,ct));}
        catch(LoyaltyRuleException){return Forbid();}
    }
    [HttpPost("Create"),Authorize(Roles="owner,expert"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix="Form")] PromotionForm form,CancellationToken ct)
    {
        try
        {
            if(!ModelState.IsValid)throw new LoyaltyRuleException("Check the highlighted fields and try again.");
            await service.CreateAsync(Id,Role,Stamp,form,ct);
            TempData["Message"]="Your offer is published.";return RedirectToAction(nameof(Index));
        }
        catch(Exception ex) when(ex is LoyaltyRuleException or System.ComponentModel.DataAnnotations.ValidationException)
        {
            var page=await service.LoadAsync(Id,Role,Stamp,ct);page.Form=form;page.Error=ex.Message;Response.StatusCode=422;return View("Index",page);
        }
    }
    [HttpPost("SetActive"),Authorize(Roles="owner,expert"),ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int offerId,bool active,CancellationToken ct)
    {
        try{await service.SetActiveAsync(Id,Role,Stamp,offerId,active,ct);TempData["Message"]=active?"Offer resumed.":"Offer paused.";}
        catch(LoyaltyRuleException ex){TempData["PromotionError"]=ex.Message;}
        return RedirectToAction(nameof(Index));
    }
}
