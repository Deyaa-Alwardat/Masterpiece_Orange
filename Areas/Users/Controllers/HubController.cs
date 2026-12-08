using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;
[Area("Users"),Authorize(Roles="user"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class HubController(NexusDbContext db,IUserProfileService profiles,ILogger<HubController> logger):Controller
{
 [HttpGet]
 public async Task<IActionResult> Index(string? q,string group="all",CancellationToken ct=default)
 {
  var userId=int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
  var model=new MemberHubPage{Q=(q??"").Trim(),Group=new[]{"work","personal","account","discover"}.Contains(group)?group:"all"};
  if(model.Q.Length>80)model.Q=model.Q[..80];
  model.Links=MemberHubPage.Directory.Where(link=>(model.Group=="all"||link.Group==model.Group)&&
   (model.Q.Length==0||(link.Label+" "+link.Description+" "+link.Keywords).Contains(model.Q,StringComparison.OrdinalIgnoreCase))).ToList();
  try{
   model.Profile=await profiles.GetProfileAsync(userId,ct);
   model.Unread=await db.Messages.CountAsync(m=>m.SenderId!=userId&&db.ThreadParticipants.Any(p=>p.ThreadId==m.ThreadId&&p.UserId==userId&&(!p.LastReadAt.HasValue||m.SentAt>p.LastReadAt)),ct);
  }catch(Exception ex)when(ex is SqlException||ex.GetBaseException()is SqlException){logger.LogWarning(ex,"Account hub data unavailable.");Response.StatusCode=503;model.LoadError="Account details are temporarily unavailable. You can still use the page links below.";}
  return View(model);
 }
}
