using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Startup;

public static class PortalAuthorizationMiddleware
{
    // Defense in depth for all current and future private portal MVC actions.
    public static IApplicationBuilder UseNexusPortalAuthorization(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
            if (action is not null && action.RouteValues.TryGetValue("area", out var area))
            {
                var requiredRole = area?.ToLowerInvariant() switch
                {
                    "users" when action.ControllerName is not ("Account" or "CompaniesApi") => "user",
                    "experts" => "expert",
                    "owners" => "owner",
                    "companies" => "company",
                    "admin" => "admin",
                    _ => null
                };
                if (requiredRole is not null)
                {
                    if (context.User.Identity?.IsAuthenticated != true)
                    {
                        await context.ChallengeAsync();
                        return;
                    }
                    if (!context.User.IsInRole(requiredRole))
                    {
                        await context.ForbidAsync();
                        return;
                    }
                }
            }
            await next();
        });
}
