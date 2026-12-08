using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NEXUS_Masterpiece_Orange.Areas.Messaging.Services;
using NEXUS_Masterpiece_Orange.Areas.Messaging.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Messaging.Controllers;

[ApiController]
[Area("Messaging")]
[Authorize]
[Route("api/v1/messages")]
public class MessagingApiController(MessagingService messaging) : ControllerBase
{
    [HttpGet("threads")]
    public async Task<ActionResult<IReadOnlyList<MessagingThreadResponse>>> Threads(CancellationToken ct) =>
        Ok(await messaging.GetThreadsAsync(CurrentUserId(), ct));

    [HttpPost("threads"), ValidateAntiForgeryToken]
    public async Task<ActionResult<StartedConversationResponse>> Start(StartConversationRequest request, CancellationToken ct)
    {
        if (NativeInbox()) return Conflict(new { error = "Use your platform inbox to send a protected message." });
        try
        {
            var thread = await messaging.StartAsync(CurrentUserId(), request, ct);
            return StatusCode(StatusCodes.Status201Created, thread);
        }
        catch (InvalidOperationException exception) { return BadRequest(new { error = exception.Message }); }
    }

    [HttpGet("threads/{threadId:int}/messages")]
    public async Task<IActionResult> Messages(int threadId, CancellationToken ct)
    {
        var messages = await messaging.GetMessagesAsync(threadId, CurrentUserId(), ct);
        return messages is null ? NotFound() : Ok(messages);
    }

    [HttpPost("threads/{threadId:int}/messages"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int threadId, SendMessageRequest request, CancellationToken ct)
    {
        if (NativeInbox()) return Conflict(new { error = "Use your platform inbox to send a protected message." });
        try
        {
            var sent = await messaging.SendAsync(threadId, CurrentUserId(), request.Body, ct);
            return sent ? StatusCode(StatusCodes.Status201Created) : NotFound();
        }
        catch (InvalidOperationException exception) { return BadRequest(new { error = exception.Message }); }
    }

    [HttpPost("threads/{threadId:int}/read"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int threadId, CancellationToken ct)
    {
        if (NativeInbox()) return Conflict(new { error = "Use your platform inbox to acknowledge displayed messages." });
        return await messaging.MarkReadAsync(threadId, CurrentUserId(), ct) ? NoContent() : NotFound();
    }
    private bool NativeInbox() => User.IsInRole("user") || User.IsInRole("expert") || User.IsInRole("owner");

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
