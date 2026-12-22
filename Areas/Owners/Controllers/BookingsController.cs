using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles = "owner"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(OwnerBookingsService bookings, ILogger<BookingsController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    [HttpGet]
    public async Task<IActionResult> Index(OwnerBookingsQuery query, CancellationToken ct)
    {
        try
        {
            return View(await bookings.ListAsync(UserId, query, ct));
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, string kind = "booking", string? intent = null, bool partial = false, CancellationToken ct = default)
    {
        try
        {
            var page = await bookings.DetailsAsync(UserId, Stamp, id, kind, intent, ct);
            if (page is null)
            {
                Response.StatusCode = 404;
                page = new()
                {
                    LoadError = "We couldn't find this item in your workspace account."
                };
            }

            return partial ? PartialView("_Details", page) : View(page);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex, partial);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("owner-booking-actions"), RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Confirm(ConfirmOwnerBooking form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest();
        try
        {
            TempData["OwnerBookingsMessage"] = await bookings.ConfirmAsync(UserId, Stamp, form, ct);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["OwnerBookingsError"] = "This item changed or the confirmation expired. Review the latest details before trying again.";
        }
        catch (BookingRuleException ex)
        {
            TempData["OwnerBookingsError"] = ex.Message;
        }
        catch (DeskServiceRuleException ex)
        {
            TempData["OwnerBookingsError"] = ex.Message;
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Owner booking action could not be confirmed.");
            TempData["OwnerBookingsError"] = "We could not confirm the result. Refresh the latest booking or service request before trying again.";
        }

        if (form.Kind == "booking" && form.Action == "approve")
            return RedirectToAction(nameof(Details), new { id = form.Id });

        return RedirectToAction(nameof(Index), new { tab = form.Kind == "service" ? "services" : "bookings" });
    }

    [HttpGet, EnableRateLimiting("owner-booking-export")]
    public async Task<IActionResult> Export(OwnerBookingsQuery query, CancellationToken ct)
    {
        try
        {
            var rows = await bookings.ExportAsync(UserId, query, ct);
            var csv = new StringBuilder("Reference,Guest,Workspace,Date,Start,End,Status,Payment,Customer total JOD\r\n");
            foreach (var b in rows)
                csv.AppendLine(string.Join(',', new[] { b.Reference, b.Guest, b.Space, b.Date.ToString("yyyy-MM-dd"), b.Start?.ToString("HH:mm") ?? "Full day", b.End?.ToString("HH:mm") ?? "", b.StatusLabel, b.PaymentLabel, b.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) }.Select(Cell)));
            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", "NEXUS-workspace-bookings.csv");
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    private static string Cell(string value)
    {
        if ("=+-@".Contains(value.TrimStart().FirstOrDefault()) || value.StartsWith('\t') || value.StartsWith('\r'))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private IActionResult Unavailable(Exception ex, bool partial = false)
    {
        logger.LogWarning(ex, "Owner bookings unavailable.");
        Response.StatusCode = 503;
        return partial ? PartialView("_Details", new OwnerBookingDetails { LoadError = "Bookings and service requests are temporarily unavailable. Please try again in a moment." }) : View("Index", new OwnerBookingsPage { LoadError = "Bookings and service requests are temporarily unavailable. Please try again in a moment." });
    }

    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
