using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[ApiController]
[Area("Users")]
[Authorize]
[Route("api/v1/companies")]
public class CompaniesApiController(CompanyManagementService companies) : ControllerBase
{
    [HttpPost("apply"), Authorize(Roles = "user")]
    public async Task<ActionResult<CompanyApplicationResponse>> Apply(ApplyCompanyRequest request, CancellationToken ct)
    {
        try { return StatusCode(StatusCodes.Status201Created, await companies.ApplyAsync(CurrentUserId(), request, ct)); }
        catch (InvalidOperationException exception) { return Conflict(new { error = exception.Message }); }
        catch (DbUpdateException) { return Conflict(new { error = "The company tax id or registration already exists." }); }
    }

    [HttpGet("me"), Authorize(Roles = "company")]
    public async Task<ActionResult<CompanyProfileResponse>> Mine(CancellationToken ct)
    {
        var company = await companies.GetMineAsync(CurrentUserId(), ct);
        return company is null ? NotFound() : Ok(company);
    }

    [HttpPut("me"), Authorize(Roles = "company"), ValidateAntiForgeryToken]
    public IActionResult Update(UpdateCompanyRequest request, CancellationToken ct) =>
        Conflict(new { error = "Use the company profile page to review and save company details." });

    [HttpPost("me/team"), Authorize(Roles = "company")]
    public IActionResult AddMember(AddCompanyMemberRequest request) => Conflict(new { error = "Use /Companies/Organisation/Team to manage team contacts." });
    [HttpDelete("me/team/{memberId:int}"), Authorize(Roles = "company")]
    public IActionResult RemoveMember(int memberId) => Conflict(new { error = "Use /Companies/Organisation/Team to manage team contacts." });

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
