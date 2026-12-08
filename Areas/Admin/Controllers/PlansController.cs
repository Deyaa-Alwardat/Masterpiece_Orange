using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin")]
public class PlansController(SubscriptionService subscriptions) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await subscriptions.GetPlansAsync(activeOnly: false, ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string code, SaveSubscriptionPlanRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Check the plan details and try again.";
            return RedirectToAction(nameof(Index));
        }
        try
        {
            await subscriptions.SavePlanAsync(code, request, ct);
            TempData["Message"] = "The subscription plan was saved.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}
