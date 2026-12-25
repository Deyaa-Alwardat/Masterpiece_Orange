using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class CompletedBookingsWorker(IServiceScopeFactory scopeFactory, ILogger<CompletedBookingsWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CompleteEndedItemsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not complete ended bookings or update loyalty points.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Stopping the application also cancels the wait between checks.
                break;
            }
        }
    }

    private async Task CompleteEndedItemsAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        var loyalty = scope.ServiceProvider.GetRequiredService<LoyaltyService>();
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);

        var bookings = (await db.Bookings.Where(item => item.Status == "confirmed" && item.PaymentStatus == "paid" && item.BookingDate <= today)
            .ToListAsync(ct)).Where(item => (item.BookingDate < today || item.EndTime.HasValue && item.EndTime.Value <= time) &&
            (!item.NoShowRecoveryEligible || item.PaymentMethod != "wallet" || item.CompanyId != null ||
             BookingTime.EndLocal(item).AddHours(24) <= now)).ToList();
        var consultations = (await db.Consultations.Where(item => item.Status == "confirmed" && item.PaymentStatus == "paid" && item.SessionDate <= today)
            .ToListAsync(ct)).Where(item => item.SessionDate.ToDateTime(item.SessionTime).AddHours(1) <= now).ToList();
        foreach (var booking in bookings)
        {
            var previousStatus = booking.Status;
            booking.Status = "completed";
            db.AuditLog.Add(new AuditLog
            {
                Action = "Booking status changed",
                Detail = $"Booking {booking.Id}: {previousStatus} -> {booking.Status}"
            });
        }
        foreach (var consultation in consultations) consultation.Status = "completed";
        if (bookings.Count != 0 || consultations.Count != 0) await db.SaveChangesAsync(ct);

        // Award completed activity once for every affected account; isolate failures per user.
        var userIds = bookings.Select(item => item.UserId).Concat(consultations.Select(item => item.UserId)).Distinct();
        foreach (var userId in userIds)
        {
            try
            {
                await loyalty.SyncPointsAsync(userId, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not sync loyalty points for user {UserId}.", userId);
            }
        }
    }
}
