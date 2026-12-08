using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

// Shared eligibility for received workspace reviews and public workspace ratings.
public static class SpaceReviewQuery
{
    public static IQueryable<Review> Eligible(NexusDbContext db, DateTime ammanNow)
    {
        var today = DateOnly.FromDateTime(ammanNow);
        var time = TimeOnly.FromDateTime(ammanNow);
        return db.Reviews.Where(r => r.ConsultationId == null && r.BookingId != null &&
            db.Bookings.Any(b => b.Id == r.BookingId && b.UserId == r.AuthorId &&
                b.Status == "completed" && (b.PaymentStatus == "paid" || b.PaymentStatus == "refunded") &&
                (b.BookingDate < today || b.BookingDate == today && b.DurationType == "hourly" &&
                    b.EndTime.HasValue && b.EndTime.Value <= time)));
    }
}
