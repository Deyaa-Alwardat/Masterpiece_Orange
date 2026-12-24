using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;
[Area("Companies"),Authorize(Roles="company"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganisationController(CompanyOrganisationService pages,ILogger<OrganisationController> logger):Controller
{
    private int Actor=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp=>User.FindFirstValue("nexus_security_stamp")??"";
    [HttpGet] public Task<IActionResult> Team(int page=1,CancellationToken ct=default)=>Show(true,page,ct);
    [HttpGet] public Task<IActionResult> Invoices(int page=1,CancellationToken ct=default)=>Show(false,page,ct);
    private async Task<IActionResult> Show(bool team,int page,CancellationToken ct){try{var model=await pages.LoadAsync(Actor,Stamp,team,page,ct);return model is null?Forbid():View(team?"Team":"Invoices",model);}catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}}
    [HttpGet] public async Task<IActionResult> Invoice(int id, string? method, CancellationToken ct)
    {
        try
        {
            var model = await pages.InvoiceAsync(Actor, Stamp, id, ct);
            if (model is null) return NotFound();
            if (Request.Query["download"] == "pdf")
            {
                if (model.Invoice is not { } invoice || invoice.Status == "draft") return NotFound();
                var pdfStatus = invoice.Status == "paid" ? "Paid" :
                    model.Attempts.Any(p => p.Status == "pending") || model.PayPalInProgress ? "Payment under review" :
                    invoice.Status == "issued" ? "Unpaid - issued" :
                    invoice.Status == "overdue" ? "Unpaid - overdue" : CompanyDashboardPage.StatusLabel(invoice.Status);
                var facts = new List<(string Label,string Value)> {
                    ("Invoice number",invoice.InvoiceNumber),
                    ("Issued",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(invoice.IssuedAt)),
                    ("Invoice due date",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(invoice.DueAt)),
                    ("Billing period",invoice.PeriodStart.ToString("yyyy-MM-dd")+" to "+invoice.PeriodEnd.ToString("yyyy-MM-dd"))
                };
                if(invoice.PaidAt.HasValue) facts.Add(("Paid on",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(invoice.PaidAt)));
                if(model.PromotionDiscount>0) facts.Add(("Discount included",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Money(model.PromotionDiscount,invoice.Currency)));
                var charges = new List<(string Label, decimal Amount)>();
                var reservations = HttpContext.RequestServices.GetRequiredService<CompanyBookingsService>();
                foreach (var line in model.Lines)
                {
                    var kind = line.BookingId.HasValue ? "spaces" : "sessions";
                    var reservationId = line.BookingId ?? line.ConsultationId;
                    var detail = reservationId.HasValue ? await reservations.DetailsAsync(Actor, Stamp, reservationId.Value, kind, ct) : null;
                    if(detail?.Detail is not { } r)
                    {
                        charges.Add((line.Description,line.Amount));
                        continue;
                    }
                    facts.Add(("Reservation "+r.Reference, r.Name));
                    facts.Add(("Visit", r.Date.ToString("yyyy-MM-dd")+(r.Start.HasValue?" / "+r.Start.Value.ToString("HH:mm")+(r.End.HasValue?" - "+r.End.Value.ToString("HH:mm"):"")+" (Amman)":"")));
                    if(r.People.HasValue) facts.Add(("People",r.People.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    if(detail.Units.Count>0) facts.Add(("Reserved units",string.Join(", ",detail.Units)));
                    if(detail.Services.Count>0) facts.Add(("Add-ons",string.Join(", ",detail.Services)));
                    if(!r.PaymentStatus.Equals("paid",StringComparison.OrdinalIgnoreCase)&&r.PayBy.HasValue&&r.Status=="approved") facts.Add(("Payment deadline",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(r.PayBy)));
                    facts.Add(("Invoice line memo",line.Description));
                    // Only itemise current reservation charges if they still reconcile exactly with the immutable invoice line.
                    if(r.Total==line.Amount && r.Base+r.Fee+r.Addons-r.Discount==line.Amount)
                    {
                        var prefix=model.Lines.Count>1?r.Reference+" / ":"";
                        charges.Add((prefix+"Base price",r.Base));
                        charges.Add((prefix+"Service fee",r.Fee));
                        if(kind=="spaces") charges.Add((prefix+"Add-ons",r.Addons));
                        if(r.Discount>0) charges.Add((prefix+"Discount",-r.Discount));
                    }
                    else charges.Add((line.Description,line.Amount));
                }
                var bytes = NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create("Company invoice",invoice.InvoiceNumber,model.Account.CompanyName,pdfStatus,facts,charges,invoice.Total,invoice.Currency,"Generated from the NEXUS company invoice record. Payment status is based on the current saved invoice.");
                return File(bytes,"application/pdf",$"NEXUS-Company-Invoice-{invoice.Id}.pdf");
            }
            if ((method == "paypal" && model.PayPalSandboxReady) || (model.DemoPaymentsEnabled && method == "cliq"))
                ViewData["ReviewMethod"] = method;
            return View(model);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-settings"),RequestSizeLimit(8192)]
    public async Task<IActionResult> AddContact([Bind(Prefix="Contact")]CompanyContactDraft form,CancellationToken ct)
    {
        try{if(!ModelState.IsValid)throw new ValidationException("Check the contact name, email and job title.");await pages.AddContactAsync(Actor,Stamp,form,ct);TempData["OrganisationNotice"]="Team contact saved. No account or administrator permission was created.";}
        catch(UnauthorizedAccessException){return Forbid();}catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}catch(Exception ex)when(ex is ValidationException or InvalidOperationException){TempData["OrganisationError"]="The contact could not be saved. Check its details and existing team contacts.";}
        return RedirectToAction(nameof(Team));
    }
    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-settings"),RequestSizeLimit(4096)]
    public async Task<IActionResult> RemoveContact(int id,CancellationToken ct){try{if(!await pages.RemoveContactAsync(Actor,Stamp,id,ct))return NotFound();TempData["OrganisationNotice"]="Contact removed. Existing login accounts were not disabled.";}catch(UnauthorizedAccessException){return Forbid();}catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}return RedirectToAction(nameof(Team));}
    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("company-settings"),RequestSizeLimit(8192)]
    public async Task<IActionResult> Transfer(CompanyTransferDraft form,CancellationToken ct)
    {
        try{if(!ModelState.IsValid)throw new ValidationException();await pages.SubmitReferenceAsync(Actor,Stamp,form,ct);TempData["OrganisationNotice"]=form.DemoMethod is null?"Reference recorded for administrator review. The invoice is not marked paid yet.":"Test reference recorded for administrator review. No money was transferred.";}
        catch(UnauthorizedAccessException){return Forbid();}catch(DbUpdateConcurrencyException){TempData["OrganisationError"]="The invoice review changed or expired. Review the latest invoice before submitting again.";}catch(Exception ex)when(DatabaseError(ex)){return Unavailable(ex);}catch(Exception ex)when(ex is ValidationException or InvalidOperationException){TempData["OrganisationError"]="The reference could not be confirmed. Review the invoice, current payment attempts and reference before trying again.";}
        return RedirectToAction(nameof(Invoice),new{id=form.Id});
    }
    private IActionResult Unavailable(Exception ex){logger.LogWarning(ex,"Company administration unavailable.");Response.StatusCode=503;return View("Invoices",new CompanyOrganisationPage{Error="Company records are temporarily unavailable. Please try again."});}
    private static bool DatabaseError(Exception ex)=>ex is SqlException or DbUpdateException||ex.GetBaseException()is SqlException;
}
