using System.Security.Cryptography;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.AspNetCore.WebUtilities;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class BrowserPushOptions(IConfiguration config)
{
    public string? PublicKey => config["WebPush:PublicKey"];
    public string? PrivateKey => config["WebPush:PrivateKey"];
    public string? Subject => config["WebPush:Subject"];
    public bool Configured
    {
        get
        {
            try
            {
                var point = WebEncoders.Base64UrlDecode(PublicKey ?? "");
                var secret = WebEncoders.Base64UrlDecode(PrivateKey ?? "");
                if (point.Length != 65 || point[0] != 4 || secret.Length != 32 ||
                    !Uri.TryCreate(Subject, UriKind.Absolute, out var subject) || subject.Scheme is not ("mailto" or "https")) return false;
                using var key = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = point[1..33], Y = point[33..65] }, D = secret });
                byte[] sample = [1, 2, 3];
                return key.VerifyData(sample, key.SignData(sample, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256);
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException) { return false; }
        }
    }
}

public interface IBrowserPushSender
{
    Task SendAsync(PushSubscription subscription, string locale, int? noticeId, CancellationToken ct, string role = "user");
}

public sealed class BrowserPushSender(IHttpClientFactory clients, BrowserPushOptions options) : IBrowserPushSender
{
    public async Task SendAsync(PushSubscription subscription, string locale, int? noticeId, CancellationToken ct, string role = "user")
    {
        if (!options.Configured) throw new InvalidOperationException("Browser push is not configured.");
        // Validate again after decrypting SQL data. Redirects are disabled on the HTTP client.
        if (!BrowserPushService.IsTrustedEndpoint(subscription.Endpoint)) throw new InvalidOperationException("Invalid push provider.");
        var ar = locale == "ar";
        var settingsUrl = role switch { "expert" => "/Experts/Settings", "owner" => "/Owners/Settings", "company" => "/Companies/Settings", _ => "/Users/Settings" };
        var payload = JsonSerializer.Serialize(new
        {
            title = "NEXUS",
            body = noticeId.HasValue ? (ar ? "لديك تحديث جديد في حسابك. اضغط لعرضه." : "You have a new account update. Tap to view it.")
                : (ar ? "إشعارات المتصفح تعمل على هذا الجهاز." : "Browser notifications are working on this device."),
            url = noticeId.HasValue ? settingsUrl + "?notice=" + noticeId.Value : settingsUrl + "#browser-notifications",
            tag = noticeId.HasValue ? "nexus-notice-" + noticeId.Value : "nexus-push-test"
        });
        using var http = clients.CreateClient("browser-push");
        using var auth = new VapidAuthentication(options.PublicKey!, options.PrivateKey!) { Subject = options.Subject };
        var client = new PushServiceClient(http) { AutoRetryAfter = false, DefaultTimeToLive = 300 };
        await client.RequestPushMessageDeliveryAsync(subscription, new PushMessage(payload) { TimeToLive = 300 }, auth, ct);
    }
}
