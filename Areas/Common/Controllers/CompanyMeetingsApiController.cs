using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Controllers;

// Retire the legacy endpoints so room links cannot bypass MVC authorization.
[ApiController, Area("Common"), Authorize(Roles = "company"), AutoValidateAntiforgeryToken]
[Route("api/v1/company/meetings")]
public sealed class CompanyMeetingsApiController : ControllerBase
{
    [HttpGet] public IActionResult Mine() => UseMeetings();
    [HttpPost] public IActionResult Create() => UseMeetings();
    [HttpPost("{id:int}/cancel")] public IActionResult Cancel(int id) => UseMeetings();
    private IActionResult UseMeetings() => Conflict(new { error = "Use /Companies/Meetings to manage company meetings." });
}
