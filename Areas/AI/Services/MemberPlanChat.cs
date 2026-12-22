using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class MemberPlanChat
{
    private static string Clean(string text) => PlatformGuide.Clean(text);
    private static bool Has(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
    private const string ExpertWords = @"\b(?:expert|consultant|advisor|consultation)\b|خبير|استشار";
    private static string Digits(string s) => Regex.Replace(s, @"[\u0660-\u0669\u06f0-\u06f9]",
        m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
    private static string? KnownTopic(string text) =>
        Has(text, @"(?<![a-z0-9])c\s*#|#\s*c(?![a-z])") ? ".NET / C#" : MemberExpertJourney.KnownSpecialty(text);

    internal static int? People(string text)
    {
        var q = Digits(Clean(text));
        var count = Regex.Match(q, @"(?<!\d)(?<n>\d{1,3})\s*(?:اشخاص|شخص|افراد|ناس|people|persons?|participants?|attendees|seats)(?!\p{L})|\b(?:room|workspace)\s+for\s+(?<n>\d{1,3})(?!\d)");
        if (count.Success && int.TryParse(count.Groups["n"].Value, out var n) && n is >= 1 and <= 100) return n;
        var word = Regex.Match(q, @"(?<n>واحد|اثنين|اثنان|ثلاثه|ثلاث|اربعه|اربع|خمسه|خمس|سته|ست|سبعه|سبع|ثمانيه|ثمان|تسعه|تسع|عشره|عشر|one|two|three|four|five|six|seven|eight|nine|ten)\s*(?:اشخاص|شخص|افراد|ناس|people|persons?)(?!\p{L})");
        return word.Groups["n"].Value switch
        {
            "واحد" or "one" => 1, "اثنين" or "اثنان" or "two" => 2, "ثلاثه" or "ثلاث" or "three" => 3,
            "اربعه" or "اربع" or "four" => 4, "خمسه" or "خمس" or "five" => 5, "سته" or "ست" or "six" => 6,
            "سبعه" or "سبع" or "seven" => 7, "ثمانيه" or "ثمان" or "eight" => 8, "تسعه" or "تسع" or "nine" => 9,
            "عشره" or "عشر" or "ten" => 10, _ => null
        };
    }
    private static bool ExplicitSpecialty(string text) =>
        KnownTopic(text) is not null ||
        Has(Clean(text), @"(?:خبير|consultant|expert)(?:\s+(?:ب|في|in|on|for|with)\s*|\s+)(?!(?:و?ميزاني|يوم|بتاريخ|متاح|بكرا|بكره|الاحد|الاثنين|الثلاثاء|الاربعاء|الخميس|الجمعه|السبت|مع|please|available|on|tomorrow|today|and|within|under)\b)\p{L}{2,}|(?:مساعده|help)\s+(?:في|ب|with)\s*\p{L}");

    internal static DateOnly? MentionedDate(string text)
    {
        var q = Digits(Clean(text));
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var iso = Regex.Match(q, @"\b\d{4}-\d{2}-\d{2}\b");
        if (iso.Success) return DateOnly.TryParseExact(iso.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var full) ? full : DateOnly.MinValue;
        var numeric = Regex.Match(q, @"\b(?<day>\d{1,2})/(?<month>\d{1,2})(?:/(?<year>\d{4}))?\b");
        if (numeric.Success)
        {
            var d = int.Parse(numeric.Groups["day"].Value, CultureInfo.InvariantCulture);
            var m = int.Parse(numeric.Groups["month"].Value, CultureInfo.InvariantCulture);
            var y = numeric.Groups["year"].Success ? int.Parse(numeric.Groups["year"].Value, CultureInfo.InvariantCulture) : today.Year;
            return y > 0 && m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m) ? new DateOnly(y, m, d) : DateOnly.MinValue;
        }
        if (Has(q, @"بعد (?:بكرا|بكره|غد)|day after tomorrow")) return today.AddDays(2);
        if (Has(q, @"بكرا|بكره|\bغدا?\b|\btomorrow\b")) return today.AddDays(1);
        if (Has(q, @"\b(?:اليوم|today)\b")) return today;
        var names = new[] { @"الاحد|sunday", @"الاثنين|الاثنان|monday", @"الثلاثاء|tuesday", @"الاربعاء|wednesday", @"الخميس|thursday", @"الجمع[هة]|friday", @"السبت|saturday" };
        for (var i = 0; i < names.Length; i++)
            if (Has(q, @"\b(?:" + names[i] + @")\b"))
                return today.AddDays((i + 7 - (int)today.DayOfWeek) % 7);
        return null;
    }

    internal static bool Starts(string text)
    {
        var q = Clean(text);
        return Has(q, @"\b(?:plan my day|plan (?:my|our|a) workday|day planner|workday plan)\b|خطط.{0,12}(?:يومي|يومنا|يوم عمل)|(?:خطه|تخطيط).{0,8}(?:يومي|يومنا|يوم عمل)")
            || Has(q, @"\b(?:workspace|room|desk|office)\b|غرف|مساح|مكتب|مكات") &&
               Has(q, @"\b(?:expert|consultant|advisor|consultation)\b|خبير|استشار") &&
               Has(q, @"\b(?:need|want|find|plan|book|with|and|plus|for|looking for)\b|بدي|بنا|بدنا|احتاج|نحتاج|دور|احجز|مع|وخبير|واستشار");
    }

    internal static bool Continues(string text, MemberPlanDraft? draft)
    {
        if (draft is null) return false;
        var q = Clean(text);
        if (Has(q, @"\b(?:bookings|wallet|report|refund|cancel|profile|spent|did i pay|pay my|how do i pay|opening hours|reserve now)\b|حجوزاتي|حجوزات|محفظ|تقرير|ارجع مصاري|الغاء|كنسل|ملفي|دفعت|كم صرفت|كيف ادفع|احجزلي|احجز لي|احجز الان|ساعات الدوام|متى بفتح")) return false;
        if (draft.Missing == "expert" && Has(q, @"\b(?:where|when|what|how)\b|وين|متى|شو|كيف|كم")) return false;
        return q.Length <= 160 || Starts(q);
    }

    internal static async Task<(AssistantReply Reply, MemberPlanDraft? Draft)> RunAsync(
        DayPlanService planner, OllamaDayPlanner model, User account, string stamp, AssistantRequest request,
        MemberPlanDraft? draft, CancellationToken ct)
    {
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var prompt = request.Prompt.Trim();
        var turns = (draft?.Turns ?? []).Append(prompt[..Math.Min(prompt.Length, 600)]).TakeLast(6).ToArray();
        var input = string.Join("\n", turns);
        if (input.Length > 1200)
            return (new() { Kind = "clarification", Intent = "member_day_plan",
                Message = T("Could you send the plan details together in one short message?", "ممكن تبعت تفاصيل الخطة كلها برسالة قصيرة؟") }, null);

        var city = MemberCostJourney.FindCity(prompt)
            ?? JordanGovernorates.Find(draft?.City)
            ?? turns.Reverse().Select(MemberCostJourney.FindCity).FirstOrDefault(x => x is not null);
        var people = People(prompt);
        if (people is null && draft?.Missing is ("people" or "alternatives") &&
            int.TryParse(Digits(prompt).Trim(' ', '.', '!', '؟'), out var singleCount) && singleCount is >= 1 and <= 100)
            people = singleCount;
        people ??= draft?.People ?? turns.Reverse().Select(People).FirstOrDefault(n => n.HasValue);
        var roomOnly = Has(Clean(prompt), @"\b(?:meeting room|private room|a room|room for)\b|غرف") ||
            draft?.RoomOnly == true || turns.Any(t => Has(Clean(t), @"\b(?:meeting room|private room|a room|room for)\b|غرف"));
        var asksForDesks = Has(Clean(prompt), @"مكاتب منفصله|مكاتب بدل|(?:separate|individual) desks|desks instead");
        if (asksForDesks) roomOnly = false;
        var dateFromText = MentionedDate(prompt) ?? draft?.Date ?? turns.Reverse().Select(MentionedDate).FirstOrDefault(d => d.HasValue);
        var chooseForMe = draft?.Missing is ("date" or "alternatives") &&
            Has(Clean(prompt), @"اقترح|رشح|اختارلي|اختار لي|suggest|recommend|pick for me|you choose");
        if (chooseForMe && dateFromText is null)
            dateFromText = DateOnly.FromDateTime(BookingTime.JordanNow).AddDays(1);
        var rememberedTopic = draft?.Topic;
        var answer = new AssistantReply { Intent = "member_day_plan", Kind = "clarification",
            Source = T("NEXUS workday planner", "مخطط اليوم في NEXUS") };
        (AssistantReply, MemberPlanDraft?) Ask(string missing, string en, string arabic)
        {
            answer.Message = T(en, arabic);
            return (answer, new MemberPlanDraft(turns, missing, city?.Name, people, rememberedTopic, dateFromText == DateOnly.MinValue ? null : dateFromText, roomOnly));
        }

        if (draft is null && Has(Clean(prompt).Trim(' ', '.', '!', '?', '؟'), @"^(?:plan my day|plan a workday|خطط يومي|خططلي يومي|خطط لي يومي|خطه يومي)$"))
        {
            answer.Suggestions = [T("A meeting room for 4 in Irbid with an SQL expert", "بدي غرفة اجتماع لـ٤ بإربد وخبير SQL")];
            return Ask("intro", "What do you need for your day? Tell me the city, how many people, and whether you also need an expert.",
                "شو بدك ترتّب ليومك؟ احكيلي بأي مدينة، لكم شخص، وإذا بدك كمان خبير.");
        }

        var priorExpertRequest = rememberedTopic is not null || turns.Any(t => Has(Clean(t), ExpertWords));
        var knownSpecialty = KnownTopic(prompt) ?? rememberedTopic ?? turns.Reverse().Select(KnownTopic).FirstOrDefault(x => x is not null);
        var specialtyReply = draft?.Missing == "expert" && prompt.Length <= 120 &&
            Has(prompt, @"\p{L}") && !Has(Clean(prompt), @"^(?:ما بعرف|مش عارف|أي|اي|any|not sure|i don.t know)$") &&
            !Has(Clean(prompt), @"^(?:غدا?|بكرا|بكره|اليوم|tomorrow|today)$") && MemberCostJourney.FindCity(prompt) is null;
        rememberedTopic = KnownTopic(prompt) ?? (specialtyReply ? prompt : knownSpecialty);
        var explicitSpecialty = rememberedTopic is not null || turns.Any(ExplicitSpecialty);
        if (priorExpertRequest && !explicitSpecialty)
        {
            answer.Suggestions = ["SQL", ".NET", "UI/UX"];
            return Ask("expert", "What specialty should the expert have?", "خبير بأي تخصص؟");
        }

        if (city is not null && people is { } group && roomOnly)
        {
            var place = T(city.Name, city.Name switch { "Amman" => "عمّان", "Irbid" => "إربد", "Zarqa" => "الزرقاء", _ => city.Name });
            var capacity = await planner.RoomCapacityAsync(city.Name, ct);
            if (!capacity.HasPublishedSpace)
                return Ask("alternatives", $"There are no published workspaces in {place} on NEXUS. Which other city should I check for {group} people?",
                    $"ما في مساحات منشورة في {place} على NEXUS. بأي مدينة ثانية أشيّك على غرفة لـ{group} أشخاص؟");
            if (capacity.LargestRoom is not { } max)
                return Ask("alternatives", $"NEXUS doesn't list any rooms in {place}. Want to try another city?",
                    $"ما في غرف معروضة في {place} على NEXUS. بدّك أشيّك بمدينة ثانية؟");
            if (max < group)
                return Ask("alternatives", $"The largest listed room in {place} fits {max}, not {group}. Should I check another city or look for separate desks?",
                    $"أكبر غرفة معروضة في {place} بتسع {max}، مش {group}. بدّك أشيّك بمدينة ثانية أو أبحث عن مكاتب منفصلة؟");
        }

        if (city is null)
            return Ask("city", "Which city should I look in?", "بأي مدينة بدك أدور؟");
        if (people is null && !Has(Clean(input), @"\b(?:just me|by myself|only me|solo)\b|لحالي|انا بس"))
            return Ask("people", "How many people need the workspace?", "لكم شخص بدك المساحة؟");
        people ??= 1;
        if (dateFromText == DateOnly.MinValue)
            return Ask("date", "That date isn't valid. What date did you mean?", "هاد التاريخ مش صحيح. شو التاريخ اللي قصدته؟");
        if (dateFromText is null && !turns.Any(t => Has(Clean(t),
            @"\b(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday|next week|december|january)\b|(?:الاحد|الاثنين|الثلاثاء|الاربعاء|الخميس|الجمعه|السبت|الاسبوع الجاي|كانون|شباط|اذار|نيسان|ايار|حزيران|تموز|ايلول|تشرين|ديسمبر|يناير)")))
            return Ask("date", "Which date are you planning for?", "لأي يوم بدك الخطة؟");
        DayPlanCriteria form;
        try
        {
            form = await model.UnderstandAsync(input, ct, forChat: true);
        }
        catch (PlannerAiException)
        {
            return Ask(draft?.Missing ?? "intro", "I couldn't read the planning details right now. Try again shortly; nothing was booked.",
                "ما قدرت أفهم تفاصيل الخطة هسا. جرّب كمان شوي؛ ما انحجز إشي.");
        }
        catch (ValidationException)
        {
            return Ask(draft?.Missing ?? "intro", "Could you give me the city, group size, date and any specific expert specialty in one message?",
                "ممكن تكتبلي المدينة، عدد الأشخاص، التاريخ، وتخصص الخبير إذا بدك خبير؟");
        }

        var whole = Clean(input);
        var requestedHelp = Has(whole, @"\b(?:expert|consultant|help with|advisor|consultation)\b|خبير|استشار|مساعده ب|مساعده في");
        form.NeedExpert = priorExpertRequest || requestedHelp;
        if (Has(Clean(prompt), @"\b(?:no expert|without an expert|room only)\b|بدون خبير|من غير خبير|غرفه بس")) form.NeedExpert = false;
        form.ExpertTopic = form.NeedExpert ? rememberedTopic ?? form.ExpertTopic : null;
        if (!Has(whole, @"ميزاني|دينار|دنانير|اقل من|حد اقصى|\b(?:jod|budget|under|at most)\b"))
            form.MaxBudget = null;
        if (!Has(whole, @"\b(?:quiet|calm|silent|social)\b|هادئ|هادي|هدوء|اجتماعي")) form.Zone = "any";
        if (!Has(whole, @"\b(?:adjacent|nearby|together)\b|جنب بعض|متجاور")) form.Adjacent = false;
        if (!Has(whole, @"\b(?:hour|hours|am|pm|from \d|full day)\b|ساعه|ساعات|صباحا|مساء|(?:\d{1,2}:\d{2})|من\s*\d{1,2}\s*(?:ل|الى)"))
        {
            form.DurationType = "daily";
            form.StartTime = null;
            form.EndTime = null;
        }
        if (Has(whole, @"\bmeeting room\b|غرفه اجتماع")) form.UnitType = "team";
        else if (Has(whole, @"\bprivate room\b|غرفه خاصه")) form.UnitType = "private";
        else if (roomOnly) form.UnitType = "any";
        form.City = city?.Name ?? form.City;
        form.People = people ?? form.People;
        form.RoomOnly = roomOnly;
        if (asksForDesks) form.UnitType = "desk";
        form.Date = dateFromText ?? form.Date;
        if (form.NeedExpert && string.IsNullOrWhiteSpace(form.ExpertTopic))
            return Ask("expert", "What specialty should the expert have?", "خبير بأي تخصص؟");
        if (string.IsNullOrWhiteSpace(form.City))
            return Ask("city", "Which city should I look in?", "بأي مدينة بدك أدور؟");
        if (form.People == 0)
            return Ask("people", "How many people need the workspace?", "لكم شخص بدك المساحة؟");
        if (form.Date == default)
            return Ask("date", "Which date are you planning for?", "لأي يوم بدك الخطة؟");
        if (form.DurationType == "hourly" && (form.StartTime is null || form.EndTime is null))
            return Ask("hours", "What start and end time do you need for the workspace?", "من أي ساعة لأي ساعة بدك المساحة؟");

        var requestedDate = form.Date;
        DayPlannerPage page;
        DateOnly checkedThrough;
        bool roomOnlyFallback;
        try { (page, checkedThrough, roomOnlyFallback) = await planner.FindChatAsync(form, account.Id, stamp, ct); }
        catch (PlannerAiException)
        {
            return Ask("alternatives", "I couldn't verify the expert matches just now. Try again; I won't guess at availability.",
                "ما قدرت أتحقق من مطابقة الخبراء هسا. جرّب مرة ثانية؛ ما رح أخمّن التوفّر.");
        }
        catch (ValidationException)
        {
            return Ask("schedule", "That date or time doesn't work for booking. What future date and time should I check instead?",
                "هاد التاريخ أو الوقت مش متاح للحجز. شو الموعد الجاي اللي بدك أشيّك عليه بدلًا منه؟");
        }

        if (page.Options.FirstOrDefault() is not { } option || page.PlanId is not { } planId)
        {
            if (page.LowestTotal is { } lowest && form.MaxBudget.HasValue && lowest > form.MaxBudget.Value)
                return Ask("budget", $"No complete plan fits that budget. The lowest checked total was {Money(lowest)}. Should I check another budget or date?",
                    $"ما لقيت خطة كاملة ضمن ميزانيتك. أقل مجموع لقيته {Money(lowest)}. بدك أشيّك على ميزانية أو تاريخ ثاني؟");
            if (page.Notice?.StartsWith("New reservations are paused", StringComparison.Ordinal) == true)
                return Ask("schedule", "New reservations are paused right now. I can't verify a bookable plan.",
                    "الحجوزات الجديدة موقوفة هسا، فما بقدر أأكد لك خطة متاحة للحجز.");
            var range = $"{requestedDate:dd/MM}–{checkedThrough:dd/MM}";
            return Ask("alternatives", $"I checked {range} in the same city and couldn't verify a complete plan that fits. If your dates are flexible, tell me another week to check.",
                $"شيّكت من {range} بنفس المدينة وما لقيت خطة كاملة بتطابق الطلب. إذا الموعد مرن، احكيلي أي أسبوع ثاني بناسبك.");
        }

        form = page.Form;
        var date = form.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var detail = T($"{date} · {form.People} people · {option.Location}", $"{date} · العدد: {form.People} · {option.Location}")
            + "\n" + T("Workspace: ", "المساحة: ") + string.Join(", ", option.Units) + " (" + Money(option.Price.Total) + ")";
        if (form.DurationType == "hourly")
            detail += $" · {form.StartTime:HH:mm}–{form.EndTime:HH:mm}";
        if (option.Expert is { } expert)
            detail += "\n" + T("Online expert session: ", "جلسة خبير أونلاين: ") +
                $"{expert.Name} · {expert.Time:HH:mm} ({Money(expert.Total)})";
        answer.Kind = "plan-preview";
        answer.Message = roomOnlyFallback
            ? T("I couldn't verify the full plan. This is an available room-only alternative for the original date, without the expert. Nothing has been booked.",
                "ما لقيت خطة كاملة، بس لقيت هالغرفة بتاريخك الأصلي بدون خبير. هذا بديل للحجز، وما انحجز إشي.")
            : form.Date != requestedDate
                ? T($"No complete plan on {requestedDate:dd/MM}; the first verified alternative I found is {date}, with the same requirements. Nothing has been booked.",
                    $"ما لقيت خطة كاملة يوم {requestedDate:dd/MM}. أول بديل متاح لقيته هو {date} بنفس باقي الشروط. ما انحجز إشي.")
                : T("Here's the first available plan I found. Nothing has been booked or paid.", "هاي أول خطة متاحة لقيتها. ما انحجز ولا اندفع إشي.");
        answer.Cards = [new(option.Name, detail, T("Total: ", "المجموع: ") + Money(option.Total),
            new(T("View plan details", "شوف تفاصيل الخطة"), $"/Users/Planner/Details/{planId}?spaceId={option.SpaceId}"))];
        return (answer, null);
    }

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
}

public sealed record MemberPlanDraft(string[] Turns, string Missing, string? City = null, int? People = null, string? Topic = null, DateOnly? Date = null, bool RoomOnly = false);

