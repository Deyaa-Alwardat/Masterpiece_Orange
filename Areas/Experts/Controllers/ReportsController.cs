using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Controllers;

[Area("Experts"), Authorize(Roles = "expert"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController(ExpertReportService service, ILogger<ReportsController> logger) : Controller
{
    [HttpGet]
    public Task<IActionResult> Index(int days = 30, string? mode = null, CancellationToken ct = default) =>
        LoadAsync(days, mode, false, ct);

    [HttpGet, EnableRateLimiting("expert-report-export")]
    public Task<IActionResult> Excel(int days = 30, string? mode = null, CancellationToken ct = default) =>
        LoadAsync(days, mode, true, ct);

    private async Task<IActionResult> LoadAsync(int days, string? mode, bool excel, CancellationToken ct)
    {
        if (!ModelState.IsValid || days is not (7 or 30 or 90) || mode is not (null or "online" or "inperson")) return BadRequest();
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var expert)) return Forbid();
        try
        {
            var report = await service.LoadAsync(expert, User.FindFirstValue("nexus_security_stamp") ?? "", days, mode, DateTime.UtcNow, ct);
            if (report is null) return NotFound();
            if (!excel) return View("Index", report);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(ExpertReportWorkbook.Build(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"NEXUS-Expert-Sessions-{report.Through:yyyy-MM-dd}.xlsx");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (ex is SqlException or DbUpdateException)
        {
            logger.LogWarning(ex, "Expert sessions report unavailable.");
            return StatusCode(503);
        }
    }
}

