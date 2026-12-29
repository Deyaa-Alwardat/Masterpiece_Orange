using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class PayPalPaymentService(NexusDbContext db, PayPalOptions options, PayPalGateway gateway, MemberBookingsService reservations)
{
    private async Task ActiveAsync(int userId, string stamp, CancellationToken ct)
    {
        if (!options.Enabled || !await db.Users.AnyAsync(u => u.Id == userId && u.Role == "user" && u.Status == "active" && u.SecurityStamp == stamp, ct))
            throw new PayPalException("Sign in with an active member account to continue.");
    }

    public async Task<PayPalPayment?> ReadAsync(int userId, string stamp, Guid id, CancellationToken ct)
    {
        await ActiveAsync(userId, stamp, ct);
        return await db.Set<PayPalPayment>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && p.UserId == userId && p.CompanyInvoiceId == null, ct);
    }

    public async Task<PayPalPayment> StartAsync(int userId, string stamp, StartTestPayment form, CancellationToken ct)
    {
        await ActiveAsync(userId, stamp, ct);
        if (!options.Ready) throw new PayPalException("PayPal is not configured yet.");
        if (form.RequestId == Guid.Empty || form.Amount is < 1 or > 2000 || decimal.Round(form.Amount, 2) != form.Amount || form.Kind is not ("spaces" or "sessions"))
            throw new PayPalException("Choose an amount from 1 to 2,000 JOD with at most two decimal places.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await EnsureEnvironmentAsync(ct);
        var existing = await db.Set<PayPalPayment>().SingleOrDefaultAsync(p => p.UserId == userId && p.RequestId == form.RequestId && p.CompanyInvoiceId == null, ct);
        if (existing is not null)
        {
            if (existing.SecurityStamp != stamp) throw new PayPalException("Start a new checkout after changing your password.");
            return existing;
        }
        var payment = new PayPalPayment { UserId = userId, SecurityStamp = stamp, RequestId = form.RequestId, AmountJod = form.Amount, UsdPerJod = options.UsdPerJod, Environment = options.Mode, MerchantId = options.MerchantId };
        if (form.ReservationId.HasValue)
        {
            var page = await reservations.DetailsAsync(userId, stamp, form.ReservationId.Value, form.Kind, null, ct);
            if (page?.Item?.CanPay != true) throw new PayPalException("This reservation is no longer available for payment.");
            payment.AmountJod = page.Item.Total;
            payment.BookingId = form.Kind == "spaces" ? form.ReservationId : null;
            payment.ConsultationId = form.Kind == "sessions" ? form.ReservationId : null;
        }
        if (payment.AmountJod is < 1 or > 2000) throw new PayPalException("This amount is outside the checkout limit.");
        payment.AmountUsd = decimal.Round(payment.AmountJod * payment.UsdPerJod, 2, MidpointRounding.AwayFromZero);
        db.Add(payment); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return payment;
    }

    public async Task<string> CreateOrderAsync(int userId, string stamp, Guid id, CancellationToken ct)
    {
        await ActiveAsync(userId, stamp, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await LockedAsync(userId, stamp, id, ct);
        EnsurePaymentEnvironment(payment);
        if (payment.SecurityStamp != stamp) throw new PayPalException("Start a new checkout after changing your password.");
        if (payment.Status != "pending" || payment.CreatedAt.AddMinutes(30) < DateTime.UtcNow) throw new PayPalException("This checkout has ended. Check its status or start a new checkout.");
        if (payment.OrderId is null)
        {
            payment.OrderId = await gateway.CreateAsync(payment, ct);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct); return payment.OrderId;
    }

    public async Task<PayPalPayment> AbandonAsync(int userId, string stamp, Guid id, CancellationToken ct)
    {
        await ActiveAsync(userId, stamp, ct);
        await EnsureEnvironmentAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await LockedAsync(userId, stamp, id, ct);
        EnsurePaymentEnvironment(payment);
        if (payment.SecurityStamp != stamp) throw new PayPalException("Start a new checkout after changing your password.");
        if (payment.Status == "expired") return payment;
        if (payment.Status != "pending" || payment.CaptureId is not null || payment.WalletTransactionId is not null)
            throw new PayPalException("This payment is already confirmed or needs review. Check its status before changing methods.");
        if (payment.OrderId is not null)
        {
            using var order = await gateway.SendAsync(HttpMethod.Get, "v2/checkout/orders/" + payment.OrderId, null, null, ct);
            if (!CompanyPayPalSandboxService.CanAbandonOrder(order.RootElement, payment))
                throw new PayPalException("PayPal has not verified this order as unpaid and unapproved. Check its payment status before changing methods.");
        }
        payment.Status = "expired";
        payment.CompletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return payment;
    }

    public async Task<PayPalPayment> ConfirmAsync(int userId, string stamp, Guid id, bool capture, CancellationToken ct)
    {
        await ActiveAsync(userId, stamp, ct);
        return await ConfirmCoreAsync(userId, stamp, id, capture, ct);
    }

    internal Task<PayPalPayment> ReconcileAsync(PayPalPayment payment, CancellationToken ct) => ConfirmCoreAsync(payment.UserId, "", payment.Id, false, ct);

    private async Task<PayPalPayment> ConfirmCoreAsync(int userId, string stamp, Guid id, bool capture, CancellationToken ct)
    {
        await EnsureEnvironmentAsync(ct);
        // A row lock serializes confirmations; stable provider request IDs also survive process/network failures.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await LockedAsync(userId, stamp, id, ct);
        EnsurePaymentEnvironment(payment);
        if (payment.Status == "completed") return payment;
        if (payment.Status != "pending") throw new PayPalException("This checkout has ended. Choose a new payment method.");
        if (payment.OrderId is null) throw new PayPalException("Start PayPal checkout first.");
        using var order = await gateway.SendAsync(HttpMethod.Get, "v2/checkout/orders/" + payment.OrderId, null, null, ct);
        var state = order.RootElement.GetProperty("status").GetString();
        System.Text.Json.JsonDocument? captured = null;
        try
        {
            if (state != "COMPLETED")
            {
                if (!capture || payment.SecurityStamp != stamp || state != "APPROVED") throw new PayPalException("PayPal has not completed this payment. No funds have been added.");
                if (payment.CreatedAt.AddMinutes(30) < DateTime.UtcNow) throw new PayPalException("Checkout expired before capture. Start a new checkout.");
                captured = await gateway.SendAsync(HttpMethod.Post, "v2/checkout/orders/" + payment.OrderId + "/capture", new { }, payment.Id.ToString("N") + "p", ct);
            }
            payment.CaptureId = PayPalGateway.VerifyCapture((captured ?? order).RootElement, payment);
            var credit = new WalletTransaction { UserId = userId, Type = "topup", Amount = payment.AmountJod, Method = "transfer",
                Description = (payment.Environment == "Sandbox" ? "PAYPAL SANDBOX | " : "PayPal | ") + payment.CaptureId };
            db.WalletTransactions.Add(credit); await db.SaveChangesAsync(ct);
            payment.WalletTransactionId = credit.Id; payment.Status = "completed"; payment.CompletedAt = DateTime.UtcNow;
            db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "paypal_verified", Detail = "PayPal checkout " + payment.Id + " credited once." });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return payment;
        }
        finally { captured?.Dispose(); }
    }

    private async Task EnsureEnvironmentAsync(CancellationToken ct)
    {
        if (!options.Ready) throw new PayPalException("PayPal is not configured yet.");
        if (!options.Sandbox && (await db.Settings.AnyAsync(s => s.Name == "nexus_development_dataset", ct) ||
            await db.SimulatedPayments.AnyAsync(p => p.Status == "succeeded", ct) ||
            await db.Set<PayPalPayment>().AnyAsync(p => p.Environment == "Sandbox" && p.Status == "completed", ct)))
            throw new PayPalException("Live PayPal requires a separate wallet database without demo funds. Contact platform support.");
    }

    private void EnsurePaymentEnvironment(PayPalPayment payment)
    {
        if (payment.Environment != options.Mode || payment.MerchantId != options.MerchantId)
            throw new PayPalException("This checkout belongs to another PayPal environment or merchant.");
    }

    private async Task<PayPalPayment> LockedAsync(int userId, string stamp, Guid id, CancellationToken ct) =>
        await db.Set<PayPalPayment>().FromSqlInterpolated($"SELECT * FROM paypal_payments WITH (UPDLOCK, ROWLOCK) WHERE Id={id} AND UserId={userId} AND CompanyInvoiceId IS NULL")
            .SingleOrDefaultAsync(ct) ?? throw new PayPalException("Checkout not found.");
}
