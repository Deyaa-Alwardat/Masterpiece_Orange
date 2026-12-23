using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Controllers;

[Area("Spaces")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SpacesController(ISpaceManagementService management, WorkspaceDirectoryService directory, WorkspaceReservationService reservations,
    IBookingWorkflowService bookings, IUserProfileService profiles, ILogger<SpacesController> logger, NEXUS_Masterpiece_Orange.Infrastructure.Data.NexusDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(WorkspaceFilters filters, string? search, CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(filters.Q) && search is not null) filters.Q = search;
            var model = await directory.ListAsync(filters, cancellationToken);
            model.Profile = await ProfileAsync(cancellationToken);
            return View("Directory", model);
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, WorkspaceSchedule schedule, CancellationToken cancellationToken, int? unitId = null, bool book = false)
    {
        try
        {
            // Type and vibe are presentation filters on the original interactive floor, not missing units.
            schedule.Type = ""; schedule.Zone = "";
            var model = await directory.DetailsAsync(id, schedule, cancellationToken);
            if (model is null) return Missing();
            if (unitId.HasValue)
            {
                var selected = model.Units.SingleOrDefault(u => u.Id == unitId.Value);
                if (selected is null) return Missing();
                if (selected.Available) model.Selection.UnitIds = [selected.Id];
                else model.Error ??= "The selected desk or room is no longer available. Choose another available unit or date.";
            }
            if (book && User.Identity?.IsAuthenticated != true)
            {
                var next = "/Spaces/Spaces/Details?id=" + id + "&date=" + model.Schedule.Date?.ToString("yyyy-MM-dd") + "&unitId=" + unitId + "&book=true";
                return RedirectToAction("Login", "Account", new { area = "Users", role = "user", next });
            }
            if (book && User.IsInRole("company"))
                return Redirect(Url.Action("Index", "Booking", new { area = "Companies", space = id, unitId, date = model.Schedule.Date?.ToString("yyyy-MM-dd") }) + "#cbSelection");
            model.Profile = await ProfileAsync(cancellationToken);
            ViewData["WorkspaceVisual"] = await directory.VisualAsync(model, model.Profile?.Id, cancellationToken);
            return View("Workspace", model);
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> Preview(int id, WorkspaceSchedule schedule, CancellationToken ct)
    {
        try
        {
            schedule.Type = ""; schedule.Zone = "";
            var page = await directory.DetailsAsync(id, schedule, ct);
            if (page is null) return NotFound();
            return Json(await directory.VisualAsync(page, User.Identity?.IsAuthenticated == true ? CurrentUserId() : null, ct));
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { logger.LogWarning(ex, "Visual workspace availability unavailable."); return StatusCode(503); }
    }

    [Authorize(Roles = "user,expert,company"), HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-saved"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Favorite(int id, bool save, [FromServices] NEXUS_Masterpiece_Orange.Areas.Common.Services.SavedItemsService saved, CancellationToken ct)
    {
        if (!ModelState.IsValid || id < 1) return BadRequest();
        try
        {
            var role = User.FindFirstValue(ClaimTypes.Role)!;
            var ok = save ? await saved.SaveAsync(CurrentUserId(), role, "spaces", id, ct) : await saved.RemoveAsync(CurrentUserId(), role, "spaces", id, ct);
            if (!ok) return NotFound();
            return Json(new { saved = await db.FavoriteSpaces.AnyAsync(f => f.UserId == CurrentUserId() && f.SpaceId == id, ct) });
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { logger.LogWarning(ex, "Workspace favorite unavailable."); return StatusCode(503); }
    }

    [Authorize(Roles = "user"), HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("workspace-reservations")]
    [RequestSizeLimit(16 * 1024), RequestFormLimits(ValueCountLimit = 128)]
    public async Task<IActionResult> Review([Bind(Prefix = "Selection")] WorkspaceSelection selection, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["WorkspaceError"] = "Check your date, selected units and group size, then review again.";
            return BackToSelection(selection);
        }
        try
        {
            var model = await reservations.ReviewAsync(CurrentUserId(), Stamp, selection, ct);
            model.Profile = await ProfileAsync(ct);
            return View(model);
        }
        catch (Exception ex) when (ex is BookingRuleException or ValidationException)
        { TempData["WorkspaceError"] = ex is BookingRuleException ? ex.Message : "Check your date, selected units and group size, then review again."; return BackToSelection(selection); }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    [Authorize(Roles = "user"), HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("workspace-reservations")]
    [RequestSizeLimit(16 * 1024), RequestFormLimits(ValueCountLimit = 16)]
    public async Task<IActionResult> Reserve(ReserveWorkspaceRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Missing(400);
        try
        {
            var quote = reservations.Read(request.QuoteToken, CurrentUserId(), Stamp);
            var saved = await bookings.CreateAsync(CurrentUserId(), quote.Request, ct, quote.Review);
            TempData["BookingMessage"] = "Your reservation request is saved. Check its latest status and next steps below.";
            return RedirectToAction("Details", "Bookings", new { area = "Users", id = saved.Id, kind = "spaces" });
        }
        catch (DbUpdateConcurrencyException) { TempData["WorkspaceError"] = "Prices or booking details changed, or your review expired. Check availability and review again."; }
        catch (BookingRuleException ex) { TempData["WorkspaceError"] = ex.Message; }
        catch (ValidationException) { TempData["WorkspaceError"] = "Check your date, selected units and group size, then review again."; }
        catch (Exception ex) when (IsDatabaseError(ex))
        { logger.LogWarning(ex, "Workspace reservation could not be confirmed."); TempData["WorkspaceError"] = "We couldn't confirm the reservation result. Check My bookings before sending another request."; }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Photo(int id, CancellationToken ct)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        try
        {
            var bytes = await (from image in db.SpaceImages.AsNoTracking() join space in db.Spaces on image.SpaceId equals space.Id
                join owner in db.Users on space.OwnerId equals owner.Id where image.Id == id && space.Status == "active" && owner.Status == "active" && (owner.Role == "owner" || owner.Role == "admin") select image.Content).SingleOrDefaultAsync(ct);
            return bytes is null ? NotFound() : File(bytes,"image/jpeg");
        }
        catch(Exception ex) when(IsDatabaseError(ex)){logger.LogWarning(ex,"Public workspace image unavailable.");return StatusCode(503);}
    }

    private IActionResult BackToSelection(WorkspaceSelection selection) => RedirectToAction(nameof(Details), new
    { id = selection.SpaceId, date = selection.BookingDate.ToString("yyyy-MM-dd"), durationType = selection.DurationType, startTime = selection.StartTime?.ToString("HH:mm"), endTime = selection.EndTime?.ToString("HH:mm") });

    private Task<NEXUS_Masterpiece_Orange.Areas.Users.ViewModels.UserProfileResponse?> ProfileAsync(CancellationToken ct) =>
        User.Identity?.IsAuthenticated == true ? profiles.GetProfileAsync(CurrentUserId(), ct) : Task.FromResult<NEXUS_Masterpiece_Orange.Areas.Users.ViewModels.UserProfileResponse?>(null);
    private IActionResult Missing(int status = 404)
    { Response.StatusCode = status; return View("Unavailable", new WorkspacePage { Title = "Workspace unavailable", Error = "This workspace is not available. Browse the latest approved spaces instead." }); }
    private IActionResult Unavailable(Exception ex)
    { logger.LogError(ex, "Public workspace information could not be loaded."); Response.StatusCode = 503; return View("Unavailable", new WorkspacePage { Error = "We can't load workspaces right now. Please try again in a moment." }); }
    private static bool IsDatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
    private string Stamp => User.FindFirstValue("nexus_security_stamp")!;

    [Authorize(Roles = "owner,admin"), HttpGet]
    public async Task<IActionResult> Mine(CancellationToken ct) => User.IsInRole("owner") ? Redirect("/Owners/Inventory") : View(await management.GetMineAsync(CurrentUserId(), ct));

    [Authorize(Roles = "owner,admin"), HttpGet]
    public IActionResult Create() => User.IsInRole("owner") ? Redirect("/Owners/Inventory?new=true") : View(new SaveSpaceRequest());

    [Authorize(Roles = "owner,admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SaveSpaceRequest request, CancellationToken ct)
    {
        if(User.IsInRole("owner")) return StatusCode(409,"Use /Owners/Inventory to review and submit the latest workspace form.");
        if(!WorkspaceHours.TryRead(request.OpeningHours,out _))ModelState.AddModelError(nameof(request.OpeningHours),"Enter valid opening hours, such as 09:00-18:00 or 24/7.");
        if (!ModelState.IsValid) return View(request);
        await management.CreateAsync(CurrentUserId(), request, ct);
        TempData["Message"] = "Your workspace was submitted for review.";
        return RedirectToAction(nameof(Mine));
    }

    [Authorize(Roles = "owner,admin"), HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if(User.IsInRole("owner")) return RedirectToAction("Index","Inventory",new{area="Owners",space=id,edit=true});
        var space = (await management.GetMineAsync(CurrentUserId(), ct)).SingleOrDefault(item => item.Id == id);
        if (space is null) return NotFound();
        return View(new SaveSpaceRequest { Name = space.Name, Area = space.Area, City = space.City,
            DailyPrice = space.DailyPrice, HourlyPrice = space.HourlyPrice, Description = space.Description });
    }

    [Authorize(Roles = "owner,admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SaveSpaceRequest request, CancellationToken ct)
    {
        if(User.IsInRole("owner")) return StatusCode(409,"Use /Owners/Inventory to review and submit the latest workspace form.");
        if(!WorkspaceHours.TryRead(request.OpeningHours,out _))ModelState.AddModelError(nameof(request.OpeningHours),"Enter valid opening hours, such as 09:00-18:00 or 24/7.");
        if (!ModelState.IsValid) return View(request);
        if (await management.UpdateAsync(CurrentUserId(), id, request, ct) is null) return NotFound();
        TempData["Message"] = "Your workspace changes were submitted.";
        return RedirectToAction(nameof(Mine));
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
