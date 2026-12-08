using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeetingsController(CompanyMeetingsPageService pages, ILogger<MeetingsController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private bool Partial => Request.Headers["X-Nexus-Partial"] == "company-meetings";
    [HttpGet]
    public async Task<IActionResult> Index(CompanyMeetingsQuery filter, CancellationToken ct)
    {
        try
        {
            var page = await pages.ListAsync(Actor, Stamp, filter, ct);
            return page is null ? NotFound() : View(page);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }
    [HttpGet]
    public async Task<IActionResult> New(CancellationToken ct)
    {
        try
        {
            var page = await pages.NewAsync(Actor, Stamp, ct);
            if (page is null) return Forbid();
            return Partial ? PartialView("_Form", page) : View(page);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, string kind = "team", CancellationToken ct = default)
    {
        try
        {
            var page = await pages.DetailsAsync(Actor, Stamp, id, kind, ct);
            if (page is null) return NotFound();
            return Partial ? PartialView("_Details", page) : View(page);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-meetings"), RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 32)]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] MeetingEdit form, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid) return await FormError(form, "Check the meeting title, date, time and attendee addresses.", 422, ct);
            var id = await pages.CreateAsync(Actor, Stamp, form, ct);
            TempData["CompanyMeetingsMessage"] = "Meeting saved. Copy the invitation to share it with your team.";
            if (Partial) return Json(new
            {
                redirect = Url.Action(nameof(Details), new
                {
                    id,
                    kind = "team"
                })
            });
            return RedirectToAction(nameof(Details), new
            {
                id,
                kind = "team"
            });
        }
        catch (ValidationException)
        {
            return await FormError(form, "Check the meeting title, date, time and attendee addresses.", 422, ct);
        }
        catch (BookingRuleException ex)
        {
            return await FormError(form, ex.Message, 422, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await FormError(form, "This meeting form expired or changed. Open a new form and check your meetings before submitting again.", 409, ct);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Meeting creation result could not be confirmed.");
            return await FormError(form, "We could not confirm the result. Check your meetings before retrying this form.", 503, ct);
        }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-meetings"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Cancel(ConfirmMeetingCancel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            var changed = await pages.CancelAsync(Actor, Stamp, form, ct);
            TempData["CompanyMeetingsMessage"] = changed ? "Meeting cancelled in NEXUS. Tell anyone who received an external invitation." : "This meeting was already cancelled.";
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["CompanyMeetingsError"] = "This meeting changed or the confirmation expired. Review the latest details.";
        }
        catch (BookingRuleException ex)
        {
            TempData["CompanyMeetingsError"] = ex.Message;
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Meeting cancellation result could not be confirmed.");
            TempData["CompanyMeetingsError"] = "We could not confirm the result. Reload your meetings before trying again.";
        }
        return RedirectToAction(nameof(Details), new
        {
            id = form.Id,
            kind = "team"
        });
    }
    [HttpGet]
    public async Task<IActionResult> Join(int id, string kind = "team", CancellationToken ct = default)
    {
        try
        {
            var url = await pages.JoinUrlAsync(Actor, Stamp, id, kind, ct);
            if (url is null)
            {
                TempData["CompanyMeetingsError"] = "Meeting access is unavailable. Check the scheduled window, confirmation, payment and booking account.";
                return RedirectToAction(nameof(Index));
            }
            Response.Headers["Referrer-Policy"] = "no-referrer";
            return Redirect(url);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }
    [HttpGet, EnableRateLimiting("member-booking-export")]
    public async Task<IActionResult> Calendar(int id, string kind = "team", CancellationToken ct = default)
    {
        try
        {
            var page = await pages.DetailsAsync(Actor, Stamp, id, kind, ct);
            if (page?.Selected is not
                {
                }
            m || !m.CanCalendar(Actor)) return NotFound();
            // Calendar links return through NEXUS authorization, with no room codes or guest emails.
            var join = Url.Action(nameof(Join), "Meetings", new
            {
                area = "Companies",
                id,
                kind
            })!;
            string Date(DateTime d) => d.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
            var lines = new[] {
 "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//NEXUS//Company Meetings//EN", "CALSCALE:GREGORIAN", "BEGIN:VEVENT", $"UID:nexus-{kind}-{id}@nexus.local", "DTSTAMP:" + Date(DateTime.UtcNow), "DTSTART:" + Date(m.StartUtc), "DTEND:" + Date(m.EndUtc), "SUMMARY:" + Escape(m.Title), "DESCRIPTION:" + Escape((m.Agenda ?? "") + "\nOpen NEXUS and use Video meetings to join: " + join), "END:VEVENT", "END:VCALENDAR" };
            return File(Encoding.UTF8.GetBytes(string.Join("\r\n", lines.Select(Fold)) + "\r\n"), "text/calendar; charset=utf-8", $"NEXUS-{kind}-{id}.ics");
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }
    private async Task<IActionResult> FormError(MeetingEdit form, string error, int status, CancellationToken ct)
    {
        CompanyMeetingsPage? page;
        try
        {
            page = await pages.ListAsync(Actor, Stamp, new(), ct);
            if (page?.Account.CanBook != true) return Forbid();
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            page = new();
        }
        page.Form = form;
        page.Error = error;
        Response.StatusCode = status;
        return Partial ? PartialView("_Form", page) : View("New", page);
    }
    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Company meetings unavailable.");
        Response.StatusCode = 503;
        var page = new CompanyMeetingsPage
        {
            Error = "Your meetings are temporarily unavailable. Please try again."
        };
        return Partial ? PartialView("_Details", page) : View("Index", page);
    }
    private static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\\n").Replace(",", "\\,").Replace(";", "\\;");
    private static string Fold(string text)
    {
        var sb = new StringBuilder();
        var bytes = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var value = rune.ToString();
            var size = Encoding.UTF8.GetByteCount(value);
            if (bytes + size > 75)
            {
                sb.Append("\r\n ");
                bytes = 1;
            }
            sb.Append(value);
            bytes += size;
        }
        return sb.ToString();
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
