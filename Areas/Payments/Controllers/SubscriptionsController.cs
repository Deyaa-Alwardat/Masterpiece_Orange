using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Controllers;

[Area("Payments"), Authorize(Roles = "user,company")]
public class SubscriptionsController(SubscriptionService subscriptions) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(new SubscriptionIndexViewModel
        {
            Plans = await subscriptions.GetPlansAsync(activeOnly: true, ct),
            Subscriptions = await subscriptions.MineAsync(CurrentUserId(), ct)
        });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("subscriptions")]
    public async Task<IActionResult> Subscribe(SubscribeRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Choose a valid subscription plan and payment method.";
            return RedirectToAction(nameof(Index));
        }
        try
        {
            await subscriptions.SubscribeAsync(CurrentUserId(), request, ct);
            TempData["Message"] = "Your subscription was saved.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("subscriptions")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var changed = await subscriptions.CancelAtPeriodEndAsync(id, CurrentUserId(), ct);
        TempData[changed ? "Message" : "Error"] = changed
            ? "The subscription will end with its current billing period."
            : "The subscription could not be found or is no longer active.";
        return RedirectToAction(nameof(Index));
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
