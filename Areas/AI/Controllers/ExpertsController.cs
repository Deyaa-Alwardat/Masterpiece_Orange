using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Controllers;

[Area("AI")]
public class ExpertsController(ExpertDirectoryService experts) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? city, decimal? maxPrice, CancellationToken ct)
    {
        // Show only active expert profiles approved by an administrator.
        var model = new ExpertSearchPageViewModel
        {
            Search = search,
            City = city,
            MaxPrice = maxPrice,
            Experts = await experts.GetPublicAsync(search, city, maxPrice, ct)
        };
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, DateOnly? date, CancellationToken ct)
    {
        var expert = await experts.GetPublicAsync(id, ct);
        if (expert is null) return NotFound();
        var start = date ?? DateOnly.FromDateTime(DateTime.Today);
        var slots = await experts.GetSlotsAsync(id, start, 7, "online", null, false, ct);
        return View(new ExpertDetailsPageViewModel { Expert = expert, Slots = slots });
    }

    [Authorize(Roles = "user,expert")]
    [HttpGet]
    public async Task<IActionResult> Apply(CancellationToken ct)
    {
        var current = await experts.GetMineAsync(CurrentUserId(), ct);
        return View(ToPageModel(current));
    }

    [Authorize(Roles = "user,expert"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(ExpertProfilePageViewModel model, CancellationToken ct)
    {
        model.Skills = model.SkillsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (!ModelState.IsValid) return View(model);
        try
        {
            var saved = await experts.SaveProfileAsync(CurrentUserId(), model, ct);
            TempData["Message"] = "Your expert profile was saved for review.";
            return RedirectToAction(nameof(Apply), new { status = saved.Status });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [Authorize(Roles = "user,expert"), HttpGet]
    public async Task<IActionResult> Availability(CancellationToken ct)
    {
        var slots = await experts.GetAvailabilityAsync(CurrentUserId(), ct);
        return View(new ExpertAvailabilityPageViewModel { Slots = slots, SlotsText = string.Join(Environment.NewLine,
            slots.Select(slot => $"{slot.Weekday},{slot.StartTime:HH\\:mm},{slot.EndTime:HH\\:mm},{slot.Mode},{slot.SpaceId}")) });
    }

    [Authorize(Roles = "user,expert"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Availability(ExpertAvailabilityPageViewModel model, CancellationToken ct)
    {
        // Parse one weekly period per line: weekday,start,end,mode,spaceId (use - for online).
        var slots = new List<ExpertAvailabilitySlotRequest>();
        foreach (var line in model.SlotsText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 5 || !byte.TryParse(parts[0], out var weekday) || weekday > 6 ||
                !TimeOnly.TryParse(parts[1], out var start) || !TimeOnly.TryParse(parts[2], out var end) ||
                parts[3] is not ("online" or "space") || (parts[4] != "-" && !int.TryParse(parts[4], out _)))
            {
                ModelState.AddModelError(nameof(model.SlotsText), "Each line must be: weekday,start,end,online|space,spaceId (use - for online).");
                break;
            }
            slots.Add(new ExpertAvailabilitySlotRequest { Weekday = weekday, StartTime = start, EndTime = end,
                Mode = parts[3], SpaceId = parts[4] == "-" ? null : int.Parse(parts[4]) });
        }
        if (slots.Count == 0) ModelState.AddModelError(nameof(model.SlotsText), "Enter at least one availability period.");
        if (!ModelState.IsValid)
        {
            model.Slots = await experts.GetAvailabilityAsync(CurrentUserId(), ct);
            return View(model);
        }
        try
        {
            await experts.SaveAvailabilityAsync(CurrentUserId(), new SaveExpertAvailabilityRequest { Slots = slots }, ct);
            TempData["Message"] = "Your weekly availability was saved.";
            return RedirectToAction(nameof(Availability));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.Slots = await experts.GetAvailabilityAsync(CurrentUserId(), ct);
            return View(model);
        }
    }

    private static ExpertProfilePageViewModel ToPageModel(ExpertResponse? expert) => new()
    {
        Title = expert?.Title ?? string.Empty,
        Bio = expert?.Bio,
        HourlyRate = expert?.HourlyRate ?? 1m,
        HomeSpaceId = expert?.HomeSpaceId,
        SkillsText = expert is null ? string.Empty : string.Join(", ", expert.Skills),
        Status = expert?.Status
    };

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
