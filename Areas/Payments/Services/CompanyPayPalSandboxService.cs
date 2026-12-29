using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

// Company workspace invoices go to the company ledger, never the member wallet.
public sealed class CompanyPayPalSandboxService(NexusDbContext db, PayPalOptions options, PayPalGateway gateway, IConfiguration configuration)
{
    private const string Provider = "paypal_sandbox";
    public bool Enabled => options.Sandbox && options.Ready && configuration.GetValue("CompanyPayments:PayPalSandboxEnabled", false);
    public string ClientId => options.ClientId;
    private DbSet<PayPalPayment> Payments => db.Set<PayPalPayment>();

    private void EnsureEnabled()
    {
        if (!Enabled) throw new PayPalException("Company PayPal Sandbox is not available.");
    }

    private IQueryable<int> Companies(int actor, string stamp) =>
        from u in db.Users
        join c in db.Companies on u.CompanyId equals c.Id
        join m in db.CompanyMembers on c.Id equals m.CompanyId
        where u.Id == actor && u.Role == "company" && u.Status == "active" && u.SecurityStamp == stamp &&
              c.Status == "approved" && m.UserId == actor && m.IsAdmin
        select c.Id;

    private async Task<CompanyInvoice> InvoiceAsync(int invoiceId, CancellationToken ct) =>
        await db.CompanyInvoices.FromSqlInterpolated($"SELECT * FROM dbo.company_invoices WITH (UPDLOCK, HOLDLOCK) WHERE id={invoiceId}")
            .SingleOrDefaultAsync(ct) ?? throw new PayPalException("Invoice not found.");

    private static string Key(Guid id) => "paypal-company-" + id.ToString("N");
    private enum OrderAction { Wait, Close, Review, Capture, Verify }

    // Recheck both deadlines after network I/O. A late receipt is evidence for
    // finance, not permission to reopen a checkout or settle an invoice.
    private static bool CanSettle(PayPalPayment payment, DateTime? payBy, DateTime now) =>
        payment.Status == "pending" && payment.CreatedAt.AddMinutes(30) > now && payBy > now;

    // Absence of a receipt is not evidence that an approved order was never captured.
    private static OrderAction DecideOrder(JsonElement order, PayPalPayment payment, bool expired, bool canCapture)
    {
        if (order.ValueKind != JsonValueKind.Object ||
            !order.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String || id.GetString() != payment.OrderId ||
            !order.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String)
            throw new PayPalException("PayPal could not verify this order. Do not pay again.");

        var state = status.GetString();
        if (state == "COMPLETED") return OrderAction.Verify;
        var reviewing = payment.Status == "review";
        var noPaymentReported = order.TryGetProperty("purchase_units", out var units) &&
            units.ValueKind == JsonValueKind.Array && units.GetArrayLength() == 1 &&
            units[0].ValueKind == JsonValueKind.Object &&
            units[0].TryGetProperty("custom_id", out var reference) && reference.ValueKind == JsonValueKind.String &&
            reference.GetString() == payment.Id.ToString("N") && !units[0].TryGetProperty("payments", out _);
        if (noPaymentReported && (state == "VOIDED" || !reviewing && expired && (state is "CREATED" or "SAVED")))
            return OrderAction.Close;
        if (reviewing) return OrderAction.Wait;
        if (expired) return OrderAction.Review;
        return state == "APPROVED" && canCapture && noPaymentReported ? OrderAction.Capture : OrderAction.Wait;
    }
    internal static bool CanAbandonOrder(JsonElement order, PayPalPayment payment)
    {
        if (payment.Status != "pending" || payment.CaptureId is not null || payment.WalletTransactionId is not null) return false;
        if (DecideOrder(order, payment, true, false) == OrderAction.Close) return true;
        // PayPal can create a CAPTURE-intent order awaiting payer interaction before
        // the customer approves it. No authorization or capture exists at this stage.
        // The same invoice/payment lock blocks all local capture paths when we close it.
        return order.TryGetProperty("status", out var status) && status.GetString() == "PAYER_ACTION_REQUIRED" &&
            order.TryGetProperty("intent", out var intent) && intent.ValueKind == JsonValueKind.String && intent.GetString() == "CAPTURE" &&
            order.TryGetProperty("purchase_units", out var units) && units.ValueKind == JsonValueKind.Array && units.GetArrayLength() == 1 &&
            units[0].ValueKind == JsonValueKind.Object &&
            units[0].TryGetProperty("custom_id", out var reference) && reference.ValueKind == JsonValueKind.String &&
            reference.GetString() == payment.Id.ToString("N") && !units[0].TryGetProperty("payments", out _);
    }
    private async Task<Booking?> EligibleBooking(CompanyInvoice invoice, CancellationToken ct)
    {
        if (invoice.Status is not ("issued" or "overdue") || invoice.Currency != "JOD" || invoice.Total is < 1 or > 2000) return null;
        var lines = await db.CompanyInvoiceLines.Where(l => l.InvoiceId == invoice.Id).Take(2).ToListAsync(ct);
        if (lines.Count != 1 || lines[0].BookingId is not int id || lines[0].Amount != invoice.Total ||
            lines[0].ConsultationId.HasValue || lines[0].SubscriptionId.HasValue) return null;
        return await db.Bookings.SingleOrDefaultAsync(b => b.Id == id && b.CompanyId == invoice.CompanyId &&
            b.Payer == "company" && b.Status == "approved" && b.PaymentStatus == "invoiced" && b.TotalFee == invoice.Total, ct);
    }

    public async Task<bool> CanStartAsync(int invoiceId, CancellationToken ct)
    {
        if (!Enabled) return false;
        var invoice = await db.CompanyInvoices.AsNoTracking().SingleOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (invoice is null) return false;
        var booking = await EligibleBooking(invoice, ct);
        return booking?.PayBy is DateTime deadline && deadline > DateTime.UtcNow;
    }

    public async Task<PayPalPayment?> ReadAsync(int actor, string stamp, Guid id, CancellationToken ct)
    {
        EnsureEnabled();
        return await (from p in Payments.AsNoTracking()
                      join i in db.CompanyInvoices on p.CompanyInvoiceId equals i.Id
                      where p.Id == id && p.UserId == actor && p.SecurityStamp == stamp &&
                            p.Environment == options.Mode && p.MerchantId == options.MerchantId &&
                            Companies(actor, stamp).Contains(i.CompanyId)
                      select p).SingleOrDefaultAsync(ct);
    }

    public async Task<PayPalPayment> StartAsync(int actor, string stamp, int invoiceId, CancellationToken ct)
    {
        EnsureEnabled();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invoice = await InvoiceAsync(invoiceId, ct);
        if (!await Companies(actor, stamp).ContainsAsync(invoice.CompanyId, ct)) throw new UnauthorizedAccessException();
        var current = await Payments.SingleOrDefaultAsync(p => p.CompanyInvoiceId == invoiceId && (p.Status == "pending" || p.Status == "review"), ct);
        if (current is not null)
        {
            if (current.UserId != actor || current.SecurityStamp != stamp || current.Environment != options.Mode || current.MerchantId != options.MerchantId)
                throw new PayPalException("This invoice already has a checkout. Ask the company administrator to review it.");
            await tx.CommitAsync(ct);
            return current;
        }
        if (await db.PaymentAttempts.AnyAsync(a => a.InvoiceId == invoiceId && (a.Status == "pending" || a.Status == "succeeded"), ct))
            throw new PayPalException("This invoice already has a payment reference. Check its status before trying again.");
        var booking = await EligibleBooking(invoice, ct);
        if (booking?.PayBy is not DateTime due || due <= DateTime.UtcNow) throw new PayPalException("This invoice is no longer payable in PayPal Sandbox.");
        var payment = new PayPalPayment
        {
            UserId = actor, SecurityStamp = stamp, RequestId = Guid.NewGuid(), Environment = options.Mode, MerchantId = options.MerchantId,
            CompanyInvoiceId = invoiceId, AmountJod = invoice.Total, UsdPerJod = options.UsdPerJod,
            AmountUsd = decimal.Round(invoice.Total * options.UsdPerJod, 2, MidpointRounding.AwayFromZero)
        };
        db.Add(payment);
        db.PaymentAttempts.Add(new PaymentAttempt { UserId = actor, InvoiceId = invoiceId, Provider = Provider,
            IdempotencyKey = Key(payment.Id), Amount = invoice.Total, Currency = invoice.Currency, Status = "pending" });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return payment;
    }

    public async Task<string> CreateOrderAsync(int actor, string stamp, Guid id, CancellationToken ct)
    {
        var visible = await ReadAsync(actor, stamp, id, ct) ?? throw new PayPalException("Checkout not found.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invoice = await InvoiceAsync(visible.CompanyInvoiceId!.Value, ct);
        if (!await Companies(actor, stamp).ContainsAsync(invoice.CompanyId, ct)) throw new UnauthorizedAccessException();
        var payment = await Payments.SingleAsync(p => p.Id == id, ct);
        var booking = await EligibleBooking(invoice, ct);
        if (!CanSettle(payment, booking?.PayBy, DateTime.UtcNow))
            throw new PayPalException("This checkout is no longer payable. Check its status.");
        if (payment.OrderId is null)
        {
            payment.OrderId = await gateway.CreateAsync(payment, ct);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return payment.OrderId;
    }

    // Explicit method change releases only an unstarted or provider-verified uncaptured order.
    public async Task<int> AbandonUnstartedAsync(int actor, string stamp, Guid id, CancellationToken ct)
    {
        var visible=await ReadAsync(actor,stamp,id,ct)??throw new PayPalException("Checkout not found.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var invoice=await InvoiceAsync(visible.CompanyInvoiceId!.Value,ct);
        if(!await Companies(actor,stamp).ContainsAsync(invoice.CompanyId,ct))throw new UnauthorizedAccessException();
        var current=await Payments.SingleAsync(p=>p.Id==id && p.CompanyInvoiceId==invoice.Id,ct);
        if(current.UserId!=actor||current.SecurityStamp!=stamp||current.Environment!=options.Mode||current.MerchantId!=options.MerchantId)throw new UnauthorizedAccessException();
        if(current.Status=="expired"){await tx.CommitAsync(ct);return invoice.Id;}
        if(current.Status!="pending"||current.CaptureId is not null)
            throw new PayPalException("This payment is already confirmed or needs review. Check its status before changing methods.");
        var attempt=await db.PaymentAttempts.SingleAsync(a=>a.InvoiceId==invoice.Id&&a.IdempotencyKey==Key(current.Id)&&a.Provider==Provider,ct);
        if(attempt.Status!="pending"||attempt.ExternalPaymentId is not null)throw new PayPalException("The payment status changed. Check the invoice.");
        if(current.OrderId is not null)
        {
            EnsureEnabled();
            // Invoice lock serializes method changes with CreateOrder/Capture/Reconcile.
            using var order=await gateway.SendAsync(HttpMethod.Get,"v2/checkout/orders/"+current.OrderId,null,null,ct);
            if(!CanAbandonOrder(order.RootElement,current))
                throw new PayPalException("PayPal has not verified this order as unpaid and unapproved. Check its payment status before changing methods.");
        }
        ClosePending(current,attempt,DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return invoice.Id;
    }

    public async Task ConfirmAsync(int actor, string stamp, Guid id, bool capture, CancellationToken ct)
    {
        var payment = await ReadAsync(actor, stamp, id, ct) ?? throw new PayPalException("Checkout not found.");
        await ConfirmCoreAsync(payment, actor, stamp, capture, ct);
    }

    internal async Task ReconcileAsync(PayPalPayment payment, CancellationToken ct)
    {
        if (Enabled) await ConfirmCoreAsync(payment, null, null, false, ct);
    }

    private async Task ConfirmCoreAsync(PayPalPayment visible, int? actor, string? stamp, bool capture, CancellationToken ct)
    {
        EnsureEnabled();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invoice = await InvoiceAsync(visible.CompanyInvoiceId!.Value, ct);
        if (actor.HasValue && !await Companies(actor.Value, stamp!).ContainsAsync(invoice.CompanyId, ct)) throw new UnauthorizedAccessException();
        var payment = await Payments.SingleAsync(p => p.Id == visible.Id && p.CompanyInvoiceId == invoice.Id, ct);
        if (payment.Environment != options.Mode || payment.MerchantId != options.MerchantId) throw new PayPalException("Wrong PayPal merchant or environment.");
        var reviewing = payment.Status == "review" && payment.OrderId is not null;
        if ((payment.Status != "pending" && !reviewing) || payment.CaptureId is not null) return;
        var key = Key(payment.Id);
        var attempt = await db.PaymentAttempts.SingleAsync(a => a.IdempotencyKey == key && a.InvoiceId == invoice.Id && a.Provider == Provider, ct);
        if (attempt.Status != "pending" || attempt.ExternalPaymentId is not null) return;
        var booking = await EligibleBooking(invoice, ct);
        var now = DateTime.UtcNow;
        if (payment.OrderId is null)
        {
            if (!CanSettle(payment, booking?.PayBy, now)) { ClosePending(payment, attempt, now); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
            else if (actor.HasValue) throw new PayPalException("Open PayPal before checking for payment.");
            return;
        }

        using var order = await gateway.SendAsync(HttpMethod.Get, "v2/checkout/orders/" + payment.OrderId, null, null, ct);
        // The deadline can pass during the provider GET. Only the initiating user may capture.
        now = DateTime.UtcNow;
        var action = DecideOrder(order.RootElement, payment, !CanSettle(payment, booking?.PayBy, now),
            capture && actor == payment.UserId && payment.SecurityStamp == stamp && payment.AmountJod == invoice.Total);
        if (action == OrderAction.Close)
        {
            ClosePending(payment, attempt, now); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return;
        }
        if (action == OrderAction.Review)
        {
            // Keep the pending attempt as the invoice lock. A later GET may supply a verified receipt.
            payment.Status = "review";
            db.AuditLog.Add(new AuditLog { ActorId = payment.UserId, Action = "company_paypal_review",
                Detail = $"Expired sandbox checkout for company invoice {invoice.Id}. Capture unconfirmed; payment remains blocked for reconciliation." });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return;
        }
        if (action == OrderAction.Wait)
        {
            if (actor.HasValue && !reviewing) throw new PayPalException("PayPal has not confirmed payment. Check the existing checkout before retrying.");
            return;
        }
        JsonDocument? captured = null;
        try
        {
            if (action == OrderAction.Capture)
            {
                captured = await gateway.SendAsync(HttpMethod.Post, "v2/checkout/orders/" + payment.OrderId + "/capture", new { }, payment.Id.ToString("N") + "p", ct);
            }
            var captureId = PayPalGateway.VerifyCapture((captured ?? order).RootElement, payment);
            payment.CaptureId = captureId;
            attempt.ExternalPaymentId = captureId;
            now = DateTime.UtcNow;
            // Never reopen a cancelled/changed invoice after a late or recovered provider receipt.
            if (booking is null || invoice.Total != payment.AmountJod || attempt.Status != "pending" ||
                !CanSettle(payment, booking.PayBy, now))
            {
                payment.Status = "review";
                db.AuditLog.Add(new AuditLog { ActorId = payment.UserId, Action = "company_paypal_review", Detail = $"Verified sandbox capture needs review for company invoice {invoice.Id}." });
            }
            else
            {
                payment.Status = "completed"; payment.CompletedAt = now;
                attempt.Status = "succeeded"; attempt.UpdatedAt = now; attempt.CompletedAt = now;
                invoice.Status = "paid"; invoice.PaidAt = now;
                booking.Status = "confirmed"; booking.PaymentStatus = "paid"; booking.PaymentMethod = "invoice"; booking.PaidAt = now;
                db.Notifications.Add(new Notification { UserId = payment.UserId, Type = "paid", Title = "Company invoice paid in PayPal Sandbox",
                    Body = $"Test settlement verified for {invoice.InvoiceNumber}. No real money was transferred.", Href = $"/Companies/Organisation/Invoice?id={invoice.Id}" });
                db.AuditLog.Add(new AuditLog { ActorId = payment.UserId, Action = "company_paypal_verified", Detail = $"Sandbox settlement verified once for company invoice {invoice.Id}." });
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        finally { captured?.Dispose(); }
    }

    private static void ClosePending(PayPalPayment payment, PaymentAttempt attempt, DateTime now)
    {
        payment.Status = "expired"; payment.CompletedAt = now;
        if (attempt.Status == "pending") { attempt.Status = "cancelled"; attempt.UpdatedAt = now; attempt.CompletedAt = now; }
    }
}
