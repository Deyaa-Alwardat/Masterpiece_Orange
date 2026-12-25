using System.Text.RegularExpressions;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Startup;

public static partial class LegacyRedirectsMiddleware
{
    private static readonly Dictionary<string, string> ExactRedirects = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/index.html"] = "/",
        ["/pages/about.html"] = "/Home/About",
        ["/pages/contact.html"] = "/Home/Contact",
        ["/pages/legal.html"] = "/Home/Legal",
        ["/pages/experts.html"] = "/Home/Experts",
        ["/pages/services.html"] = "/Home/Services",
        ["/pages/spaces.html"] = "/Spaces/Spaces",
        ["/pages/space.html"] = "/Spaces/Spaces/Details",
        ["/pages/login.html"] = "/Users/Account/Login",
        ["/pages/register.html"] = "/Users/Account/Register",

        ["/pages/user-hub.html"] = "/Users/Hub",
        ["/pages/user-matchmaking.html"] = "/Users/Matching",
        ["/pages/user-pass.html"] = "/Users/Pass",
        ["/pages/user-dashboard.html"] = "/Users/Dashboard",
        ["/pages/user-feedback.html"] = "/Users/Reviews",
        ["/pages/user-saved.html"] = "/Users/Saved",
        ["/pages/user-messages.html"] = "/Users/Messages",
        ["/pages/user-wallet.html"] = "/Users/Wallet",
        ["/pages/user-bookings.html"] = "/Users/Bookings",
        ["/pages/user-settings.html"] = "/Users/Settings",
        ["/pages/user-profile.html"] = "/Users/Profile",

        ["/pages/expert-settings.html"] = "/Experts/Settings",
        ["/pages/expert-wallet.html"] = "/Experts/Wallet",
        ["/pages/expert-feedback.html"] = "/Experts/Feedback",
        ["/pages/expert-saved.html"] = "/Experts/Saved",
        ["/pages/expert-messages.html"] = "/Experts/Messages",
        ["/pages/expert-meetings.html"] = "/Experts/Meetings",
        ["/pages/expert-calendar.html"] = "/Experts/Calendar",
        ["/pages/expert-profile.html"] = "/Experts/Profile",
        ["/pages/expert-dashboard.html"] = "/Experts/Dashboard",

        ["/pages/owner-messages.html"] = "/Owners/Messages",
        ["/pages/owner-settings.html"] = "/Owners/Settings",
        ["/pages/owner-feedback.html"] = "/Owners/Feedback",
        ["/pages/owner-financials.html"] = "/Owners/Financials",
        ["/pages/owner-bookings.html"] = "/Owners/Bookings",
        ["/pages/owner-inventory.html"] = "/Owners/Inventory",
        ["/pages/owner-profile.html"] = "/Owners/Profile",
        ["/pages/owner-dashboard.html"] = "/Owners/Dashboard",

        ["/pages/company-bookings.html"] = "/Companies/Bookings",
        ["/pages/company-meetings.html"] = "/Companies/Meetings",
        ["/pages/company-reports.html"] = "/Companies/Reports",
        ["/pages/company-feedback.html"] = "/Companies/Feedback",
        ["/pages/company-saved.html"] = "/Companies/Saved",
        ["/pages/company-messages.html"] = "/Companies/Messages",
        ["/pages/company-settings.html"] = "/Companies/Settings",
        ["/pages/company-experts.html"] = "/Companies/Experts",
        ["/pages/company-booking.html"] = "/Companies/Booking",
        ["/pages/company-profile.html"] = "/Companies/Profile",
        ["/pages/company-dashboard.html"] = "/Companies/Dashboard",

        ["/pages/admin-feedback.html"] = "/Admin/Feedback",
        ["/pages/admin-settings.html"] = "/Admin/Settings",
        ["/pages/admin-profile.html"] = "/Admin/Profile",
        ["/pages/admin-financials.html"] = "/Admin/Financials",
        ["/pages/admin-approvals.html"] = "/Admin/Approvals",
        ["/pages/admin-management.html"] = "/Admin/Management",
        ["/pages/admin-dashboard.html"] = "/Admin/Dashboard"
    };

    private static readonly HashSet<string> ReservationRedirects = new(StringComparer.OrdinalIgnoreCase)
    {
        "/pages/booking-summary.html",
        "/pages/checkout.html"
    };

    [GeneratedRegex(@"^/pages/(?:user|expert|owner|company|admin)-.*\.html?$", RegexOptions.IgnoreCase)]
    private static partial Regex UnmappedProtectedPageRegex();

    [GeneratedRegex("/+")]
    private static partial Regex RepeatedSlashesRegex();

    public static IApplicationBuilder UseNexusLegacyRedirects(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? string.Empty;
            if (ReservationRedirects.Contains(path))
            {
                context.Response.Redirect("/Home/LegacyReservation");
                return;
            }
            if (ExactRedirects.TryGetValue(path, out var target))
            {
                context.Response.Redirect(target + context.Request.QueryString);
                return;
            }

            // Fail closed for any unmapped protected static HTML.
            var normalized = RepeatedSlashesRegex().Replace(path.Replace('\\', '/'), "/");
            if (UnmappedProtectedPageRegex().IsMatch(normalized))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                context.Response.Headers.CacheControl = "no-store";
                return;
            }
            await next();
        });
}
