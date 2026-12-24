using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class BookingReviewExpiryService(NexusDbContext db)
{
    public static async Task<int> HoursAsync(NexusDbContext db, CancellationToken ct)
    {
        var raw = await db.Settings.Where(s => s.Name == "booking_review_hours").Select(s => s.Value).SingleOrDefaultAsync(ct);
        return int.TryParse(raw, out var hours) && hours is >= 1 and <= 168 ? hours : 24;
    }
    public async Task RunAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow; var hours = await HoursAsync(db, ct);
        // Legacy pending requests receive a fresh grace window, capped by their original start.
        var legacy = await db.Bookings.AsNoTracking().Where(b => b.Status == "pending" && b.PaymentStatus == "unpaid" && b.ReviewBy == null).Take(500).ToListAsync(ct);
        foreach (var b in legacy)
        {
            var due = new[] { now.AddHours(hours), BookingTime.StartUtc(b.BookingDate, b.StartTime) }.Min();
            await db.Bookings.Where(x => x.Id == b.Id && x.Status == "pending" && x.PaymentStatus == "unpaid" && x.ReviewBy == null).ExecuteUpdateAsync(u => u.SetProperty(x => x.ReviewBy, due), ct);
        }
        var rows = await db.Bookings.AsNoTracking().Where(b => b.Status == "pending" && b.PaymentStatus == "unpaid" && b.ReviewBy != null && b.ReviewBy <= now.AddHours(2))
            .OrderBy(b => b.ReviewBy).Take(500).Select(b => new { b.Id, b.UserId, b.SpaceId, b.ReviewBy, b.CreatedAt, b.Payer }).ToListAsync(ct);
        foreach (var b in rows)
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var expired = b.ReviewBy <= now;
            var query = db.Bookings.Where(x => x.Id == b.Id && x.Status == "pending" && x.PaymentStatus == "unpaid");
            int changed;
            if (expired) changed = await query.Where(x => x.ReviewBy <= now).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, "cancelled").SetProperty(x => x.CancellationReason, "timeout"), ct);
            else if (b.CreatedAt <= now.AddHours(-1)) changed = await query.Where(x => x.ReviewReminderSentAt == null && x.ReviewBy > now).ExecuteUpdateAsync(u => u.SetProperty(x => x.ReviewReminderSentAt, now), ct);
            else changed = 0;
            if (changed > 0)
            {
                if(expired&&b.Payer=="company")await db.OfferUses.Where(u=>u.BookingId==b.Id&&u.CompanyId!=null&&u.Status=="used").ExecuteUpdateAsync(u=>u.SetProperty(x=>x.Status,"released").SetProperty(x=>x.ReleasedAt,now),ct);
                var owner = await db.Spaces.Where(s => s.Id == b.SpaceId).Select(s => s.OwnerId).SingleAsync(ct);
                var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(b.ReviewBy!.Value, DateTimeKind.Utc), BookingTime.Jordan).ToString("yyyy-MM-dd HH:mm");
                db.Notifications.Add(new() { UserId = owner, BookingId = b.Id, Type = expired ? "expired" : "request", Title = expired ? "Reservation review expired" : "Reservation needs your review", Body = expired ? $"Request B-{b.Id} expired without payment and its units were released." : $"Review B-{b.Id} before {local} (Amman).", Href = "/Owners/Bookings/Details/" + b.Id });
                if (expired) db.Notifications.Add(new() { UserId = b.UserId, BookingId = b.Id, Type = expired ? "expired" : "request", Title = "Reservation request expired", Body = "The owner review deadline passed. No payment was taken. You can choose another available reservation.", Href = (b.Payer == "company" ? "/Companies" : "/Users") + "/Bookings/Details/" + b.Id + "?kind=spaces" });
                db.AuditLog.Add(new() { Action = expired ? "workspace_review_expired" : "workspace_review_reminder", Detail = $"Booking {b.Id}; no payment or refund executed." });
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }
    }
}
public sealed class BookingReviewDeadlineWorker(IServiceScopeFactory scopes, ILogger<BookingReviewDeadlineWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await using var scope = scopes.CreateAsyncScope(); await scope.ServiceProvider.GetRequiredService<BookingReviewExpiryService>().RunAsync(stoppingToken); await scope.ServiceProvider.GetRequiredService<NEXUS_Masterpiece_Orange.Core.Interfaces.IBookingWorkflowService>().ExpireNoShowRecoveriesAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { logger.LogWarning(e, "Reservation review deadline processing will retry."); }
            try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
