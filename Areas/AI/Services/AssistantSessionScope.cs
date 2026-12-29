using System.Security.Claims;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// This identifier partitions conversation state; it does not authorize actions.
internal static class AssistantSessionScope
{
    internal const string Claim = "nexus_chat_session";
    internal const string GuestCookie = "Nexus.Chat.Guest";
    public static string? Get(HttpContext? context)
    {
        if (context is null) return null;
        if (context.User.Identity?.IsAuthenticated == true)
            return context.User.FindFirstValue(Claim);
        if (context.Items.TryGetValue(GuestCookie, out var cached)) return cached as string;
        var id = context.Request.Cookies[GuestCookie];
        if (!Guid.TryParseExact(id, "N", out _))
        {
            id = Guid.NewGuid().ToString("N");
            context.Response.Cookies.Append(GuestCookie, id, new CookieOptions
            {
                HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax,
                IsEssential = true, Path = "/"
            });
        }
        context.Items[GuestCookie] = id;
        return id;
    }
}
