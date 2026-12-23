using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Controllers;

[Area("Payments")]
public class BookingsController(IBookingWorkflowService bookings, NexusDbContext db) : Controller
{
    [Authorize(Roles = "user,company,owner,admin")]
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (User.IsInRole("user")) return Redirect("/Users/Bookings");
        if (User.IsInRole("company")) return Redirect("/Companies/Bookings");
        if (User.IsInRole("owner")) return Redirect("/Owners/Bookings");
        // A member sees only bookings belonging to their signed-in account.
        var items = await bookings.GetMineAsync(CurrentUserId(), ct);
        return View(items);
    }

    [Authorize(Roles = "user,company")]
    [HttpGet]
    public async Task<IActionResult> Create(int spaceId, CancellationToken ct)
    {
        if (User.IsInRole("company")) return RedirectToAction("Index", "Booking", new { area = "Companies", space = spaceId });
        if (User.IsInRole("user")) return RedirectToAction("Details", "Spaces", new { area = "Spaces", id = spaceId });
        var model = await BuildFormAsync(spaceId, ct);
        return model is null ? NotFound() : View(model);
    }

    [Authorize(Roles = "user,company"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookingFormViewModel model, CancellationToken ct)
    {
        if (User.IsInRole("company")) return RedirectToAction("Index", "Booking", new { area = "Companies", space = model.SpaceId });
        if (User.IsInRole("user")) return RedirectToAction("Details", "Spaces", new { area = "Spaces", id = model.SpaceId });
        if (!ModelState.IsValid) return await ReturnFormAsync(model, ct);
        try
        {
            var request = new CreateBookingRequest
            {
                SpaceId = model.SpaceId,
                UnitIds = model.UnitIds,
                BookingDate = model.BookingDate,
                DurationType = model.DurationType,
                StartTime = model.StartTime,
                EndTime = model.EndTime,
                People = model.People
            };
            await bookings.CreateAsync(CurrentUserId(), request, ct);
            TempData["Message"] = "Your booking request was saved.";
            return RedirectToAction(nameof(Index));
        }
        catch (BookingRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await ReturnFormAsync(model, ct);
        }
    }

    [Authorize(Roles = "user"), HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("member-booking-actions")]
    public async Task<IActionResult> Pay(int id, string? couponCode, CancellationToken ct)
    {
        try
        {
            var booking = await bookings.PayFromWalletAsync(id, CurrentUserId(), ct, couponCode);
            if (booking is null) return NotFound();
            TempData["Message"] = "Your booking was paid from your wallet.";
        }
        catch (BookingRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "user"), HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("member-booking-actions")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return StatusCode(409, "Review this reservation in /Admin/Management before confirming an action.");
        if (User.IsInRole("company")) return StatusCode(409,"Review this reservation in /Companies/Bookings before confirming cancellation.");
        if (User.IsInRole("owner")) return StatusCode(409,"Review this booking in /Owners/Bookings before confirming an action.");
        try
        {
            var changed = await bookings.CancelAsync(id, CurrentUserId(), User.IsInRole("admin"),
                User.IsInRole("owner"), ct);
            TempData[changed ? "Message" : "Error"] = changed ? "The booking was cancelled." : "The booking could not be found.";
        }
        catch (BookingRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "owner,admin")]
    [HttpGet]
    public async Task<IActionResult> OwnerQueue(CancellationToken ct) =>
        User.IsInRole("owner") ? Redirect("/Owners/Bookings?status=pending") : View(await bookings.GetOwnerQueueAsync(CurrentUserId(), User.IsInRole("admin"), ct));

    [Authorize(Roles = "owner,admin")]
    [HttpGet]
    public async Task<IActionResult> OwnerBookings(CancellationToken ct)
    {
        if (User.IsInRole("owner")) return Redirect("/Owners/Bookings");
        // Owners see only confirmed bookings belonging to their own workspaces.
        var userId = CurrentUserId();
        var rows = await (from booking in db.Bookings.AsNoTracking()
                          join space in db.Spaces.AsNoTracking() on booking.SpaceId equals space.Id
                          where booking.Status == "confirmed" && (User.IsInRole("admin") || space.OwnerId == userId)
                          orderby booking.BookingDate descending
                          select new OwnerBookingPageItem(booking.Id, space.Name, booking.BookingDate,
                              booking.Status, booking.PaymentStatus, booking.TotalFee, booking.StartTime, booking.EndTime))
            .ToListAsync(ct);
        return View(rows);
    }

    [Authorize(Roles = "owner,admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return StatusCode(409, "Review this reservation in /Admin/Management before confirming an action.");
        if (User.IsInRole("owner")) return StatusCode(409,"Review this booking in /Owners/Bookings before confirming an action.");
        var result = await bookings.ApproveAsync(id, CurrentUserId(), User.IsInRole("admin"), ct);
        TempData[result is null ? "Error" : "Message"] = result is null ? "The request is no longer available." : "The booking was approved.";
        return RedirectToAction(nameof(OwnerQueue));
    }

    [Authorize(Roles = "owner,admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(int id, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return StatusCode(409, "Review this reservation in /Admin/Management before confirming an action.");
        if (User.IsInRole("owner")) return StatusCode(409,"Review this booking in /Owners/Bookings before confirming an action.");
        var result = await bookings.DeclineAsync(id, CurrentUserId(), User.IsInRole("admin"), ct);
        TempData[result is null ? "Error" : "Message"] = result is null ? "The request is no longer available." : "The booking was declined.";
        return RedirectToAction(nameof(OwnerQueue));
    }

    [Authorize(Roles = "owner,admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> NoShow(int id, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return StatusCode(409, "Review this reservation in /Admin/Management before confirming an action.");
        if (User.IsInRole("owner")) return StatusCode(409,"Review this booking in /Owners/Bookings before confirming an action.");
        try
        {
            var updated = await bookings.MarkNoShowAsync(id, CurrentUserId(), User.IsInRole("admin"), ct);
            TempData[updated ? "Message" : "Error"] = updated
                ? "The booking was recorded as a no-show."
                : "The booking could not be found or is not confirmed.";
        }
        catch (BookingRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(OwnerBookings));
    }

    private async Task<BookingFormViewModel?> BuildFormAsync(int spaceId, CancellationToken ct)
    {
        var space = await db.Spaces.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == spaceId && item.Status == "active", ct);
        if (space is null) return null;
        var units = await db.Units.AsNoTracking()
            .Where(item => item.SpaceId == spaceId && !item.IsBlocked)
            .OrderBy(item => item.Code)
            .Select(item => new UnitOptionViewModel(item.Id, item.Name ?? item.Code, item.Capacity,
                item.DailyPrice ?? space.DailyPrice))
            .ToListAsync(ct);
        return new BookingFormViewModel
        {
            SpaceId = space.Id,
            SpaceName = space.Name,
            BookingDate = DateOnly.FromDateTime(DateTime.Today),
            Units = units
        };
    }

    private async Task<IActionResult> ReturnFormAsync(BookingFormViewModel model, CancellationToken ct)
    {
        var page = await BuildFormAsync(model.SpaceId, ct);
        if (page is null) return NotFound();
        page.UnitIds = model.UnitIds;
        page.BookingDate = model.BookingDate;
        page.DurationType = model.DurationType;
        page.StartTime = model.StartTime;
        page.EndTime = model.EndTime;
        page.People = model.People;
        return View("Create", page);
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
