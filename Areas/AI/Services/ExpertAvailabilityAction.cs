using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Weekly availability and single-date availability use separate persisted scopes.
// Never translate a date into a repeating change without the expert explicitly selecting weekly recurrence.
internal static class ExpertAvailabilityAction
{
    private const string Kind = "expert_availability";
    private const string CalendarUrl = "/Experts/Calendar";
    private sealed record Input(int? Weekday = null, DateOnly? Date = null, TimeOnly? Start = null,
        TimeOnly? End = null, string? Mode = null, int? SpaceId = null, bool Weekly = false, string? EditToken = null, bool SingleDate = false);

    private static string Clean(string value) => Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(value)).Replace('ة', 'ه').Replace('ى', 'ي'),
        @"[\u0660-\u0669\u06f0-\u06f9]", m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
    private static bool Has(string value, string pattern) => Regex.IsMatch(value, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static bool Weekly(string q) => Has(q, @"(?:كل\s+(?:يوم|اسبوع|احد|اثنين|اثن|ثلاثاء|اربعاء|خميس|جمعه|سبت)|اسبوعي|متكرر|\bweekly\b|\bevery\b|\brecurring\b)");
    private static bool Once(string q) => Has(q, @"(?:مره\s+واحده|ليوم\s+واحد|بس\s+(?:هذا|هاد)\s+اليوم|فقط\s+هذا\s+اليوم|مش\s+كل\s+اسبوع|مو\s+كل\s+اسبوع|غير\s+متكرر|\bone[- ]?time\b|\bnot\s+weekly\b|\bjust\s+once\b|\bonly\s+on\s+this\s+date\b|\bnon[- ]?recurring\b)");
    private static bool Question(string q) => Has(q, @"^(?:كيف|شو|وين|متي|كم|لماذا|ما هو|ما هي|how|what|when|why|where|which)\b");
    private static bool SeparateTopic(string q) => Has(q,
        @"(?:احجز|احجزلي|الغي|الغاء|ادفع|الغ\s+الحجز|حجوزاتي|جلساتي|طلبات\s+الحجز|محفظتي|رصيدي|ارباحي|فواتيري|تقريري|تقاريري|رسائلي|بيانات\s+حسابي|\b(?:book|reserve|cancel|pay|refund|wallet|invoice|earnings|reports?|messages?|my bookings|my sessions)\b)");
    internal static bool Matches(string prompt)
    {
        var q = Clean(prompt).Trim();
        return !Question(q) && Has(q, @"(?:اضف|ضيف|ضف|زود|سجل|خليني|اجعلني|حددلي|حطني|(?:بدي|بدنا)\s+(?:اكون|نكون|اصير)|اعمل|\badd\b|\bset\b|\bmake me\b|\bmark me\b|\bregister\b|\bupdate\b)") &&
            (Has(q, @"(?:متاح|توفر|اتاح|اوقات\s+العمل|اوقات\s+التوفر|جدول\s+التوفر|\bavailable\b|\bavailability\b)") || Has(q,@"(?:موعد|فتره|وقت).{0,32}(?:اونلاين|اون لاين|حضوري|وجاهي|online|in person|بكرا|اليوم|تاريخ|كل يوم|اسبوع)"));
    }

    internal static bool IsEdit(string prompt)
    {
        var q=Clean(prompt).Trim();
        return !Question(q) && !SeparateTopic(q) && !Matches(prompt) &&
            (Clocks(q).Times.Length>0 || Has(q,@"^(?:عدل|غير|تعديل|change|edit)\s*(?:الوقت|الساعه|الموعد|time|hours)$") ||
             Has(q,@"^(?:اونلاين|اون لاين|حضوري|وجاهي|online|in person|(?:workspace|مساحه(?: رقم)?)\s*#?\s*\d+)$") ||
             ExplicitDate(prompt,q).HasValue);
    }
    private static int[] NamedDays(string q)
    {
        string[] patterns = [
            @"(?<!\p{L})(?:الاحد|احد|sunday)(?!\p{L})", @"(?<!\p{L})(?:الاثنين|اثنين|الاثن|اتنين|monday)(?!\p{L})",
            @"(?<!\p{L})(?:الثلاثاء|ثلاثاء|الثلوث|tuesday)(?!\p{L})", @"(?<!\p{L})(?:الاربعاء|اربعاء|الاربعا|wednesday)(?!\p{L})",
            @"(?<!\p{L})(?:الخميس|خميس|thursday)(?!\p{L})", @"(?<!\p{L})(?:الجمعه|جمعه|friday)(?!\p{L})",
            @"(?<!\p{L})(?:السبت|سبت|saturday)(?!\p{L})"
        ];
        return Enumerable.Range(0, 7).Where(i => Has(q, patterns[i])).ToArray();
    }

    private static DateOnly? ExplicitDate(string original, string q)
    {
        if (!Has(q, @"\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}(?:/\d{4})?|بكرا|بكره|غدا|اليوم|\btomorrow\b|\btoday\b")) return null;
        return MemberPlanChat.MentionedDate(original);
    }

    private static readonly string ClockPattern = @"(?<![\d:/])(?<h>\d{1,2}):(?<m>\d{2})(?!\d)\s*(?<part>am\b|pm\b|صباحا?|مساء?|ص(?!\p{L})|م(?!\p{L}))?";
    private static (bool Valid, TimeOnly[] Times) Clocks(string q)
    {
        var times = new List<TimeOnly>();
        foreach (Match match in Regex.Matches(q, ClockPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            if (!int.TryParse(match.Groups["h"].Value, out var h) || !int.TryParse(match.Groups["m"].Value, out var m) || h > 23 || m > 59)
                return (false, []);
            var part = match.Groups["part"].Value;
            if (part.Length > 0)
            {
                if (h < 1 || h > 12) return (false, []);
                h %= 12;
                if (part is "pm" or "م" or "مساء" or "مسا") h += 12;
            }
            times.Add(new TimeOnly(h, m));
        }
        if(times.Count==0){var shortRange=Regex.Match(q,@"(?:^|\s)(?:من|from)\s*(?<a>\d{1,2})\s*(?:لل?|الي|الى|to|-)\s*(?<b>\d{1,2})(?=\s|$|[.!؟?،,])",RegexOptions.IgnoreCase);if(shortRange.Success){if(int.TryParse(shortRange.Groups["a"].Value,out var a)&&int.TryParse(shortRange.Groups["b"].Value,out var b)&&a>=0&&a<b&&b<=23)return(true,[new TimeOnly(a,0),new TimeOnly(b,0)]);return(false,[]);}}
        return (times.Count <= 2, times.ToArray());
    }

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        if (account.Role != "expert" || account.Status != "active") return null;
        bool ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply
        {
            Intent = Kind,
            Language = request.Language,
            Source = T("Expert calendar · NEXUS database", "تقويم الخبير · قاعدة بيانات NEXUS"),
            Kind = "clarification"
        };
        void Link() => reply.Actions.Add(new(T("Open my calendar", "افتح تقويمي"), CalendarUrl));
        AssistantActionResult Answer(string en, string arabic, Input? keep = null)
        {
            reply.Message = T(en, arabic);
            Link();
            return new(reply, keep is null ? null : new AssistantActionDraft(Kind, JsonSerializer.Serialize(keep), false));
        }
        Input? prior = null;
        if (draft?.Kind == Kind)
        {
            try { prior = JsonSerializer.Deserialize<Input>(draft.Payload); }
            catch (JsonException) { /* Invalid state cannot authorize any change. */ }
        }

        var q = Clean(request.Prompt).Trim();
        var calendar = services.GetRequiredService<ExpertCalendarService>();
        if (confirmed)
        {
            if (draft?.Ready != true || prior is not { Weekday: { } day, Start: { } start, End: { } end, Mode: { } mode, EditToken: { Length: > 0 } editToken } || (!prior.Weekly && (!prior.SingleDate || prior.Date is null))
                || day is < 0 or > 6 || mode is not ("online" or "space"))
                return Answer("There is no verified availability change waiting for confirmation. Please request it again.",
                    "ما في تعديل توفر مؤكد وجاهز للتنفيذ. اطلب التعديل من جديد.");
            var current = await calendar.LoadAsync(account.Id, stamp, prior.Date, ct);
            if (current.Profile is null || current.Status != "approved")
                return Answer("I couldn't verify an active approved expert calendar. Nothing was changed.",
                    "ما قدرت أتحقق من تقويم خبير فعّال ومعتمد. ما تم أي تعديل.");
            var candidate = Period(prior);
            if (Periods(current).Any(p => Same(p, candidate)))
                return Answer("That exact period is already in your calendar. No duplicate was added.",
                    "الفترة نفسها موجودة في تقويمك. ما ضفت نسخة مكررة.");
            if (Periods(current).Any(p => Overlap(p, candidate)))
                return Answer("The calendar already contains an overlapping period. Nothing was changed; reload the calendar.",
                    "تقويمك فيه فترة متداخلة. ما تم أي تعديل؛ افتح التقويم وأعد الطلب.");
            if (mode == "space" && !current.Spaces.Any(s => s.Id == prior.SpaceId))
                return Answer("That workspace is no longer available. Nothing was changed.",
                    "المساحة المطلوبة لم تعد متاحة. ما تم أي تعديل.");
            // Preserve every period loaded from the actual calendar. The token must be the ORIGINAL
            // preview token; SaveAsync checks the user stamp, snapshot and transaction for stale edits.
            current.Edit.EditToken = editToken;
            current.Edit.Periods.Add(candidate);
            try
            {
                if (prior.SingleDate && !prior.Weekly) await calendar.SaveDateAsync(account.Id, stamp, candidate, editToken, ct); else await calendar.SaveAsync(account.Id, stamp, current.Edit, ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Answer("Your calendar or profile changed since the preview. Nothing was changed by this request. Please request a fresh preview.",
                    "تغيّر التقويم أو الملف بعد المعاينة. ما تم تعديل بسبب هاد الطلب. اطلب معاينة جديدة.");
            }
            catch (ValidationException ex)
            {
                return Answer("The calendar rejected that change: " + ex.Message, "التقويم رفض التعديل: " + ex.Message);
            }

            // SaveAsync has completed its guarded SQL transaction. Verify the actual saved period.
            ExpertCalendarPage saved;
            try { saved = await calendar.LoadAsync(account.Id, stamp, prior.Date, ct); }
            catch (Exception ex) when (ex is SqlException or DbUpdateException)
            {
                return Answer("The save completed, but I couldn't verify it with a fresh calendar query. Open your calendar before trying again.",
                    "عملية الحفظ خلصت، بس ما قدرت أتحقق منها باستعلام جديد للتقويم. افتح تقويمك قبل إعادة الطلب.");
            }
            if (!Periods(saved).Any(p => Same(p, candidate)))
                return Answer("I couldn't verify the saved period. Open your calendar before trying again.",
                    "ما قدرت أتحقق من الفترة المحفوظة. افتح تقويمك قبل إعادة الطلب.");
            reply.Kind = "action-result";
            return Answer("Your availability was saved: " + Describe(prior, saved, false) + ". Existing sessions were not changed.",
                "تم حفظ توفرك: " + Describe(prior, saved, true) + ". الجلسات المحجوزة ما تغيّرت.");
        }

        bool fresh = Matches(request.Prompt);
        var date = ExplicitDate(request.Prompt, q);
        var days = NamedDays(q);
        int? weekday = days.Length == 1 ? days[0] : null;
        var clocks = Clocks(q);
        bool weekly = Weekly(q);
        bool once = Once(q); bool changeTime=Has(q,@"^(?:عدل|غير|تعديل|change|edit)\s*(?:الوقت|الساعه|الموعد|time|hours)$");
        bool online = Has(q, @"(?<!\p{L})(?:اونلاين|اون\s+لاين|عن\s+بعد|online)(?!\p{L})");
        bool space = Has(q, @"(?<!\p{L})(?:حضوري|وجاهي|وجه\s+لوجه|داخل\s+المساحه|in[- ]person|onsite|workspace)(?!\p{L})");
        var spaceMatch = Regex.Match(q, @"(?:workspace|space|مساحه|مساحه رقم)\s*#?\s*(?<id>[1-9]\d{0,8})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (spaceMatch.Success) space = true;
        // Only consume relevant follow-ups. A greeting, unrelated question or another NEXUS action
        // must fall through and not be forced into this pending calendar conversation.
        if (SeparateTopic(q))
            return fresh ? Answer("Please request a calendar update separately from other actions. Nothing was changed.",
                "اطلب تعديل التقويم بشكل منفصل عن الأكشنز الثانية. ما تم أي تعديل.") : null;
        if (!fresh && (prior is null || Question(q) ||
            !(weekly || once || date.HasValue || days.Length > 0 || clocks.Times.Length > 0 || online || space || changeTime || !clocks.Valid)))
            return null;


        var input = (fresh ? new Input() : prior ?? new Input()) with { EditToken = null }; if(changeTime) input=input with {Start=null,End=null};
        if (days.Length > 1 || Regex.Matches(q, @"\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}(?:/\d{4})?").Count > 1)
            return Answer("Please specify only one weekday or date per availability change.", "حدد يوم أو تاريخ واحد لكل تعديل توفر.", input);
        if (date is { } requested)
        {
            if (requested == DateOnly.MinValue || requested < DateOnly.FromDateTime(BookingTime.JordanNow))
                return Answer("Please give a valid future date or a weekly weekday. Nothing was changed.",
                    "حدد تاريخ صحيح غير ماضي، أو يوم أسبوعي. ما تم أي تعديل.", input);
            if (weekday.HasValue && weekday.Value != (int)requested.DayOfWeek)
                return Answer("The date and weekday do not match. Please clarify which day you mean.",
                    "التاريخ واليوم مش متطابقين. حدد اليوم المقصود.", input);
            input = input with { Date = requested, Weekday = (int)requested.DayOfWeek, SingleDate = once || (!weekly && !fresh && prior?.SingleDate==true), Weekly = weekly || (!once && !fresh && prior?.Weekly==true) };
        }
        else if (weekday.HasValue)
            input = input with { Date = null, Weekday = weekday };
        if (weekly) input = input with { Weekly = true, SingleDate=false, Date=null };
        if (once) input = input with { Weekly=false, SingleDate=true };
        if(input.SingleDate && input.Date is null && input.Weekday.HasValue)
        {
            var today=DateOnly.FromDateTime(BookingTime.JordanNow);
            input=input with {Date=today.AddDays((input.Weekday.Value-(int)today.DayOfWeek+7)%7)};
        }
        if (!clocks.Valid)
            return Answer("Use one start and one end time in 24-hour HH:mm format, for example 10:00–12:00.",
                "اكتب وقت بداية ونهاية بصيغة 24 ساعة، مثل 10:00–12:00.", input);
        if (clocks.Times.Length == 2) input = input with { Start = clocks.Times[0], End = clocks.Times[1] };
        else if (clocks.Times.Length == 1)
        {
            bool explicitlyEnd = Has(q, @"(?:نهايه|حتي|لحد|لغاية|الى|until|\bend\b|\bto\b)");
            input = explicitlyEnd || input.Start.HasValue && !input.End.HasValue
                ? input with { End = clocks.Times[0] }
                : input with { Start = clocks.Times[0] };
        }

        if (online && space) return Answer("Choose either online or in-person availability, not both in one period.",
            "حدد الفترة إما أونلاين أو حضوري، مش الاثنين بنفس الفترة.", input);
        if (online) input = input with { Mode = "online", SpaceId = null };
        if (space)
        {
            input = input with { Mode = "space", SpaceId = spaceMatch.Success
                && int.TryParse(spaceMatch.Groups["id"].Value, out var id) ? id : input.SpaceId };
        }
        if (!input.Weekday.HasValue) {
            var today=DateOnly.FromDateTime(BookingTime.JordanNow);
            var limit=(await WorkspaceBookingRules.RatesAsync(services.GetRequiredService<NexusDbContext>(),ct)).AdvanceDays;
            reply.InputKind="expert-date"; reply.InputContext=today.ToString("yyyy-MM-dd")+"|"+today.AddDays(limit).ToString("yyyy-MM-dd");
            return Answer("Choose an availability date on the calendar.","اختار التاريخ من التقويم.",input);
        }
        if (!input.Weekly && !input.SingleDate)
        {
            var dateLabel=input.Date is {} selected?selected.ToString("yyyy-MM-dd")+" · "+DayLabel(input.Weekday.Value,ar):DayLabel(input.Weekday.Value,ar);
            reply.InputKind="select"; reply.InputOptions=[new(T("This date only","هذا اليوم فقط"),"one-time"),new(T("Repeat weekly (same weekday)","يتكرر أسبوعياً (نفس يوم الأسبوع)"),"weekly")];
            return Answer("Selected: "+dateLabel+"\nShould availability be for this date only, or repeat on the same weekday each week?",
                "التاريخ المختار: "+dateLabel+"\nبدك التوفر لهذا اليوم فقط، ولا يتكرر بنفس يوم الأسبوع؟",input);
        }
        if (input.Mode is null)
        {
            reply.InputKind="select"; reply.InputOptions=[new(T("Online","أونلاين"),"online"),new(T("In person","حضوري"),"in person")];
            return Answer("Is this period online or in person at a NEXUS workspace?",
                "الفترة أونلاين ولا حضوري بمساحة NEXUS؟", input);
        }
        var page = await calendar.LoadAsync(account.Id, stamp, input.Date, ct);
        if (page.Profile is null || page.Status != "approved" || string.IsNullOrWhiteSpace(page.Edit.EditToken))
            return Answer("I couldn't verify an active approved expert calendar. Nothing was changed.",
                "ما قدرت أتحقق من تقويم خبير فعّال ومعتمد. ما تم أي تعديل.");
        var db = services.GetRequiredService<NexusDbContext>();
        if(input.SingleDate && input.Date is {} d && d>DateOnly.FromDateTime(BookingTime.JordanNow).AddDays((await WorkspaceBookingRules.RatesAsync(db,ct)).AdvanceDays))
            return Answer("That date is outside the booking window. Choose another date.","هالتاريخ خارج فترة الحجز، اختار تاريخ ثاني.",input with {Date=null,Weekday=null,SingleDate=false});
        WorkspaceHours? hours=null;
        if (input.Mode == "space")
        {
            var ids=page.Spaces.Select(s=>s.Id).ToArray();
            var spaceHours=await db.Spaces.AsNoTracking().Where(s=>ids.Contains(s.Id)&&s.Status=="active").Select(s=>new{s.Id,s.OpeningHours}).ToDictionaryAsync(s=>s.Id,s=>s.OpeningHours,ct);
            var validSpaces=page.Spaces.Where(s=>spaceHours.TryGetValue(s.Id,out var raw)&&WorkspaceHours.TryRead(raw,out _)).ToList();
            if (!validSpaces.Any(s => s.Id == input.SpaceId))
            {
                reply.InputKind="select";reply.InputOptions=validSpaces.Select(s=>new AssistantFact(s.Name+" · "+s.City+" · "+(WorkspaceHours.TryRead(spaceHours[s.Id],out var h)?h.Canonical:""),"Workspace "+s.Id)).ToList();
                reply.InputOptions.Add(new(T("Online instead","أونلاين بدل الحضوري"),"online"));
                return Answer("Select a workspace first; its opening hours are shown next to its name.",
                    "اختار المساحة أولاً. ساعات عمل كل مساحة مكتوبة جنب اسمها.",input with {SpaceId=null});
            }
            if(!WorkspaceHours.TryRead(spaceHours[input.SpaceId!.Value],out hours))
                return Answer("Choose a workspace with published opening hours.","اختار مساحة ساعات عملها منشورة.",input with {SpaceId=null});
        }
        var rangeLabel=hours is null?T("Online · Amman time","أونلاين · توقيت عمّان"):page.Spaces.First(s=>s.Id==input.SpaceId).Name+" · "+hours.Canonical;
        bool Allowed(TimeOnly start,TimeOnly end)
        {
            if(start.Minute%30!=0||end.Minute%30!=0||end.Ticks-start.Ticks<TimeSpan.TicksPerHour||end>new TimeOnly(23,0))return false;
            if(hours is not null&&!hours.Contains(start,end))return false;
            if(input.SingleDate&&input.Date is {} day&&day.ToDateTime(start)<BookingTime.JordanNow.AddHours(1))return false;
            return !Periods(page).Any(p=>Overlap(p,Period(input with {Start=start,End=end})));
        }
        AssistantActionResult AskTimes(string? problem=null)
        {
            var starts=new List<AssistantFact>();
            for(var i=0;i<=44;i++){
                var start=new TimeOnly(i/2,(i%2)*30);
                var ends=Enumerable.Range(i+2,45-i).Where(j=>j<=46).Select(j=>new TimeOnly(j/2,(j%2)*30)).Where(e=>Allowed(start,e)).Select(e=>e.ToString("HH:mm")).ToArray();
                if(ends.Length>0)starts.Add(new(start.ToString("HH:mm"),start.ToString("HH:mm")+"|"+string.Join(",",ends)));
            }
            if(starts.Count==0){
                reply.InputKind="select";reply.InputOptions=[new(T("Online","أونلاين"),"online"),new(T("Choose another workspace","اختيار مساحة ثانية"),"in person"),new(T("Tomorrow","بكرا"),"tomorrow")];
                return Answer(rangeLabel+" — No non-overlapping hour fits this date. Choose another date or mode.",rangeLabel+" — ما في ساعة كاملة متاحة بدون تداخل بهذا اليوم. اختار يوم ثاني أو طريقة ثانية.",input with{Start=null,End=null,SpaceId=null});
            }
            reply.InputKind="expert-hours";reply.InputContext="expert-hours-restricted";reply.InputOptions=starts;
            return Answer(rangeLabel+"\n"+(problem??T("Choose a start and end time from the available periods.","اختار وقت البداية والنهاية من الأوقات المسموحة.")),rangeLabel+"\n"+(problem??T("Choose a start and end time from the available periods.","اختار وقت البداية والنهاية من الأوقات المسموحة.")),input with{Start=null,End=null});
        }
        if(input.Start is null||input.End is null)return AskTimes();
        var proposed=Period(input);
        if(!Allowed(proposed.StartTime,proposed.EndTime))
        {
            if(Periods(page).Any(p=>Same(p,proposed)))return Answer("That exact period is already in your calendar. No change is needed.","هاي الفترة موجودة أصلاً في تقويمك. ما في داعي للتعديل.");
            return AskTimes(T("That time is outside the permitted hours or overlaps your calendar. Choose an available period.","الوقت خارج الساعات المسموحة أو متداخل مع تقويمك. اختار فترة متاحة."));
        }
        if (Periods(page).Any(p => Same(p, proposed)))
            return Answer("That exact period is already in your calendar. No change is needed.",
                "هاي الفترة موجودة أصلاً في تقويمك. ما في داعي للتعديل.");
        if (Periods(page).Any(p => Overlap(p, proposed)))
            return Answer("The new period overlaps existing availability. Choose a different start and end time; I won't replace your schedule.",
                "الفترة الجديدة بتتداخل مع وقت توفر موجود. اختار وقت بداية ونهاية مختلف، ما رح أستبدل جدولك.",
                input with { Start = null, End = null });

        var validation = new List<ValidationResult>();
        var form = input.SingleDate ? new ExpertCalendarEdit{EditToken=page.Edit.EditToken,Periods=[proposed]} : page.Edit; if(!input.SingleDate) form.Periods.Add(proposed);
        if (!Validator.TryValidateObject(form, new ValidationContext(form), validation, true))
            return Answer("The calendar cannot accept this period: " + string.Join(" ", validation.Select(v => v.ErrorMessage)),
                "التقويم ما بقبل هاي الفترة: " + string.Join(" ", validation.Select(v => v.ErrorMessage)), input);
        input = input with { EditToken = page.Edit.EditToken };
        reply.Kind = "clarification";
        reply.Message = input.SingleDate ? T("Review before saving: "+Describe(input,page,false)+". This is for that date only. Confirm to save; nothing has been saved yet.","راجع قبل الحفظ: "+Describe(input,page,true)+". هاي الفترة لهذا التاريخ فقط، مش أسبوعية. أكّد التنفيذ؛ لسه ما تم الحفظ.") : T("Review before saving: " + Describe(input, page, false) + ". This repeats every week immediately after saving; existing sessions and other weekly periods remain unchanged. Confirm to save, or change the details. Nothing has been saved yet.",
            "راجع قبل الحفظ: " + Describe(input, page, true) + ". هاي الفترة بتتكرر كل أسبوع من لحظة الحفظ؛ الجلسات المحجوزة والفترات الأخرى بتظل زي ما هي. أكّد التنفيذ أو غيّر التفاصيل. لسه ما تم الحفظ.");
        reply.Cards.Add(new(input.SingleDate?T("Date-specific availability","توفر بتاريخ محدد"):T("Weekly availability","التوفر الأسبوعي"),input.SingleDate?input.Date!.Value.ToString("yyyy-MM-dd"):DayLabel(input.Weekday!.Value,ar),null,null){Facts=[new(T("Period","الفترة"),input.Start!.Value.ToString("HH:mm")+"–"+input.End!.Value.ToString("HH:mm")),new(T("Mode","الطريقة"),input.Mode=="online"?T("Online","أونلاين"):page.Spaces.First(x=>x.Id==input.SpaceId).Name)]});
        reply.Suggestions.Add(T("Confirm action", "تأكيد التنفيذ"));
        Link();
        return new(reply, new AssistantActionDraft(Kind, JsonSerializer.Serialize(input)));
    }

    private static CalendarPeriod Period(Input input) => new()
    {
        Enabled = true, SpecificDate=input.SingleDate&&!input.Weekly?input.Date:null, Weekday = input.Weekday!.Value, StartTime = input.Start!.Value, EndTime = input.End!.Value,
        Mode = input.Mode!, SpaceId = input.Mode == "space" ? input.SpaceId : null
    };
    private static bool Same(CalendarPeriod a, CalendarPeriod b) => a.Enabled && a.Weekday == b.Weekday && a.SpecificDate==b.SpecificDate &&
        a.StartTime == b.StartTime && a.EndTime == b.EndTime && a.Mode == b.Mode && a.SpaceId == b.SpaceId;
    private static IEnumerable<CalendarPeriod> Periods(ExpertCalendarPage p)=>p.Edit.Periods.Concat(p.DatePeriods.Where(d=>d.SpecificDate>=p.Today));
    private static bool Overlap(CalendarPeriod a, CalendarPeriod b) => a.Enabled && a.Weekday == b.Weekday && (a.SpecificDate==null || b.SpecificDate==null || a.SpecificDate==b.SpecificDate) &&
        a.StartTime < b.EndTime && b.StartTime < a.EndTime;
    private static string DayLabel(int weekday, bool ar) => ar
        ? new[] { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" }[weekday]
        : ExpertCalendarPage.Days[weekday];
    private static string Describe(Input input, ExpertCalendarPage page, bool ar)
    {
        string mode = input.Mode == "online" ? (ar ? "أونلاين" : "online")
            : page.Spaces.FirstOrDefault(p => p.Id == input.SpaceId)?.Name ?? (ar ? $"مساحة رقم {input.SpaceId}" : $"Workspace {input.SpaceId}");
        return (input.SingleDate?input.Date!.Value.ToString("yyyy-MM-dd"):(ar ? "كل " : "Every ") + DayLabel(input.Weekday!.Value, ar)) + " " +
            input.Start!.Value.ToString("HH:mm", CultureInfo.InvariantCulture) + "–" +
            input.End!.Value.ToString("HH:mm", CultureInfo.InvariantCulture) +
            (ar ? " بتوقيت عمّان، " : " Amman time, ") + mode;
    }
}

