using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MessagesController(MemberMessagesService messages, IUserProfileService profiles, ILogger<MessagesController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? t, string? q, bool unread = false, int page = 1, int? before = null, int? booking = null, CancellationToken ct = default)
    {
        try
        {
            return await RenderAsync(t, q, unread, page, before, ct, booking);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-message-send"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Send(MemberSendMessage form, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid)
                return await InvalidAsync(form.ThreadId, "Write a message between 1 and 2,000 characters, then try again.", ct, form);
            if (!await messages.SendAsync(UserId, form, ct, "company", Stamp))
                return NotFound();
            return RedirectToAction(nameof(Index), new { t = form.ThreadId });
        }
        catch (MemberMessageException ex)
        {
            return await InvalidAsync(form.ThreadId, ex.Message, ct, form);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-message-start"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Start(MemberStartMessage form, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid)
                return await InvalidAsync(null, "Choose a contact, a subject and a message before sending.", ct, start: form);
            var threadId = await messages.StartAsync(UserId, form, ct, "company", Stamp);
            return RedirectToAction(nameof(Index), new { t = threadId });
        }
        catch (MemberMessageException ex)
        {
            return await InvalidAsync(null, ex.Message, ct, start: form);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-message-read"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Read(int threadId, int lastMessageId, CancellationToken ct)
    {
        try
        {
            if (!await messages.MarkReadAsync(UserId, threadId, lastMessageId, ct, "company", Stamp))
                return NotFound();
            if (Request.Headers["X-Nexus-Partial"] == "read")
                return NoContent();
            return RedirectToAction(nameof(Index), new { t = threadId });
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    private async Task<IActionResult> RenderAsync(int? t, string? q, bool unread, int page, int? before, CancellationToken ct, int? booking)
    {
        var model = await messages.LoadAsync(UserId, t, q, unread, page, before, ct, "company");
        if (model is null)
            return NotFound();
        model.Profile = await profiles.GetProfileAsync(UserId, ct);
        if (booking.HasValue && model.CanSend)
        {
            var contact = model.Contacts.FirstOrDefault(item => item.Key == "spaces:" + booking.Value);
            if (contact is null)
                return NotFound();
            if (!model.Contacts.Any(c => c.Key == contact.Key))
                model.Contacts.Insert(0, contact);
            model.StartForm.Contact = contact.Key;
            model.StartForm.Subject = "Booking B-" + booking.Value;
            model.OpenStart = true;
        }

        return View("Index", model);
    }

    private async Task<IActionResult> InvalidAsync(int? t, string error, CancellationToken ct, MemberSendMessage? send = null, MemberStartMessage? start = null)
    {
        try
        {
            var model = await messages.LoadAsync(UserId, t, null, false, 1, null, ct, "company");
            if (model is null)
                return NotFound();
            model.Profile = await profiles.GetProfileAsync(UserId, ct);
            model.Error = error;
            if (send is not null)
            {
                model.Draft = send.Body ?? "";
                model.SendRequestId = send.RequestId == Guid.Empty ? Guid.NewGuid() : send.RequestId;
            }

            if (start is not null)
            {
                model.StartForm = start;
                model.OpenStart = true;
                if (start.RequestId == Guid.Empty)
                    start.RequestId = Guid.NewGuid();
            }

            Response.StatusCode = 422;
            return View("Index", model);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            return Unavailable(ex);
        }
    }

    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Company inbox could not be loaded or changed.");
        Response.StatusCode = 503;
        return View("Index", new MemberMessagesPage { PortalRole = "company", CanSend = false, LoadError = "Messages are temporarily unavailable. Refresh to check delivery before sending again." });
    }

    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
