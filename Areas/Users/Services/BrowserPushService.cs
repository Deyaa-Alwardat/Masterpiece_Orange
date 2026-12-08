using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class BrowserPushService(NexusDbContext db, IDataProtectionProvider protection, BrowserPushOptions options)
{
    private const string DeviceCookie = "Nexus.PushDevice";
    private readonly IDataProtector subscriptions = protection.CreateProtector("Nexus.BrowserPush.Subscription.v1");
    private readonly IDataProtector cookies = protection.CreateProtector("Nexus.BrowserPush.Device.v1");

    public async Task<BrowserPushState> StateAsync(HttpContext context, int userId, CancellationToken ct)
    {
        var id = ReadDevice(context);
        var enabled = id.HasValue && await (from d in db.BrowserPushDevices
            join u in db.Users on d.UserId equals u.Id
            where d.Id == id && d.UserId == userId && d.Enabled && u.Status == "active" && (u.Role == "user" || u.Role == "expert" || u.Role == "owner" || u.Role == "company") && d.SecurityStamp == u.SecurityStamp
            select d.Id).AnyAsync(ct);
        return new(options.Configured, enabled, options.Configured ? options.PublicKey : null);
    }

    public async Task EnableAsync(HttpContext context, int userId, EnableBrowserPushRequest request, CancellationToken ct)
    {
        if (!options.Configured) throw new InvalidOperationException("Browser notifications are temporarily unavailable. Please try again later.");
        var subscription = ValidateSubscription(request);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(subscription.Endpoint)));
        // SQL transaction protects ownership, version checks and the derived preference flag together.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId && x.Status == "active" && (x.Role == "user" || x.Role == "expert" || x.Role == "owner" || x.Role == "company"), ct);
        var preference = await db.UserPreferences.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if ((preference is null && request.Version != "new") || (preference is not null && Convert.ToBase64String(preference.RowVersion) != request.Version))
            throw new DbUpdateConcurrencyException();
        var device = await db.BrowserPushDevices.SingleOrDefaultAsync(x => x.EndpointHash == hash, ct);
        var previousOwner = device?.UserId;
        if (device is not null && device.UserId != userId && (device.Enabled || ReadDevice(context) != device.Id))
            throw new InvalidOperationException("This browser subscription belongs to another account. Turn it off on that account first.");
        if (device is null)
        {
            device = new BrowserPushDevice { UserId = userId, EndpointHash = hash };
            db.BrowserPushDevices.Add(device);
        }
        // Re-enabling starts with future updates, so old alerts are never sent in a burst.
        if (!device.Enabled || device.SecurityStamp != user.SecurityStamp)
            device.FirstNotificationId = await db.Notifications.Where(x => x.UserId == userId).Select(x => (int?)x.Id).MaxAsync(ct) ?? 0;
        // Retire any previous subscription represented by this browser's protected cookie.
        var oldId = ReadDevice(context);
        if (oldId.HasValue && oldId != device.Id)
            await db.BrowserPushDevices.Where(x => x.Id == oldId && x.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false), ct);
        device.UserId = userId;
        device.Enabled = true;
        device.SecurityStamp = user.SecurityStamp;
        device.Locale = request.Locale;
        device.ProtectedSubscription = subscriptions.Protect(JsonSerializer.Serialize(subscription));
        device.UpdatedAt = DateTime.UtcNow;
        if (preference is null) { preference = new UserPreference { UserId = userId }; db.UserPreferences.Add(preference); }
        preference.PushNotifications = true;
        // Even a device refresh advances the preference version for other open tabs.
        db.Entry(preference).Property(x => x.PushNotifications).IsModified = preference.RowVersion.Length > 0;
        await db.SaveChangesAsync(ct);
        if (previousOwner.HasValue && previousOwner != userId) await RefreshPreferenceAsync(previousOwner.Value, ct);
        await transaction.CommitAsync(ct);
        context.Response.Cookies.Append(DeviceCookie, cookies.Protect(device.Id.ToString("N")), new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, IsEssential = true,
            Path = "/", MaxAge = TimeSpan.FromDays(365)
        });
    }

    public async Task DisableAsync(HttpContext context, int userId, CancellationToken ct)
    {
        var id = ReadDevice(context);
        if (!id.HasValue) return;
        await DisableDeviceAsync(id.Value, userId, ct);
        // Keep the protected proof so another account on this browser can safely claim its disabled endpoint.
    }

    public async Task DisableDeviceAsync(Guid deviceId, int userId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.BrowserPushDevices.Where(x => x.Id == deviceId && x.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false).SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);
        await RefreshPreferenceAsync(userId, ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RevokePreviousAccountAsync(HttpContext context, int nextUserId, CancellationToken ct)
    {
        var id = ReadDevice(context);
        var previous = id.HasValue ? await db.BrowserPushDevices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (previous is not null && previous.UserId != nextUserId) await DisableDeviceAsync(previous.Id, previous.UserId, ct);
    }

    public async Task<BrowserPushDevice?> CurrentDeviceAsync(HttpContext context, int userId, CancellationToken ct)
    {
        var id = ReadDevice(context);
        return id.HasValue ? await db.BrowserPushDevices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId && x.Enabled &&
            db.Users.Any(u => u.Id == userId && u.Status == "active" && (u.Role == "user" || u.Role == "expert" || u.Role == "owner" || u.Role == "company") && u.SecurityStamp == x.SecurityStamp), ct) : null;
    }

    public PushSubscription Unprotect(BrowserPushDevice device) =>
        JsonSerializer.Deserialize<PushSubscription>(subscriptions.Unprotect(device.ProtectedSubscription)) ?? throw new CryptographicException();

    private Guid? ReadDevice(HttpContext context)
    {
        try { return context.Request.Cookies.TryGetValue(DeviceCookie, out var value) && Guid.TryParse(cookies.Unprotect(value), out var id) ? id : null; }
        catch (CryptographicException) { return null; }
    }

    private async Task RefreshPreferenceAsync(int userId, CancellationToken ct)
    {
        var any = await db.BrowserPushDevices.AnyAsync(x => x.UserId == userId && x.Enabled, ct);
        await db.UserPreferences.Where(x => x.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.PushNotifications, any), ct);
    }

    public static bool IsTrustedEndpoint(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Port != 443 ||
            uri.UserInfo.Length > 0 || uri.Fragment.Length > 0 || uri.HostNameType != UriHostNameType.Dns || endpoint.Length > 2048) return false;
        var host = uri.IdnHost.ToLowerInvariant();
        return (host == "fcm.googleapis.com" && (uri.AbsolutePath.StartsWith("/fcm/send/", StringComparison.Ordinal) || uri.AbsolutePath.StartsWith("/wp/", StringComparison.Ordinal))) ||
            host == "updates.push.services.mozilla.com" || host == "web.push.apple.com" ||
            host.EndsWith(".notify.windows.com", StringComparison.Ordinal);
    }

    public static PushSubscription ValidateSubscription(EnableBrowserPushRequest request)
    {
        try
        {
            if (!IsTrustedEndpoint(request.Endpoint)) throw new ArgumentException();
            var key = WebEncoders.Base64UrlDecode(request.P256dh);
            if (key.Length != 65 || key[0] != 4 || WebEncoders.Base64UrlDecode(request.Auth).Length != 16) throw new ArgumentException();
            using var validatedKey = ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = key[1..33], Y = key[33..65] } });
            return new PushSubscription { Endpoint = request.Endpoint, Keys = new Dictionary<string, string> { ["p256dh"] = request.P256dh, ["auth"] = request.Auth } };
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
        { throw new ArgumentException("The browser subscription is invalid. Reload the page and try again."); }
    }
}
