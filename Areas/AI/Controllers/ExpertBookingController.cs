using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Controllers;

[Area("AI"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExpertBookingController(ExpertDirectoryService directory, NexusDbContext db, IAntiforgery antiforgery) : Controller
{
    [HttpPost, Authorize(Roles = "user,company"), ValidateAntiForgeryToken,
     EnableRateLimiting("expert-match-ai"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Match([FromBody] ExpertMatchPrompt request,
        [FromServices] OllamaExpertMatcher matcher, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(new { error = "Describe your problem using 12–1,200 characters." });
        try
        {
            var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var stamp = User.FindFirstValue("nexus_security_stamp") ?? "";
            return Json(await matcher.MatchAsync(id, stamp, request, ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ValidationException) { return BadRequest(new { error = "Describe your problem using 12–1,200 characters." }); }
        catch (PlannerAiException e) { return StatusCode(503, new { error = e.Message }); }
        catch (Exception e) when (e is DbUpdateException || e.GetBaseException() is Microsoft.Data.SqlClient.SqlException)
        { return StatusCode(503, new { error = "Expert recommendations are temporarily unavailable. Please try again." }); }
    }

    [HttpGet]
    public async Task<IActionResult> Catalog(int? expertId, CancellationToken ct)
    {
        var experts = (await directory.GetPublicAsync(null, null, null, ct)).ToList();
        // A valid deep link must still work when the expert is outside the main catalog page limit.
        // The same approved-and-active visibility check applies, never exposing private profiles.
        if (expertId is > 0 && !experts.Any(e => e.Id == expertId.Value))
        {
            var selected = await directory.GetPublicAsync(expertId.Value, ct);
            if (selected is not null) experts.Add(selected);
        }
        var ids = experts.Select(e => e.Id).ToArray();
        var todayForAvailability = DateOnly.FromDateTime(NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.JordanNow);
        var availability = await db.ExpertAvailability.AsNoTracking().Where(a => ids.Contains(a.ExpertId) && (a.SpecificDate == null || a.SpecificDate >= todayForAvailability))
            .Select(a => new { a.ExpertId, a.Mode, a.SpaceId }).Distinct().ToListAsync(ct);
        var spaces = await db.Spaces.AsNoTracking().Where(s => s.Status == "active" &&
            db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active"))
            .Select(s => new { s.Id, s.Name, s.City, s.Area }).ToListAsync(ct);
        var feeValue = await db.Settings.Where(s => s.Name == "consultation_user_fee").Select(s => s.Value).SingleOrDefaultAsync(ct);
        var fee = decimal.TryParse(feeValue, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) && rate >= 0 ? rate : 6m;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var stamp = User.FindFirstValue("nexus_security_stamp");
        var user = int.TryParse(userId, out var id) ? await db.Users.AsNoTracking()
            .Where(u => u.Id == id && u.Status == "active" && u.SecurityStamp == stamp)
            .Select(u => new { u.Id, u.Name, u.Role, u.City }).SingleOrDefaultAsync(ct) : null;
        return Json(new { experts, availability, spaces, fee, user, token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
    }

    [HttpGet]
    public async Task<IActionResult> Slots(int id, string mode = "online", int? spaceId = null, DateOnly? date = null, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || id < 1 || mode is not ("online" or "space")) return BadRequest();
        if (await directory.GetPublicAsync(id, ct) is null) return NotFound();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman")));
        var window = (await NEXUS_Masterpiece_Orange.Areas.Payments.Services.WorkspaceBookingRules.RatesAsync(db, ct)).AdvanceDays;
        if (date.HasValue && (date < today || date > today.AddDays(window))) return BadRequest();
        return Json(await directory.GetSlotsAsync(id, date ?? today, date.HasValue ? 1 : Math.Min(7, window + 1), mode, mode == "online" ? null : spaceId, true, ct));
    }
}
