using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles = "user")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(MemberBookingsService pages, IBookingWorkflowService bookings, ConsultationWorkflowService sessions,
    IUserProfileService profiles, NexusDbContext db, SimulatedPaymentService payments, PayPalOptions paypalOptions, LoyaltyService loyalty, DeskServiceRequestService deskServices, ILogger<BookingsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(MemberBookingsQuery query, CancellationToken ct)
    {
        try
        {
            var page = await pages.ListAsync(UserId, query, ct);
            page.Profile = await profiles.GetProfileAsync(UserId, ct);
            if (page.Items.Any(item => item.Kind == "spaces" && !item.CompanyBooking && item.Status == "confirmed" && item.PaymentStatus == "paid"))
            {
                try
                {
                    var active = (await deskServices.MemberChoicesAsync(UserId, ct)).Select(choice => choice.BookingId).ToHashSet();
                    foreach (var item in page.Items.Where(item => item.Kind == "spaces" && !item.CompanyBooking))
                        item.CanRequestDeskAssistance = active.Contains(item.Id);
                }
                catch (Exception ex) when (IsDatabaseError(ex)) { logger.LogWarning(ex, "Could not load desk assistance eligibility for the booking list."); }
            }
            return View(page);
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, string kind = "spaces", string? intent = null, bool wallet = false, CancellationToken ct = default)
    {
        try
        {
            var page = await pages.DetailsAsync(UserId, Stamp, id, kind, intent, ct);
            if (page is null) return Missing();
            if (intent == "pay" && !wallet && page.Item?.CanPay == true && (payments.Enabled || paypalOptions.Enabled))
                return RedirectToAction("AddFunds", "Wallet", new { area = "Users", reservationId = id, kind });
            page.Profile = await profiles.GetProfileAsync(UserId, ct);
            if (Request.Query["download"] == "pdf")
            {
                if (page.Item is not { } item || item.CompanyBooking) return NotFound();
                var heading = item.HasRefundOutcome ? "Reservation refund statement" : item.PaymentStatus is "paid" or "refunded" ? "Reservation invoice" : item.CanPay ? "Reservation payment summary" : "Reservation details";
                var facts = new List<(string Label,string Value)> {
                    ("Reservation",item.Reference),
                    ("Service",item.Name),
                    ("Visit date",item.Date.ToString("yyyy-MM-dd")),
                    ("Booking status",item.StatusLabel)
                };
                if(item.StartTime.HasValue) facts.Add(("Start (Amman)",item.StartTime.Value.ToString("HH:mm")+(item.EndTime.HasValue?" - "+item.EndTime.Value.ToString("HH:mm"):"")));
                if(item.ReviewBy.HasValue && item.Status is "pending" or "requested") facts.Add(("Review deadline (Amman)",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(item.ReviewBy)));
                if(item.CanPay && item.PayBy.HasValue) facts.Add(("Payment deadline (Amman)",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(item.PayBy)));
                if(page.Units.Count>0) facts.Add(("Reserved units",string.Join(", ",page.Units)));
                if(page.Services.Count>0) facts.Add(("Add-ons",string.Join(", ",page.Services)));
                if(item.PaidAt.HasValue) facts.Add(("Paid on",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(item.PaidAt)));
                if (item.HasRefundOutcome)
                {
                    facts.Add(("Original paid total", NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Money(item.Total)));
                    facts.Add(("Retained fee", NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Money(item.Penalty)));
                    facts.Add(("Returned to wallet (ledger)", NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Money(item.RecordedWalletRefund)));
                }
                var charges = new List<(string Label,decimal Amount)>{("Base price",item.BaseFee),("Service fee",item.ServiceFee)};
                if(item.Kind=="spaces") charges.Add(("Add-ons",item.AddonsFee));
                if(item.Discount>0) charges.Add(("Discount",-item.Discount));
                if (item.HasRefundOutcome && item.RecordedWalletRefund > 0)
                    charges.Add(("Wallet refund", -item.RecordedWalletRefund));
                var note = item.HasRefundOutcome && !item.RefundMatchesRecord
                    ? "The recorded wallet refund does not match the saved cancellation amount. Contact support. No unrecorded refund is assumed."
                    : "Generated from the NEXUS reservation record. Payment status reflects the saved account record, not independent proof of a bank transfer.";
                var bytes=NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create(heading,item.Reference,page.Profile?.Name??"NEXUS member",item.PaymentLabel,facts,charges,item.HasRefundOutcome ? item.NetRecordedPayment : item.Total,"JOD",note,
                    totalLabel:item.HasRefundOutcome ? (item.RefundMatchesRecord ? "NET RETAINED" : "NET RECORDED") : "TOTAL");
                return File(bytes,"application/pdf",$"NEXUS-Reservation-{item.Reference}.pdf");
            }
            // Ownership was already verified by DetailsAsync. Keep assistance independent
            // of the booking/payment record and query the very same server eligibility path
            // used by CreateAsync, scoped to this one personal workspace reservation.
            if (page.Item is { Kind: "spaces", CompanyBooking: false } workspace)
            {
                try
                {
                    var choices = await deskServices.MemberChoicesAsync(UserId, ct, workspace.Id);
                    workspace.CanRequestDeskAssistance = choices.Count > 0;
                    var history = await deskServices.GetMineAsync(UserId, ct, true, workspace.Id);
                    IReadOnlyList<DeskCatalogItem> catalog = choices.Count > 0 ? await deskServices.CatalogAsync(ct) : [];
                    page.DeskAssistance = new MemberDeskServicesPage(choices, catalog, history);
                }
                catch (Exception ex) when (IsDatabaseError(ex))
                {
                    logger.LogWarning(ex, "Could not load the booking assistance panel.");
                    page.DeskAssistance = new MemberDeskServicesPage([], [], [], "Assistance is temporarily unavailable. Refresh to try again.");
                }
            }
            return View(page);
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-booking-actions"), RequestSizeLimit(8 * 1024)]
    public Task<IActionResult> Cancel(ConfirmMemberBookingAction request, CancellationToken ct) => ConfirmAsync(request, "cancel", ct);

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-booking-actions"), RequestSizeLimit(8 * 1024)]
    public async Task<IActionResult> RecoverNoShow(int id, DateOnly? date, TimeOnly? start, CancellationToken ct)
    {
        if (id < 1 || !ModelState.IsValid || !date.HasValue) return BadRequest();
        try
        {
            if (!await bookings.RecoverNoShowAsync(id, UserId, Stamp, date.Value, start, ct)) return Missing();
            TempData["BookingMessage"] = "Replacement booking confirmed. No additional payment was taken.";
        }
        catch (BookingRuleException ex) { TempData["BookingError"] = ex.Message; }
        catch (Exception ex) when (IsDatabaseError(ex))
        {
            logger.LogWarning(ex, "A no-show recovery change could not be confirmed.");
            TempData["BookingError"] = "The replacement could not be confirmed. Check the latest booking before retrying.";
        }
        return RedirectToAction(nameof(Details), new { id, kind = "spaces" });
    }

    [HttpGet, EnableRateLimiting("member-saved")]
    public async Task<IActionResult> UseCoupon(int id, int page = 1, CancellationToken ct = default)
    {
        try
        {
            var entry = await ReadCouponAsync(id, ct);
            if (entry is null) return NotFound();
            var result = new MemberCouponUsePage
            {
                Profile = await profiles.GetProfileAsync(UserId, ct), Title = "Use a coupon",
                Subtitle = "Choose a reservation and preview your wallet total.",
                CouponId = id, CouponTitle = entry.Offer.Title, MinSpend = entry.Offer.MinSpend,
                BookingType = entry.Offer.AppliesTo == "space" ? "Workspace bookings" :
                    entry.Offer.AppliesTo == "consultation" ? "Expert sessions" : "Workspaces and expert sessions",
                Page = Math.Clamp(page, 1, 10000)
            };
            if (!CouponAvailable(entry))
            {
                result.CouponNotice = "This coupon is no longer available. Check My coupons for other codes.";
                return View(result);
            }
            var candidatePage = await pages.CouponCandidatesAsync(UserId, entry.Offer, result.Page, ct);
            result.CanGoNext = candidatePage.HasMore;
            var choices = new List<MemberCouponBookingChoice>();
            foreach (var item in candidatePage.Items.Where(b => b.CanPay))
            {
                try
                {
                    var discount = await QuoteCouponAsync(item, entry.Coupon.Code, ct);
                    choices.Add(new(item, discount));
                }
                catch (LoyaltyRuleException) { /* Ineligible reservations don't get a pay link. */ }
            }
            result.Choices = choices;
            return View(result);
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    private Task<CouponAndOffer?> ReadCouponAsync(int id, CancellationToken ct) =>
        (from coupon in db.Coupons.AsNoTracking()
         join offer in db.Offers.AsNoTracking() on coupon.OfferId equals offer.Id
         where coupon.Id == id && coupon.UserId == UserId
         select new CouponAndOffer(coupon, offer)).SingleOrDefaultAsync(ct);

    private static bool CouponAvailable(CouponAndOffer entry)
    {
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        return entry.Coupon.Status == "unused" && entry.Offer.IsActive &&
            !(entry.Coupon.ExpiresAt < today) && !(entry.Offer.ExpiresAt < today);
    }

    private async Task<OfferValidationResponse> QuoteCouponAsync(MemberBookingItem item, string value, CancellationToken ct)
    {
        if (value.Length is < 1 or > 30 || !Regex.IsMatch(value, "^[A-Za-z0-9-]+$"))
            throw new LoyaltyRuleException("Enter a valid discount code.");
        var offer = await loyalty.ValidateCodeAsync(UserId, new() { Code = value, Amount = item.Total,
            Kind = item.Kind == "spaces" ? "space" : "consultation", SpaceId = item.SpaceId, ExpertId = item.ExpertId }, ct);
        if (offer.ProviderType == "owner" && offer.Discount > Math.Max(0, item.BaseFee + item.AddonsFee - item.Commission))
            throw new LoyaltyRuleException("This provider discount is not available for this reservation.");
        return offer;
    }

    private sealed record CouponAndOffer(Coupon Coupon, Offer Offer);


    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-booking-actions"), RequestSizeLimit(8 * 1024)]
    public async Task<IActionResult> PreviewCoupon(int id, string kind, string? code, int? couponId, CancellationToken ct)
    {
        try
        {
            var page = await pages.DetailsAsync(UserId, Stamp, id, kind, "pay", ct);
            if (page?.Item is null) return Missing();
            page.Profile = await profiles.GetProfileAsync(UserId, ct);
            if (page.Intent != "pay") return View("Details", page);
            try
            {
                var value = code?.Trim() ?? "";
                if (couponId is int selectedId)
                {
                    var entry = await ReadCouponAsync(selectedId, ct);
                    if (entry is null || !CouponAvailable(entry))
                        throw new LoyaltyRuleException("This coupon is no longer available. Check My coupons for other codes.");
                    value = entry.Coupon.Code;
                }
                var offer = await QuoteCouponAsync(page.Item, value, ct);
                pages.ApplyCouponReview(page, UserId, Stamp, offer);
            }
            catch (LoyaltyRuleException ex)
            {
                page.CouponError = ex.Message;
                page.ReviewToken = null;
            }
            return View("Details", page);
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }


    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-booking-actions"), RequestSizeLimit(8 * 1024)]
    public Task<IActionResult> Pay(ConfirmMemberBookingAction request, CancellationToken ct) => ConfirmAsync(request, "pay", ct);

    private async Task<IActionResult> ConfirmAsync(ConfirmMemberBookingAction request, string action, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Missing(StatusCodes.Status400BadRequest);
        try
        {
            var review = pages.ReadReview(request, UserId, Stamp, action);
            // Recheck ownership, company billing and action availability against SQL, never against hidden inputs.
            var current = await pages.DetailsAsync(UserId, Stamp, request.Id, request.Kind, null, ct);
            if (current?.Item is null) return Missing();
            if (action == "cancel" ? !current.Item.CanCancel : !current.Item.CanPay)
                throw new DbUpdateConcurrencyException();
            bool changed;
            if (action == "cancel") changed = request.Kind == "spaces"
                ? await bookings.CancelAsync(request.Id, UserId, false, false, ct, review)
                : await sessions.CancelAsync(request.Id, UserId, "user", ct, review);
            else changed = request.Kind == "spaces"
                ? await bookings.PayFromWalletAsync(request.Id, UserId, ct, couponCode: review.ExpectedOffer?.Code, review: review) is not null
                : await sessions.PayAsync(request.Id, UserId, ct, couponCode: review.ExpectedOffer?.Code, review: review) is not null;
            if (!changed) throw new DbUpdateConcurrencyException();
            TempData["BookingMessage"] = action == "cancel" ? "Your reservation was cancelled. Any eligible refund has been returned to your wallet." : "Payment received. Your reservation is confirmed.";
        }
        catch (DbUpdateConcurrencyException)
        { TempData["BookingError"] = "This booking changed or the confirmation expired. Review the latest details before confirming again."; }
        catch (LoyaltyRuleException ex) { TempData["BookingError"] = ex.Message; }
        catch (BookingRuleException ex) { TempData["BookingError"] = ex.Message; }
        catch (InvalidOperationException ex) when (request.Kind == "sessions" && !IsDatabaseError(ex))
        {
            if (ex.Message is "There is not enough money in the wallet." or "This session has already started. Payment is no longer available." or "This session has already started. Contact support if you need help.")
                TempData["BookingError"] = ex.Message;
            else { logger.LogWarning(ex, "The expert session action was not available."); TempData["BookingError"] = "This action is no longer available. Check the latest booking details below."; }
        }
        catch (Exception ex) when (IsDatabaseError(ex))
        {
            logger.LogWarning(ex, "A member booking action could not be completed.");
            TempData["BookingError"] = "We couldn't confirm the result. Reload the latest details before trying again.";
        }
        return RedirectToAction(nameof(Details), new { id = request.Id, kind = request.Kind });
    }

    [HttpGet, EnableRateLimiting("member-booking-export")]
    public async Task<IActionResult> ExportExcel(MemberBookingsQuery query, CancellationToken ct)
    {
        try
        {
            var rows = await pages.ExportAsync(UserId, query, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(MemberBookingsWorkbook.Build(rows, query),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"NEXUS-{(query.Tab == "spaces" ? "workspace-bookings" : "expert-sessions")}-{BookingTime.JordanNow:yyyy-MM-dd}.xlsx");
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet, EnableRateLimiting("member-booking-export")]
    public async Task<IActionResult> Export(MemberBookingsQuery query, CancellationToken ct)
    {
        try
        {
            var rows = await pages.ExportAsync(UserId, query, ct);
            var csv = new StringBuilder("Reference,Name,Location,Date,Time,Status,Payment,Total JOD\r\n");
            foreach (var row in rows)
                csv.AppendLine(string.Join(',', new[] { row.Reference, row.Name, row.Location, row.Date.ToString("yyyy-MM-dd"), row.StartTime?.ToString("HH:mm") ?? "Full day", row.StatusLabel, row.PaymentLabel, MemberBookingItem.Money(row.Total) }.Select(CsvCell)));
            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", "NEXUS-my-bookings.csv");
        }
        catch (Exception ex) when (IsDatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> Join(int id, CancellationToken ct)
    {
        var page = await pages.DetailsAsync(UserId, Stamp, id, "sessions", null, ct);
        if (page?.Item is null) return Missing();
        if (!page.Item.CanJoin) return RedirectToAction(nameof(Details), new { id, kind = "sessions" });
        var code = await db.Consultations.AsNoTracking().Where(x => x.Id == id && x.UserId == UserId && x.Status == "confirmed" && x.PaymentStatus == "paid")
            .Select(x => x.MeetingRoomCode).SingleOrDefaultAsync(ct);
        if (code is null || !Regex.IsMatch(code, "^nexus-session-[a-zA-Z0-9-]{20,40}$"))
        {
            TempData["BookingError"] = "The meeting link is unavailable. Please contact support.";
            return RedirectToAction(nameof(Details), new { id, kind = "sessions" });
        }
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return Redirect("https://meet.jit.si/" + code);
    }

    private static string CsvCell(string value)
    {
        // Spreadsheet programs must treat user-entered names as text, never as formulas.
        if ("=+-@".Contains(value.TrimStart().FirstOrDefault()) || value.StartsWith('\t') || value.StartsWith('\r')) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
    private IActionResult Missing(int status = StatusCodes.Status404NotFound)
    {
        Response.StatusCode = status;
        return View("Unavailable", new MemberBookingsPage { Title = "Reservation unavailable", LoadError = "We couldn't find this reservation in your account. Return to My bookings to see your latest reservations." });
    }
    private IActionResult Unavailable(Exception ex)
    {
        logger.LogError(ex, "Member bookings could not be loaded.");
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return View("Unavailable", new MemberBookingsPage { LoadError = "We can't load your bookings right now. Please try again in a moment." });
    }
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static bool IsDatabaseError(Exception exception) => exception is SqlException or DbUpdateException || exception.GetBaseException() is SqlException;
    private string Stamp => User.FindFirstValue("nexus_security_stamp")!;
}
