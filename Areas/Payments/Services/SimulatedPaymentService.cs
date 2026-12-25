using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class SimulatedPaymentService(NexusDbContext db, IHostEnvironment environment, IConfiguration configuration,
    MemberBookingsService reservations, IBookingWorkflowService bookings, ConsultationWorkflowService sessions)
{
    // A production deployment cannot expose buttons that create simulated funds.
    public bool Enabled => environment.IsDevelopment() && configuration.GetValue("Payments:SimulationEnabled", false) && !(configuration.GetValue("PayPal:Enabled", false) && configuration["PayPal:Environment"] == "Live");

    public async Task<SimulatedPayment> StartAsync(int userId, StartTestPayment form, CancellationToken ct)
    {
        EnsureEnabled();
        if (form.Provider is not ("cliq" or "card")) throw new PaymentSimulationException("Choose an available payment method.");
        Validator.ValidateObject(form, new ValidationContext(form), true);
        if (form.RequestId == Guid.Empty || decimal.Round(form.Amount, 2) != form.Amount)
            throw new PaymentSimulationException("Use an amount from 1 to 2,000 JOD with at most two decimal places.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await ActiveMemberAsync(userId, ct);
        var existing = await db.SimulatedPayments.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId && x.RequestId == form.RequestId, ct);
        if (existing is not null)
        {
            if (existing.SecurityStamp != user.SecurityStamp) throw new PaymentSimulationException("Start a new checkout after changing your password.");
            return existing; // Retrying the same form returns the same checkout.
        }
        var payment = new SimulatedPayment
        {
            UserId = userId,
            SecurityStamp = user.SecurityStamp,
            RequestId = form.RequestId,
            Provider = form.Provider,
            Amount = form.Amount,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10)
        };
        if (form.ReservationId.HasValue)
        {
            var page = await reservations.DetailsAsync(userId, user.SecurityStamp, form.ReservationId.Value, form.Kind, null, ct);
            var item = page?.Item;
            if (item?.CanPay != true) throw new PaymentSimulationException("This reservation is no longer available for payment.");
            // The reservation price and version come from SQL, not posted fields.
            payment.Amount = item.Total;
            payment.TargetVersion = item.RowVersion;
            payment.BookingId = form.Kind == "spaces" ? item.Id : null;
            payment.ConsultationId = form.Kind == "sessions" ? item.Id : null;
            if (payment.Amount is < 1 or > 2000) throw new PaymentSimulationException("This amount is outside the test checkout limit.");
        }
        db.SimulatedPayments.Add(payment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return payment;
    }

    public async Task<SimulatedPayment?> ReadAsync(int userId, int id, CancellationToken ct)
    {
        var user = await ActiveMemberAsync(userId, ct);
        var payment = await db.SimulatedPayments.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        // Reading a checkout never creates funds. Only expiration is persisted here.
        if (payment?.Status == "pending" && (payment.ExpiresAt <= DateTime.UtcNow || payment.SecurityStamp != user.SecurityStamp))
        {
            payment.Status = "expired";
            payment.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return payment;
    }

    // Only the verified checkout flow calls this inside its existing transaction.
    internal async Task<SimulatedPayment> FinishVerifiedAsync(Core.Entities.Users.User user, SimulatedPayment payment, string outcome, CancellationToken ct)
    {
        EnsureEnabled();
        if (db.Database.CurrentTransaction is null || payment.UserId != user.Id || payment.SecurityStamp != user.SecurityStamp || payment.Status != "pending" || outcome is not ("succeeded" or "failed"))
            throw new PaymentSimulationException("Payment verification is required.");
        var userId = user.Id;
        if (outcome == "succeeded")
        {
            var credit = new WalletTransaction
            {
                UserId = userId,
                Type = "topup",
                Amount = payment.Amount,
                Method = payment.Provider == "card" ? "card" : "transfer",
                Description = $"SIMULATION ONLY | {MemberWalletPage.ProviderName(payment.Provider)} | TEST-{payment.Id}"
            };
            db.WalletTransactions.Add(credit);
            await db.SaveChangesAsync(ct);
            var review = new BookingActionReview(payment.TargetVersion ?? [], payment.Amount);
            // Existing booking rules run inside this same transaction. If payment fails,
            // the credit also rolls back; the user never receives an orphaned credit.
            if (payment.BookingId.HasValue && await bookings.PayFromWalletAsync(payment.BookingId.Value, userId, ct, review: review) is null)
                throw new PaymentSimulationException("This booking changed. Start a new checkout from My bookings.");
            if (payment.ConsultationId.HasValue && await sessions.PayAsync(payment.ConsultationId.Value, userId, ct, review: review) is null)
                throw new PaymentSimulationException("This session changed. Start a new checkout from My bookings.");
            payment.WalletTransactionId = credit.Id;
        }
        payment.Status = outcome;
        payment.CompletedAt = DateTime.UtcNow;
        db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "simulated_payment", Detail = $"TEST-{payment.Id}: {payment.Provider}, {payment.Status}" });
        await db.SaveChangesAsync(ct);
        return payment;
    }

    private async Task<Core.Entities.Users.User> ActiveMemberAsync(int id, CancellationToken ct) =>
        await db.Users.SingleOrDefaultAsync(x => x.Id == id && x.Role == "user" && x.Status == "active", ct)
        ?? throw new PaymentSimulationException("An active member account is required.");
    private void EnsureEnabled()
    {
        if (!Enabled) throw new PaymentSimulationException("Simulated payments are available only in development.");
    }
}

public sealed class PaymentSimulationException(string message) : Exception(message);
