namespace NEXUS_Masterpiece_Orange.Infrastructure.Startup;

public static class SecurityHeadersMiddleware
{
    public static IApplicationBuilder UseNexusSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                if (!headers.ContainsKey("X-Content-Type-Options"))
                    headers["X-Content-Type-Options"] = "nosniff";
                if (!headers.ContainsKey("Referrer-Policy"))
                    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                if (!headers.ContainsKey("X-Frame-Options") &&
                    !(headers.TryGetValue("Content-Security-Policy", out var csp) && csp.ToString().Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase)))
                    headers["X-Frame-Options"] = "SAMEORIGIN";
                if (!headers.ContainsKey("Permissions-Policy"))
                    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(self), payment=()";
                if (!headers.ContainsKey("Cross-Origin-Opener-Policy"))
                    headers["Cross-Origin-Opener-Policy"] = "same-origin-allow-popups";
                return Task.CompletedTask;
            });
            await next();
        });
}
