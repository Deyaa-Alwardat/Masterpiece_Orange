using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

// Recover completed captures when the browser closes or a local commit fails.
// This worker only reads provider status: it never captures/charges a pending order.
public sealed class PayPalReconciliationWorker(IServiceScopeFactory scopes, PayPalOptions options, ILogger<PayPalReconciliationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (!options.Ready) continue;
                try
                {
                    using var scope = scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
                    // Only unresolved company reviews need further GETs. Captured reviews stay with finance.
                    var payments = await db.Set<PayPalPayment>().AsNoTracking().Where(p =>
                        ((p.Status == "pending" && (p.OrderId != null || p.CompanyInvoiceId != null)) ||
                         (p.Status == "review" && p.CompanyInvoiceId != null && p.OrderId != null && p.CaptureId == null)) &&
                        p.Environment == options.Mode && p.MerchantId == options.MerchantId && p.NextCheckAt <= DateTime.UtcNow && p.CreatedAt >= DateTime.UtcNow.AddDays(-29))
                        .OrderBy(p => p.NextCheckAt).Take(20).ToListAsync(stoppingToken);
                    foreach (var payment in payments)
                    {
                        using var paymentScope = scopes.CreateScope();
                        try
                        {
                            if (payment.CompanyInvoiceId.HasValue)
                                await paymentScope.ServiceProvider.GetRequiredService<CompanyPayPalSandboxService>().ReconcileAsync(payment, stoppingToken);
                            else
                                await paymentScope.ServiceProvider.GetRequiredService<PayPalPaymentService>().ReconcileAsync(payment, stoppingToken);
                        }
                        catch (PayPalException) { /* Unapproved and pending captures do not create credit. */ }
                        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                        { logger.LogWarning("PayPal recovery deferred for {CheckoutId}: {ErrorType}", payment.Id, ex.GetType().Name); }
                        await db.Set<PayPalPayment>().Where(p => p.Id == payment.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.NextCheckAt, DateTime.UtcNow.AddMinutes(5)), stoppingToken);
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                { logger.LogWarning("PayPal recovery cycle unavailable: {ErrorType}", ex.GetType().Name); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping Visual Studio or the host is a normal shutdown, not a failed payment.
        }
    }
}
