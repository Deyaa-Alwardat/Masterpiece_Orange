using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Controllers;

[Area("AI"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssistantController(PlatformAssistantService assistant, AssistantHandoff handoffs, IAntiforgery antiforgery, GuestAssistantService guest) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet, EnableRateLimiting("assistant-context")]
    public async Task<IActionResult> Context(CancellationToken ct)
    {
        try
        {
            var role = "guest";
            var session = AssistantSessionScope.Get(HttpContext);
            var chatScope = Convert.ToHexString(SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(new { role, session })));
            DateTimeOffset? sessionExpiresAt = null;
            if (User.Identity?.IsAuthenticated == true)
            {
                var account = await assistant.AuthorizeAsync(Actor, Stamp, ct);
                role = account.Role;
                // An opaque browser storage scope, never used to authorize a request.
                var scopeContext = JsonSerializer.SerializeToUtf8Bytes(new { account.Id, role, Stamp, session });
                chatScope = Convert.ToHexString(SHA256.HashData(scopeContext));
                var authentication = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                sessionExpiresAt = authentication.Properties?.ExpiresUtc;
            }
            var token = antiforgery.GetAndStoreTokens(HttpContext);
            return Json(new { role, chatScope, sessionExpiresAt, actions = PlatformAssistantService.Shortcuts(role), token = token.RequestToken, header = token.HeaderName });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception e) when (e is SqlException or DbUpdateException) { return StatusCode(503, new { error = "Assistant data is temporarily unavailable." }); }
    }
    [HttpGet, Authorize(Roles = "user"), EnableRateLimiting("assistant-context")]
    public async Task<IActionResult> ExpertDraft(string? handoff, CancellationToken ct)
    {
        try
        {
            await assistant.AuthorizeAsync(Actor, Stamp, ct);
            var prompt = handoffs.Read(Actor, Stamp, "match", handoff);
            return prompt is null ? NotFound() : Json(new { prompt });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception e) when (e is SqlException or DbUpdateException) { return StatusCode(503); }
    }
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("guest-assistant-public"), RequestSizeLimit(32768)]
    public async Task<IActionResult> AskGuest([FromBody] AssistantRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid || request.Prompt.Trim().Length is < 1 or > 400)
            return UnprocessableEntity(new { error = "Write a question using 1-400 characters." });
        try { return Json(await guest.AskAsync(request, ct)); }
        catch (Exception e) when (e is SqlException or DbUpdateException)
        { return StatusCode(503, new { error = "Public NEXUS information is temporarily unavailable." }); }
    }

    [HttpPost, Authorize(Roles = "user,expert,owner,company,admin"), ValidateAntiForgeryToken, EnableRateLimiting("assistant-context")]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        try { await assistant.ResetAsync(Actor, Stamp, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception e) when (e is SqlException or DbUpdateException) { return StatusCode(503, new { error = "Could not reset the assistant. Try again." }); }
    }

    [HttpPost, Authorize(Roles = "user,expert,owner,company,admin"), ValidateAntiForgeryToken, EnableRateLimiting("platform-assistant-ai"), RequestSizeLimit(49152)]
    public async Task<IActionResult> Ask([FromBody] AssistantRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return UnprocessableEntity(new { error = "Write a question using 1–1,200 characters." });
        try { return Json(await assistant.AskAsync(Actor, Stamp, request, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (System.ComponentModel.DataAnnotations.ValidationException) { return UnprocessableEntity(new { error = "Describe your request more clearly and try again." }); }
        catch (PlannerAiException e) { return StatusCode(503, new { error = e.Message }); }
        catch (Exception e) when (e is SqlException or DbUpdateException) { return StatusCode(503, new { error = "Assistant data is temporarily unavailable. I could not confirm whether an action completed. Check its status on the relevant page before trying again." }); }
    }
}
