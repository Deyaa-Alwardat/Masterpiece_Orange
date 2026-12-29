using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Read-only status from the same ownership-scoped booking service as My bookings.
// This handler never accepts confirmation tokens and never performs payment, cancellation or creation.
internal static class MemberBookingStatusAction
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string Ref = @"(?<![\p{L}\d])(?<kind>bk?|s)\s*[-#\u2013]\s*(?<id>\d{1,10})(?![\p{L}\d])";
    private static string Clean(string text) => Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('\u0629', '\u0647').Replace('\u0649', '\u064a'),
        @"[\u0660-\u0669\u06f0-\u06f9]", m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
    private static bool H(string q, string p) => Regex.IsMatch(q, p, Options);

    private static bool IsDue(string q) => H(q,
        @"(?:\b(?:what|which|do i have|any|show|list|my)\b).{0,40}\b(?:payments? due|unpaid bookings?|awaiting payment|to pay|outstanding payments?)\b|(?:\u0639\u0644\u064a|\u0639\u0646\u062f\u064a|\u0627\u0644\u064a|\u0644\u0627\u0632\u0645).{0,18}(?:\u062f\u0641\u0639\u0627\u062a|\u0627\u062f\u0641\u0639|\u062f\u0641\u0639|\u0641\u0644\u0648\u0633|\u0645\u0628\u0627\u0644\u063a)|(\u062f\u0641\u0639\u0627\u062a(?:\u064a)?|\u0645\u0628\u0627\u0644\u063a|\u0641\u0644\u0648\u0633).{0,24}(?:\u0639\u0644\u064a|\u0628\u0627\u0642\u064a\u0647|\u0645\u062a\u0628\u0642\u064a\u0647|\u0645\u0634 \u0645\u062f\u0641\u0648\u0639|\u063a\u064a\u0631 \u0645\u062f\u0641\u0648\u0639)|\u0634\u0648.{0,15}(?:\u0644\u0633\u0627|\u0628\u0627\u0642\u064a).{0,18}(?:\u0627\u062f\u0641\u0639|\u062f\u0641\u0639)");
    private static bool IsLatest(string q) => H(q,
        @"\b(?:latest|most recent|last)\s+(?:personal\s+|my\s+)?(?:booking|reservation|appointment|session)\b|(?:\u0627\u062e\u0631|\u0627\u062d\u062f\u062b)\s+(?:\u062d\u062c\u0632|\u062d\u062c\u0648\u0632\u0627\u062a|\u062c\u0644\u0633\u0647|\u0645\u0648\u0639\u062f)");
    internal static bool IsImplicitPaymentQuestion(string prompt)
    {
        var q = Clean(prompt);
        // A singular-record question, not a payment command, refund, aggregate, or a new booking.
        return !H(q, Ref) && !IsLatest(q) && !IsDue(q) && !ReadDate(q).Date.HasValue && !ReadDate(q).Invalid && !H(q, @"\b(?:cancel|refund|pay now|pay for me|how much|total|company|admin|owner)\b|\u0627\u0644\u063a\u064a|\u0627\u0644\u063a\u0627\u0621|\u0627\u062f\u0641\u0639\u0644\u064a|\u0627\u062f\u0641\u0639 \u0644\u064a|\u0627\u062d\u062c\u0632|\u0643\u0645|\u0645\u0628\u0644\u063a|\u0645\u062c\u0645\u0648\u0639|\u0627\u062c\u0645\u0627\u0644\u064a") &&
            H(q, @"(?:\u062f\u0641\u0639\u062a|\u062f\u0627\u0641\u0639|\u062f\u0627\u0641\u0639\u0647|\u0645\u062f\u0641\u0648\u0639|\u0627\u0646\u062f\u0641\u0639|\u062f\u0641\u0639\u062a\u0647|\u062f\u0641\u0639\u062a\u0647\u0627|\u062f\u0641\u0639\u0646\u0627).{0,24}(?:\u0627\u0644\u062d\u062c\u0632|\u062d\u062c\u0632\u064a|\u0627\u0644\u062c\u0644\u0633\u0647|\u0647\u0627\u0644\u062d\u062c\u0632|\u0647\u0627\u0636|\u0647\u0627\u062f|\u0647\u0630\u0627|\u0644\u0633\u0627|\u0644\u0633\u0647|\u0648\u0644\u0627)|(?:\u0627\u0644\u062d\u062c\u0632|\u062d\u062c\u0632\u064a|\u0627\u0644\u062c\u0644\u0633\u0647|\u0647\u0627\u0644\u062d\u062c\u0632).{0,24}(?:\u062f\u0641\u0639\u062a|\u0645\u062f\u0641\u0648\u0639|\u0627\u0646\u062f\u0641\u0639|\u062f\u0641\u0639\u062a\u0647|\u062f\u0641\u0639\u062a\u0647\u0627|\u062f\u0627\u0641\u0639|\u062f\u0627\u0641\u0639\u0647)|(?:^|[ ]|[?])(?:\u062f\u0641\u0639\u062a|\u062f\u0641\u0639\u062a\u0647|\u0627\u0646\u062f\u0641\u0639|\u0645\u062f\u0641\u0648\u0639|\u062f\u0627\u0641\u0639|\u062f\u0627\u0641\u0639\u0647)\s*(?:\u0648\u0644\u0627\s*)?(?:\u0644\u0633\u0627|\u0644\u0633\u0647|\u0644\u0627)?\s*[?.!\u061f]*$|\b(?:did i pay (?:for )?(?:this|that|the) (?:booking|reservation|session)|is (?:this|that|the) (?:booking|reservation|session) paid|was it paid|did i pay it)\b");
    }

    private record DateScope(DateOnly? Date = null, bool Invalid = false);
    private static DateScope ReadDate(string q)
    {
        var now = DateOnly.FromDateTime(BookingTime.JordanNow);
        var iso = Regex.Match(q, @"(?<![\d-])\d{4}-\d{2}-\d{2}(?![\d-])");
        if (iso.Success)
            return DateOnly.TryParseExact(iso.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? new(date) : new(Invalid: true);
        var slash = Regex.Match(q, @"(?<![\d/])(?<d>\d{1,2})/(?<m>\d{1,2})(?:/(?<y>\d{4}))?(?![\d/])");
        if (slash.Success)
        {
            var year = slash.Groups["y"].Success ? int.Parse(slash.Groups["y"].Value, CultureInfo.InvariantCulture) : now.Year;
            var month = int.Parse(slash.Groups["m"].Value, CultureInfo.InvariantCulture);
            var day = int.Parse(slash.Groups["d"].Value, CultureInfo.InvariantCulture);
            if (year is < 1 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return new(Invalid: true);
            return new(new DateOnly(year, month, day));
        }
        if (H(q, @"\u0628\u0639\u062f (?:\u0628\u0643\u0631\u0627|\u0628\u0643\u0631\u0647|\u063a\u062f\u0627)|\bday after tomorrow\b")) return new(now.AddDays(2));
        if (H(q, @"\u0628\u0643\u0631\u0627|\u0628\u0643\u0631\u0647|\u063a\u062f\u0627|\u063a\u062f|(?:\btomorrow\b)")) return new(now.AddDays(1));
        if (H(q, @"\u0627\u0644\u064a\u0648\u0645|(?:\btoday\b)")) return new(now);
        if (H(q, @"\u0645\u0628\u0627\u0631\u062d|\u0627\u0645\u0628\u0627\u0631\u062d|\u0627\u0645\u0633|\u0627\u0644\u0628\u0627\u0631\u062d\u0647|\byesterday\b")) return new(now.AddDays(-1));
        var weekday = new (string Pattern, DayOfWeek Day)[]
        {
            (@"\u0627\u0644\u0627\u062d\u062f|\bsunday\b", DayOfWeek.Sunday), (@"\u0627\u0644\u0627\u062b\u0646\u064a\u0646|\u0627\u0644\u0627\u062b\u0627\u0646\u064a\u0646|\u0627\u0644\u062a\u0646\u064a\u0646|\bmonday\b", DayOfWeek.Monday),
            (@"\u0627\u0644\u062b\u0644\u0627\u062b\u0627\u0621|\u0627\u0644\u062b\u0644\u0627\u062b\u0627|\u0627\u0644\u062a\u0644\u0627\u062a\u0627|\btuesday\b", DayOfWeek.Tuesday),
            (@"\u0627\u0644\u0627\u0631\u0628\u0639\u0627\u0621|\u0627\u0644\u0627\u0631\u0628\u0639\u0627|\bwednesday\b", DayOfWeek.Wednesday), (@"\u0627\u0644\u062e\u0645\u064a\u0633|\bthursday\b", DayOfWeek.Thursday),
            (@"\u0627\u0644\u062c\u0645\u0639\u0647|\bfriday\b", DayOfWeek.Friday), (@"\u0627\u0644\u0633\u0628\u062a|\bsaturday\b", DayOfWeek.Saturday)
        }.Where(x => H(q, x.Pattern)).Select(x => x.Day).Distinct().ToArray();
        if (weekday.Length > 1) return new(Invalid: true);
        if (weekday.Length == 1)
        {
            var delta = ((int)weekday[0] - (int)now.DayOfWeek + 7) % 7;
            if (H(q, @"\u0627\u0644\u0645\u0627\u0636\u064a|\u0627\u0644\u0633\u0627\u0628\u0642|\blast\b|\bprevious\b")) delta = delta == 0 ? -7 : delta - 7;
            else if (delta == 0 && H(q, @"\u0627\u0644\u062c\u0627\u064a|\u0627\u0644\u0642\u0627\u062f\u0645|\u0627\u0644\u0645\u0642\u0628\u0644|\bnext\b")) delta = 7;
            return new(now.AddDays(delta));
        }

        return new();
    }

    internal static bool Matches(string prompt)
    {
        var q = Clean(prompt);
        // Explicit commands, public policy, other people's records and aggregate financial questions
        // keep their existing handlers instead of becoming a read-only status query.
        if (H(q, @"\b(?:cancel|refund|delete|remove|save|favorite|favourite|reschedule|create|plan|book for me|pay for me|pay now|how to|how do|how can|how much|how many|count|total|sum|another user|other users?|company|admin|owner)\b|(?:\u0627\u0644\u063a\u064a|\u0627\u0644\u063a\u0627\u0621|\u0627\u062d\u0630\u0641|\u0627\u062d\u0641\u0638|\u0645\u0641\u0636\u0644\u0647|\u062e\u0637\u0647|\u0627\u062d\u062c\u0632\u0644\u064a|\u0627\u062d\u062c\u0632 \u0644\u064a|\u0627\u062d\u062c\u0632|\u0627\u062f\u0641\u0639\u0644\u064a|\u0627\u062f\u0641\u0639 \u0644\u064a|\u063a\u064a\u0631\u0644\u064a|\u0643\u064a\u0641|\u0643\u0645|\u0645\u062c\u0645\u0648\u0639|\u0627\u062c\u0645\u0627\u0644\u064a|\u0634\u0631\u0643\u0647|\u062d\u0633\u0627\u0628 \u062b\u0627\u0646\u064a|\u0645\u0633\u062a\u062e\u062f\u0645 \u0627\u062e\u0631|\u062d\u062c\u0648\u0632\u0627\u062a \u063a\u064a\u0631\u064a|\u062d\u062c\u0648\u0632\u0627\u062a \u0632\u0645\u064a\u0644\u064a|\u062d\u062c\u0648\u0632\u0627\u062a \u0635\u0627\u062d\u0628\u062a\u064a)"))
            return false;
        bool field = H(q, @"\b(?:status|state|paid|payment|unpaid|confirmed|approved|pending|details|where|when|what time)\b|\u062d\u0627\u0644\u0647|\u062d\u0627\u0644\u062a\u0647\u0627|\u0627\u0644\u062f\u0641\u0639|\u0645\u062f\u0641\u0648\u0639|\u062f\u0641\u0639\u062a|\u062f\u0627\u0641\u0639|\u0627\u0646\u062f\u0641\u0639|\u0645\u0648\u0627\u0641\u0642|\u0645\u0648\u0643\u062f|\u0645\u0639\u0644\u0642|\u0648\u0636\u0639|\u062a\u0641\u0627\u0635\u064a\u0644|\u0648\u064a\u0646|\u0627\u064a\u0646|\u0645\u062a\u0649|\u0645\u0648\u0639\u062f");
        if (H(q, Ref)) return field;
        // Leave date ranges/period analytics to their existing handlers. A specific calendar day
        // (including Jordanian today/tomorrow phrasing) is handled here.
        if (H(q, @"\b(?:week|month|year|history|spent|spend)\b|\u0627\u0644\u0627\u0633\u0628\u0648\u0639|\u0647\u0627\u0644\u0627\u0633\u0628\u0648\u0639|\u0627\u0644\u0634\u0647\u0631|\u0647\u0627\u0644\u0634\u0647\u0631|\u0627\u0644\u0633\u0646\u0647|\u0641\u062a\u0631\u0647")) return false;
        if (IsImplicitPaymentQuestion(q)) return true;
        if (IsDue(q)) return true;
        bool mine = H(q, @"\b(?:my|i have|for me|i paid|i booked)\b|\u062d\u062c\u0648\u0632\u0627\u062a\u064a|\u062d\u062c\u0648\u0632\u0627\u062a \u0639\u0646\u062f\u064a|\u062d\u062c\u0632\u064a|\u062d\u062c\u0632\u062a\u064a|\u062c\u0644\u0633\u0627\u062a\u064a|\u0645\u0648\u0639\u062f\u064a|\u0645\u0648\u0627\u0639\u064a\u062f\u064a|\u0637\u0644\u0628\u0627\u062a\u064a|\u0639\u0646\u062f\u064a|\u0627\u0644\u064a|\u0644\u064a|\u062a\u0628\u0639\u064a|\u062a\u0628\u0639\u062a\u064a|\u062f\u0641\u0639\u0627\u062a\u064a|\u0645\u062f\u0641\u0648\u0639\u0627\u062a\u064a");
        bool list = H(q, @"\b(?:bookings?|reservations?|sessions?|consultations?|appointments?|schedule)\b|\u062d\u062c\u0632|\u062d\u062c\u0648\u0632\u0627\u062a|\u062c\u0644\u0633\u0647|\u062c\u0644\u0633\u0627\u062a|\u0645\u0648\u0627\u0639\u064a\u062f|\u0645\u0648\u0639\u062f|\u0627\u0633\u062a\u0634\u0627\u0631\u0647");
        bool upcoming = H(q, @"\b(?:upcoming|next|up ahead|future)\b|(?:\u0627\u0644)?\u0642\u0627\u062f\u0645(?:\u0647)?|(?:\u0627\u0644)?\u062c\u0627\u064a(?:\u0647|\u064a\u0646)?|(?:\u0627\u0644)?\u0645\u0642\u0628\u0644(?:\u0647)?|(?:\u0627\u0644)?\u0644\u064a \u062c\u0627\u064a");
        bool read = H(q, @"^(?:(?:please|show me|list|show|display|give me|view|what are|what is|see|find|check|tell me|what's|whats|\u0645\u0627 \u0647\u064a|\u0645\u0627|\u0634\u0648|\u0627\u064a\u0634|\u0627\u0639\u0631\u0636\u0644\u064a|\u0627\u0639\u0631\u0636 \u0644\u064a|\u0627\u0639\u0631\u0636|\u0648\u0631\u062c\u064a\u0646\u064a|\u0641\u0631\u062c\u064a\u0646\u064a|\u062c\u064a\u0628\u0644\u064a|\u062c\u064a\u0628 \u0644\u064a|\u0628\u062f\u064a \u0627\u0634\u0648\u0641|\u0628\u062f\u064a \u0627\u0639\u0631\u0641|\u0628\u062f\u064a|\u0648\u064a\u0646|\u0627\u0637\u0644\u0639\u0644\u064a|\u0637\u0644\u0639\u0644\u064a|\u0637\u0644\u0639 \u0644\u064a|\u0639\u0646\u062f\u064a|\u0645\u062a\u0649|\u0627\u064a\u0645\u062a\u0649)\s+)*(?:(?:my|the|all)\s+)?(?:(?:upcoming|next|future|latest|last)\s+)?(?:(?:workspace|expert|space)\s+)?(?:bookings?|reservations?|appointments?|sessions?|consultations?|\u062d\u062c\u0648\u0632\u0627\u062a\u064a|\u062d\u062c\u0648\u0632\u0627\u062a|\u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a|\u062d\u062c\u0632\u064a|\u0627\u0644\u062d\u062c\u0632|\u062c\u0644\u0633\u0627\u062a\u064a|\u062c\u0644\u0633\u0627\u062a|\u0645\u0648\u0627\u0639\u064a\u062f\u064a|\u0645\u0648\u0627\u0639\u064a\u062f)(?:\s|[?.!\u061f]|$)");
        var date = ReadDate(q);
        return (mine && list && (upcoming || field || read || IsLatest(q) || date.Date.HasValue || date.Invalid)) ||
            (list && field && (date.Date.HasValue || date.Invalid)) ||
            (mine && H(q, @"\b(?:payment status|payment state|status of my payments)\b|\u062d\u0627\u0644\u0647 \u0627\u0644\u062f\u0641\u0639|\u062d\u0627\u0644\u0647 \u0645\u062f\u0641\u0648\u0639\u0627\u062a\u064a|\u0648\u0636\u0639 \u0627\u0644\u062f\u0641\u0639|\u0648\u0636\u0639 \u0645\u062f\u0641\u0648\u0639\u0627\u062a\u064a")) ||
            H(q, @"^(?:\u0634\u0648|\u0627\u064a\u0634|\u0628\u062f\u064a \u0627\u0639\u0631\u0641|\u0648\u0631\u062c\u064a\u0646\u064a|\u0627\u0639\u0631\u0636\u0644\u064a)\s+(?:\u062d\u0627\u0644\u0647|\u0648\u0636\u0639)\s+(?:\u0627\u0644\u062f\u0641\u0639|\u062f\u0641\u0639\u0627\u062a\u064a|\u0645\u062f\u0641\u0648\u0639\u0627\u062a\u064a)[?.!\u061f]*$") ||
            (IsLatest(q) && H(q, @"\u0648\u064a\u0646|\u0645\u062a\u0649|\u0634\u0648|\u0627\u064a\u0634|\u0627\u0639\u0631\u0636|\u0648\u0631\u062c\u064a\u0646\u064a|\u062c\u064a\u0628|\u0628\u062f\u064a|where|when|show|list|check"));
    }


    private static (int Id, string Kind)[] References(string prompt) => Regex.Matches(Clean(prompt), Ref, Options)
        .Select(m => int.TryParse(m.Groups["id"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0
            ? (Id: id, Kind: m.Groups["kind"].Value.StartsWith('s') ? "sessions" : "spaces") : (Id: 0, Kind: ""))
        .Where(x => x.Id > 0).Distinct().ToArray();

    internal static int? OrdinalNumber(string prompt)
    {
        var q=Clean(prompt).Trim(' ','.','!','?','؟','،');
        var m=Regex.Match(q,@"^(?:(?:و\s*|طيب\s+|and\s+|what about\s+|قصدي\s+))?(?:(?:الحجز|الجلسه|الموعد|the)\s+)?(?<n>الاول|الاولي|اول|الثاني|الثانيه|التاني|التانيه|تاني|الثالث|الثالثه|التالت|تالت|first|second|third)(?:\s+(?:واحد|وحده|booking|reservation|session|one))?$",Options);
        return !m.Success ? null : m.Groups["n"].Value switch
        {
            "الاول" or "الاولي" or "اول" or "first" => 1,
            "الثاني" or "الثانيه" or "التاني" or "التانيه" or "تاني" or "second" => 2,
            _ => 3
        };
    }

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct, int? ordinal=null)
    {
        if (confirmed || !Matches(request.Prompt)) return null;
        if (account.Role != "user" || account.Status != "active") throw new UnauthorizedAccessException();
        var db = services.GetRequiredService<NexusDbContext>();
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == account.Id && u.Role == "user" &&
            u.Status == "active" && u.SecurityStamp == stamp, ct))
            throw new UnauthorizedAccessException();

        var pages = services.GetRequiredService<MemberBookingsService>();
        bool ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply { Intent = "member_booking_status", Kind = "account", Language = ar ? "ar" : "en",
            Title = T("My reservations", "\u062d\u062c\u0648\u0632\u0627\u062a\u064a"), Source = T("Your personal NEXUS booking records", "\u0633\u062c\u0644\u0627\u062a \u062d\u062c\u0648\u0632\u0627\u062a\u0643 \u0627\u0644\u0634\u062e\u0635\u064a\u0629 \u0641\u064a NEXUS") };
        var refs = References(request.Prompt);
        string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
        string Local(DateTime value) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc),
            BookingTime.Jordan).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        string BookingStatus(MemberBookingItem item) => !ar ? item.StatusLabel : item.StatusLabel switch
        {
            "Review expired" => "\u0627\u0646\u062a\u0647\u062a \u0645\u0647\u0644\u0629 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629",
            "Review deadline passed" => "\u062a\u062c\u0627\u0648\u0632 \u0645\u0647\u0644\u0629 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629",
            "Payment expired" => "\u0627\u0646\u062a\u0647\u062a \u0645\u0647\u0644\u0629 \u0627\u0644\u062f\u0641\u0639",
            "Awaiting approval" => "\u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629",
            "Awaiting payment" => "\u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u062f\u0641\u0639",
            "Confirmed" => "\u0645\u0624\u0643\u062f",
            "Completed" => "\u0645\u0643\u062a\u0645\u0644",
            "Awaiting rebooking" => "\u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0625\u0639\u0627\u062f\u0629 \u0627\u0644\u062d\u062c\u0632",
            "Cancelled" => "\u0645\u0644\u063a\u0649",
            "Declined" => "\u0645\u0631\u0641\u0648\u0636",
            _ => "\u063a\u064a\u0631 \u0645\u062a\u0627\u062d"
        };
        string PaymentStatus(MemberBookingItem item) => !ar ? item.PaymentLabel : item.PaymentLabel switch
        {
            "Company invoice" => "\u0641\u0627\u062a\u0648\u0631\u0629 \u0627\u0644\u0634\u0631\u0643\u0629",
            "Refund needs review" => "\u0627\u0644\u0627\u0633\u062a\u0631\u062f\u0627\u062f \u0628\u062d\u0627\u062c\u0629 \u0644\u0645\u0631\u0627\u062c\u0639\u0629",
            "Partially refunded to wallet" => "\u0627\u0633\u062a\u0631\u062f\u0627\u062f \u062c\u0632\u0626\u064a \u0644\u0644\u0645\u062d\u0641\u0638\u0629",
            "Refunded to wallet" => "\u0645\u0633\u062a\u0631\u062f \u0644\u0644\u0645\u062d\u0641\u0638\u0629",
            "Not charged" => "\u0644\u0645 \u064a\u062a\u0645 \u0627\u0644\u062e\u0635\u0645",
            "Paid" => "\u0645\u062f\u0641\u0648\u0639",
            _ => "\u063a\u064a\u0631 \u0645\u062f\u0641\u0648\u0639"
        };
        void AddCard(MemberBookingItem item)
        {
            var when = item.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            if (item.StartTime is { } start)
                when += " " + start.ToString("HH:mm", CultureInfo.InvariantCulture) +
                    (item.EndTime is { } end ? " - " + end.ToString("HH:mm", CultureInfo.InvariantCulture) : "");
            else if (item.Duration == "daily")
                when += " \u00b7 " + T("Full day", "\u064a\u0648\u0645 \u0643\u0627\u0645\u0644");
            var facts = new List<AssistantFact>
            {
                new(T("Reservation", "\u0646\u0648\u0639 \u0627\u0644\u062d\u062c\u0632"), item.Kind == "sessions" ? T("Expert session", "\u062c\u0644\u0633\u0629 \u062e\u0628\u064a\u0631") : T("Workspace", "\u0645\u0633\u0627\u062d\u0629 \u0639\u0645\u0644")),
                new(T("Date / Amman", "\u0627\u0644\u0645\u0648\u0639\u062f / \u0639\u0645\u0651\u0627\u0646"), when),
                new(T("Booking status", "\u062d\u0627\u0644\u0629 \u0627\u0644\u062d\u062c\u0632"), BookingStatus(item)),
                new(T("Payment status", "\u062d\u0627\u0644\u0629 \u0627\u0644\u062f\u0641\u0639"), PaymentStatus(item))
            };
            if (item.Kind != "sessions" || item.Mode != "online")
            {
                var location = string.Join(", ", new[] { item.Location, item.City, item.Address }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
                if (location.Length > 0) facts.Add(new(T("Location", "\u0627\u0644\u0645\u0648\u0642\u0639"), location));
            }
            if (item.CanPay && item.PayBy is { } payBy)
                facts.Add(new(T("Payment deadline / Amman", "\u0645\u0647\u0644\u0629 \u0627\u0644\u062f\u0641\u0639 / \u0639\u0645\u0651\u0627\u0646"), Local(payBy)));
            if (item.PaymentStatus == "paid" && item.PaidAt is { } paidAt)
                facts.Add(new(T("Paid on / Amman", "\u062a\u0627\u0631\u064a\u062e \u0627\u0644\u062f\u0641\u0639 / \u0639\u0645\u0651\u0627\u0646"), Local(paidAt)));
            if (item.HasRefundOutcome && item.RefundMatchesRecord)
                facts.Add(new(T("Recorded wallet refund", "\u0627\u0644\u0645\u0628\u0644\u063a \u0627\u0644\u0645\u0633\u062a\u0631\u062f \u0644\u0644\u0645\u062d\u0641\u0638\u0629 \u062d\u0633\u0628 \u0627\u0644\u0633\u062c\u0644"), Money(item.RecordedWalletRefund)));
            reply.Cards.Add(new AssistantCard(item.Reference + " \u00b7 " + item.Name, item.Kind == "sessions" && item.Mode == "online"
                ? T("Online session", "\u062c\u0644\u0633\u0629 \u0623\u0648\u0646\u0644\u0627\u064a\u0646") : item.City, Money(item.Total),
                new(T("Open reservation", "\u0639\u0631\u0636 \u0627\u0644\u062d\u062c\u0632"), $"/Users/Bookings/Details/{item.Id}?kind={item.Kind}")) { Facts = facts });
        }

        // Explicit reservation reference: show exactly one personal record, even when it is no longer upcoming.
        if (H(Clean(request.Prompt), Ref))
        {
            if(ordinal is >1)
            {
                reply.Message=T("That earlier request was for one specific booking, not a list. Ask for your upcoming reservations to compare others.","سؤالك السابق كان عن حجز محدد، مش قائمة حجوزات. اسأل عن حجوزاتك القادمة لعرض الباقي.");
                return new(reply);
            }
            if (refs.Length != 1)
            {
                reply.Kind = "clarification";
                reply.Message = T("Please provide one valid reservation reference, such as B-123 (workspace) or S-123 (expert session).",
                    "\u0623\u0631\u0633\u0644 \u0631\u0642\u0645 \u062d\u062c\u0632 \u0648\u0627\u062d\u062f \u0635\u062d\u064a\u062d \u0645\u062b\u0644 B-123 \u0644\u0644\u0645\u0633\u0627\u062d\u0629 \u0623\u0648 S-123 \u0644\u062c\u0644\u0633\u0629 \u0627\u0644\u062e\u0628\u064a\u0631.");
                reply.Actions.Add(new(T("My bookings", "\u062d\u062c\u0648\u0632\u0627\u062a\u064a"), "/Users/Bookings"));
                return new(reply);
            }
            var key = refs[0];
            bool personal = key.Kind == "spaces"
                ? await db.Bookings.AsNoTracking().AnyAsync(b => b.Id == key.Id && b.UserId == account.Id && b.Payer == "user" && b.CompanyId == null, ct)
                : await db.Consultations.AsNoTracking().AnyAsync(c => c.Id == key.Id && c.UserId == account.Id && c.Payer == "user" && c.CompanyId == null, ct);
            var page = personal ? await pages.DetailsAsync(account.Id, stamp, key.Id, key.Kind, null, ct) : null;
            if (page?.Item is not { CompanyBooking: false } item)
            {
                reply.Message = T("No personal reservation with that reference was found in your account.",
                    "\u0644\u0645 \u0623\u062c\u062f \u062d\u062c\u0632\u064b\u0627 \u0634\u062e\u0635\u064a\u064b\u0627 \u0628\u0647\u0630\u0627 \u0627\u0644\u0631\u0642\u0645 \u0641\u064a \u062d\u0633\u0627\u0628\u0643.");
                reply.Actions.Add(new(T("My bookings", "\u062d\u062c\u0648\u0632\u0627\u062a\u064a"), "/Users/Bookings"));
                return new(reply);
            }
            AddCard(item);
            reply.Title = T("Reservation status", "\u062d\u0627\u0644\u0629 \u0627\u0644\u062d\u062c\u0632");
            reply.Message = T("This is the latest saved booking and payment status in your NEXUS account. No payment was initiated.",
                "\u0647\u0627\u064a \u062d\u0627\u0644\u0629 \u0627\u0644\u062d\u062c\u0632 \u0648\u0627\u0644\u062f\u0641\u0639 \u0627\u0644\u0645\u0633\u062c\u0644\u0629 \u062d\u0627\u0644\u064a\u064b\u0627 \u0641\u064a \u062d\u0633\u0627\u0628\u0643 \u0639\u0644\u0649 NEXUS. \u0644\u0645 \u0623\u0628\u062f\u0623 \u0623\u064a \u0639\u0645\u0644\u064a\u0629 \u062f\u0641\u0639.");
            reply.RecordReferences = [item.Reference];
            return new(reply);
        }

        var q = Clean(request.Prompt);
        var dateScope = ReadDate(q);
        if (dateScope.Invalid)
        {
            reply.Kind = "clarification";
            reply.Message = T("That date is invalid. Please use a valid date, such as 29/12/2026.",
                "\u0627\u0644\u062a\u0627\u0631\u064a\u062e \u0645\u0634 \u0635\u062d\u064a\u062d. \u0627\u0643\u062a\u0628 \u062a\u0627\u0631\u064a\u062e \u0635\u062d\u064a\u062d \u0645\u062b\u0644 29/12/2026.");
            return new(reply);
        }
        bool dueOnly = IsDue(q);
        bool latest = IsLatest(q);
        bool implicitPayment = !latest && !dueOnly && IsImplicitPaymentQuestion(q);
        bool past = H(q, @"\b(?:past|previous|older)\b|\u0627\u0644\u0633\u0627\u0628\u0642\u0647|\u0627\u0644\u0645\u0627\u0636\u064a\u0647|\u0627\u0644\u0642\u062f\u064a\u0645\u0647");
        string group = latest || implicitPayment || dateScope.Date.HasValue ? "all" : past ? "past" : "upcoming";
        bool spaces = H(q, @"\b(?:workspaces?|spaces?|desks?|rooms?)\b|\u0645\u0633\u0627\u062d\u0647|\u0645\u0633\u0627\u062d\u0627\u062a|\u0645\u0643\u0627\u062a\u0628|\u063a\u0631\u0641");
        bool sessions = H(q, @"\b(?:expert|sessions?|consultations?)\b|\u062e\u0628\u064a\u0631|\u062e\u0628\u0631\u0627\u0621|\u062c\u0644\u0633\u0647|\u062c\u0644\u0633\u0627\u062a|\u062c\u0644\u0633\u0627\u062a\u064a|\u0627\u0633\u062a\u0634\u0627\u0631\u0627\u062a");
        var tabs = spaces && !sessions ? new[] { "spaces" } : sessions && !spaces ? new[] { "sessions" } : new[] { "spaces", "sessions" };
        var selected = new List<MemberBookingItem>();
        bool capped = false;
        foreach (var tab in tabs)
        {
            // ExportAsync is the existing bounded, ownership-scoped GET query (no export/write side-effect).
            var records = group == "upcoming"
                ? await pages.AssistantUpcomingAsync(account.Id, tab, ct)
                : await pages.ExportAsync(account.Id, new MemberBookingsQuery { Tab = tab, Group = group }, ct);
            capped |= records.Count == 500;
            var candidates = records.Where(x => !x.CompanyBooking).Select(x => x.Id).ToArray();
            var allowed = tab == "spaces"
                ? await db.Bookings.AsNoTracking().Where(b => candidates.Contains(b.Id) && b.UserId == account.Id && b.Payer == "user" && b.CompanyId == null).Select(b => b.Id).ToListAsync(ct)
                : await db.Consultations.AsNoTracking().Where(c => candidates.Contains(c.Id) && c.UserId == account.Id && c.Payer == "user" && c.CompanyId == null).Select(c => c.Id).ToListAsync(ct);
            var own = allowed.ToHashSet();
            var personal = records.Where(x => own.Contains(x.Id) && !x.CompanyBooking);
            if (dateScope.Date is { } day) personal = personal.Where(x => x.Date == day);
            if (dueOnly) personal = personal.Where(x => x.CanPay);
            selected.AddRange(personal);
            reply.Actions.Add(new(tab == "spaces" ? T("Workspace bookings", "\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a") : T("Expert sessions", "\u062c\u0644\u0633\u0627\u062a \u0627\u0644\u062e\u0628\u0631\u0627\u0621"),
                "/Users/Bookings?tab=" + tab + "&group=" + group + (dueOnly ? "&status=approved" : "")));
        }

        // When all future-dated requests have expired, explicitly show them as expired history,
        // never as active upcoming reservations. This reconciles the dashboard with the user's records.
        if(group=="upcoming" && !dueOnly && selected.Count==0)
        {
            var expired=new List<MemberBookingItem>();var utc=DateTime.UtcNow;
            foreach(var tab in tabs)
            {
                var records=await pages.ExportAsync(account.Id,new MemberBookingsQuery{Tab=tab,Group="upcoming"},ct);
                var inactive=records.Where(x=>!x.CompanyBooking&&(x.Expired||x.Status=="expired"||
                    x.Status=="pending"&&x.ReviewBy.HasValue&&x.ReviewBy<=utc)).ToArray();
                var ids=inactive.Select(x=>x.Id).ToArray();
                var own=tab=="spaces"
                    ? await db.Bookings.AsNoTracking().Where(b=>ids.Contains(b.Id)&&b.UserId==account.Id&&b.Payer=="user"&&b.CompanyId==null).Select(b=>b.Id).ToListAsync(ct)
                    : await db.Consultations.AsNoTracking().Where(c=>ids.Contains(c.Id)&&c.UserId==account.Id&&c.Payer=="user"&&c.CompanyId==null).Select(c=>c.Id).ToListAsync(ct);
                expired.AddRange(inactive.Where(x=>own.Contains(x.Id)));
            }
            var orderedExpired=expired.OrderBy(x=>x.Date).ThenBy(x=>x.StartTime).ThenBy(x=>x.Kind).ThenBy(x=>x.Id).ToArray();
            var expiredShown=(ordinal.HasValue?orderedExpired.Skip(ordinal.Value-1).Take(1):orderedExpired.Take(6)).ToArray();
            foreach(var item in expiredShown)AddCard(item);
            reply.Title=T("No active upcoming bookings","لا توجد حجوزات قادمة نشطة");
            reply.Message=expiredShown.Length>0
                ? T($"You have no active upcoming reservations. {expired.Count} future-dated request(s) have expired; they are shown separately below and are not confirmed upcoming bookings.",$"ما عندك حجوزات قادمة نشطة. عندك {expired.Count} طلب موعده بالمستقبل لكن انتهت مهلة الدفع أو الموافقة، لذلك بعرضه كحجز منتهي وليس حجزًا قادمًا.")
                : T("You have no active upcoming reservations matching this request.","ما عندك حجوزات قادمة نشطة تطابق طلبك.");
            if(ordinal.HasValue&&expiredShown.Length==0)reply.Message=T("There is no reservation at that position in your current records.","ما في حجز بهالترتيب ضمن النتائج الحالية.");
            return new(reply);
        }
        bool next = H(q, @"\bnext\s+(?:personal\s+|workspace\s+|expert\s+)?(?:booking|reservation|appointment|session)\b|(?:\u062d\u062c\u0632\u064a|\u0645\u0648\u0639\u062f\u064a|\u0627\u0644\u062d\u062c\u0632|\u0627\u0644\u0645\u0648\u0639\u062f) (?:\u0627\u0644)?(?:\u0642\u0627\u062f\u0645|\u062c\u0627\u064a)");
        var maxCards = latest ? 1 : next ? 3 : implicitPayment ? 3 : 6;
        var ordered = latest || implicitPayment || past
            ? selected.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).ThenBy(x => x.Kind)
            : selected.OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Kind).ThenBy(x => x.Id);
        var shown = ordinal.HasValue ? ordered.Skip(ordinal.Value-1).Take(1).ToArray() : ordered.Take(maxCards).ToArray();
        foreach (var item in shown) AddCard(item);
        reply.RecordReferences = shown.Select(x => x.Reference).ToArray();
        if (ordinal.HasValue)
        {
            reply.Title=T("Requested reservation","الحجز المطلوب");
            reply.Message=shown.Length==0
                ? T("There is no booking at that position in your current matching records.","ما في حجز بهالترتيب ضمن حجوزاتك المطابقة حاليًا.")
                : T($"Here is reservation {ordinal.Value} of the matching records, with its current status.",$"هاد الحجز رقم {ordinal.Value} ضمن النتائج الحالية، مع حالته المسجلة.");
            return new(reply);
        }
        if (dateScope.Date is { } requestedDate)
        {
            var formatted = requestedDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            reply.Title = T("Personal bookings on " + formatted, "\u062d\u062c\u0648\u0632\u0627\u062a\u064a \u0628\u062a\u0627\u0631\u064a\u062e " + formatted);
            reply.Message = selected.Count == 0
                ? capped ? T("No matching personal records were found in the available results.", "\u0645\u0627 \u0644\u0642\u064a\u062a \u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629 \u0645\u0637\u0627\u0628\u0642\u0629 \u0636\u0645\u0646 \u0627\u0644\u0646\u062a\u0627\u0626\u062c \u0627\u0644\u0645\u062a\u0627\u062d\u0629.")
                    : T("You have no matching personal bookings on that date.", "\u0645\u0627 \u0639\u0646\u062f\u0643 \u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629 \u0645\u0637\u0627\u0628\u0642\u0629 \u0628\u0647\u0627\u0644\u062a\u0627\u0631\u064a\u062e.")
                : T($"Found {selected.Count} matching personal bookings in the returned records, showing {shown.Length}.",
                    $"\u0644\u0642\u064a\u062a {selected.Count} \u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629 \u0645\u0637\u0627\u0628\u0642\u0629 \u0636\u0645\u0646 \u0627\u0644\u0646\u062a\u0627\u0626\u062c\u060c \u0628\u0639\u0631\u0636 {shown.Length} \u0645\u0646\u0647\u0627.");
            return new(reply);
        }
        if (dueOnly)
        {
            reply.Title = T("Payments currently due", "\u0627\u0644\u062f\u0641\u0639\u0627\u062a \u0627\u0644\u0645\u0637\u0644\u0648\u0628\u0629 \u062d\u0627\u0644\u064a\u064b\u0627");
            reply.Message = selected.Count == 0
                ? capped ? T("No payable bookings were found in the returned records. Open your bookings for the full account list.", "\u0645\u0627 \u0644\u0642\u064a\u062a \u062d\u062c\u0648\u0632\u0627\u062a \u062c\u0627\u0647\u0632\u0629 \u0644\u0644\u062f\u0641\u0639 \u0636\u0645\u0646 \u0627\u0644\u0646\u062a\u0627\u0626\u062c \u0627\u0644\u0645\u062a\u0627\u062d\u0629. \u0627\u0641\u062a\u062d \u062d\u062c\u0648\u0632\u0627\u062a\u0643 \u0644\u0644\u0642\u0627\u0626\u0645\u0629 \u0627\u0644\u0643\u0627\u0645\u0644\u0629.")
                    : T("No approved personal bookings currently require payment.", "\u0645\u0627 \u0639\u0644\u064a\u0643 \u062f\u0641\u0639\u0627\u062a \u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629 \u0645\u0639\u062a\u0645\u062f\u0629 \u062d\u0627\u0644\u064a\u064b\u0627.")
                : capped ? T($"Payable bookings found in the returned records: {Money(selected.Sum(x => x.Total))}. The complete account total is not verified.",
                    $"\u0642\u064a\u0645\u0629 \u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u062c\u0627\u0647\u0632\u0629 \u0644\u0644\u062f\u0641\u0639 \u0627\u0644\u0644\u064a \u0644\u0642\u064a\u062a\u0647\u0627 \u0636\u0645\u0646 \u0627\u0644\u0646\u062a\u0627\u0626\u062c: {Money(selected.Sum(x => x.Total))}. \u0627\u0644\u0625\u062c\u0645\u0627\u0644\u064a \u0627\u0644\u0643\u0627\u0645\u0644 \u0644\u0644\u062d\u0633\u0627\u0628 \u063a\u064a\u0631 \u0645\u0624\u0643\u062f.")
                    : T($"You have {selected.Count} approved personal bookings ready for payment, totalling {Money(selected.Sum(x => x.Total))}.",
                        $"\u0639\u0646\u062f\u0643 {selected.Count} \u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629 \u0645\u0639\u062a\u0645\u062f\u0629 \u062c\u0627\u0647\u0632\u0629 \u0644\u0644\u062f\u0641\u0639\u060c \u0645\u062c\u0645\u0648\u0639\u0647\u0627 {Money(selected.Sum(x => x.Total))}.");
            reply.Message += T(" No payment was initiated.", " \u0645\u0627 \u062a\u0645 \u0628\u062f\u0621 \u0623\u064a \u062f\u0641\u0639\u0629.");
            return new(reply);
        }
        if (implicitPayment && (selected.Count > 1 || capped))
        {
            // Singular wording without a unique record must not guess which one was paid.
            reply.Title = T("Which booking?", "\u0623\u064a \u062d\u062c\u0632 \u062a\u0642\u0635\u062f\u061f");
            reply.Kind = "clarification";
            reply.Message = T("I don't want to assume which reservation you mean. Choose its reference below or send B- / S- followed by its number.",
                "\u062d\u062a\u0649 \u0645\u0627 \u0623\u0639\u0637\u064a\u0643 \u062d\u0627\u0644\u0629 \u062f\u0641\u0639 \u0644\u062d\u062c\u0632 \u063a\u0644\u0637\u060c \u0627\u062e\u062a\u0627\u0631 \u0631\u0642\u0645 \u0627\u0644\u062d\u062c\u0632 \u0645\u0646 \u0627\u0644\u0644\u064a \u062a\u062d\u062a \u0623\u0648 \u0627\u0643\u062a\u0628 \u0631\u0642\u0645\u0647 B- \u0644\u0644\u0645\u0633\u0627\u062d\u0629 \u0623\u0648 S- \u0644\u0644\u062e\u0628\u064a\u0631.");
            foreach (var item in shown) reply.Suggestions.Add(T("Payment status ", "\u062d\u0627\u0644\u0629 \u0627\u0644\u062f\u0641\u0639 ") + item.Reference);
            return new(reply);
        }
        if (latest || implicitPayment)
        {
            reply.Title = latest ? T("Latest personal reservation", "\u0622\u062e\u0631 \u062d\u062c\u0632 \u0634\u062e\u0635\u064a") : T("Reservation payment status", "\u062d\u0627\u0644\u0629 \u062f\u0641\u0639 \u0627\u0644\u062d\u062c\u0632");
            reply.Message = selected.Count == 0 ? T("I didn't find a personal reservation in the available records.", "\u0645\u0627 \u0644\u0642\u064a\u062a \u062d\u062c\u0632 \u0634\u062e\u0635\u064a \u0636\u0645\u0646 \u0627\u0644\u0633\u062c\u0644\u0627\u062a \u0627\u0644\u0645\u062a\u0627\u062d\u0629.")
                : T("This is the saved status for the displayed personal reservation. No payment was initiated.",
                    "\u0647\u0627\u064a \u062d\u0627\u0644\u0629 \u0627\u0644\u062d\u062c\u0632 \u0627\u0644\u0634\u062e\u0635\u064a \u0627\u0644\u0638\u0627\u0647\u0631 \u062d\u0633\u0628 \u0627\u0644\u0633\u062c\u0644. \u0645\u0627 \u062a\u0645 \u0628\u062f\u0621 \u0623\u064a \u062f\u0641\u0639\u0629.");
            return new(reply);
        }

        reply.Title = past ? T("Past personal reservations", "\u062d\u062c\u0648\u0632\u0627\u062a\u064a \u0627\u0644\u0634\u062e\u0635\u064a\u0629 \u0627\u0644\u0633\u0627\u0628\u0642\u0629") : T("Upcoming personal reservations", "\u062d\u062c\u0648\u0632\u0627\u062a\u064a \u0627\u0644\u0634\u062e\u0635\u064a\u0629 \u0627\u0644\u0642\u0627\u062f\u0645\u0629");
        reply.Message = selected.Count == 0
            ? capped ? T("No personal reservations were found in the returned records. Open My bookings for the complete list.", "\u0645\u0627 \u0644\u0642\u064a\u062a \u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629 \u0636\u0645\u0646 \u0627\u0644\u0646\u062a\u0627\u0626\u062c \u0627\u0644\u0645\u062a\u0627\u062d\u0629. \u0627\u0641\u062a\u062d \u062d\u062c\u0648\u0632\u0627\u062a\u064a \u0644\u0639\u0631\u0636 \u0627\u0644\u0642\u0627\u0626\u0645\u0629 \u0643\u0627\u0645\u0644\u0629.")
                : T(past?"You have no matching past personal reservations.":"You have no active upcoming personal reservations.", "\u0645\u0627 \u0639\u0646\u062f\u0643 \u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629 \u0645\u0637\u0627\u0628\u0642\u0629 \u0644\u0647\u0627\u0644\u0637\u0644\u0628.")
            : capped ? T($"Showing {shown.Length} personal reservations found in the returned records. Open My bookings for the full list.",
                    $"\u0628\u0639\u0631\u0636 {shown.Length} \u0645\u0646 \u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0634\u062e\u0635\u064a\u0629 \u0627\u0644\u0644\u064a \u0644\u0642\u064a\u062a\u0647\u0627. \u0627\u0641\u062a\u062d \u062d\u062c\u0648\u0632\u0627\u062a\u064a \u0644\u0644\u0642\u0627\u0626\u0645\u0629 \u0643\u0627\u0645\u0644\u0629.")
                : T($"Found {selected.Count} personal reservations. Showing {shown.Length}, with their saved payment status.",
                    $"\u0644\u0642\u064a\u062a {selected.Count} \u062d\u062c\u0648\u0632\u0627\u062a \u0634\u062e\u0635\u064a\u0629\u060c \u0628\u0639\u0631\u0636 {shown.Length} \u0645\u0646\u0647\u0627 \u0645\u0639 \u062d\u0627\u0644\u0629 \u0627\u0644\u062f\u0641\u0639 \u0627\u0644\u0645\u0633\u062c\u0644\u0629.");
        return new(reply);

    }
}
