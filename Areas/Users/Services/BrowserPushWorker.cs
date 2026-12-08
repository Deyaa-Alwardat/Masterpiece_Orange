using System.Security.Cryptography;
using Lib.Net.Http.WebPush;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class BrowserPushWorker(IServiceScopeFactory scopes, BrowserPushOptions options, IConfiguration configuration, ILogger<BrowserPushWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (options.Configured && configuration.GetValue("WebPush:AutomaticDelivery", true))
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await DeliverPendingAsync(scope.ServiceProvider.GetRequiredService<NexusDbContext>(), scope.ServiceProvider.GetRequiredService<BrowserPushService>(), scope.ServiceProvider.GetRequiredService<IBrowserPushSender>(), stoppingToken);
                }
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("WebPush:PollIntervalSeconds", 5), 1, 3600)), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogWarning("Browser notification processing failed ({ErrorType}). Will retry.", ex.GetType().Name);
                try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            }
        }
    }

    public static async Task DeliverPendingAsync(NexusDbContext db, BrowserPushService push, IBrowserPushSender sender, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var recent = now.AddDays(-2);
        var pending = await (from device in db.BrowserPushDevices.AsNoTracking()
            join user in db.Users on device.UserId equals user.Id
            join preference in db.UserPreferences on user.Id equals preference.UserId
            join notice in db.Notifications on user.Id equals notice.UserId
            where device.Enabled && (user.Role == "user" || user.Role == "expert" || user.Role == "owner") && user.Status == "active" && device.SecurityStamp == user.SecurityStamp &&
                notice.Id > device.FirstNotificationId && notice.CreatedAt >= recent && !notice.IsRead &&
                (preference.BookingAlerts || (notice.BookingId == null && notice.ConsultationId == null)) &&
                !db.BrowserPushDeliveries.Any(d => d.DeviceId == device.Id && d.NotificationId == notice.Id && (d.CompletedAt != null || d.Attempts >= 5 || d.RetryAt > now))
            orderby notice.Id, device.Id
            select new { Device = device, NoticeId = notice.Id, Role = user.Role }).Take(20).ToListAsync(ct);
        foreach (var item in pending)
        {
            var lease = DateTime.UtcNow.AddMinutes(1);
            var receipt = await db.BrowserPushDeliveries.SingleOrDefaultAsync(d => d.DeviceId == item.Device.Id && d.NotificationId == item.NoticeId, ct);
            if (receipt is null)
            {
                receipt = new BrowserPushDelivery { DeviceId = item.Device.Id, NotificationId = item.NoticeId, Attempts = 1, RetryAt = lease };
                db.BrowserPushDeliveries.Add(receipt);
                try { await db.SaveChangesAsync(ct); }
                catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { db.Entry(receipt).State = EntityState.Detached; continue; }
            }
            else
            {
                var claimed = await db.BrowserPushDeliveries.Where(d => d.DeviceId == item.Device.Id && d.NotificationId == item.NoticeId && d.CompletedAt == null && d.Attempts < 5 && d.RetryAt <= now)
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.Attempts, d => d.Attempts + 1).SetProperty(d => d.RetryAt, lease), ct);
                if (claimed == 0) continue;
                await db.Entry(receipt).ReloadAsync(ct);
            }
            // Recheck immediately before the network call; logout may have revoked this device.
            var valid = await db.BrowserPushDevices.AnyAsync(d => d.Id == item.Device.Id && d.Enabled && d.UserId == item.Device.UserId && d.SecurityStamp == item.Device.SecurityStamp && d.FirstNotificationId < item.NoticeId &&
                db.Users.Any(u => u.Id == d.UserId && u.Status == "active" && u.Role == item.Role && u.SecurityStamp == d.SecurityStamp) &&
                db.Notifications.Any(n => n.Id == item.NoticeId && !n.IsRead && db.UserPreferences.Any(p => p.UserId == d.UserId && (p.BookingAlerts || (n.BookingId == null && n.ConsultationId == null)))), ct);
            if (!valid) { receipt.CompletedAt = DateTime.UtcNow; await db.SaveChangesAsync(ct); continue; }
            try
            {
                await sender.SendAsync(push.Unprotect(item.Device), item.Device.Locale, item.NoticeId, ct, item.Role);
                receipt.StatusCode = 201;
                receipt.CompletedAt = DateTime.UtcNow;
            }
            catch (PushServiceClientException ex)
            {
                receipt.StatusCode = (int)ex.StatusCode;
                if ((int)ex.StatusCode is 404 or 410)
                    await push.DisableDeviceAsync(item.Device.Id, item.Device.UserId, ct);
                if ((int)ex.StatusCode is >= 400 and < 500 && (int)ex.StatusCode != 429) receipt.CompletedAt = DateTime.UtcNow;
            }
            catch (CryptographicException)
            {
                await push.DisableDeviceAsync(item.Device.Id, item.Device.UserId, ct);
                receipt.CompletedAt = DateTime.UtcNow;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { receipt.StatusCode = 0; }
            receipt.RetryAt = DateTime.UtcNow.AddSeconds(Math.Min(900, 30 * Math.Pow(2, receipt.Attempts - 1)));
            await db.SaveChangesAsync(ct);
        }
    }
}
