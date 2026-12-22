using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

// The confirmation page signs this server-calculated snapshot. No posted price is trusted.
public sealed record BookingActionReview(byte[] RowVersion, decimal TotalFee, decimal Penalty = 0m)
{
    public int? CompanyId { get; init; }
    public string? CompanyActorStamp { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.OfferValidationResponse? ExpectedOffer { get; init; }
    public void CheckOffer(NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.OfferValidationResponse? actual)
    {
        if (ExpectedOffer is not null && ExpectedOffer != actual)
            throw new DbUpdateConcurrencyException("The discount changed. Review the updated amount before paying.");
    }
    public void Check(byte[] currentVersion, decimal currentTotal, decimal currentPenalty = 0m)
    {
        if (ExpiresAt <= DateTime.UtcNow || !RowVersion.SequenceEqual(currentVersion) || TotalFee != currentTotal || Penalty != currentPenalty)
            throw new DbUpdateConcurrencyException("This booking changed. Review the latest details before confirming again.");
    }
}

public static class BookingTime
{
    public static TimeZoneInfo Jordan => TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
    public static DateTime JordanNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Jordan);
    public static DateTime StartUtc(DateOnly date, TimeOnly? time) => TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time ?? new TimeOnly(9, 0)), Jordan);
    public static DateTime EndLocal(Core.Entities.Payments.Booking booking) =>
        booking.BookingDate.ToDateTime(booking.EndTime.HasValue ? booking.EndTime.Value : TimeOnly.MinValue)
            .AddDays(booking.EndTime.HasValue ? 0 : 1);
    public static bool HasEnded(Core.Entities.Payments.Booking booking) => EndLocal(booking) <= JordanNow;
    public static decimal Penalty(decimal total, string paymentStatus, DateTime startsAt, int hours) =>
        paymentStatus == "paid" && (startsAt - DateTime.UtcNow).TotalHours < hours ? Math.Round(total * .5m, 2) : 0m;

    public static async Task<int> CancellationHoursAsync(NexusDbContext db, CancellationToken ct)
    {
        var raw = await db.Settings.AsNoTracking().Where(x => x.Name == "cancel_hours").Select(x => x.Value).SingleOrDefaultAsync(ct);
        return decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var hours) && hours >= 0
            ? (int)Math.Min(decimal.Truncate(hours), 8760m) : 24;
    }
}
