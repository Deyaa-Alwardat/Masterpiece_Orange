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
    private static string Clean(string text) => PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('ة','ه');
    private static bool Has(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
    private const string ExpertWords = @"\b(?:expert|consultant|advisor|consultation)\b|خبير|استشار";
    private static string Digits(string s) => Regex.Replace(s, @"[\u0660-\u0669\u06f0-\u06f9]",
        m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
    internal const string ComputerScienceTopic = "Computer science / software engineering";
    private static string? KnownTopic(string text) =>
        Has(text, @"(?<![a-z0-9])c\s*#|#\s*c(?![a-z])") ? ".NET / C#" :
        MemberExpertJourney.KnownSpecialty(text) ??
        (Has(Clean(text), @"(?:علم|علوم)\s+(?:ال)?حاسوب|(?:علم|علوم)\s+(?:ال)?كمبيوتر|computer\s+science|software\s+engineering|هندسه\s+(?:ال)?برمجيات|(?:^|\s)برمجه(?:\s|$)") ? ComputerScienceTopic : null);

    internal static int? People(string text)
    {
        var q = Digits(Clean(text));
        if (Has(q, @"(?:^|\s)(?:شخص واحد|انا لحالي|لحالي|لوحدي|just me|only me|one person)(?:\s|$|[.؟!])")) return 1;
        if (Has(q, @"(?:^|\s)(?:ل?شخص\s+واحد|ل?شخص\s+واحده|انا\s+لحالي|لحالي)(?=\s|$|[.?!])")) return 1;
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

    private const string SpaceWords = @"\b(?:workspace|space|room|desk|office)s?\b|مساح|غرف|مكتب|مكات";
    private const string RequestWords = @"\b(?:need|want|find|plan|book|looking for|recommend|with|and|plus)\b|بدي|بنا|بدنا|احتاج|نحتاج|دور|احجز|مع|وخبير|واستشار|اقترح";
    // Common Jordanian variants for creating a new workday plan, not viewing saved plans.
    private static bool ColloquialPlan(string q) => Has(q,
        @"(?:\u0631\u062a\u0628\s*\u0644\u064a|\u0646\u0631\u062a\u0628|\u062e\u0637\u064a\s*\u0644\u064a|\u0627\u062e\u0637)\s+(?:\u064a\u0648\u0645\u064a|\u064a\u0648\u0645(?:\s+\u0634\u063a\u0644)?)|(?:\u0628\u062f\u064a|\u0627\u0639\u0645\u0644\u064a|\u0633\u0648\u064a\u0644\u064a)\s+\u0628\u0644\u0627\u0646\s+(?:\u0644\u064a\u0648\u0645\u064a|\u0644\u064a\u0648\u0645|\u064a\u0648\u0645\u064a)");
    internal static bool Starts(string text)
    {
        var q = Clean(text);
        if(Has(q,@"(?:مش|ما|مو|لا)\s*بدي\s*(?:ال)?خطه|(?:no|dont|do not|don.t)\s+(?:want|need)\s+(?:a |the )?plan|(?:خلينا|خلص)\s*(?:نترك|نلغي|الغي)\s*(?:ال)?خطه"))return false;
        return ColloquialPlan(q) || Has(q, @"\b(?:plan my day|plan (?:my|our|a) workday|day planner|workday plan|make me a plan|plan my workday)\b|خطط.{0,12}(?:يومي|يومنا|يوم عمل)|(?:خطه|تخطيط).{0,8}(?:يومي|يومنا|يوم عمل)|(?:اعمللي|اعملي|اعمل لي|اعمل|رتبلي|رتب لي|سويلي|اقترحلي|جهزلي|بدي)\s+(?:افضل\s+)?خطه")
            || (Has(q, SpaceWords) || Has(q, @"\u062f\u064a\u0633\u0643|\u0645\u064a\u062a\u0646\u062c\s+\u0631\u0648\u0645|\u0633\u0628\u064a\u0633")) && (Has(q, ExpertWords) || Has(q, @"\u0627\u0643\u0633\u0628\u064a\u0631\u062a|\u0627\u0643\u0633\u0628\u064a\u0631")) && Has(q, RequestWords);
    }

    internal static bool IsNewPlan(string text)
    {
        var q = Clean(text).Trim(' ', '.', '!', '?', '؟');
        if(Has(q,@"(?:مش|ما|مو|لا)\s*بدي\s*(?:ال)?خطه|(?:no|dont|do not|don.t)\s+(?:want|need)\s+(?:a |the )?plan|(?:خلينا|خلص)\s*(?:نترك|نلغي|الغي)\s*(?:ال)?خطه"))return false;
        return ColloquialPlan(q) || Has(q, @"^(?:plan my day|plan a workday|make me a plan|خطط يومي|خطط لي يومي|خطه يومي|اعملي خطه|اعمللي خطه)(?:\s+(?:based on my profile|حسب معلوماتي|على اساس معلوماتي))?$");
    }

    private static int? BarePeople(string text)
    {
        var q = Digits(Clean(text)).Trim(' ', '.', '!', '?', '؟');
        if (int.TryParse(q, out var n)) return n is >= 1 and <= 100 ? n : null;
        return q switch { "واحد" or "لحالي" or "لوحدي" or "انا بس" or "just me" or "only me" or "solo" => 1,
            "اثنين" or "اثنان" or "تنين" or "two" => 2, "ثلاثه" or "ثلاث" or "تلاته" or "three" => 3,
            "اربعه" or "اربع" or "four" => 4, "خمسه" or "خمس" or "five" => 5,
            "سته" or "ست" or "six" => 6, "سبعه" or "سبع" or "seven" => 7,
            "ثمانيه" or "ثمان" or "eight" => 8, "تسعه" or "تسع" or "nine" => 9, "عشره" or "عشر" or "ten" => 10, _ => null };
    }
    private static bool WantsOnlyExpert(string q) => Has(q, ExpertWords) && !Has(q, SpaceWords) && Has(q, RequestWords);
    private static bool NoExpert(string q) => Has(q, @"\b(?:no expert|without an expert|room only|space only|without expert)\b|بدون خبير|ما بدي خبير|مش بدي خبير|مساحه بس|مساحه فقط|غرفه فقط|غرفه بس");
    private static bool BudgetMentioned(string q) => Has(q, @"ميزاني|دينار|دنانير|jod|\bbudget\b|\bunder\b|at most|حد اقصى|ما يزيد عن|usd|eur|دولار|يورو");
    private static bool NoBudget(string q) => Has(q, @"بدون حد|بدون ميزانيه|ما في ميزانيه|no budget limit|no limit|unlimited budget");
    private static decimal? ReadBudget(string text, bool bare = false)
    {
        var q = Digits(Clean(text)).Replace('٫','.').Trim();
        if (Has(q, @"\b(?:usd|eur|gbp)\b|دولار|يورو|جنيه|[$€£]")) return null;
        var values = Regex.Matches(q, @"(?:ميزاني(?:تي|ه)?|budget|under|at most|حد اقصى|ما يزيد عن)\s*[:=]?\s*(?:حوالي\s+|حدود\s+)?(?<n>\d+(?:[.,]\d{1,2})?)(?![\d.,])|(?<n>\d+(?:[.,]\d{1,2})?)\s*(?:دينار|دنانير|jod)\b")
            .Select(m=>m.Groups["n"].Value.Replace(',','.')).Distinct().ToArray();
        if (values.Length == 0 && bare && Has(q, @"^\d+(?:[.,]\d{1,2})?$")) values = [q.Replace(',','.')];
        return values.Length == 1 && decimal.TryParse(values[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var result)
            && result is >= 1 and <= 100000 ? result : null;
    }
    private static bool IsProfilePlan(string q) => Has(q, @"حسب معلوماتي|حسب بياناتي|على اساس معلوماتي|بناء على معلوماتي|حسب ملفي|based on my (?:profile|information|details)|using my profile");
    internal static bool Continues(string text, MemberPlanDraft? draft)
    {
        if (draft is null || AssistantActionRouter.IsGreeting(text) || IsNewPlan(text)) return false;
        var q = Clean(text);
        if (Has(q, @"\b(?:bookings|wallet|report|refund|cancel|profile|spent|did i pay|pay my|how do i pay|opening hours|reserve now)\b|حجوزاتي|محفظ|تقرير|ارجع مصاري|الغاء|كنسل|ملفي|دفعت|كم صرفت|كيف ادفع|احجزلي|احجز لي|احجز الان|ساعات الدوام|متى بفتح") && !IsProfilePlan(q)) return false;
        if(Has(q,@"(?:مش|ما|مو|لا)\s*بدي\s*(?:ال)?خطه|(?:no|dont|do not|don.t)\s+(?:want|need)\s+(?:a |the )?plan|كوبون|اوفر|خصومات|عروض|نقاطي|\b(?:coupon|offers?|rewards?|my points)\b"))return false;
        // Repeating a complete request starts a fresh plan. Only explicit edits to the
        // existing plan preserve its prior headcount, specialty, date and city.
        if (Starts(q))
            return Has(q, @"(?:^|\s)(?:نفس\s+(?:ال)?خطه|نفس\s+(?:ال)?طلب|بدل|بدال|عدل(?:لي)?|غير(?:لي)?|خليها|خليه|الخطه السابقه|same plan|same request|instead|change|modify|update)(?=\s|$|[.?!])");
        // A fresh standalone expert lookup is not a workspace headcount answer. A short specialty
        // answer is still accepted when the planner explicitly asked for one.
        if (WantsOnlyExpert(q) && (draft.Missing != "expert" || Has(q, @"خبير (?:فقط|بس)|only an expert|expert only"))) return false;
        var city = MemberCostJourney.FindCity(text);
        var date = MentionedDate(text);
        var people = People(text);
        var budget = Has(q, @"(?:ميزاني|ميزانيه|ميزانية|دينار|دنانير|jod|budget|under|at most)");
        var hours = Has(q, @"\b(?:hours?|am|pm|full day|daily|hourly)\b|ساعه|ساعات|يوم كامل|(?:\d{1,2}:\d{2})");
        var choices = Has(q, @"بدون خبير|ما بدي خبير|غرفه فقط|مساحه فقط|طاولات منفصله|مكاتب منفصله|desks instead|separate desks|room only|without expert|no expert");
        if (draft.Missing == "expert")
            return KnownTopic(text) is not null || NoExpert(q) ||
                q.Length is >= 2 and <= 70 && q.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 4 &&
                Has(q, @"\p{L}") && !Has(q, @"(?:^|\s)(?:وين|متى|شو|كيف|كم|ليش|where|when|what|how|why|مرحبا|السلام)(?:\s|$)") &&
                city is null && date is null && people is null && !budget && !hours;
        if (draft.Missing is ("people" or "intro") && BarePeople(q).HasValue) return true;
        if (draft.Missing == "city" && IsProfilePlan(q)) return true;
        if (draft.Missing is "date" or "alternatives" or "schedule" && Has(q, @"^(?:اقترح|انت اختار|اختارلي|اختار لي|بكيفك|suggest|recommend|pick for me|you choose)")) return true;
        if (draft.Missing == "budget" && Has(q, @"^\d+(?:[.,]\d{1,2})?$")) return true;
        if (draft.Missing == "intro" && (Has(q, SpaceWords) || choices)) return true;
        // Accept concrete plan fields, not all short utterances. Questions that ask about data
        // elsewhere must be independently classified.
        if (Has(q, @"^(?:شو|كيف|ليش|كم|وين|متى|what|how|where|why|when)\b") && !people.HasValue) return false;
        return city is not null || date.HasValue || people.HasValue || budget || hours || choices;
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

        var profileCity = IsProfilePlan(Clean(input)) && account.City is { Length: > 0 } savedCity ? JordanGovernorates.Find(savedCity) ?? MemberCostJourney.FindCity(savedCity) : null;
        var city = MemberCostJourney.FindCity(prompt)
            ?? JordanGovernorates.Find(draft?.City)
            ?? turns.Reverse().Select(MemberCostJourney.FindCity).FirstOrDefault(x => x is not null)
            ?? profileCity;
        var people = People(prompt);
        if (people is null && draft?.Missing is ("people" or "alternatives" or "intro"))
            people = BarePeople(prompt);
        people ??= draft?.People ?? turns.Reverse().Select(People).FirstOrDefault(n => n.HasValue);
        var roomOnly = Has(Clean(prompt), @"\b(?:meeting room|private room|a room|room for)\b|غرف") ||
            draft?.RoomOnly == true || turns.Any(t => Has(Clean(t), @"\b(?:meeting room|private room|a room|room for)\b|غرف"));
        var asksForDesks = Has(Clean(prompt), @"مكاتب منفصله|مكاتب بدل|(?:separate|individual) desks|desks instead");
        if (asksForDesks) roomOnly = false;
        var correction = Regex.Match(Clean(prompt), @"(?:\u0628\u062f\u0644|\u0628\u062f\u0627\u0644).{1,35}?(?:\u062e\u0644\u064a\u0647\u0627|\u062e\u0644\u064a\u0647|\u062e\u0644\u064a)\s+(?<target>.+)$", RegexOptions.IgnoreCase);
        var dateFromText = (correction.Success ? MentionedDate(correction.Groups["target"].Value) : MentionedDate(prompt)) ?? draft?.Date ?? turns.Reverse().Select(MentionedDate).FirstOrDefault(d => d.HasValue);
        var chooseForMe = draft?.Missing is ("date" or "alternatives") &&
            Has(Clean(prompt), @"اقترح|رشح|اختارلي|اختار لي|suggest|recommend|pick for me|you choose");
        if (chooseForMe && dateFromText is null)
            dateFromText = DateOnly.FromDateTime(BookingTime.JordanNow).AddDays(1);
        var explicitBudget = BudgetMentioned(Clean(prompt)) || draft?.Missing == "budget" && Has(Digits(Clean(prompt)), @"^\d+(?:[.,]\d+)?$");
        var requestedBudget = NoBudget(Clean(prompt)) ? null : ReadBudget(prompt, draft?.Missing == "budget") ?? draft?.Budget;
        var rememberedTopic = draft?.Topic;
        var answer = new AssistantReply { Intent = "member_day_plan", Kind = "clarification",
            Source = T("NEXUS workday planner", "مخطط اليوم في NEXUS") };
        (AssistantReply, MemberPlanDraft?) Ask(string missing, string en, string arabic)
        {
            answer.Message = (profileCity is not null && city?.Name == profileCity.Name ? T($"Using your saved profile city: {profileCity.Name}. ", $"استخدمت المدينة المحفوظة في ملفك: {MemberCostJourney.CityLabel(profileCity, true)}. ") : "") + T(en, arabic);
            if(missing=="hours"){answer.InputKind="workspace-hours";answer.Suggestions.Clear();}
            return (answer, new MemberPlanDraft(turns, missing, city?.Name, people, rememberedTopic, dateFromText == DateOnly.MinValue ? null : dateFromText, roomOnly, requestedBudget));
        }

        if (draft is null && IsNewPlan(prompt))
        {
            if (profileCity is not null && city?.Name == profileCity.Name)
            {
                answer.Suggestions = [T("One person tomorrow, no expert", "شخص واحد بكرا بدون خبير"),
                    T("4 people tomorrow, SQL expert", "4 أشخاص بكرا مع خبير SQL")];
                return Ask("intro", "How many people, which date, and do you also need an expert?",
                    "باقي أعرف كم شخص، بأي تاريخ، وإذا بدك خبير مع المساحة.");
            }
            answer.Suggestions = [T("A meeting room for 4 in Irbid with an SQL expert", "غرفة لأربعة أشخاص في إربد مع خبير SQL")];
            return Ask("intro", "What do you need for your day? Tell me the city, how many people, and whether you also need an expert.",
                "شو بدك ترتّب ليومك؟ احكيلي بأي مدينة، لكم شخص، وإذا بدك كمان خبير.");
        }

        if (explicitBudget && !NoBudget(Clean(prompt)) && ReadBudget(prompt, draft?.Missing == "budget") is null)
        {
            return Ask("budget", "What is your total budget in JOD, for example 60 JOD?", "كم ميزانيتك الكلية بالدينار الأردني؟ مثلاً 60 دينار.");
        }
        var latestExpertChoice = turns.Reverse().Select(t => NoExpert(Clean(t)) ? (bool?)false :
            Has(Clean(t), ExpertWords) ? true : null).FirstOrDefault(x => x.HasValue);
        var priorExpertRequest = latestExpertChoice ?? (rememberedTopic is not null);
        if (!priorExpertRequest) rememberedTopic = null;
        var knownSpecialty = KnownTopic(prompt) ?? rememberedTopic ?? turns.Reverse().Select(KnownTopic).FirstOrDefault(x => x is not null);
        var specialtyReply = draft?.Missing == "expert" && prompt.Length <= 120 &&
            Has(prompt, @"\p{L}") && !Has(Clean(prompt), @"^(?:ما بعرف|مش عارف|أي|اي|any|not sure|i don.t know)$") &&
            !Has(Clean(prompt), @"^(?:غدا?|بكرا|بكره|اليوم|tomorrow|today)$") && MemberCostJourney.FindCity(prompt) is null;
        rememberedTopic = KnownTopic(prompt) ?? (specialtyReply ? prompt : knownSpecialty);
        // A location, date or connective after the word expert is not a specialty.
        if (priorExpertRequest && rememberedTopic is null)
            rememberedTopic = await planner.FindPublishedSpecialtyAsync(turns, ct);
        var explicitSpecialty = rememberedTopic is not null;
        if (priorExpertRequest && !explicitSpecialty)
        {
            answer.Suggestions = (await planner.PublishedSpecialtiesAsync(ct)).ToList();
            return Ask("expert", "Which specialty do you need? Pick a published skill below or describe your topic.", "خبير بأي تخصص بدك؟ اختاري من تخصصات الخبراء المنشورين أو اكتبي المجال اللي بدك إياه.");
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
        {
            answer.Suggestions = [T("1 person","1"),T("2 people","2"),T("4 people","4")];
            return Ask("people", "How many people need the workspace?", "لكم شخص بدك المساحة؟");
        }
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
            // A complete simple request can use the verified SQL planner even when the local model is unavailable.
            // Do not guess any price limit, specific hours or a specialty.
            if (dateFromText is { } verifiedDate && verifiedDate != DateOnly.MinValue && city is not null && people.HasValue &&
                (!priorExpertRequest || rememberedTopic is not null) &&
                (requestedBudget.HasValue || !BudgetMentioned(Clean(input)) || NoBudget(Clean(input))) &&
                !Has(Clean(input), @"ساعه|ساعات|من\s*\d|hours?|(?:\d{1,2}:\d{2})|\bam\b|\bpm\b|هادئ|هادي|quiet|social|adjacent|together|جنب بعض|متجاور"))
                form = new DayPlanCriteria { Prompt = input, Date = verifiedDate, People = people.Value, City = city.Name,
                    NeedExpert = priorExpertRequest, ExpertTopic = rememberedTopic, RoomOnly = roomOnly, MaxBudget = requestedBudget };
            else
            {
                answer.Actions.Add(new(T("Open planning form", "افتح نموذج التخطيط"), "/Users/Planner"));
                return Ask(draft?.Missing ?? "intro", "I couldn't verify all the planning details right now. Use the planning form or try again; nothing was booked.",
                    "ما قدرت اتحقق من كل تفاصيل الخطة حالياً. استخدم نموذج التخطيط أو حاول مرة ثانية، ما انحجز شيء.");
            }
        }
        catch (ValidationException)
        {
            return Ask(draft?.Missing ?? "intro", "Could you give me the city, group size, date and any specific expert specialty in one message?",
                "ممكن تكتبلي المدينة، عدد الأشخاص، التاريخ، وتخصص الخبير إذا بدك خبير؟");
        }

        var whole = Clean(input);
        var requestedHelp = Has(whole, @"\b(?:expert|consultant|help with|advisor|consultation)\b|خبير|استشار|مساعده ب|مساعده في");
        form.NeedExpert = latestExpertChoice ?? (priorExpertRequest || requestedHelp);
        if (Has(Clean(prompt), @"\b(?:no expert|without an expert|room only)\b|بدون خبير|من غير خبير|غرفه بس")) form.NeedExpert = false;
        form.ExpertTopic = form.NeedExpert ? rememberedTopic ?? form.ExpertTopic : null;
        form.MaxBudget = requestedBudget; // Only explicit validated amounts, never a model-invented budget.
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
        else if (Has(whole, @"\b(?:desk|desks)\b|مكتب|مكاتب|ديسك")) form.UnitType = "desk";
        else form.UnitType = "any"; // No explicit type: do not let the language model invent a room preference.
        form.City = city?.Name ?? form.City;
        form.People = people ?? form.People;
        form.RoomOnly = roomOnly;
        if (asksForDesks) form.UnitType = "desk";
        form.Date = dateFromText ?? form.Date;
        if (form.NeedExpert && string.IsNullOrWhiteSpace(form.ExpertTopic))
            return Ask("expert", "Which specialty do you need? Pick a published skill below or describe your topic.", "خبير بأي تخصص بدك؟ اختاري من تخصصات الخبراء المنشورين أو اكتبي المجال اللي بدك إياه.");
        if (string.IsNullOrWhiteSpace(form.City))
            return Ask("city", "Which city should I look in?", "بأي مدينة بدك أدور؟");
        if (form.People == 0)
        {
            answer.Suggestions = [T("1 person","1"),T("2 people","2"),T("4 people","4")];
            return Ask("people", "How many people need the workspace?", "لكم شخص بدك المساحة؟");
        }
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
        AssistantCard BuildCard(DayPlanOption candidate)
        {
            var detail = T($"{date} · {form.People} people · {candidate.Location}", $"{date} · الأشخاص: {form.People} · {candidate.Location}")
                + "\n" + T("Workspace: ", "المساحة: ") + string.Join(", ", candidate.Units) + " (" + Money(candidate.Price.Total) + ")";
            if (form.DurationType == "hourly") detail += $" · {form.StartTime:HH:mm}-{form.EndTime:HH:mm}";
            if (candidate.Expert is { } expert)
                detail += "\n" + T("Online expert session: ", "جلسة خبير أونلاين: ") +
                    $"{expert.Name} · {expert.Time:HH:mm} ({Money(expert.Total)})";
            return new(candidate.Name, detail, T("Total: ", "المجموع: ") + Money(candidate.Total),
                null);
        }
        answer.Kind = "plan-preview";
        answer.Message = roomOnlyFallback
            ? T($"I couldn't verify the full plan. This is an available workspace-only alternative on {date}, without the expert. Nothing has been booked.",
                $"ما لقيت خطة كاملة، بس لقيت مساحة متاحة بتاريخ {date} بدون خبير. هذا بديل جزئي، وما انحجز إشي.")
            : form.Date != requestedDate
                ? T($"No complete plan on {requestedDate:dd/MM}; the first verified alternative I found is {date}, with the same requirements. Nothing has been booked.",
                    $"ما لقيت خطة كاملة يوم {requestedDate:dd/MM}. أول بديل متاح لقيته هو {date} بنفس باقي الشروط. ما انحجز إشي.")
                : T("Here is a verified available plan matching your criteria, ranked by checked total cost. Nothing has been booked or paid.", "هاي خطة متاحة تحققت منها، مرتبة حسب أقل تكلفة من الخيارات اللي فحصناها. ما انحجز ولا اندفع إشي.");
        answer.Cards = page.Options.Take(3).Select(BuildCard).ToList();
        if (form.NeedExpert && form.ExpertTopic == ComputerScienceTopic)
            answer.Message += T(" For computer science, I matched published software development and database expertise.", " بالنسبة لعلم الحاسوب، رشّحت خبراء عندهم تخصص منشور بالبرمجيات أو قواعد البيانات.");
        answer.Message += T(" Choose an option to review and submit the booking requests here in chat. Payment is separate.", " اختاري أحد الخيارات لتراجعي وتؤكدي طلبات الحجز من الشات. الدفع منفصل.");
        answer.Suggestions = page.Options.Take(3).Select((_, i) => T($"Option {i+1}", $"الخيار {i+1}")).ToList();
        return (answer, new MemberPlanDraft(turns, "select", BookingAction: MemberPlanBookingAction.Prepare(planId, page.Options.Take(3).ToArray())));
    }

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
}

public sealed record MemberPlanDraft(string[] Turns, string Missing, string? City = null, int? People = null, string? Topic = null, DateOnly? Date = null, bool RoomOnly = false, decimal? Budget = null, AssistantActionDraft? BookingAction = null);

