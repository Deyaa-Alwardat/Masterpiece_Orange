using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Controllers;

public class HomeController(WorkspaceDirectoryService directory, NexusDbContext db, ILogger<HomeController> logger) : Controller
{
    public IActionResult Index() => Redirect("/");

    public IActionResult Error() => View();

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> FeaturedWorkspaces(CancellationToken ct)
    {
        var roleHue = User.IsInRole("owner") ? 160 : User.IsInRole("expert") ? 253
            : User.IsInRole("company") ? 216 : User.IsInRole("admin") ? 40
            : User.IsInRole("user") ? 188 : 262;
        try
        {
            var page = await directory.ListAsync(new WorkspaceFilters(), ct);
            return Json(page.Items.Take(3).Select(s => new
            {
                id = s.Id, name = s.Name, area = s.Area, city = s.City, price = s.Price, rating = s.Rating,
                hue = roleHue, am = s.Amenities, desks = s.DeskAvailability.Count,
                busyCount = s.DeskAvailability.Count(a => !a)
            }));
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException)
        { logger.LogWarning(ex, "Featured workspaces unavailable."); return StatusCode(503); }
    }

    // Public, read-only preview. The same availability rules are checked again at reservation.
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> WorkspacePreview(CancellationToken ct)
    {
        try
        {
            var id = await directory.Active.Where(s => db.Units.Any(u => u.SpaceId == s.Id && u.UnitType == "desk"))
                .OrderBy(s => s.Id).Select(s => (int?)s.Id).FirstOrDefaultAsync(ct);
            if (id is null) return NotFound();
            var page = await directory.DetailsAsync(id.Value, new WorkspaceSchedule(), ct);
            if (page is null) return NotFound();
            var date = page.Schedule.Date!.Value.ToString("yyyy-MM-dd");
            var labels = WorkspaceUnitLabels.Create(page.Units);
            var layout = await WorkspaceFloorPlans.ReadAsync(db, page.Space.Id, page.Units, false, ct);
            object Unit(WorkspaceUnit unit) => new
            {
                id = labels[unit.Id], sqlId = unit.Id, name = unit.Name ?? unit.Code, code = unit.Code, type = unit.Type,
                zone = unit.Zone, capacity = unit.Capacity, price = unit.Price, busy = !unit.Available,
                chooseUrl = Url.Action("Details", "Spaces", new { area = "Spaces", id, date, unitId = unit.Id, book = true }) + "#workspaceSelection"
            };
            return Json(new
            {
                id, name = page.Space.Name, date, rating = page.Space.RatingAvg, layout,
                detailsUrl = Url.Action("Details", "Spaces", new { area = "Spaces", id, date }),
                desks = page.Units.Where(u => u.Type == "desk").Select(Unit),
                rooms = page.Units.Where(u => u.Type != "desk").Select(Unit)
            });
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException)
        {
            logger.LogWarning(ex, "Home workspace preview unavailable.");
            return StatusCode(503);
        }
    }
}
