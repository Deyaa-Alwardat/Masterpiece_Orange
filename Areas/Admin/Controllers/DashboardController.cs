using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(NexusDbContext db, AdminOverviewService overview,
    ILogger<DashboardController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var stamp = User.FindFirstValue("nexus_security_stamp") ?? "";
            // SQL is the authority, including after an administrator is suspended or demoted.
            var account = await db.Users.AsNoTracking().Where(user => user.Id == id &&
                user.Role == "admin" && user.Status == "active" && user.SecurityStamp == stamp)
                .Select(user => new { user.Name }).SingleOrDefaultAsync(ct);
            if (account is null) return Forbid();
            return View(new AdminDashboardPage { Name = account.Name, Overview = await overview.GetDashboardAsync(ct) });
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException || exception.GetBaseException() is SqlException)
        {
            logger.LogWarning(exception, "Administration overview is unavailable.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View(new AdminDashboardPage { LoadError = "The administration overview is temporarily unavailable. Please try again." });
        }
    }
}
