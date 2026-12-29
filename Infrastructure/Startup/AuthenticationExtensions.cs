using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Startup;

public static class AuthenticationExtensions
{
    private static readonly object DatabaseUnavailableKey = new();

    private static readonly string[] ApiLikePrefixes =
    [
        "/api",
        "/Companies/BrowserPush",
        "/Common/Notifications",
        "/AI/Assistant",
        "/Users/BrowserPush",
        "/Experts/BrowserPush",
        "/Owners/BrowserPush"
    ];

    public static IServiceCollection AddNexusAuthentication(this IServiceCollection services, WebApplicationBuilder builder, bool developmentData)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/Users/Account/Login";
                options.AccessDeniedPath = "/Users/Account/Denied";
                options.Cookie.Name = builder.Environment.IsDevelopment() && builder.Configuration.GetValue("CompanyCycle:Enabled", false)
                    ? "Nexus.CompanyCycle.Auth"
                    : developmentData ? "Nexus.DevelopmentData.Auth" : "Nexus.Auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.Events.OnSigningIn = context =>
                {
                    if (context.Principal?.Identity is ClaimsIdentity identity &&
                        !identity.HasClaim(c => c.Type == "nexus_chat_session"))
                        identity.AddClaim(new Claim("nexus_chat_session", Guid.NewGuid().ToString("N")));
                    return Task.CompletedTask;
                };

                options.Events.OnRedirectToLogin = context =>
                {
                    if (IsApiLikePath(context.Request.Path)) context.Response.StatusCode = 401;
                    else context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    if (IsApiLikePath(context.Request.Path)) context.Response.StatusCode = 403;
                    else context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };
                options.Events.OnValidatePrincipal = async context =>
                {
                    // Recheck role and account status so admin changes take effect without stale access.
                    var idValue = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                    if (!int.TryParse(idValue, out var userId))
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        return;
                    }

                    var db = context.HttpContext.RequestServices.GetRequiredService<NexusDbContext>();
                    (string Status, string Role, string? SecurityStamp)? current;
                    try
                    {
                        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId)
                            .Select(u => new { u.Status, u.Role, u.SecurityStamp })
                            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                        current = user is null ? null : (user.Status, user.Role, user.SecurityStamp);
                    }
                    catch (Exception ex) when (ex.GetBaseException() is SqlException)
                    {
                        // Fail closed without deleting a still-valid cookie on a transient database outage.
                        var sql = (SqlException)ex.GetBaseException();
                        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Nexus.Session")
                            .LogWarning("Could not revalidate a session in SQL Server. SQL error {SqlError}.", sql.Number);
                        context.HttpContext.Items[DatabaseUnavailableKey] = true;
                        context.RejectPrincipal(); 
                        return;
                    }

                    var oldRole = context.Principal!.FindFirst(ClaimTypes.Role)?.Value;
                    var oldStamp = context.Principal.FindFirst("nexus_security_stamp")?.Value;
                    if (current is null || current.Value.Status != "active" || current.Value.Role != oldRole || current.Value.SecurityStamp != oldStamp)
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                    else if (!context.Principal.HasClaim(c => c.Type == "nexus_chat_session") &&
                             context.Principal.Identity is ClaimsIdentity identity)
                    {
                        // Upgrade an existing valid login once; renewals keep this same identifier.
                        identity.AddClaim(new Claim("nexus_chat_session", Guid.NewGuid().ToString("N")));
                        context.ShouldRenew = true;
                    }
                };
            });

        services.AddAuthorization();
        return services;
    }

    public static IApplicationBuilder UseNexusSessionOutageHandler(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (!context.Items.ContainsKey(DatabaseUnavailableKey))
            {
                await next();
                return;
            }

            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers["Retry-After"] = "5";
            context.Response.Headers["Cache-Control"] = "no-store";
            if (HttpMethods.IsHead(context.Request.Method)) return;

            var html = context.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
            if (!html)
            {
                await context.Response.WriteAsJsonAsync(new { error = "NEXUS could not verify your session because its database is temporarily unavailable. Try again shortly." }, context.RequestAborted);
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync("""
                <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
                <title>NEXUS temporarily unavailable</title><main style="max-width:42rem;margin:12vh auto;padding:1rem;font-family:system-ui,sans-serif">
                <h1>NEXUS temporarily unavailable</h1><p>We couldn't verify your session because the database connection is temporarily unavailable.
                Refresh this page in a moment. You don't need to sign in again.</p>
                <p lang="ar" dir="rtl">الاتصال بقاعدة البيانات منقطع مؤقتًا. حدّث الصفحة بعد شوي. ما في داعي تسجّل دخول من جديد.</p></main></html>
                """, context.RequestAborted);
        });

    private static bool IsApiLikePath(PathString path)
    {
        foreach (var prefix in ApiLikePrefixes)
        {
            if (path.StartsWithSegments(prefix)) return true;
        }
        return false;
    }
}
