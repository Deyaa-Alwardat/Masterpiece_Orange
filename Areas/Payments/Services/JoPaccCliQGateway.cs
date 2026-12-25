using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class JoPaccException(string message, string? errorCode = null) : Exception(message)
{
    public string? ErrorCode { get; } = errorCode;
}

public sealed record JoPaccInitiationResult(string Status, string MessageId, string? ConfirmationId, string? ErrorCode, string? ErrorMessage);
public sealed record JoPaccStatusResult(string Status, string MessageId, string? ConfirmationId, string? ErrorCode, string? ErrorMessage);

public sealed class JoPaccCliQGateway(HttpClient client, JoPaccCliQOptions options)
{
    private async Task<string> GetAccessTokenAsync(CancellationToken ct)
    {
        if (!options.HasRemoteCredentials)
            throw new JoPaccException("JoPACC Sandbox API credentials are not configured.");

        using var request = new HttpRequestMessage(HttpMethod.Post, options.TokenUrl);
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.ClientId}:{options.ClientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["scope"] = "cliq.payments"
        });

        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new JoPaccException("JoPACC Sandbox authentication failed. Check ClientId and ClientSecret.", "AUTH_FAILED");

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (!doc.RootElement.TryGetProperty("access_token", out var token) || string.IsNullOrWhiteSpace(token.GetString()))
            throw new JoPaccException("JoPACC Sandbox did not return an access token.", "AUTH_NO_TOKEN");

        return token.GetString()!;
    }

    public async Task<JoPaccInitiationResult> InitiateAsync(string transactionReference, decimal amountJod, string debtorAlias, string description, CancellationToken ct)
    {
        if (!options.Ready)
            throw new JoPaccException("JoPACC CliQ Sandbox is currently disabled.", "DISABLED");

        if (!options.HasRemoteCredentials)
            return SimulateLocalInitiation(transactionReference, debtorAlias);

        var token = await GetAccessTokenAsync(ct);
        var identifierType = debtorAlias.StartsWith("JO", StringComparison.OrdinalIgnoreCase) && debtorAlias.Length >= 20 ? "IBAN" : "ALIAS";
        var payload = new
        {
            endToEndIdentification = transactionReference,
            debtorIdentifier = new { type = identifierType, value = debtorAlias },
            creditorIdentifier = new { type = "IBAN", value = options.CreditorIban },
            instructedAmount = new { currency = "JOD", amount = decimal.Round(amountJod, 2) },
            purposeCode = options.PurposeCode,
            additionalInformation = description.Length > 140 ? description[..140] : description
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.BaseUrl}/request");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Idempotency-Key", transactionReference);
        request.Content = JsonContent.Create(payload);

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            var err = ParseError(body);
            return new JoPaccInitiationResult("failed", $"ERR-{transactionReference}", null, err.Code ?? $"HTTP_{(int)response.StatusCode}", err.Message);
        }

        return ParseInitiation(body, transactionReference);
    }

    public async Task<JoPaccStatusResult> ConfirmStatusAsync(string messageId, string debtorAlias, CancellationToken ct)
    {
        if (!options.Ready)
            throw new JoPaccException("JoPACC CliQ Sandbox is currently disabled.", "DISABLED");

        if (!options.HasRemoteCredentials)
            return SimulateLocalConfirmation(messageId, debtorAlias);

        var token = await GetAccessTokenAsync(ct);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}/request/{Uri.EscapeDataString(messageId)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            var err = ParseError(body);
            return new JoPaccStatusResult("failed", messageId, null, err.Code ?? $"HTTP_{(int)response.StatusCode}", err.Message);
        }

        return ParseStatus(body, messageId);
    }

    private static JoPaccInitiationResult ParseInitiation(string body, string fallbackRef)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var messageId = GetString(root, "paymentId") ?? GetString(root, "messageId") ?? $"MSG-{fallbackRef}";
            var confirmationId = GetString(root, "transactionId") ?? GetString(root, "transactionReference");
            var rawStatus = (GetString(root, "status") ?? "PDNG").ToUpperInvariant();
            var status = MapIsoStatus(rawStatus);
            var err = status == "failed" ? ParseError(body) : (null, null);
            return new JoPaccInitiationResult(status, messageId, confirmationId, err.Item1, err.Item2);
        }
        catch (JsonException)
        {
            throw new JoPaccException("JoPACC Sandbox returned an unreadable payment response.", "INVALID_RESPONSE");
        }
    }

    private static JoPaccStatusResult ParseStatus(string body, string messageId)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var confirmationId = GetString(root, "transactionId") ?? GetString(root, "transactionReference");
            var rawStatus = (GetString(root, "status") ?? "PDNG").ToUpperInvariant();
            var status = MapIsoStatus(rawStatus);
            var err = status == "failed" ? ParseError(body) : (null, null);
            return new JoPaccStatusResult(status, messageId, confirmationId, err.Item1, err.Item2);
        }
        catch (JsonException)
        {
            throw new JoPaccException("JoPACC Sandbox returned an unreadable confirmation response.", "INVALID_RESPONSE");
        }
    }

    private static string MapIsoStatus(string iso) => iso switch
    {
        "ACCP" or "ACSC" or "ACCC" or "SUCCEEDED" or "COMPLETED" or "PAID" => "succeeded",
        "RJCT" or "CANC" or "FAILED" or "DECLINED" or "REJECTED" => "failed",
        _ => "pending"
    };

    private static (string? Code, string? Message) ParseError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("errorDetails", out var details) && details.ValueKind == JsonValueKind.Object)
            {
                return (GetString(details, "code") ?? "RJCT", GetString(details, "message") ?? "JoPACC Sandbox declined this CliQ payment.");
            }
            return (GetString(root, "code") ?? GetString(root, "error") ?? "RJCT",
                    GetString(root, "message") ?? GetString(root, "error_description") ?? "JoPACC Sandbox declined this CliQ payment.");
        }
        catch (JsonException)
        {
            return ("RJCT", "JoPACC Sandbox could not process the CliQ request.");
        }
    }

    private static string? GetString(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

    // Deterministic Development Sandbox simulation matching JoPACC ISO 20022 status codes.
    private static JoPaccInitiationResult SimulateLocalInitiation(string transactionReference, string debtorAlias)
    {
        var alias = debtorAlias.Trim().ToLowerInvariant();
        var msgId = "JPC-MSG-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        if (alias is "nexus.decline" or "0790000001")
        {
            return new JoPaccInitiationResult("failed", msgId, null, "AM04",
                "JoPACC Sandbox (RJCT / AM04): Insufficient funds or declined alias.");
        }
        if (alias is "nexus.pending" or "0790000002")
        {
            return new JoPaccInitiationResult("pending", msgId, null, null, null);
        }
        if (alias is "nexus.demo" or "0790000000")
        {
            return new JoPaccInitiationResult("pending", msgId, null, null, null);
        }
        return new JoPaccInitiationResult("failed", msgId, null, "AC01",
            "Unknown sandbox alias. Use 0790000000 (success), 0790000002 (pending), or 0790000001 (declined).");
    }

    private static JoPaccStatusResult SimulateLocalConfirmation(string messageId, string debtorAlias)
    {
        var alias = debtorAlias.Trim().ToLowerInvariant();
        if (alias is "nexus.decline" or "0790000001")
        {
            return new JoPaccStatusResult("failed", messageId, null, "AM04",
                "JoPACC Sandbox (RJCT / AM04): Payment declined by debtor bank.");
        }
        // A dedicated pending alias must never settle or credit a wallet until confirmed.
        if (alias is "nexus.pending" or "0790000002")
        {
            return new JoPaccStatusResult("pending", messageId, null, null, null);
        }
        var confId = "CLIQ-TRX-" + DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-" +
                     Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        return new JoPaccStatusResult("succeeded", messageId, confId, null, null);
    }
}
