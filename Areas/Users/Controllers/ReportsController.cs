using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles="user"), ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ReportsController(MemberReportsService reports,ILogger<ReportsController> logger):Controller
{
    [HttpGet]
    public Task<IActionResult> Index(int days=30,string kind="all",string payment="all",CancellationToken ct=default,int page=1) => Show(days,kind,payment,false,ct,page);
    [HttpGet,EnableRateLimiting("member-booking-export")]
    public Task<IActionResult> Excel(int days=30,string kind="all",string payment="all",CancellationToken ct=default) => Show(days,kind,payment,true,ct);

    private async Task<IActionResult> Show(int days,string kind,string payment,bool excel,CancellationToken ct,int page=1)
    {
        if(!ModelState.IsValid || days is not (7 or 30 or 90 or 365)||kind is not ("all" or "spaces" or "sessions")||payment is not ("all" or "paid" or "unpaid"))return BadRequest();
        if(!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id))return Forbid();
        try
        {
            var report=await reports.LoadAsync(id,User.FindFirstValue("nexus_security_stamp")??"",days,kind,payment,DateTime.UtcNow,excel,ct,page);
            if(!excel) return View("Index",report);
            var rows=report.Rows.Select(r=>new BuyerReportLine(r.Reference,r.Kind,r.Date,r.Name,r.StatusLabel,r.PaymentLabel,r.Total)).ToArray();
            Response.Headers["X-Content-Type-Options"]="nosniff";
            return File(BuyerReportWorkbook.Build("NEXUS | My booking report",report.From,report.Through,report.Breakdown,rows,false,report.Truncated),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"NEXUS-Member-Report-{report.Through:yyyy-MM-dd}.xlsx");
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex) when(ex is SqlException or DbUpdateException){logger.LogWarning(ex,"Member report temporarily unavailable.");return StatusCode(503);}
    }
}

