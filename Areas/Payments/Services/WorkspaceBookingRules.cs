using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed record WorkspaceRates(decimal UserFee, decimal OwnerCommission, int AdvanceDays, int PaymentHours);
public sealed record WorkspacePrice(decimal Base, decimal Service, decimal Addons, decimal Commission, decimal Total);

// Both the public review page and the final transaction use these same rules.
public static class WorkspaceBookingRules
{
    public static decimal Money(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
    public static async Task<WorkspaceRates> RatesAsync(NexusDbContext db, CancellationToken ct)
    {
        var values = await db.Settings.AsNoTracking().Where(x => new[] { "workspace_user_fee", "workspace_commission", "booking_window_days", "pay_hours" }.Contains(x.Name))
            .ToDictionaryAsync(x => x.Name, x => x.Value, ct);
        decimal Rate(string key, decimal fallback) => values.TryGetValue(key, out var raw) && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= 100 ? value : fallback;
        int Limit(string key, int fallback, int max) => values.TryGetValue(key, out var raw) && int.TryParse(raw, out var value) && value >= 1 && value <= max ? value : fallback;
        return new(Rate("workspace_user_fee", 6), Rate("workspace_commission", 8), Limit("booking_window_days", 30, 365), Limit("pay_hours", 24, 720));
    }

    public static void ValidateSchedule(CreateBookingRequest request, Space space, int advanceDays)
    {
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        if (request.BookingDate < today || request.BookingDate > today.AddDays(advanceDays))
            throw new BookingRuleException("Choose a date within the available booking window.");
        if (request.DurationType == "daily")
        {
            if (request.StartTime.HasValue || request.EndTime.HasValue) throw new BookingRuleException("Daily bookings do not use start or end times.");
        }
        else if (request.DurationType == "hourly")
        {
            if (!request.StartTime.HasValue || !request.EndTime.HasValue || request.EndTime <= request.StartTime ||
                request.StartTime.Value.Ticks % TimeSpan.FromMinutes(30).Ticks != 0 || request.EndTime.Value.Ticks % TimeSpan.FromMinutes(30).Ticks != 0)
                throw new BookingRuleException("Choose a valid hourly slot in 30-minute steps within one day.");
            if (!WithinOpeningHours(space.OpeningHours, request.StartTime.Value, request.EndTime.Value))
                throw new BookingRuleException("The selected time is outside the workspace's opening hours.");
        }
        else throw new BookingRuleException("Choose a daily or hourly booking.");
        if (BookingTime.StartUtc(request.BookingDate, request.DurationType == "hourly" ? request.StartTime : null) <= DateTime.UtcNow)
            throw new BookingRuleException("This start time has passed. Choose a future time or another date.");
    }

    private static bool WithinOpeningHours(string? hours, TimeOnly start, TimeOnly end)
    {
        if (string.IsNullOrWhiteSpace(hours) || hours.Contains("24/7", StringComparison.Ordinal)) return true;
        var match = Regex.Match(hours, @"^\s*(\d{1,2}:\d{2})\s*[-–—]\s*(\d{1,2}:\d{2})\s*$");
        if (!match.Success || !TimeOnly.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out var opens) || !TimeOnly.TryParse(match.Groups[2].Value, CultureInfo.InvariantCulture, out var closes)) return true;
        return closes > opens ? start >= opens && end <= closes : start >= opens || end <= closes;
    }

    public static WorkspacePrice Calculate(Space space, IReadOnlyList<Unit> units, CreateBookingRequest request, decimal addons, WorkspaceRates rates)
    {
        decimal hours = request.DurationType == "hourly" ? (decimal)(request.EndTime!.Value - request.StartTime!.Value).TotalHours : 1m;
        var baseFee = Money(units.Sum(x => request.DurationType == "hourly" ? (x.HourlyPrice ?? space.HourlyPrice) * hours : x.DailyPrice ?? space.DailyPrice));
        var service = Money(baseFee * rates.UserFee / 100m);
        var extra = Money(addons);
        var commission = Money(baseFee * rates.OwnerCommission / 100m);
        var total = Money(baseFee + service + extra);
        if (new[] { baseFee, service, extra, commission, total }.Any(x => x is < 0 or > 99_999_999.99m))
            throw new BookingRuleException("The selected total exceeds the booking limit. Choose fewer units or a shorter slot.");
        return new(baseFee, service, extra, commission, total);
    }
}

public sealed record WorkspaceBookingReview(Guid RequestId, WorkspacePrice Price, bool Instant)
{
    public DateTime? ExpiresAt { get; init; }
    public string? ActorRole { get; init; }
    public string? ActorStamp { get; init; }
    public void Check(WorkspacePrice current, bool instant)
    {
        if (RequestId == Guid.Empty || current != Price || Instant != instant || ExpiresAt.HasValue && ExpiresAt <= DateTime.UtcNow)
            throw new DbUpdateConcurrencyException("Prices changed. Review the latest total before reserving.");
    }
}
