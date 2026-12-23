using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class PayPalOptions(IConfiguration configuration, IHostEnvironment environment)
{
    public string Mode => configuration["PayPal:Environment"] ?? "Sandbox";
    public bool Sandbox => Mode == "Sandbox";
    public bool Enabled => configuration.GetValue("PayPal:Enabled", false) && (Mode is "Sandbox" or "Live") && (!Sandbox || environment.IsDevelopment());
    public string ClientId => configuration["PayPal:ClientId"]?.Trim() ?? "";
    public string ClientSecret => configuration["PayPal:ClientSecret"]?.Trim() ?? "";
    public string MerchantId => configuration["PayPal:MerchantId"]?.Trim() ?? "";
    // This is the merchant's disclosed checkout rate, not a claimed live market exchange rate.
    public decimal UsdPerJod => configuration.GetValue("PayPal:UsdPerJod", Sandbox ? 1.41m : 0m);
    public bool Ready => Enabled && (Sandbox || !configuration.GetValue("TestData:Enabled", false)) && ClientId.Length > 0 && ClientSecret.Length > 0 && MerchantId.Length > 0 && UsdPerJod is > 0 and <= 100 && decimal.Round(UsdPerJod, 6) == UsdPerJod;
}

public sealed class PayPalException(string message, bool fundingDeclined = false) : Exception(message)
{
    public bool FundingDeclined { get; } = fundingDeclined;
}

public sealed class PayPalGateway(HttpClient client, PayPalOptions options)
{
    private string Endpoint => options.Sandbox ? "https://api-m.sandbox.paypal.com/" : "https://api-m.paypal.com/";

    private async Task<string> TokenAsync(CancellationToken ct)
    {
        if (!options.Ready) throw new PayPalException("PayPal is not configured yet.");
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint + "v1/oauth2/token");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(options.ClientId + ":" + options.ClientSecret)));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" });
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw new PayPalException("PayPal could not authenticate. Contact platform support.");
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return json.RootElement.GetProperty("access_token").GetString() ?? throw new PayPalException("PayPal authentication failed.");
    }

    public async Task<JsonDocument> SendAsync(HttpMethod method, string path, object? body, string? requestId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, Endpoint + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
        request.Headers.Add("Prefer", "return=representation");
        if (requestId is not null) request.Headers.Add("PayPal-Request-Id", requestId);
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        // Never expose the provider payload, payer information, credentials or raw errors to the browser.
        if (!response.IsSuccessStatusCode)
        {
            if (method == HttpMethod.Post && path.EndsWith("/capture", StringComparison.Ordinal) &&
                response.StatusCode == System.Net.HttpStatusCode.UnprocessableEntity)
            {
                try
                {
                    using var reason = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                    if (reason.RootElement.ValueKind == JsonValueKind.Object &&
                        reason.RootElement.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array &&
                        details.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object &&
                            item.TryGetProperty("issue", out var issue) && issue.ValueKind == JsonValueKind.String &&
                            issue.GetString() == "INSTRUMENT_DECLINED"))
                        throw new PayPalException("PayPal declined this payment method. Choose a different method in PayPal for the same checkout.", true);
                }
                catch (JsonException) { /* Unrecognized response: keep the generic guidance below. */ }
            }
            throw new PayPalException("PayPal could not confirm this payment. Use Check payment status before starting another checkout.");
        }
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    }

    // Dedicated Sandbox endpoint; no production payout request can be made by this path.
    public async Task<string> CreateSandboxPayoutBatchAsync(string senderId, string itemId, string recipient, decimal amount, CancellationToken ct)
    {
        if (!options.Sandbox || !options.Ready) throw new PayPalException("Sandbox payouts are unavailable.");
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint + "v1/payments/payouts");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
        request.Headers.Add("PayPal-Request-Id", senderId);
        request.Content = JsonContent.Create(new {
            sender_batch_header = new { sender_batch_id = senderId, email_subject = "NEXUS Sandbox payout" },
            items = new[] { new { recipient_type = "EMAIL", recipient_wallet = "PayPal", amount = new { value = amount.ToString("F2", CultureInfo.InvariantCulture), currency = "USD" }, receiver = recipient, sender_item_id = itemId, note = "NEXUS provider payout" } }
        });
        using var response = await client.SendAsync(request, ct);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (response.IsSuccessStatusCode)
            return json.RootElement.GetProperty("batch_header").GetProperty("payout_batch_id").GetString() ?? throw new PayPalException("Missing payout reference.");
        // A duplicate sender batch is a recovery path, never an invitation to create a new transfer.
        if ((json.RootElement.TryGetProperty("name", out var name) && name.GetString() == "DUPLICATE_BATCH_ID" || json.RootElement.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array && details.EnumerateArray().Any(item => item.TryGetProperty("issue", out var issue) && issue.GetString() == "DUPLICATE_BATCH_ID")) &&
            json.RootElement.TryGetProperty("links", out var links) && links.ValueKind == JsonValueKind.Array)
        {
            foreach (var link in links.EnumerateArray())
            {
                if (!link.TryGetProperty("href", out var href) || !Uri.TryCreate(href.GetString(), UriKind.Absolute, out var uri)) continue;
                const string prefix = "/v1/payments/payouts/";
                if (uri.Scheme == "https" && (uri.Host == "api-m.sandbox.paypal.com" || uri.Host == "api.sandbox.paypal.com") && uri.IsDefaultPort && uri.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal) &&
                    System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath[prefix.Length..], "^[A-Z0-9_-]{5,64}$"))
                    return uri.AbsolutePath[prefix.Length..];
            }
        }
        throw new PayPalException("PayPal has not confirmed payout submission. The amount remains reserved.");
    }

    public async Task<string> CreateAsync(PayPalPayment payment, CancellationToken ct)
    {
        using var json = await SendAsync(HttpMethod.Post, "v2/checkout/orders", new
        {
            intent = "CAPTURE",
            purchase_units = new[] { new { reference_id = payment.Id.ToString("N"), custom_id = payment.Id.ToString("N"),
                amount = new { currency_code = "USD", value = payment.AmountUsd.ToString("F2", CultureInfo.InvariantCulture) },
                description = payment.CompanyInvoiceId.HasValue ? "NEXUS Sandbox company invoice" : options.Sandbox ? "NEXUS Sandbox wallet funding" : "NEXUS wallet funding" } },
            payment_source = new { paypal = new { experience_context = new { shipping_preference = "NO_SHIPPING", user_action = "PAY_NOW" } } }
        }, payment.Id.ToString("N") + "c", ct);
        var id = json.RootElement.GetProperty("id").GetString();
        if (id is null || !System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Z0-9]{5,64}$")) throw new PayPalException("PayPal returned an invalid order reference.");
        return id;
    }

    public static string VerifyCapture(JsonElement order, PayPalPayment payment)
    {
        // Only a server response from this merchant's API is accepted, never posted browser receipt data.
        try
        {
            if (order.GetProperty("id").GetString() != payment.OrderId || order.GetProperty("status").GetString() != "COMPLETED") throw new FormatException();
            var units = order.GetProperty("purchase_units");
            if (units.GetArrayLength() != 1) throw new FormatException();
            var unit = units[0];
            if (unit.GetProperty("custom_id").GetString() != payment.Id.ToString("N")) throw new FormatException();
            if (unit.GetProperty("payee").GetProperty("merchant_id").GetString() != payment.MerchantId) throw new FormatException();
            var captures = unit.GetProperty("payments").GetProperty("captures");
            if (captures.GetArrayLength() != 1) throw new FormatException();
            var capture = captures[0]; var amount = capture.GetProperty("amount");
            if (capture.GetProperty("status").GetString() != "COMPLETED" || amount.GetProperty("currency_code").GetString() != "USD" ||
                !decimal.TryParse(amount.GetProperty("value").GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) || value != payment.AmountUsd)
                throw new FormatException();
            var id = capture.GetProperty("id").GetString();
            if (string.IsNullOrWhiteSpace(id) || id.Length > 64) throw new FormatException();
            return id;
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        { throw new PayPalException("The PayPal receipt did not match this checkout. No payment was applied."); }
    }
}
