using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SupportController(NexusDbContext db, SupportTicketManagementService support, ILogger<SupportController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private Task<bool> Allowed(CancellationToken ct) => db.Users.AsNoTracking()
        .AnyAsync(user => user.Id == Actor && user.Role == "admin" && user.Status == "active" && user.SecurityStamp == Stamp, ct);

    [HttpGet]
    public async Task<IActionResult> Index(string? status, int page = 1, int? request = null, CancellationToken ct = default)
    {
        try
        {
            if (!await Allowed(ct)) return Forbid();
            return View(await Load(status, page, request, ct));
        }
        catch (Exception ex) when (DatabaseIssue(ex)) { return Unavailable(ex); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-management"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Respond(int id, string? filter, int page, RespondSupportTicketRequest form, CancellationToken ct)
    {
        try
        {
            if (!await Allowed(ct)) return Forbid();
            if (id < 1) return NotFound();
            if (!ModelState.IsValid || (form.Status == "answered" && string.IsNullOrWhiteSpace(form.Reply)))
            {
                var invalid = await Load(filter, page, id, ct);
                if (invalid.Selected is null) return NotFound();
                Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
                invalid.Error = "Write a reply of up to 2,000 characters before sending it.";
                invalid.Draft = form.Reply;
                return View("Index", invalid);
            }
            if (!await support.RespondAsync(id, Actor, form, ct)) return NotFound();
            TempData["AdminSupportNotice"] = form.Status == "closed" ? "Support request closed." : "Reply saved. The requester can see it in NEXUS.";
            return RedirectToAction(nameof(Index), "Support", new { status = "all", request = id }, "support-detail");
        }
        catch (InvalidOperationException ex) when (!DatabaseIssue(ex))
        {
            var conflict = await Load(filter, page, id, ct);
            Response.StatusCode = StatusCodes.Status409Conflict;
            conflict.Error = "This request changed. Check its current status before trying again.";
            return View("Index", conflict);
        }
        catch (Exception ex) when (DatabaseIssue(ex)) { return Unavailable(ex); }
    }

    private async Task<AdminSupportPage> Load(string? status, int page, int? request, CancellationToken ct)
    {
        const int pageSize = 12;
        var tab = status is "all" or "open" or "answered" or "closed" ? status : "open";
        var rows = from ticket in db.SupportTickets.AsNoTracking()
                   join owner in db.Users.AsNoTracking() on ticket.UserId equals owner.Id
                   select new { ticket.Id, ticket.Subject, ticket.Category, ticket.Status,
                       owner.Name, owner.Role, ticket.CreatedAt, ticket.Message, ticket.Reply };
        var counts = await db.SupportTickets.AsNoTracking().GroupBy(t => t.Status)
            .Select(g => new { Key = g.Key, Count = g.Count() }).ToDictionaryAsync(a => a.Key, a => a.Count, ct);
        var displayed = tab == "all" ? rows : rows.Where(row => row.Status == tab);
        var total = tab == "all" ? counts.Values.Sum() : counts.GetValueOrDefault(tab);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        return new()
        {
            Status = tab, Page = page, Pages = pages, Counts = counts,
            Rows = await displayed.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(row => new AdminSupportRow(row.Id, row.Subject, row.Category, row.Status, row.Name, row.Role, row.CreatedAt, "", null)).ToListAsync(ct),
            Selected = request > 0 ? await rows.Where(row => row.Id == request)
                .Select(row => new AdminSupportRow(row.Id, row.Subject, row.Category, row.Status, row.Name, row.Role, row.CreatedAt, row.Message, row.Reply)).SingleOrDefaultAsync(ct) : null
        };
    }

    private static bool DatabaseIssue(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Admin support unavailable.");
        Response.StatusCode = 503;
        return View("Index", new AdminSupportPage { Error = "Support is temporarily unavailable. Reload to try again." });
    }
}