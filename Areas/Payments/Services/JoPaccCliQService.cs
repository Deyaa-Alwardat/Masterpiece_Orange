using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class JoPaccCliQService(
    NexusDbContext db,
    JoPaccCliQOptions options,
    JoPaccCliQGateway gateway,
    MemberBookingsService memberBookings,
    IBookingWorkflowService bookingWorkflow,
    ConsultationWorkflowService consultationWorkflow)
{
    public bool Enabled => options.Ready;
    public string Mode => options.EffectiveMode;

    public async Task<JoPaccTransaction> InitiateAsync(
        int userId,
        string stamp,
        Guid requestId,
        string debtorAlias,
        decimal amount,
        int? reservationId,
        string kind,
        int? invoiceId,
        string? subscriptionPlanCode,
        CancellationToken ct)
    {
        if (!options.Ready) throw new JoPaccException("JoPACC CliQ Sandbox is currently unavailable.");
        if (requestId == Guid.Empty) throw new JoPaccException("Refresh the checkout form and try again.");

        var cleanAlias = (debtorAlias ?? "").Trim();
        if (cleanAlias.Length is < 3 or > 60)
            throw new JoPaccException("Enter a valid CliQ alias or Jordanian mobile number (e.g. 0790000000 or nexus.demo).");

        // Serialize duplicate request IDs before contacting any payment provider.
        await using var sqlTx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={userId}", ct);
        var existing = await db.JoPaccTransactions.AsNoTracking()
            .SingleOrDefaultAsync(t => t.UserId == userId && t.RequestId == requestId, ct);
        if (existing is not null) { await sqlTx.CommitAsync(ct); return existing; }

        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId && u.Status == "active" && u.SecurityStamp == stamp, ct)
            ?? throw new JoPaccException("Sign in again before continuing.");

        decimal resolvedAmount = decimal.Round(amount, 2);
        int? bookingId = null;
        int? consultationId = null;
        int? companyId = null;
        int? targetInvoiceId = null;
        string? planCode = null;
        string description = "NEXUS wallet top-up";

        if (user.Role == "company")
        {
            if (!user.CompanyId.HasValue) throw new JoPaccException("An approved company account is required.");
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={user.CompanyId.Value}", ct);
            if (!await db.Companies.AnyAsync(c => c.Id == user.CompanyId.Value && c.Status == "approved", ct))
                throw new JoPaccException("An approved company account is required.");
        }

        if (invoiceId.HasValue)
        {
            if (user.Role != "company" || !user.CompanyId.HasValue)
                throw new JoPaccException("Only approved company accounts can pay company invoices.");
            var invoice = await db.CompanyInvoices.AsNoTracking()
                .SingleOrDefaultAsync(i => i.Id == invoiceId.Value && i.CompanyId == user.CompanyId.Value, ct)
                ?? throw new JoPaccException("Invoice not found.");
            if (invoice.Status is not ("issued" or "overdue") || invoice.Total <= 0 || invoice.Currency != "JOD")
                throw new JoPaccException("This invoice is already paid or unavailable.");
            if (await db.PaymentAttempts.AnyAsync(p => p.InvoiceId == invoice.Id && p.Status == "pending", ct))
                throw new JoPaccException("A payment is already under review for this invoice.");
            var pendingInvoice = await db.JoPaccTransactions.AsNoTracking()
                .Where(t => t.InvoiceId == invoice.Id && t.Status == "pending" && t.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).FirstOrDefaultAsync(ct);
            if (pendingInvoice is not null)
            {
                if (pendingInvoice.UserId != userId || pendingInvoice.CompanyId != user.CompanyId ||
                    pendingInvoice.Amount != invoice.Total || pendingInvoice.Currency != "JOD" || pendingInvoice.Mode != options.EffectiveMode)
                    throw new JoPaccException("An existing CliQ request requires review before starting another payment.");
                await sqlTx.CommitAsync(ct);
                return pendingInvoice;
            }
            resolvedAmount = invoice.Total;
            companyId = user.CompanyId.Value;
            targetInvoiceId = invoice.Id;
            description = $"Company invoice {invoice.InvoiceNumber}";
        }
        else if (!string.IsNullOrWhiteSpace(subscriptionPlanCode))
        {
            var code = subscriptionPlanCode.Trim().ToLowerInvariant();
            var plan = await db.SubscriptionPlans.AsNoTracking()
                .SingleOrDefaultAsync(p => p.Code == code && p.IsActive, ct)
                ?? throw new JoPaccException("Subscription plan not found.");
            if (plan.Price <= 0) throw new JoPaccException("Free plans do not require CliQ checkout.");
            if (plan.Currency != "JOD" || plan.BillingInterval is not ("month" or "year"))
                throw new JoPaccException("This plan is unavailable for CliQ.");
            if (user.Role == "company") companyId = user.CompanyId;
            var cutoff = DateTime.UtcNow;
            if (await db.Subscriptions.AnyAsync(t => (t.Status == "active" || t.Status == "pending") && t.PeriodEnd > cutoff &&
                (companyId.HasValue ? t.CompanyId == companyId : t.UserId == userId), ct) ||
                await db.JoPaccTransactions.AnyAsync(t => t.SubscriptionPlanCode != null && t.Status == "pending" && t.ExpiresAt > cutoff &&
                (companyId.HasValue ? t.CompanyId == companyId : t.UserId == userId), ct))
                throw new JoPaccException("An active subscription or pending payment already exists for this account.");
            resolvedAmount = plan.Price;
            planCode = plan.Code;
            description = $"NEXUS {plan.Name} subscription";
        }
        else if (reservationId.HasValue)
        {
            if (user.Role != "user") throw new JoPaccException("Member reservation checkout requires a member account.");
            var details = await memberBookings.DetailsAsync(userId, stamp, reservationId.Value, kind, null, ct);
            var item = details?.Item;
            if (item?.CanPay != true) throw new JoPaccException("This reservation is no longer available for payment.");
            resolvedAmount = item.Total;
            bookingId = kind == "spaces" ? item.Id : null;
            consultationId = kind == "sessions" ? item.Id : null;
            // Resume the same authenticated member's active checkout instead of issuing a second provider request.
            // The enclosing serializable transaction and user lock stay in place.
            var pendingReservation = await db.JoPaccTransactions.AsNoTracking()
                .Where(t => t.UserId == userId && t.Status == "pending" && t.ExpiresAt > DateTime.UtcNow &&
                    ((bookingId.HasValue && t.BookingId == bookingId) || (consultationId.HasValue && t.ConsultationId == consultationId)))
                .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).FirstOrDefaultAsync(ct);
            if (pendingReservation is not null)
            {
                if (pendingReservation.Amount != resolvedAmount || pendingReservation.Currency != "JOD" || pendingReservation.Mode != options.EffectiveMode)
                    throw new JoPaccException("An existing CliQ request requires review before starting another payment.");
                await sqlTx.CommitAsync(ct);
                return pendingReservation;
            }
            description = kind == "spaces" ? $"Workspace booking B-{item.Id}" : $"Expert session S-{item.Id}";
        }
        else if (user.Role != "user")
        {
            throw new JoPaccException("Choose an invoice or subscription to pay.");
        }

        if (resolvedAmount is < 1 or > 2000)
            throw new JoPaccException("JoPACC Sandbox accepts amounts between 1.00 and 2,000.00 JOD.");

        // Keep the provider idempotency reference stable across simultaneous retries.
        var txRef = $"NX-CLIQ-{userId}-{requestId:N}";
        var initResult = await gateway.InitiateAsync(txRef, resolvedAmount, cleanAlias, description, ct);
        var now = DateTime.UtcNow;

        var record = new JoPaccTransaction
        {
            RequestId = requestId,
            TransactionReference = txRef,
            UserId = userId,
            CompanyId = companyId,
            BookingId = bookingId,
            ConsultationId = consultationId,
            InvoiceId = targetInvoiceId,
            SubscriptionPlanCode = planCode,
            Amount = resolvedAmount,
            Currency = "JOD",
            Status = initResult.Status == "succeeded" ? "pending" : initResult.Status,
            Mode = options.EffectiveMode,
            DebtorAlias = cleanAlias,
            CreditorIban = options.CreditorIban,
            PurposeCode = options.PurposeCode,
            MessageId = initResult.MessageId,
            ConfirmationId = initResult.ConfirmationId,
            ErrorCode = initResult.ErrorCode,
            ErrorMessage = initResult.ErrorMessage,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(15),
            ConfirmedAt = initResult.Status == "failed" ? now : null
        };
        db.JoPaccTransactions.Add(record);
        db.AuditLog.Add(new AuditLog
        {
            ActorId = userId,
            Action = "jopacc_cliq_initiated",
            Detail = $"{txRef}: {resolvedAmount:0.00} JOD ({record.Mode}), msg={initResult.MessageId}, status={record.Status}"
        });
        await db.SaveChangesAsync(ct);

        if (initResult.Status == "succeeded")
        {
            await SettleSucceededAsync(record, userId, stamp, initResult.ConfirmationId ?? initResult.MessageId, ct);
        }

        await sqlTx.CommitAsync(ct);
        return record;
    }

    public async Task<JoPaccTransaction?> ConfirmAsync(int id, int userId, string stamp, CancellationToken ct)
    {
        await using var sqlTx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var txRow = await db.JoPaccTransactions
            .FromSqlInterpolated($"SELECT * FROM dbo.jopacc_transactions WITH (UPDLOCK, HOLDLOCK) WHERE id={id} AND user_id={userId}")
            .SingleOrDefaultAsync(ct);
        if (txRow is null)
        {
            await sqlTx.CommitAsync(ct);
            return null;
        }

        if (txRow.Status != "pending")
        {
            await sqlTx.CommitAsync(ct);
            return txRow; // Idempotent: already succeeded, failed, cancelled, or expired
        }

        if (txRow.ExpiresAt <= DateTime.UtcNow)
        {
            txRow.Status = "expired";
            txRow.ConfirmedAt = DateTime.UtcNow;
            txRow.ErrorCode = "EXPIRED";
            txRow.ErrorMessage = "The 15-minute CliQ confirmation window expired.";
            await db.SaveChangesAsync(ct);
            await sqlTx.CommitAsync(ct);
            return txRow;
        }

        var statusResult = await gateway.ConfirmStatusAsync(txRow.MessageId ?? txRow.TransactionReference, txRow.DebtorAlias, ct);
        if (statusResult.Status == "pending")
        {
            await sqlTx.CommitAsync(ct);
            return txRow;
        }

        if (statusResult.Status == "failed")
        {
            txRow.Status = "failed";
            txRow.ConfirmedAt = DateTime.UtcNow;
            txRow.ErrorCode = statusResult.ErrorCode ?? "RJCT";
            txRow.ErrorMessage = statusResult.ErrorMessage ?? "JoPACC Sandbox declined the CliQ payment.";
            db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "jopacc_cliq_failed", Detail = $"{txRow.TransactionReference}: {txRow.ErrorCode}" });
            await db.SaveChangesAsync(ct);
            await sqlTx.CommitAsync(ct);
            return txRow;
        }

        await SettleSucceededAsync(txRow, userId, stamp, statusResult.ConfirmationId ?? txRow.MessageId ?? txRow.TransactionReference, ct);
        await sqlTx.CommitAsync(ct);
        return txRow;
    }

    public async Task<JoPaccTransaction?> GetAsync(int id, int userId, CancellationToken ct) =>
        await db.JoPaccTransactions.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct);

    public async Task<bool> CancelAsync(int id, int userId, CancellationToken ct)
    {
        await using var sqlTx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var txRow = await db.JoPaccTransactions
            .FromSqlInterpolated($"SELECT * FROM dbo.jopacc_transactions WITH (UPDLOCK, HOLDLOCK) WHERE id={id} AND user_id={userId}")
            .SingleOrDefaultAsync(ct);
        if (txRow is null) { await sqlTx.CommitAsync(ct); return false; }
        if (txRow.Status == "pending")
        {
            txRow.Status = "cancelled";
            txRow.ConfirmedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        await sqlTx.CommitAsync(ct);
        return true;
    }

    private async Task SettleSucceededAsync(JoPaccTransaction txRow, int userId, string stamp, string confirmationId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        txRow.Status = "succeeded";
        txRow.ConfirmationId = confirmationId;
        txRow.ConfirmedAt = now;

        if (txRow.InvoiceId.HasValue && txRow.CompanyId.HasValue)
        {
            await SettleCompanyInvoiceAsync(txRow, confirmationId, now, ct);
        }
        else if (!string.IsNullOrWhiteSpace(txRow.SubscriptionPlanCode))
        {
            await SettleSubscriptionAsync(txRow, userId, now, ct);
        }
        else
        {
            var credit = new WalletTransaction
            {
                UserId = userId,
                Type = "topup",
                Amount = txRow.Amount,
                Method = "transfer",
                Description = $"JoPACC CliQ Sandbox | {txRow.TransactionReference} | {confirmationId}"
            };
            db.WalletTransactions.Add(credit);
            await db.SaveChangesAsync(ct);
            txRow.WalletTransactionId = credit.Id;

            if (txRow.BookingId.HasValue)
            {
                var booking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(b => b.Id == txRow.BookingId.Value && b.UserId == userId, ct)
                    ?? throw new JoPaccException("The target booking could not be loaded.");
                await bookingWorkflow.PayFromWalletAsync(booking.Id, userId, ct, review: new BookingActionReview(booking.RowVersion, booking.TotalFee));
            }
            else if (txRow.ConsultationId.HasValue)
            {
                var session = await db.Consultations.AsNoTracking().SingleOrDefaultAsync(c => c.Id == txRow.ConsultationId.Value && c.UserId == userId, ct)
                    ?? throw new JoPaccException("The target session could not be loaded.");
                await consultationWorkflow.PayAsync(session.Id, userId, ct, review: new BookingActionReview(session.RowVersion, session.TotalFee));
            }
        }

        db.Notifications.Add(new Notification
        {
            UserId = userId,
            BookingId = txRow.BookingId,
            ConsultationId = txRow.ConsultationId,
            Type = "paid",
            Title = "JoPACC CliQ payment confirmed",
            Body = $"{txRow.Amount:0.00} JOD settled ({txRow.TransactionReference}).",
            Href = txRow.InvoiceId.HasValue ? $"/Companies/Organisation/Invoice/{txRow.InvoiceId}" : "/Users/Wallet"
        });
        db.AuditLog.Add(new AuditLog
        {
            ActorId = userId,
            Action = "jopacc_cliq_confirmed",
            Detail = $"{txRow.TransactionReference}: {txRow.Amount:0.00} JOD confirmed (conf={confirmationId})."
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task SettleCompanyInvoiceAsync(JoPaccTransaction txRow, string confirmationId, DateTime now, CancellationToken ct)
    {
        var invoice = await db.CompanyInvoices.SingleOrDefaultAsync(i => i.Id == txRow.InvoiceId!.Value && i.CompanyId == txRow.CompanyId!.Value, ct)
            ?? throw new JoPaccException("Company invoice not found.");
        if (invoice.Status is not ("issued" or "overdue") || invoice.Total != txRow.Amount)
            throw new JoPaccException("Invoice state or total changed before settlement.");

        invoice.Status = "paid";
        invoice.PaidAt = now;
        db.PaymentAttempts.Add(new PaymentAttempt
        {
            UserId = txRow.UserId,
            InvoiceId = invoice.Id,
            Provider = "jopacc_cliq",
            IdempotencyKey = txRow.TransactionReference,
            Amount = txRow.Amount,
            Currency = "JOD",
            Status = "succeeded",
            ExternalPaymentId = confirmationId,
            CreatedAt = now,
            CompletedAt = now
        });

        var lines = await db.CompanyInvoiceLines.Where(l => l.InvoiceId == invoice.Id).ToListAsync(ct);
        foreach (var line in lines)
        {
            if (line.BookingId is int bId)
            {
                var booking = await db.Bookings.SingleOrDefaultAsync(b => b.Id == bId && b.CompanyId == invoice.CompanyId, ct);
                if (booking is not null && booking.PaymentStatus == "invoiced")
                {
                    booking.PaymentStatus = "paid";
                    booking.PaidAt = now;
                    if (booking.Status == "approved") booking.Status = "confirmed";
                }
            }
            if (line.ConsultationId is int cId)
            {
                var session = await db.Consultations.SingleOrDefaultAsync(c => c.Id == cId && c.CompanyId == invoice.CompanyId, ct);
                if (session is not null && session.PaymentStatus == "invoiced")
                {
                    session.PaymentStatus = "paid";
                    session.PaidAt = now;
                    if (session.Status == "approved") session.Status = "confirmed";
                }
            }
            if (line.SubscriptionId is int sId)
            {
                var sub = await db.Subscriptions.SingleOrDefaultAsync(s => s.Id == sId && s.CompanyId == invoice.CompanyId, ct);
                if (sub is not null && sub.Status == "pending")
                {
                    sub.Status = "active";
                    sub.UpdatedAt = now;
                }
            }
        }
    }

    private async Task SettleSubscriptionAsync(JoPaccTransaction txRow, int userId, DateTime now, CancellationToken ct)
    {
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(p => p.Code == txRow.SubscriptionPlanCode && p.IsActive, ct)
            ?? throw new JoPaccException("The subscription plan is no longer available.");
        if (plan.Price != txRow.Amount || plan.Currency != "JOD" || plan.BillingInterval is not ("month" or "year"))
            throw new JoPaccException("The subscription plan changed before settlement.");
        if (await db.Subscriptions.AnyAsync(t => (t.Status == "active" || t.Status == "pending") && t.PeriodEnd > now &&
            (txRow.CompanyId.HasValue ? t.CompanyId == txRow.CompanyId : t.UserId == userId), ct))
            throw new JoPaccException("An active subscription already exists for this account.");
        var periodEnd = plan.BillingInterval == "year" ? now.AddYears(1) : now.AddMonths(1);
        db.Subscriptions.Add(new Subscription
        {
            UserId = txRow.CompanyId.HasValue ? null : userId,
            CompanyId = txRow.CompanyId,
            PlanCode = plan.Code,
            Status = "active",
            Provider = "jopacc_cliq",
            StartedAt = now,
            PeriodStart = now,
            PeriodEnd = periodEnd,
            CreatedAt = now,
            UpdatedAt = now
        });
    }
}
