using System.Globalization;
using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

// Explicit opt-in, development and a separate QA database only. Live settlement remains
// blocked until verified-funds accounting, commercial approval and production review exist.
public sealed class PayPalPayoutSettings(IConfiguration configuration, PayPalOptions options, IHostEnvironment environment)
{
    public string MerchantId => options.MerchantId;
    public decimal Rate => options.UsdPerJod;
    public bool Available(NexusDbContext db)
    {
        var database = db.Database.GetDbConnection().Database;
        return environment.IsDevelopment() && options.Ready && options.Sandbox &&
            configuration.GetValue<bool>("PayPal:PayoutsEnabled") &&
            string.Equals(database, configuration["PayPal:PayoutsTestDatabase"], StringComparison.OrdinalIgnoreCase) &&
            database.StartsWith("NexusWorkspace_PayoutQA_", StringComparison.OrdinalIgnoreCase);
    }

    public decimal Quote(decimal amount) => decimal.Round(amount * options.UsdPerJod, 2, MidpointRounding.AwayFromZero);
    public static string ValidateRecipient(string? value)
    {
        var email = value?.Trim();
        if (string.IsNullOrEmpty(email) || email.Length > 254 || email.Any(char.IsControl) ||
            !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            throw new InvalidOperationException("Enter a valid PayPal account email.");
        return email;
    }
}

public sealed class PayPalPayoutProcessor(NexusDbContext db, PayPalPayoutSettings settings, PayPalGateway gateway)
{
    private static readonly Regex Reference = new("^[A-Z0-9_-]{5,64}$", RegexOptions.CultureInvariant);
    public static string SenderId(Guid requestKey) => "nx-" + requestKey.ToString("N");
    public static string ItemId(Guid requestKey) => "nx-item-" + requestKey.ToString("N");

    public async Task ProcessAsync(int id, CancellationToken ct)
    {
        if (!settings.Available(db)) return;
        var now = DateTime.UtcNow;
        // One lease per payout; retries reuse the original sender ID (never a new payment).
        var claimed = await db.Payouts.Where(p => p.Id == id && p.Status == "approved" &&
                p.Method == "PayPal payout" && p.PayPalMerchantId == settings.MerchantId &&
                p.PayPalNextCheckAt <= now && p.PayPalApprovedAt >= now.AddDays(-29))
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.PayPalNextCheckAt, now.AddMinutes(5)), ct);
        if (claimed != 1) return;
        var payout = await db.Payouts.SingleAsync(p => p.Id == id, ct);
        if (payout.PayPalRequestKey is not Guid key || payout.PayPalAmountUsd is not decimal amount ||
            amount <= 0 || payout.PayPalRecipient is null || payout.PayPalMerchantId != settings.MerchantId) return;
        var receiver = PayPalPayoutSettings.ValidateRecipient(payout.PayPalRecipient);
        if (payout.PayPalBatchId is null)
        {
            // Recheck the provider is still eligible before the first external submission.
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == payout.UserId, ct);
            if (user.Status != "active" || user.Role is not ("owner" or "expert") ||
                user.Role == "expert" && !await db.Experts.AnyAsync(e => e.UserId == user.Id && e.Status == "approved", ct))
            {
                payout.PayPalState = "REVIEW_REQUIRED";
                payout.PayPalNextCheckAt = null;
                await db.SaveChangesAsync(ct);
                return;
            }
            var batch = await gateway.CreateSandboxPayoutBatchAsync(SenderId(key), ItemId(key), receiver, amount, ct);
            if (!Reference.IsMatch(batch)) throw new PayPalException("PayPal returned an invalid payout reference.");
            payout.PayPalBatchId = batch;
            payout.PayPalState = "SUBMITTED";
            await db.SaveChangesAsync(ct);
        }
        if (!Reference.IsMatch(payout.PayPalBatchId)) throw new PayPalException("Invalid stored payout reference.");
        using var receipt = await gateway.SendAsync(HttpMethod.Get, "v1/payments/payouts/" + payout.PayPalBatchId, null, null, ct);
        var result = Verify(receipt.RootElement, payout);
        payout.PayPalState = result.State;
        payout.PayPalItemId = result.Item;
        if (result.State is "SUCCESS" or "FAILED" or "RETURNED" or "DENIED")
        {
            payout.Status = result.State == "SUCCESS" ? "paid" : "rejected";
            payout.ResolvedAt = DateTime.UtcNow;
            payout.PayPalNextCheckAt = null;
            var role = await db.Users.Where(u => u.Id == payout.UserId).Select(u => u.Role).SingleAsync(ct);
            db.Notifications.Add(new Notification { UserId = payout.UserId, Type = result.State == "SUCCESS" ? "paid" : "declined",
                Title = result.State == "SUCCESS" ? "PayPal Sandbox payout confirmed" : "PayPal Sandbox payout unsuccessful",
                Body = result.State == "SUCCESS" ? "PayPal confirmed your Sandbox payout." : "The unsuccessful payout amount is available again.",
                Href = role == "owner" ? "/Owners/Financials?tab=payouts" : "/Experts/Wallet?tab=payouts" });
        }
        await db.SaveChangesAsync(ct);
    }

    public static (string State, string? Item) Verify(JsonElement receipt, Payout payout)
    {
        try
        {
            var header = receipt.GetProperty("batch_header");
            if (header.GetProperty("payout_batch_id").GetString() != payout.PayPalBatchId ||
                header.GetProperty("sender_batch_header").GetProperty("sender_batch_id").GetString() != SenderId(payout.PayPalRequestKey!.Value))
                throw new FormatException();
            if (!receipt.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array || items.GetArrayLength() == 0)
                return ("PROCESSING", null);
            if (items.GetArrayLength() != 1) throw new FormatException();
            var item = items[0];
            var details = item.GetProperty("payout_item");
            var money = details.GetProperty("amount");
            if (details.GetProperty("sender_item_id").GetString() != ItemId(payout.PayPalRequestKey.Value) ||
                !string.Equals(details.GetProperty("receiver").GetString(), payout.PayPalRecipient, StringComparison.OrdinalIgnoreCase) ||
                details.GetProperty("recipient_type").GetString() != "EMAIL" ||
                money.GetProperty("currency").GetString() != "USD" ||
                !decimal.TryParse(money.GetProperty("value").GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ||
                value != payout.PayPalAmountUsd)
                throw new FormatException();
            var id = item.GetProperty("payout_item_id").GetString();
            if (id is null || !Reference.IsMatch(id)) throw new FormatException();
            var status = item.GetProperty("transaction_status").GetString();
            if (status is not ("SUCCESS" or "FAILED" or "RETURNED" or "PENDING" or "UNCLAIMED" or "ONHOLD" or "BLOCKED" or "DENIED" or "REFUNDED" or "REVERSED"))
                throw new FormatException();
            // Unknown or ambiguous outcomes keep the amount reserved and require reconciliation.
            return (status, id);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        { throw new PayPalException("PayPal payout receipt did not match the approved request."); }
    }
}

public sealed class PayPalPayoutWorker(IServiceScopeFactory scopes, ILogger<PayPalPayoutWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
                    var settings = scope.ServiceProvider.GetRequiredService<PayPalPayoutSettings>();
                    if (!settings.Available(db)) continue;
                    var now = DateTime.UtcNow;
                    var ids = await db.Payouts.AsNoTracking().Where(p => p.Method == "PayPal payout" && p.Status == "approved" &&
                        p.PayPalMerchantId == settings.MerchantId && p.PayPalNextCheckAt <= now && p.PayPalApprovedAt >= now.AddDays(-29))
                        .OrderBy(p => p.PayPalNextCheckAt).Select(p => p.Id).Take(10).ToListAsync(ct);
                    foreach (var id in ids)
                    {
                        using var paymentScope = scopes.CreateScope();
                        try { await paymentScope.ServiceProvider.GetRequiredService<PayPalPayoutProcessor>().ProcessAsync(id, ct); }
                        catch (Exception e) when (!ct.IsCancellationRequested) { logger.LogWarning("Payout {PayoutId} awaits reconciliation: {ErrorType}", id, e.GetType().Name); }
                    }
                }
                catch (Exception e) when (!ct.IsCancellationRequested) { logger.LogWarning("Payout reconciliation deferred: {ErrorType}", e.GetType().Name); }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }
}
