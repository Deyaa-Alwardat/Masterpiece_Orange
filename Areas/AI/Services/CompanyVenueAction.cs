using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Creates only an event-request brief, never accepts an offer, books a space, or pays.
internal static class CompanyVenueAction
{
    private const string Kind = "company_event";
    private const string VenuePage = "/Companies/VenueQuotes";
    private static string Clean(string text) => PlatformGuide.Clean(text).Replace('ة','ه').Replace('ى','ي').Trim();
    private static bool Has(string text, string expression) => Regex.IsMatch(text, expression,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static string Digits(string text) => Regex.Replace(text, @"[\u0660-\u0669\u06f0-\u06f9]",
        m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));

    internal static bool Matches(string prompt)
    {
        var q = Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt));
        // Accept colloquial imperative spelling, including joined "\u0644\u064a", hamza variants
        // and stretched letters, but do not match a question about received offers.
        if (Has(q, @"^(?:(?:\u0645\u0645\u0643\u0646|\u0644\u0648 \u0633\u0645\u062d\u062a|\u0628\u062f\u064a|\u0628\u062f\u0646\u0627|please)\s+)?(?:(?:\u0627\u0646\u0634|\u062a\u0646\u0634)(?:\u0626|\u0621|\u0627|\u064a)(?:\s*\u0644\u064a|\s*\u0644\u0646\u0627)?|(?:\u0627\u0639\u0645\u0644|\u062a\u0639\u0645\u0644)(?:\u064a|\u0644\u064a|\u0644\u0646\u0627)?|\u0633\u0648\u064a(?:\u0644\u064a|\u0644\u0646\u0627)?|\u062c\u0647\u0632(?:\u0644\u064a|\u0644\u0646\u0627)?|\u0636\u064a\u0641(?:\u0644\u064a|\u0644\u0646\u0627)?)\s+(?:\u0627\u064a\u0641\u0646\u062a|\u0627\u064a\u0641\u064a\u0646\u062a|\u0641\u0639\u0627\u0644\u064a\u0647|\u062d\u062f\u062b|event)(?!\p{L})"))
            return true;
        if (Has(q, @"^(?:كيف|وين|هل|ما هو|شو|متى|لا تنش|لا تعمل|الغ|احذف|حذف|cancel|delete|withdraw|edit|how|where|what|do not|don.t)\b")) return false;
        return Has(q, @"^(?:بدي\s+|بدنا\s+|لو سمحت\s+|ممكن\s+|please\s+)?(?:انش[ئيءا](?:\s*لي|\s*لنا)?|انشاء|اعمل(?:\s*لي|\s*لنا)?|سوي(?:\s*لي|\s*لنا)?|انشر(?:\s*لي|\s*لنا)?|create|publish|start|make|new)\s+(?:a\s+|an\s+|new\s+)?(?:ايفنت|ايفينت|event|فعاليه|مناسبه|طلب عروض|venue request)(?!\p{L})")
            || Has(q, @"^(?:بدي|بدنا|نحتاج|i need|we need)\s+(?:ايفنت|ايفينت|فعاليه|مناسبه|an event|a venue request)(?!\p{L})");
    }

    // Nullable fields distinguish explicit user choices from the web form's defaults.
    private sealed record Brief(string? Title = null, string? City = null, DateOnly? Day = null,
        DateOnly? Last = null, int? People = null, bool? SingleRoom = null, bool? FullDay = null,
        TimeOnly? Starts = null, TimeOnly? Ends = null, string? Needs = null,
        bool StepByStep = false, bool NeedsProvided = false);

    private static readonly string Label = @"(?:^|[;؛\n\r،])\s*(?<label>title|name|city|location|start date|event date|end date|last date|date|headcount|people|attendees|number|rooms?|room setup|time|hours?|needs|requirements|services|العنوان|الاسم|المدينة|والمكان|المكان|تاريخ البداية|تاريخ البدء|تاريخ النهاية|تاريخ الانتهاء|التاريخ|عدد الاشخاص|عدد الأشخاص|العدد|الاشخاص|الأشخاص|عدد الحضور|الغرف|الغرفة|نوع الغرفة|نوع الغرف|الوقت|الساعات|الاحتياجات|الخدمات|المتطلبات)\s*[:：]\s*";
    private static readonly Regex Fields = new(Label, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(150));

    private static string? FieldKey(string label) => Clean(label) switch
    {
        "title" or "name" or "العنوان" or "الاسم" => "title",
        "city" or "location" or "المدينه" or "المكان" or "والمكان" => "city",
        "start date" or "event date" or "date" or "تاريخ البدايه" or "تاريخ البدء" or "التاريخ" => "date",
        "end date" or "last date" or "تاريخ النهايه" or "تاريخ الانتهاء" => "end",
        "headcount" or "people" or "attendees" or "number" or "عدد الاشخاص" or "العدد" or "الاشخاص" or "عدد الحضور" => "people",
        "room" or "rooms" or "room setup" or "الغرف" or "الغرفه" or "نوع الغرفه" or "نوع الغرف" => "room",
        "time" or "hour" or "hours" or "الوقت" or "الساعات" => "time",
        "needs" or "requirements" or "services" or "الاحتياجات" or "الخدمات" or "المتطلبات" => "needs",
        _ => null
    };

    private static DateOnly? ReadDate(string value)
    {
        var v = Digits(Clean(value).Trim('.', '!', '؟'));
        v = Regex.Replace(v, @"^(?:بتاريخ يوم|بتاريخ|تاريخ|يوم|on)\s+", "").Trim();
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        if (v is "today" or "اليوم" or "هسا" or "هسه") return today;
        if (v is "بكرا" or "بكره" or "غدا" or "tomorrow") return today.AddDays(1);
        if (v is "بعد بكرا" or "بعد بكره" or "بعد غد" or "day after tomorrow") return today.AddDays(2);
        if (DateOnly.TryParseExact(v, ["yyyy-MM-dd", "d/M/yyyy", "dd/MM/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed;
        return null; // Never infer an omitted year or silently roll an explicit date forward.
    }

    private static (Brief Brief, List<string> Invalid) ApplyFields(Brief b, string prompt)
    {
        var invalid = new List<string>();
        var seen = new HashSet<string>();
        var matches = Fields.Matches(prompt);
        for (var i = 0; i < matches.Count; i++)
        {
            var item = matches[i];
            var start = item.Index + item.Length;
            var finish = i + 1 < matches.Count ? matches[i+1].Index : prompt.Length;
            var value = prompt[start..finish].Trim(' ', '\r', '\n', ';', '؛', '،', '.');
            var key = FieldKey(item.Groups["label"].Value);
            if (key is null) continue;
            if (!seen.Add(key))
            {
                invalid.Add(key);
                b = key switch {
                    "title" => b with { Title = null }, "city" => b with { City = null },
                    "date" => b with { Day = null }, "people" => b with { People = null },
                    "room" => b with { SingleRoom = null }, "time" => b with { FullDay = null, Starts = null, Ends = null },
                    _ => b
                };
                continue;
            }
            var q = Clean(value);
            switch (key)
            {
                case "title":
                    if (value.Length is < 4 or > 100) { b = b with { Title = null }; invalid.Add(key); }
                    else b = b with { Title = value };
                    break;
                case "city":
                    var city = JordanGovernorates.Find(value);
                    if (city is null) { b = b with { City = null }; invalid.Add(key); }
                    else b = b with { City = city.Name };
                    break;
                case "date":
                    b = b with { Day = ReadDate(value) };
                    if (!b.Day.HasValue) invalid.Add(key);
                    break;
                case "end":
                    if (q is "same day" or "نفس اليوم" or "none" or "لا يوجد") b = b with { Last = null };
                    else {
                        var end = ReadDate(value);
                        if (end.HasValue) b = b with { Last = end };
                        else { b = b with { Last = null }; invalid.Add(key); }
                    }
                    break;
                case "people":
                    if (int.TryParse(Digits(value), NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count is >=1 and <=100)
                        b = b with { People = count };
                    else { b = b with { People = null }; invalid.Add(key); }
                    break;
                case "room":
                    if (q is "one" or "single" or "one room" or "single room" or "غرفه واحده" or "غرفه وحده")
                        b = b with { SingleRoom = true };
                    else if (q is "multiple" or "multiple rooms" or "several rooms" or "عده غرف" or "اكثر من غرفه" or "غرف متعدده")
                        b = b with { SingleRoom = false };
                    else { b = b with { SingleRoom = null }; invalid.Add(key); }
                    break;
                case "time":
                    if (q is "full day" or "full days" or "all day" or "يوم كامل" or "طول اليوم")
                    {
                        b = b with { FullDay = true, Starts = null, Ends = null };
                        break;
                    }
                    var times = Regex.Match(Digits(q), @"^(?<start>\d{2}:\d{2})\s*[-–—]\s*(?<end>\d{2}:\d{2})$",
                        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
                    if (times.Success &&
                        TimeOnly.TryParseExact(times.Groups["start"].Value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t1) &&
                        TimeOnly.TryParseExact(times.Groups["end"].Value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t2) &&
                        t2 > t1 && t1.Minute % 30 == 0 && t2.Minute % 30 == 0)
                        b = b with { FullDay = false, Starts = t1, Ends = t2 };
                    else { b = b with { FullDay = null, Starts = null, Ends = null }; invalid.Add(key); }
                    break;
                case "needs":
                    if (value.Length > 650) { b = b with { Needs = null }; invalid.Add(key); }
                    else b = b with { Needs = q is "" or "none" or "لا يوجد" or "بدون احتياجات" or "بدون خدمات" or "ما في" or "ما بدي" ? null : value, NeedsProvided = true };
                    break;
            }
        }
        return (b, invalid);
    }

    private static string? MissingField(Brief b) =>
        b.Title is null ? "title" : b.City is null ? "city" : b.Day is null ? "date" :
        b.People is null ? "people" : b.SingleRoom is null ? "room" : b.FullDay is null ? "time" :
        b.StepByStep && !b.NeedsProvided ? "needs" : null;

    private static readonly string Unrelated = @"^(?:كيف|وين|ليش|شو|هل|متي|متى|كم|احكيلي|جيبلي|اعرض|طلعلي|الغ|احذف|الغاء|ارجع|حجوزاتي|فاتورتي|رصيدي|محفظتي|حسابي|مرحبا|اهلا|هلا|السلام عليكم|صباح الخير|مساء الخير|شكرا|تمام|what|where|when|why|how|can you|show|tell me|list|cancel|delete|withdraw|my bookings|my invoices|my account|my wallet|balance|hello|hi|hey|thanks|ok)(?:\s|$)|[؟?]";
    private static string? RoomChoice(string q)
    {
        q = Regex.Replace(q, @"^(?:بدي|بدنا|اختار|نحتاج|i need|we need|we want)\s+", "");
        if (q is "غرفه واحده" or "غرفه وحده" or "غرفه واحده للجميع" or "غرفه وحده للجميع" or "واحده" or "one" or "single" or "one room" or "single room" or "one room for everyone")
            return "one room";
        if (q is "عده غرف" or "غرف متعدده" or "اكثر من غرفه" or "غرفتين" or "multiple" or "multiple rooms" or "several rooms")
            return "multiple rooms";
        return null;
    }
    private static string? TimeRange(string q)
    {
        q = Digits(q);
        q = Regex.Replace(q, @"^(?:بدي|بدنا|we need|i need)\s+", "");
        if (q is "يوم كامل" or "طول اليوم" or "كامل اليوم" or "full day" or "all day") return "full day";
        var times = Regex.Match(q, @"^(?:(?:من|from)\s+)?(?:الساعه\s+)?(?<a>\d{1,2}:\d{2})\s*(?:-|–|—|الي|الى|لحد|للساعه|ل|to|until)\s*(?:الساعه\s+)?(?<b>\d{1,2}:\d{2})$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
        return times.Success ? times.Groups["a"].Value.PadLeft(5,'0') + "-" + times.Groups["b"].Value.PadLeft(5,'0') : null;
    }

    // Interpret only a recognizable reply to the next requested field. An unrelated question
    // returns null so the regular company assistant can answer it instead of trapping the user.
    internal static bool IsFieldReply(AssistantActionDraft? draft, string prompt)
    {
        if(draft is not { Kind: Kind, Ready: false } || Matches(prompt) || CompanyEventOffersAction.Matches(prompt)) return false;
        try { var b=JsonSerializer.Deserialize<Brief>(draft.Payload); return b is not null && NaturalField(b,prompt) is not null; }
        catch(JsonException) { return false; }
    }

    private static string? NaturalField(Brief b, string prompt)
    {
        var raw = prompt.Trim();
        var q = Digits(Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(raw))).Trim(' ', '.', '!');
        if (q.Length == 0 || Has(q, Unrelated) || AssistantActionRouter.IsGreeting(prompt) ||
            Has(q, @"^عرض\s+(?:حجوزاتي|الحجوزات|الفواتير|طلباتي|الطلبات|رصيدي|الحساب)") ||
            Has(q, @"^(?:بدي|بدنا|اريد|we need|i need)\s+(?:خبير|خبراء|حجز|احجز|مساحه|مكتب|الغي|الغاء|رصيد|expert|booking|workspace|cancel)")) return null;
        // Disallow field delimiters in unlabelled input. Multiple fields should use labels.
        if (Has(q, @"[;؛\r\n]")) return null;
        // Explicitly naming/correcting the title is valid even after we have moved to city/date.
        var explicitTitle=Regex.Match(raw,@"^(?:\u0627\u0633\u0645(?:\u0647|\u0647\u0627)|\u0627\u0633\u0645 \u0627\u0644\u0641\u0639\u0627\u0644\u064a\u0629|\u0627\u0633\u0645 \u0627\u0644\u0627\u064a\u0641\u0646\u062a|\u0627\u0644\u0639\u0646\u0648\u0627\u0646|\u0627\u0633\u0645\u064a\u0647|\u0633\u0645\u064a\u0647|title is|event (?:name|title)|called|named)\s*[:\uff1a]?\s+(.+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(explicitTitle.Success)
        {
            var title=explicitTitle.Groups[1].Value.Trim(' ', '"', '\u201c', '\u201d');
            if(title.Length is >=4 and <=100 && title.Any(char.IsLetter) && !title.Any(char.IsControl))
                return "Title: "+title;
        }
        var next = MissingField(b);
        if (next == "title")
        {
            var prefix = Regex.Match(raw, @"^(?:الاسم|العنوان|اسمه|اسمها|بعنوان|title is|called|named)\s+(.+)$", RegexOptions.IgnoreCase);
            if (prefix.Success) raw = prefix.Groups[1].Value.Trim();
            // A title is free text, including names not found in a keyword list.
            // Questions and explicit topic switches have already been rejected above.
            if (!prefix.Success && (raw.Any(char.IsControl) || !raw.Any(char.IsLetter))) return null;
            raw = raw.Trim('"', '“', '”');
            return raw.Length is >=4 and <=100 ? "Title: " + raw : null;
        }
        if (next == "city")
        {
            var city = JordanGovernorates.Find(raw);
            if (city is null)
            {
                var cleaned = Regex.Replace(raw, @"^(?:في(?:\s+مدينة)?|بمدينة|in)\s+", "", RegexOptions.IgnoreCase).Trim();
                city = JordanGovernorates.Find(cleaned) ?? JordanGovernorates.Find(q);
                if (city is null && cleaned.StartsWith('ب')) city = JordanGovernorates.Find(cleaned[1..]);
                var aliases = JordanGovernorates.All.Where(x => x.Cities.Any(a =>
                    Clean(a) == Clean(cleaned) || cleaned.StartsWith('ب') && Clean(a) == Clean(cleaned[1..]))).ToArray();
                if (city is null && aliases.Length == 1) city = aliases[0];
            }
            return city is not null ? "City: " + city.Name : null;
        }
        if (next == "date")
        {
            if (ReadDate(raw) is DateOnly date) return "Date: " + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (Has(q, @"^(?:(?:بتاريخ|تاريخ|يوم|on)\s+)?(?:\d{1,4}(?:[-/]\d{1,4}){1,2}|اليوم|today)$")) return "Date: " + raw;
            return null;
        }
        if (next == "people")
        {
            var m = Regex.Match(q, @"^(?:(?:العدد|عدد|ل|لعدد|حوالي|for)\s*)?(?<n>\d{1,3})\s*(?:شخص|اشخاص|فرد|افراد|حضور|حاضرين|موظف|موظفين|people|persons?|attendees|participants?)?$", RegexOptions.IgnoreCase);
            if (m.Success && !q.Contains("حوالي")) return "People: " + m.Groups["n"].Value;
            return null;
        }
        if (next == "room")
        {
            var room = RoomChoice(q);
            return room is null ? null : "Rooms: " + room;
        }
        if (next == "time")
        {
            var time = TimeRange(q);
            return time is null ? null : "Time: " + time;
        }
        if (next == "needs")
        {
            if (q is "بدون احتياجات" or "بدون خدمات" or "ما في" or "ما بدي" or "لا يوجد" or "no needs" or "none" or "nothing extra")
                return "Needs: none";
            if (Has(q, @"^(?:بدي|بدنا|نحتاج|احتاج|احتياجات|الخدمات|شاشه|ضيافه|مي|ماء|قهوه|انترنت|بروجكتر|عرض تقديمي|شاشات|مايك|screen|projector|refreshments|coffee|water|wifi|microphone|we need|i need)\b"))
                return raw.Length <= 650 ? "Needs: " + raw : null;
        }
        return null;
    }

    // A natural create sentence may give several explicit facts. Only unique, clearly labelled
    // cues are extracted; everything else is asked in the next step. No model guesses fields.
    private static string? NaturalStart(string prompt)
    {
        var q = Digits(Clean(prompt));
        var fields = new List<string>();
        var title = Regex.Match(prompt, @"(?:بعنوان|اسمه|اسمها|called|named|titled)\s+[""“](?<v>[^""”;\r\n]{4,100})[""”]", RegexOptions.IgnoreCase);
        if (title.Success) fields.Add("Title: " + title.Groups["v"].Value);
        else
        {
            title = Regex.Match(prompt, @"(?:بعنوان|اسمه|اسمها|called|named|titled)\s+(?<v>[^;\r\n]{4,100}?)(?=\s+(?:في|بتاريخ|يوم|in|on|لعدد|for|العدد)\s|\s*$)", RegexOptions.IgnoreCase);
            if (title.Success && !Has(title.Groups["v"].Value, @"[:؛?؟]"))
                fields.Add("Title: " + title.Groups["v"].Value.Trim());
        }
        var possibleCities = JordanGovernorates.All.Where(g => g.Cities.Append(g.Name).Any(a =>
            Has(q, @"(?<!\p{L})(?:في(?: المدينه)?\s+|بمدينه\s+|in\s+|ب)" + Regex.Escape(Clean(a)) + @"(?!\p{L})"))).ToArray();
        if (possibleCities.Length == 1) fields.Add("City: " + possibleCities[0].Name);
        var dates = Regex.Matches(q, @"(?<![\d/])(?:\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}/\d{4})(?![\d/])");
        if (dates.Count == 1 && ReadDate(dates[0].Value) is DateOnly day)
            fields.Add("Date: " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        else if (dates.Count == 0)
        {
            var relative = Regex.Match(q, @"(?<!\p{L})(?:بعد بكرا|بعد بكره|بعد غد|بكرا|بكره|غدا|day after tomorrow|tomorrow|today|اليوم|هسا|هسه)(?!\p{L})");
            if (relative.Success && ReadDate(relative.Value) is DateOnly rd)
                fields.Add("Date: " + rd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        var groups = Regex.Matches(q, @"(?<!\d)(?<n>\d{1,3})\s*(?:شخص|اشخاص|فرد|افراد|حضور|موظف|موظفين|people|persons?|attendees|participants?)(?!\p{L})");
        if (groups.Count == 1 && !Has(q, @"(?:حوالي|تقريبا|roughly|about|approximately)\s*\d")) fields.Add("People: " + groups[0].Groups["n"].Value);
        if (!Has(q, @"(?:لا|مش|مو|not|without|بدون)\s+(?:غرفه|غرف|one room|multiple rooms)"))
        {
            var single = Has(q, @"(?<!\p{L})(?:غرفه واحده|غرفه وحده|one room|single room)(?!\p{L})");
            var multiple = Has(q, @"(?<!\p{L})(?:عده غرف|غرف متعدده|اكثر من غرفه|multiple rooms|several rooms)(?!\p{L})");
            if (single != multiple) fields.Add("Rooms: " + (single ? "one room" : "multiple rooms"));
        }
        var hours = Regex.Matches(q, @"(?:من|from)\s+(?:الساعه\s+)?\d{1,2}:\d{2}\s*(?:-|–|—|الي|الى|لحد|للساعه|ل|to|until)\s*(?:الساعه\s+)?\d{1,2}:\d{2}");
        if (hours.Count == 1 && TimeRange(hours[0].Value) is string range) fields.Add("Time: " + range);
        else if (hours.Count == 0 && !Has(q, @"(?:مش|مو|لا|ما بدي|not)\s+(?:يوم كامل|طول اليوم|full day|all day)") && Has(q, @"(?<!\p{L})(?:يوم كامل|طول اليوم|full day|all day)(?!\p{L})")) fields.Add("Time: full day");
        if (Has(q, @"(?<!\p{L})(?:بدون احتياجات|بدون خدمات|no needs|nothing extra)(?!\p{L})")) fields.Add("Needs: none");
        return fields.Count > 0 ? string.Join("; ", fields) : null;
    }

    private static string Example(bool ar)
    {
        var day = DateOnly.FromDateTime(BookingTime.JordanNow).AddDays(3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return ar
            ? $"العنوان: اجتماع الفريق؛ المدينة: إربد؛ التاريخ: {day}؛ العدد: 20؛ الغرف: غرفة واحدة؛ الوقت: 10:00-14:00؛ الاحتياجات: شاشة وضيافة"
            : $"Title: Team meeting; City: Irbid; Date: {day}; People: 20; Rooms: one room; Time: 10:00-14:00; Needs: Screen and refreshments";
    }

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct,bool repeatStep=false)
    {
        if (account.Role != "company") return null;
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        AssistantReply Reply(string message, string kind = "clarification")
        {
            var r = new AssistantReply { Intent=Kind, Kind=kind, Language=request.Language, Message=message,
                Source=T("NEXUS company event requests", "طلبات فعاليات الشركات في NEXUS") };
            r.Actions.Add(new(T("Open event requests", "افتح طلبات الفعاليات"), VenuePage));
            return r;
        }
        AssistantActionResult Pending(AssistantReply reply, Brief brief, bool ready) =>
            new(reply, new AssistantActionDraft(Kind, JsonSerializer.Serialize(brief), ready));

        var activeDraft = draft?.Kind == Kind;
        var start = Matches(request.Prompt);
        var labelled = Fields.IsMatch(request.Prompt);
        if (!confirmed && !start && !activeDraft) return null;
        if (confirmed && (!activeDraft || draft!.Ready != true)) return new(Reply(T(
            "No complete event request is awaiting confirmation.", "ما في طلب فعالية مكتمل بانتظار التأكيد.")));
        var b = new Brief(StepByStep: start && !labelled);
        if (activeDraft && (!start || confirmed))
        {
            try { b = JsonSerializer.Deserialize<Brief>(draft!.Payload) ?? new Brief(); }
            catch (JsonException) { return new(Reply(T("Please start the event request again.", "ابدئي طلب الفعالية من جديد."))); }
        }

        // Requery the signed-in actor; do not use a company ID supplied by a prompt.
        List<string> invalid = [];
        if (!confirmed && !repeatStep)
        {
            if (labelled) (b, invalid) = ApplyFields(b, request.Prompt);
            else if (start)
            {
                // A natural create command starts the guided wizard. The user can supply any
                // unambiguous details after it and answer the remaining slots one at a time.
                var natural = NaturalStart(request.Prompt);
                if (natural is not null) (b, invalid) = ApplyFields(b, natural);
            }
            else if (activeDraft)
            {
                var natural = NaturalField(b, request.Prompt);
                if (natural is null) return null; // A different topic must escape this action.
                (b, invalid) = ApplyFields(b with { StepByStep = true }, natural);
            }
        }
        var db = services.GetRequiredService<NexusDbContext>();
        var own = await (from u in db.Users.AsNoTracking() join c in db.Companies.AsNoTracking() on u.CompanyId equals c.Id
            where u.Id == account.Id && u.Status == "active" && u.Role == "company" && u.SecurityStamp == stamp && c.Status == "approved"
            select (int?)c.Id).SingleOrDefaultAsync(ct);
        if (!own.HasValue) throw new UnauthorizedAccessException();
        var quotes = services.GetRequiredService<CompanyVenueQuoteService>();
        
        string Name(string key) => key switch
        {
            "title" => T("title", "العنوان"), "city" => T("city", "المدينة"),
            "date" => T("start date (yyyy-MM-dd)", "التاريخ (yyyy-MM-dd)"),
            "end" => T("end date or same day", "تاريخ النهاية أو نفس اليوم"),
            "people" => T("people (1-100)", "العدد (1-100)"),
            "room" => T("one room or multiple rooms", "غرفة واحدة أو عدة غرف"),
            "time" => T("full day or 30-minute time range", "يوم كامل أو وقت بخطوات 30 دقيقة"),
            "needs" => T("needs (max 650 characters)", "الاحتياجات (حتى 650 حرف)"), _ => key
        };
        // Persist invalid end/needs as empty only with a correction before proceeding. An invalid
        // attempt is not silently converted into a one-day event or no requirements.
        if (invalid.Contains("end") || invalid.Contains("needs")) {
            var messages = string.Join(", ", invalid.Distinct().Select(Name));
            return new(Reply(T($"Some fields aren't valid: {messages}. Please resend all details together. Nothing was published.\nExample: {Example(false)}",
                $"بعض الحقول غير صالحة: {messages}. ابعثي كل التفاصيل الصحيحة مع بعض. لم يتم النشر.\nمثال: {Example(true)}")));
        }

        if (b.Title is null) invalid.Add("title");
        if (b.City is null) invalid.Add("city");
        if (b.Day is null) invalid.Add("date");
        if (b.People is null) invalid.Add("people");
        if (b.SingleRoom is null) invalid.Add("room");
        if (b.FullDay is null) invalid.Add("time");
        if (b.StepByStep && !b.NeedsProvided) invalid.Add("needs");
        if (invalid.Count > 0)
        {
            var list = string.Join(", ", invalid.Distinct().Select(Name));
            if (confirmed) return new(Reply(T("The saved event details are incomplete. Start a new request.", "تفاصيل الطلب المحفوظة غير مكتملة. ابدئي طلب جديد.")));
            if (b.StepByStep && MissingField(b) is { } next)
            {
                var question = next switch
                {
                    "title" => T("What title should I use for the event? For example: Team meeting.", "شو اسم الفعالية؟ مثلاً: اجتماع للفريق."),
                    "city" => b.Title is not null ? T($"Got the event name: {b.Title}. Which city should I request offers in?", $"\u062a\u0645\u0627\u0645\u060c \u0627\u0633\u0645 \u0627\u0644\u0641\u0639\u0627\u0644\u064a\u0629: {b.Title}. \u0628\u0623\u064a \u0645\u062d\u0627\u0641\u0638\u0629 \u0628\u062f\u0643 \u062a\u0643\u0648\u0646 \u0627\u0644\u0641\u0639\u0627\u0644\u064a\u0629\u061f") : T("Which city should I request offers in?", "\u0628\u0623\u064a \u0645\u062d\u0627\u0641\u0638\u0629 \u0628\u062f\u0643 \u062a\u0643\u0648\u0646 \u0627\u0644\u0641\u0639\u0627\u0644\u064a\u0629\u061f"),
                    "date" => T("What date? Use YYYY-MM-DD, DD/MM/YYYY, or tomorrow. For multiple days, also send End date: YYYY-MM-DD.", "شو تاريخ الفعالية؟ مثلاً 30/12/2026 أو بكرا. إذا أكثر من يوم اكتبي تاريخ النهاية كمان."),
                    "people" => T("How many people will attend (1-100)?", "كم شخص رح يحضر (1-100)؟"),
                    "room" => T("Do you need one room for everyone, or are multiple rooms allowed?", "بدك غرفة واحدة للجميع ولا عدة غرف؟"),
                    "time" => T("When, in Amman time? For example: from 10:00 to 14:00, or full day.", "شو الوقت بتوقيت عمّان؟ مثلاً من 10:00 إلى 14:00، أو يوم كامل."),
                    _ => T("Any extra requirements, such as a screen or refreshments? You can also reply No needs.", "بدك أي احتياجات إضافية مثل شاشة أو ضيافة؟ أو اكتبي بدون احتياجات.")
                };
                var r = Reply(question + T(" Nothing was published.", " لسه ما تم نشر الطلب."));
                if (next == "room") r.Suggestions = ar ? ["غرفة واحدة", "عدة غرف"] : ["One room", "Multiple rooms"];
                else if (next == "time") r.InputKind="company-hours";
                else if (next == "needs") r.Suggestions = ar ? ["بدون احتياجات"] : ["No needs"];
                if(next=="city"){r.InputKind="select";r.InputContext="city";r.InputOptions=JordanGovernorates.All.Select(g=>new AssistantFact(MemberCostJourney.CityLabel(g,ar),MemberCostJourney.CityLabel(g,ar))).ToList();}
                else if(next!="time"&&r.Suggestions.Count>0){r.InputKind="select";r.InputContext=next;r.InputOptions=r.Suggestions.Select(v=>new AssistantFact(v,v)).ToList();}
                return Pending(r, b, false);
            }
            return Pending(Reply(T($"I need or need to correct: {list}. Send the missing fields in the labelled format. Optional: end date for multiple days, needs. Nothing was published.\nExample: {Example(false)}",
                $"ناقصني أو لازم تصححي: {list}. ابعثي الحقول الناقصة بصيغة الاسم والقيمة. اختياري: تاريخ النهاية لأكثر من يوم والاحتياجات. لسه ما نشرنا إشي.\nمثال: {Example(true)}")), b, false);
        }
        var form = new VenueRequestForm
        {
            Title = b.Title!, City = b.City!, VisitDate = b.Day, EndDate = b.Last,
            SameHoursEachDay = b.FullDay == false, Starts = b.Starts, Ends = b.Ends,
            People = b.People!.Value, SingleRoom = b.SingleRoom!.Value, Needs = b.Needs
        };
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var last = b.Last ?? b.Day!.Value;
        var rates = await WorkspaceBookingRules.RatesAsync(db, ct);
        if (b.Day < today || last < b.Day || last > today.AddDays(rates.AdvanceDays) || last.DayNumber - b.Day!.Value.DayNumber > 6)
        {
            var r = Reply(T($"Choose future start/end dates in order, within {rates.AdvanceDays} days, for up to seven consecutive days. Nothing was published.",
                $"اختاري تاريخ بداية ونهاية بالمستقبل وبالترتيب ضمن {rates.AdvanceDays} يوم، ولحد سبعة أيام متتالية. لم يتم النشر."));
            return confirmed ? new(r) : Pending(r, b with { Day = null, Last = null }, false);
        }
        if (await db.CompanyVenueRequests.CountAsync(x => x.CompanyId == own.Value && x.BookingId == null &&
            x.WithdrawnAt == null && x.VisitDate >= today, ct) >= 20)
            return new(Reply(T("Your company has reached the limit of 20 open event requests. Nothing was published.",
                "شركتك وصلت للحد الأقصى: 20 طلب فعالية مفتوح. لم يتم النشر.")));
        try { Validator.ValidateObject(form, new ValidationContext(form), true); }
        catch (ValidationException) { return new(Reply(T("Review the details in a new event request. Nothing was published.", "راجعي التفاصيل بطلب جديد. لم يتم النشر."))); }

        if (!CompanyVenueQuoteService.HasFutureStart(b.Day!.Value, b.Starts, BookingTime.JordanNow))
        {
            var r=Reply(T("For an event today, choose specific hours that are still in the future. Nothing was published.", "لفعالية اليوم، اختار ساعات محددة لسه ما بلشت. ما تم نشر الطلب."));
            if(!confirmed)r.InputKind="company-hours";
            return confirmed ? new(r) : Pending(r,b with { FullDay=null, Starts=null, Ends=null },false);
        }
        if (!confirmed)
        {
            try { await quotes.ValidateEventPreviewAsync(account.Id,stamp,form,ct); }
            catch (BookingRuleException ex) when(ex.Message == CompanyVenueQuoteService.EventTimeConflict)
            {
                var conflictReply=Reply(T("Your company already has an active event at this time. Choose a non-overlapping date or time. Nothing was published.", "عند شركتك فعالية ثانية نشطة بتتداخل مع هالوقت. اختار تاريخ أو وقت مختلف. ما تم النشر."));
                conflictReply.InputKind="company-hours";
                return Pending(conflictReply,b with { FullDay=null, Starts=null, Ends=null },false);
            }
            catch (BookingRuleException) { return new(Reply(T("The event does not meet current booking rules. Review its date and time. Nothing was published.", "الموعد لا يطابق شروط الحجز الحالية. راجع التاريخ والوقت. ما تم النشر."))); }
            var date = b.Day!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var end = b.Last.HasValue && b.Last != b.Day ? " – " + b.Last.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
            var hours = b.FullDay == true ? T("Full day", "يوم كامل") : $"{b.Starts:HH:mm}–{b.Ends:HH:mm} ({T("Amman time", "بتوقيت عمّان")})";
            var city = JordanGovernorates.Find(b.City);
            var cityLabel = city is null ? b.City : MemberCostJourney.CityLabel(city, ar);
            var r = Reply(T("Review this event request. Confirm to publish it for workspace owners to send offers. No reservation, invoice or payment is created.",
                "راجعي طلب الفعالية. بعد التأكيد رح يننشر لأصحاب المساحات حتى يقدموا عروض. ما رح ينشأ حجز أو فاتورة أو دفعة."), "action-preview");
            r.Cards.Add(new(b.Title!, $"{T("City", "المدينة")}: {cityLabel}\n{T("Date", "التاريخ")}: {date}{end}\n{T("People", "عدد الأشخاص")}: {b.People}\n{T("Rooms", "الغرف")}: {(b.SingleRoom == true ? T("One room", "غرفة واحدة") : T("Multiple rooms allowed", "عدة غرف مسموحة"))}\n{T("Hours", "الوقت")}: {hours}\n{T("Needs", "الاحتياجات")}: {b.Needs ?? T("Not specified", "غير محددة")}", null, null));
            r.Suggestions = ar ? ["تأكيد", "إلغاء"] : ["Confirm", "Cancel"];
            return Pending(r, b, true);
        }

        try
        {
            // Production workflow repeats company authorization, city/window/time and capacity-form validation.
            var id = await quotes.PublishAsync(account.Id, stamp, form, ct);
            var reply = Reply(T($"Event request #{id} was published. Matching workspace owners can now send offers. No booking or payment was made.",
                $"تم نشر طلب الفعالية رقم {id}. أصحاب المساحات المطابقة صار بإمكانهم يرسلوا عروض. لم يتم إنشاء حجز أو تنفيذ أي دفعة."), "action-result");
            reply.Actions.Add(new(T("View published request", "عرض الطلب المنشور"), $"{VenuePage}?id={id}"));
            return new(reply);
        }
        catch (BookingRuleException ex) when(ex.Message == CompanyVenueQuoteService.EventTimeConflict)
        { return new(Reply(T("Your company already has an active event at this time. Choose another time. Nothing was published.", "عند شركتك فعالية نشطة بتتداخل مع هالوقت. اختار وقت ثاني. ما تم النشر."))); }
        catch (BookingRuleException ex) when(ex.Message == CompanyVenueQuoteService.EventStartPassed)
        { return new(Reply(T("The selected start time has passed. Choose future hours. Nothing was published.", "وقت بداية الفعالية مرّ. اختار وقت بالمستقبل. ما تم النشر."))); }
        catch (BookingRuleException) { return new(Reply(T("The request no longer meets current booking rules. Review the event form before trying again. Nothing was published.",
            "الطلب ما عاد يطابق قواعد الحجز الحالية. راجعي نموذج الفعالية قبل إعادة المحاولة. لم يتم النشر."))); }
        catch (ValidationException) { return new(Reply(T("The event details did not pass validation. Nothing was published.", "تفاصيل الفعالية ما اجتازت التحقق. لم يتم النشر."))); }
        catch (Exception ex) when (ex is SqlException or DbUpdateException)
        {
            return new(Reply(T("I couldn't confirm whether the request was saved. Check your event-request list before submitting again.",
                "ما قدرت أتأكد إذا انحفظ الطلب. افحصي قائمة طلبات الفعاليات قبل إعادة الإرسال.")));
        }
    }
}


