using System.Globalization;
using System.Text.RegularExpressions;
namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

// A single typed interpretation for stored hours. Unknown hours never mean unrestricted availability.
public sealed record WorkspaceHours(TimeOnly Opens, TimeOnly Closes, bool AllDay = false)
{
    public string Canonical => AllDay ? "24/7" : Opens.ToString("HH:mm", CultureInfo.InvariantCulture) + "-" + Closes.ToString("HH:mm", CultureInfo.InvariantCulture);
    public TimeOnly DailyEnd => AllDay ? TimeOnly.MaxValue : Closes;
    public bool SupportsDaily => AllDay || Closes > Opens;
    public bool Contains(TimeOnly start, TimeOnly end) => end > start && (AllDay || (Closes > Opens ? start >= Opens && end <= Closes : start >= Opens || end <= Closes));
    public static bool TryRead(string? input, out WorkspaceHours hours)
    {
        hours = null!; var text = input?.Trim(); if (string.IsNullOrEmpty(text)) return false;
        if (text.Equals("24/7", StringComparison.OrdinalIgnoreCase)) { hours = new(TimeOnly.MinValue, TimeOnly.MinValue, true); return true; }
        var match = Regex.Match(text, @"^\s*(\d{1,2}:\d{2}(?:\s*[AP]M)?)\s*[-–—]\s*(\d{1,2}:\d{2}(?:\s*[AP]M)?)\s*$", RegexOptions.IgnoreCase);
        if (!match.Success || !TimeOnly.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out var opens) || !TimeOnly.TryParse(match.Groups[2].Value, CultureInfo.InvariantCulture, out var closes) || opens == closes) return false;
        hours = new(opens, closes); return true;
    }
    public static WorkspaceHours Read(string? input) => TryRead(input, out var hours) ? hours : throw new BookingRuleException("This workspace has no valid published opening hours. Contact the owner before booking.");
}
