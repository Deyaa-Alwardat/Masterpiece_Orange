using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Startup;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddNexusRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // User-or-IP partitioned policies
            AddUserOrIpPolicy(options, "platform-assistant-ai", 12);
            AddUserOrIpPolicy(options, "assistant-context", 60);
            AddUserOrIpPolicy(options, "session-assistant-ai", 3);
            AddUserOrIpPolicy(options, "session-notes", 30);
            AddUserOrIpPolicy(options, "expert-match-ai", 3);
            AddUserOrIpPolicy(options, "day-planner-ai", 3);
            AddUserOrIpPolicy(options, "member-match", 8);
            AddUserOrIpPolicy(options, "provider-payout", 12);
            AddUserOrIpPolicy(options, "member-saved", 20);
            AddUserOrIpPolicy(options, "member-message-send", 20);
            AddUserOrIpPolicy(options, "member-message-start", 8);
            AddUserOrIpPolicy(options, "member-message-read", 120);
            AddUserOrIpPolicy(options, "payment-code", 10);
            AddUserOrIpPolicy(options, "payment-issue", 6);
            AddUserOrIpPolicy(options, "member-payments", 15);
            AddUserOrIpPolicy(options, "workspace-reservations", 12);
            AddUserOrIpPolicy(options, "member-booking-actions", 12);
            AddUserOrIpPolicy(options, "owner-booking-actions", 20);
            AddUserOrIpPolicy(options, "expert-report-export", 4);
            AddUserOrIpPolicy(options, "owner-booking-export", 4);
            AddUserOrIpPolicy(options, "owner-inventory", 20);
            AddUserOrIpPolicy(options, "owner-inventory-media", 8);
            AddUserOrIpPolicy(options, "owner-profile", 10);
            AddUserOrIpPolicy(options, "owner-password", 5);
            AddUserOrIpPolicy(options, "owner-decisions", 20);
            AddUserOrIpPolicy(options, "expert-decisions", 20);
            AddUserOrIpPolicy(options, "expert-meeting-actions", 20);
            AddUserOrIpPolicy(options, "expert-calendar", 10);
            AddUserOrIpPolicy(options, "expert-profile", 10);
            AddUserOrIpPolicy(options, "company-meetings", 12);
            AddUserOrIpPolicy(options, "coupon-validate", 12);
            AddUserOrIpPolicy(options, "loyalty-redeem", 8);
            AddUserOrIpPolicy(options, "wallet-topup", 10);
            AddUserOrIpPolicy(options, "subscriptions", 10);
            AddUserOrIpPolicy(options, "review-create", 10);
            AddUserOrIpPolicy(options, "company-saved", 30);
            AddUserOrIpPolicy(options, "company-feedback", 12);
            AddUserOrIpPolicy(options, "company-reports", 30);
            AddUserOrIpPolicy(options, "member-booking-export", 4);
            AddUserOrIpPolicy(options, "browser-push", 10);
            AddUserOrIpPolicy(options, "settings", 20);
            AddUserOrIpPolicy(options, "member-support", 8, TimeSpan.FromMinutes(10));
            AddUserOrIpPolicy(options, "notification-feed", 120, fallback: "anonymous");
            AddUserOrIpPolicy(options, "notification-read", 40, fallback: "anonymous");

            // Authenticated-user-only partitioned policies
            AddUserOnlyPolicy(options, "company-password", 5);
            AddUserOnlyPolicy(options, "company-booking", 12);
            AddUserOnlyPolicy(options, "company-profile", 12);
            AddUserOnlyPolicy(options, "company-settings", 12);
            AddUserOnlyPolicy(options, "admin-settings", 20);
            AddUserOnlyPolicy(options, "admin-profile", 12);
            AddUserOnlyPolicy(options, "admin-password", 5);
            AddUserOnlyPolicy(options, "admin-financials", 30);
            AddUserOnlyPolicy(options, "admin-finance-export", 6);
            AddUserOnlyPolicy(options, "admin-approvals", 30);
            AddUserOnlyPolicy(options, "admin-management", 30);
            AddUserOnlyPolicy(options, "admin-api-write", 30);
            AddUserOnlyPolicy(options, "expert-password", 5);

            // IP partitioned public/auth policies
            options.AddPolicy("guest-assistant-public", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));

            options.OnRejected = HandleRejectedAsync;
        });

        return services;
    }

    private static void AddUserOrIpPolicy(RateLimiterOptions options, string name, int permitLimit, TimeSpan? window = null, string fallback = "unknown") =>
        options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? fallback,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window ?? TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    private static void AddUserOnlyPolicy(RateLimiterOptions options, string name, int permitLimit) =>
        options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    private static async ValueTask HandleRejectedAsync(OnRejectedContext context, CancellationToken ct)
    {
        var path = context.HttpContext.Request.Path;
        var response = context.HttpContext.Response;
        var retrySeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry)
            ? Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)).ToString(CultureInfo.InvariantCulture)
            : "60";

        if (path.StartsWithSegments("/AI/ExpertBooking/Match"))
        {
            await WriteJsonAsync(response, "60", new { error = "Please wait a minute before asking AI again." }, ct);
            return;
        }
        if (path.StartsWithSegments("/Users/Matching"))
        {
            await WriteHtmlAsync(response, "60", "<main><h1>Please wait a moment</h1><p>Local AI has received several requests. Try again in a minute.</p><a href='/Users/Matching'>Back to expert matching</a></main>", ct);
            return;
        }
        if (path.StartsWithSegments("/Users/Planner"))
        {
            await WriteHtmlAsync(response, "60", "<main><h1>Please wait a moment</h1><p>Local AI has received several requests. Wait a minute, or use the planning fields.</p><a href='/Users/Planner'>Back to Plan my day</a></main>", ct);
            return;
        }
        if (path.StartsWithSegments("/Companies/Booking") || path.StartsWithSegments("/Companies/Bookings"))
        {
            await WriteHtmlAsync(response, "60", "<main><h1>Please wait a moment</h1><p>You have made several reservation requests. Wait a minute, then check your latest requests before trying again.</p><a href='/Companies/Booking'>Back to company booking</a></main>", ct);
            return;
        }
        if (path.StartsWithSegments("/Companies/Profile"))
        {
            await WriteHtmlAsync(response, "60", "<main><h1>Please wait a moment</h1><p>You have made several profile requests. Wait a minute before trying again.</p><a href='/Companies/Profile'>Back to company profile</a></main>", ct);
            return;
        }
        if (path.StartsWithSegments("/Owners") && !path.StartsWithSegments("/Owners/BrowserPush"))
        {
            await WriteHtmlAsync(response, retrySeconds, """
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><link rel="stylesheet" href="/shared/css/base.css"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests. Refresh your dashboard before trying again.</p><a class="btn btn-primary" href="/Owners/Dashboard">Back to owner dashboard</a></main></body></html>
                """, ct);
            return;
        }
        if (path.StartsWithSegments("/Experts") && !path.StartsWithSegments("/Experts/BrowserPush"))
        {
            await WriteHtmlAsync(response, retrySeconds, """
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests. Please try again later.</p><a class="btn btn-primary" href="/Experts/Dashboard">Back to expert dashboard</a></main></body></html>
                """, ct);
            return;
        }
        if (path.StartsWithSegments("/Spaces/Spaces"))
        {
            await WriteHtmlAsync(response, "60", """
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><script src="/shared/js/i18n-boot.js?v=workspaces-sql-1"></script><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests in a short time. Check My bookings before sending another request.</p><a class="btn btn-primary" href="/Users/Bookings">My bookings</a></main></body></html>
                """, ct);
            return;
        }
        if (path.StartsWithSegments("/Users/BrowserPush") || path.StartsWithSegments("/Experts/BrowserPush") || path.StartsWithSegments("/Owners/BrowserPush"))
        {
            await WriteJsonAsync(response, "60", new { message = "Please wait a minute before trying browser notifications again." }, ct);
            return;
        }
        if (path.StartsWithSegments("/Users/Bookings"))
        {
            await WriteHtmlAsync(response, "60", """
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><script src="/shared/js/i18n-boot.js?v=bookings-sql-1"></script><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests in a short time. Please try again in a minute.</p><a class="btn btn-primary" href="/Users/Bookings">Back to My bookings</a></main></body></html>
                """, ct);
            return;
        }
        if (path.StartsWithSegments("/api"))
        {
            await WriteJsonAsync(response, retrySeconds, new { error = "Too many requests. Please wait a moment and try again." }, ct);
            return;
        }
        if (!path.StartsWithSegments("/Users/Settings")) return;
        await WriteHtmlAsync(response, retrySeconds, """
            <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><script src="/shared/js/i18n-boot.js?v=settings-sql-1"></script><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head>
            <body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests in a short time. Please try again in a few minutes.</p><a class="btn btn-primary" href="/Users/Settings">Back to settings</a></main></body></html>
            """, ct);
    }

    private static Task WriteJsonAsync(HttpResponse response, string retryAfter, object payload, CancellationToken ct)
    {
        response.Headers.RetryAfter = retryAfter;
        response.Headers.CacheControl = "no-store";
        return response.WriteAsJsonAsync(payload, ct);
    }

    private static Task WriteHtmlAsync(HttpResponse response, string retryAfter, string html, CancellationToken ct)
    {
        response.Headers.RetryAfter = retryAfter;
        response.Headers.CacheControl = "no-store";
        response.ContentType = "text/html; charset=utf-8";
        return response.WriteAsync(html, ct);
    }
}
