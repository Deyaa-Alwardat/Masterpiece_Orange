using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace NEXUS_Masterpiece_Orange.Areas.Payments.Controllers;
[ApiController,Authorize(Roles = "company"),Area("Payments"),Route("api/v1/company/invoices")]
public sealed class CompanyInvoicesApiController:ControllerBase
{
 [HttpGet] public IActionResult Mine()=>UseInvoices();
 [HttpPost("{invoiceId:int}/transfers")] public IActionResult SubmitTransfer(int invoiceId)=>UseInvoices();
 private IActionResult UseInvoices()=>Conflict(new{error="Use /Companies/Organisation/Invoices to review invoices and submit protected references."});
}
