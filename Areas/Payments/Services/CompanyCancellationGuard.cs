using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

// Called inside the cancellation transaction. Company authority never comes from posted IDs.
public static class CompanyCancellationGuard
{
    public static async Task<int> RequireAsync(NexusDbContext db, int actorId, BookingActionReview? review, CancellationToken ct)
    {
        if (review?.CompanyId is not int companyId || review.CompanyActorStamp is null || review.ExpiresAt is null || review.ExpiresAt <= DateTime.UtcNow)
            throw new BookingRuleException("Review this reservation in Team bookings before cancelling it.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id={actorId}", ct);
        if (!await db.Users.AnyAsync(u => u.Id == actorId && u.Role == "company" && u.Status == "active" && u.SecurityStamp == review.CompanyActorStamp && u.CompanyId == companyId, ct) ||
            !await db.Companies.AnyAsync(c => c.Id == companyId && c.Status == "approved", ct))
            throw new BookingRuleException("An approved linked company and an active account are required.");
        return companyId;
    }
}
