using System.Security.Claims;
using ClosedXML.Excel;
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
    public async Task<IActionResult> Details(int id, string kind = "booking", string? intent = null, bool partial = false, bool quick = false, CancellationToken ct = default)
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

            page.ReturnToList = quick;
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

        if (form.Kind == "booking" && form.Action == "approve" && !form.ReturnToList)
            return RedirectToAction(nameof(Details), new { id = form.Id });

        return RedirectToAction(nameof(Index), new { tab = form.Kind == "service" ? "services" : "bookings" });
    }

    [HttpGet, EnableRateLimiting("owner-booking-export")]
    public async Task<IActionResult> Export(OwnerBookingsQuery query, CancellationToken ct)
    {
        try
        {
            var rows = await bookings.ExportAsync(UserId, query, ct);
            using var book = new XLWorkbook();
            var sheet = book.Worksheets.Add("Reservations");
            sheet.Style.Font.FontName = "Aptos";
            sheet.Style.Font.FontSize = 11;
            var title = sheet.Range("A1:I1").Merge();
            sheet.Cell("A1").Value = "NEXUS | Workspace reservations";
            title.Style.Fill.BackgroundColor = XLColor.FromHtml("#29204F");
            title.Style.Font.FontColor = XLColor.White;
            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 17;
            sheet.Row(1).Height = 32;
            sheet.Range("A2:I2").Merge();
            sheet.Cell("A2").Value = $"Filtered reservations: {rows.Count} | All times in Amman | JOD";
            sheet.Row(2).Height = 24;
            string[] headings = ["Reference","Guest","Workspace","Date","Start","End","Status","Payment","Booking total (JOD)"];
            for (int col = 1; col <= headings.Length; col++) sheet.Cell(4,col).Value = headings[col-1];
            var header = sheet.Range("A4:I4");
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#EDE9F8");
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.FromHtml("#29204F");
            sheet.Row(4).Height = 26;
            int row = 5;
            foreach (var b in rows)
            {
                sheet.Cell(row,1).SetValue(b.Reference);
                sheet.Cell(row,2).SetValue(b.Guest);
                sheet.Cell(row,3).SetValue(b.Space);
                sheet.Cell(row,4).Value = b.Date.ToDateTime(TimeOnly.MinValue);
                sheet.Cell(row,5).SetValue(b.Start?.ToString("HH:mm") ?? "Full day");
                sheet.Cell(row,6).SetValue(b.End?.ToString("HH:mm") ?? "");
                sheet.Cell(row,7).SetValue(b.StatusLabel);
                sheet.Cell(row,8).SetValue(b.PaymentLabel);
                sheet.Cell(row,9).Value = b.Total;
                if (row % 2 == 0) sheet.Range(row,1,row,9).Style.Fill.BackgroundColor = XLColor.FromHtml("#F6F4FA");
                sheet.Row(row++).Height = 23;
            }
            sheet.Range(5,4,Math.Max(5,row-1),4).Style.DateFormat.Format = "dd mmm yyyy";
            sheet.Range(5,9,Math.Max(5,row-1),9).Style.NumberFormat.Format = "#,##0.00";
            double[] widths = [17,27,32,19,14,14,26,24,25];
            for (int i=1;i<=widths.Length;i++) sheet.Column(i).Width = widths[i-1];
            sheet.Range(4,1,Math.Max(4,row-1),9).SetAutoFilter();
            sheet.SheetView.FreezeRows(4);
            using var output = new MemoryStream();
            NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusWorkbookBrand.Apply(book);
            book.SaveAs(output);
            return File(output.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "NEXUS-workspace-bookings.xlsx");
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    private IActionResult Unavailable(Exception ex, bool partial = false)
    {
        logger.LogWarning(ex, "Owner bookings unavailable.");
        Response.StatusCode = 503;
        return partial ? PartialView("_Details", new OwnerBookingDetails { LoadError = "Bookings and service requests are temporarily unavailable. Please try again in a moment." }) : View("Index", new OwnerBookingsPage { LoadError = "Bookings and service requests are temporarily unavailable. Please try again in a moment." });
    }

    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
