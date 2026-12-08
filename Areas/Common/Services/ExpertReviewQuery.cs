using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

// Shared by the expert inbox of reviews, dashboard and rating calculation.
public static class ExpertReviewQuery
{
    public static IQueryable<Review> Eligible(NexusDbContext db, int expertId, DateTime ammanNow) => EligibleCore(db, expertId, ammanNow);
    public static IQueryable<Review> EligibleAll(NexusDbContext db, DateTime ammanNow) => EligibleCore(db, null, ammanNow);

    private static IQueryable<Review> EligibleCore(NexusDbContext db, int? expertId, DateTime ammanNow)
    {
        // Comparing the start against now minus one hour also handles sessions crossing midnight.
        var cutoff = ammanNow.AddHours(-1);
        var date = DateOnly.FromDateTime(cutoff);
        var time = TimeOnly.FromDateTime(cutoff);
        return db.Reviews.Where(r => r.BookingId == null && r.ConsultationId != null &&
            db.Consultations.Any(c => c.Id == r.ConsultationId && (!expertId.HasValue || c.ExpertId == expertId.Value) &&
                c.UserId == r.AuthorId && c.Status == "completed" &&
                (c.PaymentStatus == "paid" || c.PaymentStatus == "refunded") &&
                (c.SessionDate < date || c.SessionDate == date && c.SessionTime <= time)));
    }
}
