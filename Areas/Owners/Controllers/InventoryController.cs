using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles = "owner"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InventoryController(OwnerInventoryService inventory, ILogger<InventoryController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    [HttpGet]
    public Task<IActionResult> Index(int? space, string? q, string? status, int page = 1, bool edit = false, [FromQuery(Name = "new")] bool create = false, bool addHall = false, CancellationToken ct = default) => ShowAsync(space, q, status, page, create || edit && space.HasValue ? "space" : addHall && space.HasValue ? "unit" : null, null, null, ct, addHall: !create && !edit && addHall);
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory"), RequestSizeLimit(64 * 1024), RequestFormLimits(ValueCountLimit = 512)]
    public async Task<IActionResult> Save([Bind(Prefix = "Edit")] OwnerSpaceEdit form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await inventory.SaveSpaceAsync(UserId, Stamp, form, ct);
                TempData["InventoryMessage"] = "Draft saved. Continue setting up your workspace before sending it for review.";
                return RedirectToAction(nameof(Index), new { space = id, step = 2 });
            }
            catch (Exception ex) when (Handle(ex))
            {
                Record(ex);
            }
        }

        return await ShowAsync(form.Id > 0 ? form.Id : null, null, null, 1, "space", form, null, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Unit([Bind(Prefix = "UnitEdit")] OwnerUnitEdit form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await inventory.SaveUnitAsync(UserId, Stamp, form, ct);
                TempData["InventoryMessage"] = form.CreateEventHall ? "Event hall saved. Check your listing status before sharing it." : "Desk or room saved. Existing booking prices are unchanged.";
                return RedirectToAction(nameof(Index), new { space = form.SpaceId, step = 2 });
            }
            catch (Exception ex) when (Handle(ex))
            {
                Record(ex);
            }
        }

        return await ShowAsync(form.SpaceId, null, null, 1, "unit", null, form, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Batch(OwnerUnitBatch form, CancellationToken ct, int nextStep = 2)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await inventory.AddUnitsAsync(UserId, Stamp, form, ct);
                TempData["InventoryMessage"] = "Desks and rooms added. Default workspace prices apply; click a unit to customize it.";
                return RedirectToAction(nameof(Index), new { space = form.SpaceId, step = nextStep == 3 ? 3 : 2 });
            }
            catch (Exception ex) when (Handle(ex)) { Record(ex); }
        }
        return await ShowAsync(form.SpaceId, null, null, 1, "batch", null, null, ct, form);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory"), RequestSizeLimit(8192)]
    public async Task<IActionResult> ChangeState(OwnerInventoryAction form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest();
        try
        {
            await inventory.ChangeStateAsync(UserId, Stamp, form, ct);
            TempData["InventoryMessage"] = form.Action == "submit" ? "Workspace submitted for admin review. You will be notified after review." : "Workspace saved. Existing reservations have been kept.";
            if (form.Action == "submit") return RedirectToAction(nameof(Index));
            return RedirectToAction(nameof(Index), new { space = form.SpaceId, step = form.Action is "remove-image" or "make-cover" ? 3 : 4 });
        }
        catch (Exception ex) when (Handle(ex))
        {
            Record(ex);
            return await ShowAsync(form.SpaceId, null, null, 1, null, null, null, ct);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory"), RequestSizeLimit(8192)]
    public async Task<IActionResult> RequestRemoval(OwnerDraftDelete form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            await inventory.RequestRemovalAsync(UserId, Stamp, form, ct);
            TempData["InventoryMessage"] = "Removal request sent to the administrator. Your listing remains unchanged until review.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (Handle(ex)) { Record(ex); return await ShowAsync(null, null, null, 1, null, null, null, ct); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory"), RequestSizeLimit(8192)]
    public async Task<IActionResult> DeleteDraft(OwnerDraftDelete form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest();
        try
        {
            await inventory.DeleteDraftAsync(UserId, Stamp, form, ct);
            TempData["InventoryMessage"] = "Draft workspace deleted.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (Handle(ex))
        {
            Record(ex);
            return await ShowAsync(null, null, null, 1, null, null, null, ct);
        }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory-media")]
    [RequestSizeLimit(4 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 4 * 1024 * 1024)]
    public async Task<IActionResult> Upload(OwnerImageUpload form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await inventory.UploadAsync(UserId, Stamp, form, ct);
                TempData["InventoryMessage"] = "Image saved to your draft. Send the complete workspace for review when ready.";
                return Redirect(Url.Action(nameof(Index), new { space = form.SpaceId, step = 3 }) + "#spaceImages");
            }
            catch (Exception ex) when (Handle(ex))
            {
                Record(ex);
            }
        }

        return await ShowAsync(form.SpaceId, null, null, 1, "media", null, null, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory-media")]
    [RequestSizeLimit(4 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 4 * 1024 * 1024)]
    public async Task<IActionResult> Cover(OwnerImageUpload form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await inventory.SaveCoverAsync(UserId, Stamp, form, ct);
                TempData["InventoryMessage"] = "Cover image saved. Add any extra photos, then review your workspace.";
                return RedirectToAction(nameof(Index), new { space = form.SpaceId, step = 3 });
            }
            catch (Exception ex) when (Handle(ex)) { Record(ex); }
        }
        return await ShowAsync(form.SpaceId, null, null, 1, "media", null, null, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Image(int id, CancellationToken ct)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        try
        {
            var bytes = await inventory.ImageAsync(UserId, id, ct);
            return bytes is null ? NotFound() : File(bytes, "image/jpeg");
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Owner workspace image unavailable.");
            return StatusCode(503);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-inventory-media")]
    [RequestSizeLimit(16 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 16 * 1024 * 1024)]
    public async Task<IActionResult> UploadPhotos(OwnerPhotoUpload form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await inventory.UploadPhotosAsync(UserId, Stamp, form, ct);
                TempData["InventoryMessage"] = "Workspace photos saved to your draft.";
                return RedirectToAction(nameof(Index), new { space = form.SpaceId, step = 3 });
            }
            catch (Exception ex) when (Handle(ex)) { Record(ex); }
        }
        return await ShowAsync(form.SpaceId, null, null, 1, "media", null, null, ct);
    }

    private async Task<IActionResult> ShowAsync(int? selected, string? q, string? status, int page, string? dialog, OwnerSpaceEdit? draft, OwnerUnitEdit? unitDraft, CancellationToken ct, OwnerUnitBatch? batch = null, bool addHall = false)
    {
        try
        {
            var model = await inventory.LoadAsync(UserId, Stamp, q, status, page, selected, ct);
            if (model.RemovalLocked) dialog = null;
            if (draft is not null)
                model.Edit = draft;
            if (unitDraft is not null)
                model.UnitEdit = unitDraft;
            else if (addHall && model.Selected is not null)
            {
                model.UnitEdit.CreateEventHall = true;
                model.UnitEdit.Type = "team";
                model.UnitEdit.Zone = "social";
                model.UnitEdit.Capacity = OwnerUnitEdit.MaximumHallCapacity;
            }
            model.Dialog = dialog;
            if (batch is not null) model.Batch = batch;
            model.Step = dialog == "space" ? 1 : dialog == "media" ? 3 : dialog is "unit" or "batch" ? 2 : int.TryParse(Request.Query["step"], out var step) ? Math.Clamp(step, 1, 4) : model.Units.Count == 0 ? 2 : 4;
            // The server enforces the same readiness gate as the step navigation.
            // Backwards navigation and media/unit validation dialogs remain available.
            if (dialog is null && model.Selected is not null)
                model.Step = Math.Min(model.Step, model.MaxSetupStep);
            if (!ModelState.IsValid && Response.StatusCode == 200)
                Response.StatusCode = 422;
            return View("Index", model);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Owner inventory unavailable.");
            Response.StatusCode = 503;
            return View("Index", new OwnerInventoryPage { LoadError = "Your inventory is temporarily unavailable. Please try again in a moment." });
        }
    }

    private void Record(Exception ex)
    {
        if (ex is KeyNotFoundException)
        {
            Response.StatusCode = 404;
            ModelState.AddModelError("", "This workspace or unit is unavailable.");
        }
        else if (ex is DbUpdateConcurrencyException)
        {
            Response.StatusCode = 409;
            ViewData["InventoryConflict"] = true;
            ModelState.AddModelError("", "This workspace changed or the form expired. Copy your changes and reload before saving again.");
        }
        else if (ex is ValidationException)
        {
            Response.StatusCode = 422;
            ModelState.AddModelError("", ex.Message);
        }
        else
        {
            Response.StatusCode = 503;
            logger.LogWarning(ex, "Owner inventory action could not be confirmed.");
            ModelState.AddModelError("", "We could not confirm the save. Reload your inventory before trying again.");
        }
    }

    private static bool Handle(Exception ex) => ex is ValidationException or KeyNotFoundException || DatabaseError(ex);
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
