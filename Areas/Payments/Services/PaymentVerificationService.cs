using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

// Educational verification only: no bank, wallet provider or SMS endpoint is called.
public sealed class PaymentVerificationService(NexusDbContext db, SimulatedPaymentService payments, IDataProtectionProvider protection)
{
    private readonly IDataProtector codes = protection.CreateProtector("NEXUS.DemoCheckout.Code.v1");
    private sealed record Ticket(int User, string Stamp, int Payment, Guid Nonce, decimal Amount, string Provider, string Outcome, string Masked, string Code, DateTime Expires);
    private sealed record DemoAccount(string Masked, string Outcome);
    private void Enabled() { if (!payments.Enabled) throw new PaymentSimulationException("Payment simulation is available only in Development."); }
    private async Task<User> Actor(int id, string stamp, CancellationToken ct) => await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.Role == "user" && u.Status == "active" && u.SecurityStamp == stamp, ct) ?? throw new PaymentSimulationException("Sign in again before continuing.");
    private async Task<SimulatedPayment> Locked(int user, int id, string stamp, CancellationToken ct) => await db.SimulatedPayments.FromSqlInterpolated($"SELECT * FROM dbo.simulated_payments WITH (UPDLOCK,HOLDLOCK) WHERE id={id} AND user_id={user} AND security_stamp={stamp}").SingleOrDefaultAsync(ct) ?? throw new PaymentSimulationException("This checkout is unavailable.");
    private static void Pending(SimulatedPayment p) { if(p.Provider=="card")throw new PaymentSimulationException("Card payment is no longer available. Choose another method."); if (p.Status != "pending" || p.ExpiresAt <= DateTime.UtcNow) throw new PaymentSimulationException("This checkout expired or was already completed. Start a new payment."); }
    public async Task<DemoVerificationView?> ViewAsync(int user, string stamp, SimulatedPayment payment, CancellationToken ct)
    {
        Enabled(); await Actor(user, stamp, ct);
        if (payment.UserId != user || payment.SecurityStamp != stamp) throw new PaymentSimulationException("This checkout is unavailable.");
        var v = await db.SimulatedPaymentVerifications.AsNoTracking().SingleOrDefaultAsync(v => v.PaymentId == payment.Id, ct);
        if (v is null || v.Status == "details") return null;
        string? demo = null;
        if (payment.Status == "pending" && v.Status == "active" && v.ExpiresAt > DateTime.UtcNow) { try { demo = ReadTicket(user, stamp, payment, v).Code; } catch (PaymentSimulationException) { } }
        return new(v.Nonce, v.MaskedAccount, v.ExpiresAt, v.NextSendAt, Math.Max(0, 5 - v.Attempts), Math.Max(0, 2 - v.Resends), v.Status, demo);
    }
    public async Task IssueAsync(int user, string stamp, DemoPaymentDetails form, CancellationToken ct)
    {
        Enabled(); Validator.ValidateObject(form, new ValidationContext(form), true);
        if (form.RequestId == Guid.Empty) throw new PaymentSimulationException("Refresh the payment form before continuing.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await Actor(user, stamp, ct); var payment = await Locked(user, form.Id, stamp, ct); Pending(payment);
        var account = ValidateDemo(payment.Provider, form);
        var current = await db.SimulatedPaymentVerifications.SingleOrDefaultAsync(v => v.PaymentId == payment.Id, ct);
        if (current is not null && current.RequestId == form.RequestId) { await tx.CommitAsync(ct); return; }
        if (current is not null) { CanResend(current); current.Resends++; }
        else { current = new() { PaymentId = payment.Id }; db.SimulatedPaymentVerifications.Add(current); }
        current.RequestId = form.RequestId; current.MaskedAccount = account.Masked; current.Outcome = account.Outcome;
        NewCode(user, stamp, payment, current);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task ResendAsync(int user, string stamp, DemoPaymentCommand form, CancellationToken ct)
    {
        Enabled(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await Actor(user, stamp, ct); var payment = await Locked(user, form.Id, stamp, ct); Pending(payment);
        var v = await db.SimulatedPaymentVerifications.SingleOrDefaultAsync(v => v.PaymentId == form.Id, ct) ?? throw new PaymentSimulationException("Enter demo payment details first.");
        Match(v, form.Nonce); if (v.Status != "active") throw new PaymentSimulationException("Start a new checkout.");
        CanResend(v); ReadTicket(user, stamp, payment, v, allowExpired: true); v.Resends++; NewCode(user, stamp, payment, v);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task ChangeDetailsAsync(int user, string stamp, DemoPaymentCommand form, CancellationToken ct)
    {
        Enabled(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await Actor(user, stamp, ct); var p = await Locked(user, form.Id, stamp, ct); Pending(p);
        var v = await db.SimulatedPaymentVerifications.SingleOrDefaultAsync(v => v.PaymentId == form.Id, ct) ?? throw new PaymentSimulationException("Enter payment details first.");
        Match(v, form.Nonce); v.Status = "details"; Clear(v); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task<string?> VerifyAsync(int user, string stamp, DemoPaymentCode form, CancellationToken ct)
    {
        Enabled(); Validator.ValidateObject(form, new ValidationContext(form), true);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var actor = await Actor(user, stamp, ct); var payment = await Locked(user, form.Id, stamp, ct);
        if (payment.Status != "pending") { await tx.CommitAsync(ct); return null; } // Idempotent response after success/cancel.
        if(payment.Provider=="card")throw new PaymentSimulationException("Card payment is no longer available. Choose another method.");
        if (payment.ExpiresAt <= DateTime.UtcNow) { payment.Status = "expired"; payment.CompletedAt = DateTime.UtcNow; await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return "Checkout expired. Start a new payment."; }
        var v = await db.SimulatedPaymentVerifications.SingleOrDefaultAsync(v => v.PaymentId == payment.Id, ct) ?? throw new PaymentSimulationException("Payment verification is required.");
        Match(v, form.Nonce);
        if (v.Status != "active" || v.CodeHash is null) throw new PaymentSimulationException("Payment verification is unavailable. Start a new checkout.");
        if (v.ExpiresAt <= DateTime.UtcNow) { await tx.CommitAsync(ct); return "The verification code expired. Request a new demo code."; }
        ReadTicket(user, stamp, payment, v);
        if (!CryptographicOperations.FixedTimeEquals(Digest(form.Code, v.Nonce), v.CodeHash))
        {
            v.Attempts++;
            if (v.Attempts >= 5) { v.Status = "locked"; Clear(v); payment.Status = "failed"; payment.CompletedAt = DateTime.UtcNow; }
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return v.Attempts >= 5 ? "Too many incorrect codes. No funds were added. Start a new checkout." : "Incorrect demo code. Try again; " + (5 - v.Attempts) + " attempts remain.";
        }
        v.VerifiedAt = DateTime.UtcNow; v.Status = "consumed"; Clear(v);
        await payments.FinishVerifiedAsync(actor, payment, v.Outcome, ct);
        await tx.CommitAsync(ct); return null;
    }
    public async Task CancelAsync(int user, string stamp, int id, CancellationToken ct)
    {
        Enabled(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await Actor(user, stamp, ct); var payment = await Locked(user, id, stamp, ct);
        if (payment.Status == "pending")
        {
            payment.Status = payment.ExpiresAt <= DateTime.UtcNow ? "expired" : "cancelled"; payment.CompletedAt = DateTime.UtcNow;
            var v = await db.SimulatedPaymentVerifications.SingleOrDefaultAsync(v => v.PaymentId == id, ct); if (v is not null) { v.Status = "consumed"; Clear(v); }
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
    }
    private void NewCode(int user, string stamp, SimulatedPayment p, SimulatedPaymentVerification v)
    {
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
        v.Nonce = Guid.NewGuid(); v.CodeHash = Digest(code, v.Nonce); v.ExpiresAt = DateTime.UtcNow.AddMinutes(2); if (v.ExpiresAt > p.ExpiresAt) v.ExpiresAt = p.ExpiresAt;
        v.NextSendAt = DateTime.UtcNow.AddSeconds(30); v.Status = "active"; v.VerifiedAt = null;
        v.ProtectedDemoCode = codes.Protect(JsonSerializer.Serialize(new Ticket(user, stamp, p.Id, v.Nonce, p.Amount, p.Provider, v.Outcome, v.MaskedAccount, code, v.ExpiresAt)));
    }
    private Ticket ReadTicket(int user, string stamp, SimulatedPayment p, SimulatedPaymentVerification v, bool allowExpired = false)
    {
        try
        {
            var t = JsonSerializer.Deserialize<Ticket>(codes.Unprotect(v.ProtectedDemoCode ?? ""));
            if (t is null || t.User != user || t.Stamp != stamp || t.Payment != p.Id || t.Nonce != v.Nonce || t.Amount != p.Amount || t.Provider != p.Provider || t.Outcome != v.Outcome || t.Masked != v.MaskedAccount || t.Expires != v.ExpiresAt || !allowExpired && t.Expires <= DateTime.UtcNow) throw new PaymentSimulationException("Verification changed. Start a new checkout.");
            return t;
        }
        catch (Exception e) when (e is CryptographicException or JsonException) { throw new PaymentSimulationException("Verification could not be read. Start a new checkout."); }
    }
    private static byte[] Digest(string code, Guid nonce) => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(code), nonce.ToByteArray(), 100_000, HashAlgorithmName.SHA256, 32);
    private static void Clear(SimulatedPaymentVerification v) { v.CodeHash = null; v.ProtectedDemoCode = null; }
    private static void Match(SimulatedPaymentVerification v, Guid nonce) { if (nonce == Guid.Empty || v.Nonce != nonce) throw new PaymentSimulationException("This code was replaced or changed. Refresh the checkout."); }
    private static void CanResend(SimulatedPaymentVerification v) { if (v.Attempts >= 5 || v.Resends >= 2) throw new PaymentSimulationException("Verification limit reached. Start a new checkout."); if (v.NextSendAt > DateTime.UtcNow) throw new PaymentSimulationException("Wait 30 seconds before requesting another code."); }
    private static DemoAccount ValidateDemo(string provider, DemoPaymentDetails form)
    {
        if (provider == "card")
        {
            var number = (form.CardNumber ?? "").Replace(" ", "").Replace("-", "");
            var masked = number switch { "4242424242424242" => "Visa •••• 4242", "5555555555554444" => "Mastercard •••• 4444", "4000000000000002" => "Visa •••• 0002", _ => throw new PaymentSimulationException("Use a supplied demo card number. Real payment details are not accepted.") };
            if (string.IsNullOrWhiteSpace(form.Cardholder) || form.Cardholder.Trim().Length < 2 || form.Cardholder.Length > 70) throw new PaymentSimulationException("Enter a demo cardholder name.");
            if (form.Cvv != "123") throw new PaymentSimulationException("Use demo security code 123. Never enter a real CVV.");
            if (!DateTime.TryParseExact(form.Expiry, "MM/yy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry)) throw new PaymentSimulationException("Enter a future expiry as MM/YY.");
            var now = BookingTime.JordanNow; if (expiry.Year * 12 + expiry.Month < now.Year * 12 + now.Month || expiry.Year > now.Year + 15) throw new PaymentSimulationException("Use a future demo expiry date.");
            return new(masked, number == "4000000000000002" ? "failed" : "succeeded");
        }
        if (form.DemoPin != "1234") throw new PaymentSimulationException("Use demo approval code 1234, never your real wallet or bank PIN.");
        return provider switch
        {
            "orange_money" when form.WalletNumber == "0770000000" => new("Orange Money •••• 0000", "succeeded"),
            "orange_money" when form.WalletNumber == "0770000001" => new("Orange Money •••• 0001", "failed"),
            "cliq" when form.WalletNumber == "nexus.demo" => new("CliQ demo alias", "succeeded"),
            "cliq" when form.WalletNumber == "nexus.decline" => new("CliQ decline demo", "failed"),
            _ => throw new PaymentSimulationException("Use the supplied demo wallet or CliQ alias. Real accounts are not accepted.")
        };
    }
}
