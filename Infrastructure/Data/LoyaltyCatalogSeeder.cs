using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

public class LoyaltyCatalogSeeder(NexusDbContext db)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        // Seed a starter catalog only for a new database; later admin edits remain untouched.
        if (await db.Offers.AnyAsync(ct)) return;
        db.Offers.AddRange(
            Offer("NEXUS10", "10% off a desk day pass", "A welcome offer for desk bookings. Up to 5 JOD off.", "public", "percent", 10, 5, "space", 2, 0, 0, 60),
            Offer("FIRSTSESSION", "15% off an expert session", "For members who completed at least one paid booking or session. Up to 8 JOD off.", "member", "percent", 15, 8, "consultation", 1, 1, 0, 45),
            Offer("LOYAL15", "15% off any booking", "A thank-you for members with at least three completed paid bookings or sessions. Up to 6 JOD off.", "member", "percent", 15, 6, "any", 1, 3, 0, 90),
            Offer(null, "2 JOD off a desk booking", "Redeem points for a single-use coupon, valid for 30 days.", "reward", "fixed", 2, 0, "space", 5, 0, 200, 120),
            Offer(null, "5 JOD off any booking", "Redeem points for a single-use coupon, valid for 30 days.", "reward", "fixed", 5, 0, "any", 3, 0, 450, 120),
            Offer(null, "20% off an expert session", "Redeem points for a single-use coupon. Up to 10 JOD off, valid for 30 days.", "reward", "percent", 20, 10, "consultation", 2, 0, 600, 120));
        await db.SaveChangesAsync(ct);
    }

    private Offer Offer(string? code, string title, string description, string audience, string discountType,
        decimal value, decimal maxDiscount, string appliesTo, int perUserLimit, int minCompleted, int? pointsCost, int expiresInDays) => new()
    {
        Code = code,
        Title = title,
        Description = description,
        Audience = audience,
        DiscountType = discountType,
        DiscountValue = value,
        MaxDiscount = maxDiscount,
        AppliesTo = appliesTo,
        ProviderType = "nexus",
        PerUserLimit = perUserLimit,
        MinCompletedBookings = minCompleted,
        PointsCost = pointsCost,
        IsActive = true,
        ExpiresAt = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"))).AddDays(expiresInDays)
    };
}
