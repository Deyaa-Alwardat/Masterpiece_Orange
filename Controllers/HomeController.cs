using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Controllers;

public class HomeController(WorkspaceDirectoryService directory, NexusDbContext db, ILogger<HomeController> logger) : Controller
{
    public IActionResult Index() => View();
    [HttpGet] public IActionResult LegacyReservation() => User.IsInRole("user") ? Redirect("/Users/Bookings") : User.IsInRole("company") ? Redirect("/Companies/Bookings") : Redirect("/Spaces/Spaces");
    [HttpGet] public IActionResult About() => View();
    [HttpGet] public IActionResult Contact() => View();
    [HttpGet] public IActionResult Legal() => View();
    [HttpGet] public IActionResult Experts() => View();
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)] public IActionResult Services() => User.IsInRole("user") ? RedirectToAction("Index", "Services", new { area = "Users" }) : View();

    public IActionResult Error() => View();

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Session()
    {
        if (User.Identity?.IsAuthenticated != true) return Json(new { authenticated = false });
        var id = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        if (id is null || role is null) return Json(new { authenticated = false });
        return Json(new { authenticated = true, id, role, name = User.Identity.Name ?? "", email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "" });
    }


    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> FeaturedWorkspaces(CancellationToken ct, int page = 1, DateOnly? date = null)
    {
        var roleHue = User.IsInRole("owner") ? 160 : User.IsInRole("expert") ? 253
            : User.IsInRole("company") ? 216 : User.IsInRole("admin") ? 40
            : User.IsInRole("user") ? 188 : 262;
        try
        {
            var listing = await directory.ListAsync(new WorkspaceFilters { Page = Math.Max(1, page), Date = date }, ct);
            var cards = listing.Items.ToArray();
            var ids = cards.Select(card => card.Id).ToArray();
            var photos = await db.SpaceImages.AsNoTracking()
                .Where(image => ids.Contains(image.SpaceId) && image.Kind == "photo")
                .OrderByDescending(image => image.IsCover).ThenBy(image => image.Id)
                .Select(image => new { image.SpaceId, image.Id }).ToListAsync(ct);
            var availabilityDate = listing.Filters.Date!.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            Response.Headers["X-Total-Count"] = listing.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Response.Headers["X-Page"] = listing.Filters.Page.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Response.Headers["X-Total-Pages"] = listing.Pages.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Json(cards.Select(card =>
            {
                var photo = photos.FirstOrDefault(image => image.SpaceId == card.Id);
                var freeDesks = card.DeskAvailability.Count(available => available);
                return new
                {
                    id = card.Id, name = card.Name, area = card.Area, city = card.City,
                    price = card.Price, rating = card.Rating, hue = roleHue, am = card.Amenities,
                    desks = card.DeskAvailability.Count, busyCount = card.DeskAvailability.Count - freeDesks,
                    rooms = card.Units - card.DeskAvailability.Count, freeRooms = Math.Max(0, card.Free - freeDesks),
                    instant = card.Instant, date = availabilityDate,
                    coverUrl = photo is null ? null : Url.Action("Photo", "Spaces", new { area = "Spaces", id = photo.Id })
                };
            }));
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException)
        { logger.LogWarning(ex, "Featured workspaces unavailable."); return StatusCode(503); }
    }

    // Only published listings and approved public profiles contribute to these totals.
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        try
        {
            var spaces = directory.Active;
            var experts = from expert in db.Experts.AsNoTracking()
                          join user in db.Users.AsNoTracking() on expert.UserId equals user.Id
                          where expert.Status == "approved" && user.Status == "active" && user.Role == "expert"
                          select new { expert.Id, user.Name, expert.Title, Rate = expert.HourlyRate, Rating = expert.RatingAvg };
            var services = db.Services.AsNoTracking().Where(service => db.SpaceServices.Any(link =>
                link.ServiceId == service.Id && spaces.Any(space => space.Id == link.SpaceId)));
            var spaceCount = await spaces.CountAsync(ct);
            var deskCount = await db.Units.AsNoTracking().CountAsync(unit => unit.UnitType == "desk" &&
                !unit.IsBlocked && spaces.Any(space => space.Id == unit.SpaceId), ct);
            var expertCount = await experts.CountAsync(ct);
            var serviceCount = await services.CountAsync(ct);
            var cities = await spaces.Select(space => space.City).Distinct().OrderBy(city => city).ToListAsync(ct);
            var serviceNames = await services.OrderBy(service => service.Name).Select(service => service.Name).Take(3).ToListAsync(ct);
            var minimumExpertRate = await experts.Select(expert => (decimal?)expert.Rate).MinAsync(ct);
            var featuredExperts = await experts.OrderByDescending(expert => expert.Rating).ThenBy(expert => expert.Id).Take(4).ToListAsync(ct);
            var averageRating = await spaces.Where(space => space.RatingAvg > 0).AverageAsync(space => space.RatingAvg, ct);
            return Json(new { spaces = spaceCount, desks = deskCount, experts = expertCount, services = serviceCount,
                cities, serviceNames, minimumExpertRate, featuredExperts, averageRating });
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException)
        {
            logger.LogWarning(ex, "Home overview unavailable.");
            return StatusCode(503);
        }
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
