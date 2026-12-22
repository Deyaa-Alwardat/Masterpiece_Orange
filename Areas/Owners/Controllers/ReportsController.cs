using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles = "owner"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController(OwnerReportService service, ILogger<ReportsController> logger) : Controller
{
    [HttpGet]
    public Task<IActionResult> Index(int days = 30, int? spaceId = null, CancellationToken ct = default) =>
        LoadAsync(days, spaceId, false, ct);

    [HttpGet, EnableRateLimiting("owner-booking-export")]
    public Task<IActionResult> Excel(int days = 30, int? spaceId = null, CancellationToken ct = default) =>
        LoadAsync(days, spaceId, true, ct);

    private async Task<IActionResult> LoadAsync(int days, int? spaceId, bool excel, CancellationToken ct)
    {
        if (!ModelState.IsValid || days is not (7 or 30 or 90) || spaceId is <= 0) return BadRequest();
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var owner)) return Forbid();
        try
        {
            var report = await service.LoadAsync(owner, User.FindFirstValue("nexus_security_stamp") ?? "", days, spaceId, DateTime.UtcNow, ct);
            if (report is null) return NotFound();
            if (!excel) return View("Index", report);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(OwnerReportWorkbook.Build(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"NEXUS-Workspace-Report-{report.Through:yyyy-MM-dd}.xlsx");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (ex is SqlException or DbUpdateException)
        {
            logger.LogWarning(ex, "Owner workspace report unavailable.");
            return StatusCode(503);
        }
    }
}

