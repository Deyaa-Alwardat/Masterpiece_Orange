using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Read-only preparation, never an arbitrary model tool or a reservation transaction.
// Native review pages recheck availability and obtain the member's separate confirmation.
internal static class MemberBookingPreparationAction
{
    private const string Kind = "member_booking_prepare";
    private const RegexOptions Rx = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string WorkspaceWords = @"\b(?:workspace|space|desk|office|room)s?\b|مساح[هة]|مساحات|مكتب|غرف[هة]|سبيس|ديسك|مكان\s+(?:اشتغل|للعمل|للشغل|شغل)";
    private const string ExpertWords = @"\b(?:expert|consultant|consultation|session)s?\b|خبير|خبيره|خبراء|استشار[هة]|جلس[هة]|اكسبيرت";
    private static string Clean(string text) => Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('ى','ي').Replace('ة','ه').Replace("\u0640",""),
        @"[\u0660-\u0669\u06f0-\u06f9]", m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
    private static bool Has(string s, string pattern) => Regex.IsMatch(s, pattern, Rx);
    private static bool Excluded(string q) => Has(q, @"^(?:كيف|ليش|لماذا|هل|كم|متي|متى|وين|اين|شو|ما|what|how|why|when|where|can i)\b|(?:الغ|الغي|الغاء|احذف|cancel|refund|دفع|ادفع|payment|pay|محفظه|wallet|مفضله|favorite|قائم[هة] الحجوزات|my bookings|مش هسا|مش هسه|بس لاحقا|بس بعدين|اعطيني الاسعار|اعطيني السعر|اسعار بس|prices only|not now)");
    private static bool WantsDiscount(string q)=>Has(q,@"(?:خصم|كوبون|ديسكاونت|عرض\s+خصم|\bdiscount\b|\bcoupon\b|\boffer code\b|promo code)");
    internal static bool IsDiscountFollowup(string prompt)
    {
        var q=Clean(prompt);
        return WantsDiscount(q)&&!Has(q,@"(?:الغاء|الغي|استرجاع|refund|cancel|غرامه|points balance|كم عندي نقاط)");
    }
    private static string? RequestedCode(string q)
    {
        var m=Regex.Match(q,@"(?:كود|رمز|كوبون|code|coupon|promo)\s*[:=#]?\s*(?<code>[a-z0-9][a-z0-9-]{2,29})(?![a-z0-9-])",Rx);
        if(m.Success&&Has(m.Groups["code"].Value,@"[a-z]")&&m.Groups["code"].Value is not ("code" or "coupon" or "offer" or "promo"))return m.Groups["code"].Value.ToUpperInvariant();
        return null;
    }
    private static string? CommandKind(string input)
    {
        var q = Clean(input);
        if (Excluded(q) || MemberPlanChat.Starts(q)) return null; if (Has(q,@"^(?:ممكن|مكن|بنفع)\s+احجز(?:\s|$)") && Has(q,@"[؟?]$")) return null;
        bool space = Has(q, WorkspaceWords), expert = Has(q, ExpertWords);
        if (space == expert) return !space&&WantsDiscount(q)&&Has(q,@"^(?:(?:بدي|اريد|ممكن|i want to|please)\s+)*(?:احجز|احجزلي|اعمل\s+حجز|حجز|book|reserve)(?:\s|$)")?"choose":null;
        const string polite = @"^(?:(?:please|can you|could you|would you|i want to|i need to|ممكن|مكن|بنفع|بتقدر(?:ي)?|تقدر(?:ي)?|انا|بدي|منك|ياك|اياك|اريد|لو سمحت(?:ي)?|من فضلك|بليز)\s+)*";
        // Direct reservation requests, including colloquial feminine and joined pronoun variants.
        bool starts = Has(q, polite + @"(?:book|reserve|prepare|set up|(?:ت|ا)?حجز(?:يلي|لي|ي| لي)?|جهز(?:يلي|لي|ي| لي)?|رتب(?:يلي|لي|ي| لي)?)(?:\s+|$)");
        // 'Make me ...' is too broad by itself; require the explicit booking noun.
        starts |= Has(q, polite + @"(?:make(?: me)?|(?:ت|ا)عمل(?:يلي|لي|ي| لي)?|سو[يي](?:لي| لي)?|احضر(?:لي| لي)?)(?:\s+(?:لي|الي|me))?\s+(?:حجز(?:ا)?|(?:a\s+)?(?:booking|reservation))(?=\s|$)");
        if (!starts && !Has(q, @"^(?:بدي|اريد|i want|i need)\s+(?:حجز|a booking|a reservation)(?=\s|$)")) return null;
        return space ? "workspace" : "expert";
    }
    internal static bool Matches(string prompt) => CommandKind(prompt) is not null;

    private sealed record State(string Type, string Missing = "", string? City = null, int? TargetId = null,
        string? Topic = null, int? People = null, string? UnitType = null, DateOnly? Date = null,
        bool? Daily = null, TimeOnly? Start = null, TimeOnly? End = null, string? Mode = null,
        decimal? Budget = null, bool BudgetGiven = false, int[]? Options = null, string? WorkspaceToken=null, int? VenueId=null, decimal? ReviewedTotal=null,bool DiscountRequested=false,string? PreferredCode=null,string? ReviewedCode=null,decimal? ReviewedDiscount=null);
    private sealed record SpaceTarget(int Id, string Name, string City);
    private static bool NoLimit(string q) => Has(q, @"(?:^|\s)(?:no limit|no budget limit|any budget|unlimited|بدون ميزانيه|بلا ميزانيه|اي ميزانيه|ما في حد|بدون حد|بدون سقف|ما عندي سقف)(?:$|[.!؟? ,،])");
    private static decimal? Budget(string q, bool bare)
    {
        // Never choose one of multiple stated limits or silently convert a foreign currency.
        if (Has(q, @"(?:\b(?:usd|eur|gbp)\b|دولار|يورو|جنيه)|(?<![\d:/])\d+(?:[.,]\d{1,2})?\s*(?:(?:jod|دينار|دنانير)\s*)?(?:او|ولا|or|الي|الى)\s*\d+(?![\d:/])")) return null;
        var values=Regex.Matches(q, @"(?:\bbudget\b|\bunder\b|\bat most\b|ميزانيه|ميزانيتي|بحدود|اقل من|سقفي|حدي|ما يزيد عن|ما يتجاوز|الحد الاقصي)\s*[:=]?\s*(?<n>\d+(?:[.,]\d{1,2})?)(?![\d.,])|(?<n>\d+(?:[.,]\d{1,2})?)\s*(?:jod|دينار|دنانير)\b", Rx)
            .Select(m=>m.Groups["n"].Value.Replace(',','.')).Distinct(StringComparer.Ordinal).ToArray();
        if(values.Length==0 && bare && Has(q,@"^\d+(?:[.,]\d{1,2})?$")) values=[q.Replace(',','.')];
        return values.Length==1 && decimal.TryParse(values[0],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n) && n is >=0.01m and <=100000m ? n : null;
    }
    private static int? People(string q, bool bare)
    {
        if (MemberPlanChat.People(q) is { } n) return n; if (Has(q, @"(?<!\p{L})(?:ل\s*)?شخص\s+واحد(?!\p{L})")) return 1; if (Has(q, @"(?<!\p{L})(?:ل\s*)?(?:شخصين|شخصان)(?!\p{L})")) return 2;
        if (Has(q, @"^(?:solo|one|just me|لحالي|لوحدي|شخص واحد)$")) return 1; if (Has(q, @"^(?:two|شخصين|شخصان|اثنين|اثنان)$")) return 2;
        var spoken=Regex.Match(q,@"(?:\bل\s*|\bعدد\s+|\bفريق\s+من\s+|^)(?<n>ثلاثه|ثلاث|تلاته|تلات|اربعه|اربع|خمسه|خمس|سته|ست|سبعه|سبع|ثمانيه|ثمان|تسعه|تسع|عشره|عشر)(?:\s*(?:اشخاص|شخص|افراد))?(?!\p{L})",Rx);
        if(spoken.Success) return spoken.Groups["n"].Value switch {"ثلاثه" or "ثلاث" or "تلاته" or "تلات"=>3,"اربعه" or "اربع"=>4,"خمسه" or "خمس"=>5,"سته" or "ست"=>6,"سبعه" or "سبع"=>7,"ثمانيه" or "ثمان"=>8,"تسعه" or "تسع"=>9,_=>10};
        return bare && int.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n is >= 1 and <= 100 ? n : null;
    }
    private static string? UnitType(string q)
    {
        if (Has(q, @"\b(?:meeting room|team room)\b|غرفه اجتماع")) return "team";
        if (Has(q, @"\bprivate room\b|غرفه خاصه")) return "private";
        if (Has(q, @"\bdesk\b|مكتب|ديسك")) return "desk";
        if (Has(q, @"\broom\b|غرفه")) return "room";
        return Has(q, @"^(?:any|any type|whatever fits|اي نوع|اي اشي|لا يهم)$") ? "any" : null;
    }
    private static bool? Daily(string q)
    {
        if (Has(q, @"\b(?:full day|all day|daily)\b|يوم كامل|طول اليوم|يوميه")) return true;
        if (Has(q, @"\b(?:hourly|hours?)\b|بالساعه|ساعات|لمده|من\s+\d{1,2}:\d{2}|(?:\d{1,2}:\d{2})")) return false;
        return null;
    }
    private static string? Mode(string q)
    {
        bool online = Has(q, @"\bonline\b|اونلاين|اون لاين|عن بعد|الكتروني");
        bool onsite = Has(q, @"\bin.person\b|\bonsite\b|حضوري|وجاهي|في المكان");
        return online == onsite ? null : online ? "online" : "space";
    }
    private const string ClockPart = @"(?:am\b|pm\b|صباحا?|الصبح|الصباح|صبح|المسا(?:ء)?|مساءا?|الظهر|ظهرا?|العصر|عصرا?)";
    private static TimeOnly? ReadClock(Match m)
    {
        if (!m.Success || !int.TryParse(m.Groups["h"].Value, out int h) || h > 23) return null;
        int minute=m.Groups["min"].Success && int.TryParse(m.Groups["min"].Value,out int parsed)?parsed:0;
        if(minute>59||minute%30!=0)return null;
        var suffix = m.Groups["part"].Value.Trim();
        if (suffix.Length > 0)
        {
            if (h is < 1 or > 12) return null;
            h %= 12;
            if (Has(suffix, @"pm|مسا|ظهر|عصر")) h += 12;
        }
        return new TimeOnly(h, minute);
    }
    private static (TimeOnly? Start, TimeOnly? End) ReadTimes(string q, bool expert)
    {
        var clock=@"(?<![\d:/])(?<h>\d{1,2})(?::(?<min>\d{2})(?:\s*(?<part>"+ClockPart+@"))?|\s*(?<part>"+ClockPart+@"))(?![\d:/])";
        var times=Regex.Matches(q,clock,Rx); if(!expert&&times.Count==0){var range=Regex.Match(q,@"(?:^|\s)(?:من|from)\s*(?<a>\d{1,2})\s*(?:لل?|الي|الى|to|-)\s*(?<b>\d{1,2})(?=\s|$|[.!؟?،,])",Rx); if(range.Success&&int.TryParse(range.Groups["a"].Value,out int a)&&int.TryParse(range.Groups["b"].Value,out int b)&&a<b&&a>=0&&b<=23)return(new TimeOnly(a,0),new TimeOnly(b,0));}
        if(times.Count is <1 or >2)return(null,null);
        var start=ReadClock(times[0]);
        var end=times.Count==2?ReadClock(times[1]):null;
        if(expert && times.Count==2 && (!start.HasValue||!end.HasValue||end.Value-start.Value!=TimeSpan.FromHours(1)))return(null,null);
        if(!expert && start.HasValue && times.Count==1)
        {
            var duration=Regex.Match(q,@"(?:for|لمده)\s*(?<count>\d{1,2})\s*(?:hours?|ساع[هة]|ساعات)\b",Rx);
            int hours=duration.Success&&int.TryParse(duration.Groups["count"].Value,out int parsed)?parsed:Has(q,@"(?:لمده\s+)?ساعتين\b")?2:0;
            if(hours is >=1 and <=23&&start.Value.Hour+hours<24)end=start.Value.AddHours(hours);
        }
        return(start,expert?null:end);
    }
    private static int? ExactId(string q, string type)
    {
        var m = Regex.Match(q, @"(?:#" + @"\s*|(?:id|رقم)\s*[:#]?\s*)(?<id>\d{1,9})\b", Rx);
        if (!m.Success) m = Regex.Match(q, type == "workspace" ? @"^(?:مساحه|workspace|space)\s+(?<id>\d{1,9})$" : @"^(?:خبير|expert)\s+(?<id>\d{1,9})$", Rx);
        return m.Success && int.TryParse(m.Groups["id"].Value, out int id) && id > 0 ? id : null;
    }
    private static bool NameMentioned(string q, string name)
    {
        var cleaned = Clean(name);
        return cleaned.Length >= 3 && Has(q, @"(?<![\p{L}\d])" + Regex.Escape(cleaned) + @"(?![\p{L}\d])");
    }
    private static string? Topic(string q, bool bare)
    {
        if (MemberExpertJourney.KnownSpecialty(q) is { } known) return known;
        var m = Regex.Match(q, @"(?:specialty|topic|تخصص|مجال|موضوع)\s*[:=]\s*(?<topic>[\p{L}\p{N}.#+/_ -]{3,80})$", Rx);
        if (m.Success) return m.Groups["topic"].Value.Trim();
        // Only short, bounded specialty answers to a specific pending question. No unrelated question as a topic.
        if (bare && q.Length is >= 3 and <= 60 && q.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 4 &&
            Has(q, @"^[\p{L}\p{N}.#+/_ -]+$") && !Has(q, @"^(?:بدي|اريد|هل|شو|ليش|كم|وين|كيف|احكي(?:لي)?|خبرني|اعرف|اشرح|اعطيني|ورجيني|what|why|when|where|how|i want|book|show|find)\b|نقاط(?:ي)?|حجوزاتي|رصيد(?:ي)?|محفظه|wallet|loyalty") &&
            !Excluded(q) && MemberCostJourney.FindCity(q) is null && !MemberPlanChat.MentionedDate(q).HasValue && !Budget(q, false).HasValue &&
            !Has(q, WorkspaceWords + "|" + ExpertWords) && Mode(q) is null)
            return q;
        return null;
    }
    private const string DateValue = @"(?:\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}(?:/\d{4})?|tomorrow|today|day after tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday|بكرا|بكره|غدا|اليوم|بعد بكرا|الاحد|الاثنين|الثلاثاء|الاربعاء|الخميس|الجمعه|السبت)";
    private static DateOnly? CorrectedDate(string q)
    {
        if(q.Length>90)return null;
        // In an explicit old -> new date correction, inspect only the destination date.
        var replacement=Regex.Match(q,@"^(?:بدل|instead of|replace)\s+"+DateValue+@"\s+(?:خلي(?:ها|ه)?|غير(?:ها|ه)?|make it|change (?:it )?to|with)\s+(?:ل\s*|to\s+|on\s+|بتاريخ\s+)?(?<new>"+DateValue+@")[.!؟? ]*$",Rx);
        if(replacement.Success)return MemberPlanChat.MentionedDate(replacement.Groups["new"].Value); var negative=Regex.Match(q,@"^(?:لا\s+)?مش\s+"+DateValue+@"(?:[ ,،]+)(?:بس\s+|خليها\s+)?(?:يوم\s+)?(?<new>"+DateValue+@")[.!؟? ]*$",Rx); if(negative.Success)return MemberPlanChat.MentionedDate(negative.Groups["new"].Value);
        var correction=Regex.Match(q,@"^(?:change (?:the )?date(?: to)?|move (?:it )?to|instead on|what about|switch to|غير(?:ها|ه|لي)?|غيري|غير التاريخ|خلي(?:ها|ه)?|بدل التاريخ|بدلها|طيب بتاريخ|ولو|وماذا عن)\s+(?:to\s+|on\s+|ل\s*|بتاريخ\s+)?(?:يوم\s+)?(?<new>"+DateValue+@")[.!؟? ]*$",Rx);
        return correction.Success ? MemberPlanChat.MentionedDate(correction.Groups["new"].Value) : null;
    }
    private static bool DateCorrection(string q) => CorrectedDate(q).HasValue;
    private static string? CorrectedCity(string q)
    {
        var m=Regex.Match(q,@"^(?:لا\s+)?(?:غير(?:ها|ه|لي)?|غيري|خلي(?:ها|ه)?|بدل(?:ها|ه)?|change (?:it )?to|switch to)\s*(?:ل\s*|to\s+|ب\s*|الى\s+|الي\s+)?(?<city>[\p{L}\s]{2,30})[.!؟?]*$",Rx);
        return m.Success?MemberCostJourney.FindCity(m.Groups["city"].Value)?.Name:null;
    }
    private static int? OptionSelection(State state,string q)
    {
        if(state.Options is not {Length:>0} options || q.Length>70)return null; var ordinal=Regex.Match(q,@"^(?:(?:اختار|اختاري|select|choose)\s+)?(?:الخيار|option)\s+(?<n>[1-3])$",Rx); if(ordinal.Success&&int.TryParse(ordinal.Groups["n"].Value,out int idxNumber)&&idxNumber<=options.Length)return options[idxNumber-1];
        if (Has(q, @"^#\d{1,9}$|^(?:(?:select|choose|pick|اختار|اختاري|اختر|بختار|اختياري)\s+)(?:(?:the|workspace|expert|المساحه|مساحه|الخبير|خبير)\s*)*(?:#|id\s*)?\d{1,9}$"))
        {
            var digits=Regex.Match(q,@"\d+$").Value;
            if(int.TryParse(digits,out var id)&&options.Contains(id))return id;
        }
        var m=Regex.Match(q,@"^(?:(?:select|choose|pick|اختار|اختاري|اختر|بختار)\s+)?(?:the\s+)?(?:الخيار\s+)?(?<o>first|second|third|الاول|الاولي|الثاني|الثانيه|الثالث|الثالثه)$", Rx);
        if(!m.Success)return null;
        var idx=m.Groups["o"].Value switch{"first" or "الاول" or "الاولي"=>0,"second" or "الثاني" or "الثانيه"=>1,_=>2};
        return idx<options.Length?options[idx]:null;
    }
    private static string FieldText(string q) => Regex.Replace(q,@"^(?:(?:انا\s+)?(?:بدي|اريد|يفضل|حاب|حابه|ممكن|مكن|please|i want)\s+)+","",Rx).Trim();
    // Respect the draft only when the expected field is provided; unrelated conversation reaches normal routing.
    private static bool Answers(State s, string q)
    {
        q=FieldText(q);
        var clearBudgetLimit=s.Missing=="budget"&&(Has(q,@"^(?:ما يزيد عن|ما يتجاوز)\s+")&&Budget(q,true).HasValue||NoLimit(q)); if(Excluded(q)&&!clearBudgetLimit||AssistantActionRouter.IsGreeting(q)||MemberPlanChat.Starts(q)||
           Has(q,@"^(?:رشح|اقترح|جيب|اعرض|ورجيني|ابحث|دور|احكي(?:لي)?|خبرني|اعرف|اشرح|اعطيني|find|recommend|show|list|tell me|i want)\b")||
           Has(q,@"نقاطي|حجوزاتي|رصيدي|محفظتي|لوالتي|loyalty|my bookings"))
            return false;
        if(s.Missing=="discount_type")return Has(q,WorkspaceWords)!=Has(q,ExpertWords);
        if(s.Missing is not ("space" or "expert" or "type" or "review")&&Has(q,WorkspaceWords+"|"+ExpertWords))return false;
        return s.Missing switch
        {
            "city" => MemberCostJourney.FindCity(q) is not null && q.Length <= 65,
            "people" => People(q,true).HasValue && q.Length<=60,
            "type" => UnitType(q) is not null && q.Length<=70,
            "date" => MemberPlanChat.MentionedDate(q).HasValue && q.Length<=80,
            "hours" => Daily(q).HasValue || ReadTimes(q,s.Type=="expert").Start.HasValue,
            "mode" => Mode(q) is not null && q.Length<=60,
            "time" => ReadTimes(q,true).Start.HasValue && q.Length<=65,
            "topic" => Topic(q,true) is not null,
            "budget" => NoLimit(q) || Budget(q,true).HasValue,
            "space" or "expert" => ExactId(q,s.Type).HasValue,
            "review" => DateCorrection(q)||OptionSelection(s,q).HasValue||Has(q,@"^(?:\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}(?:/\d{4})?|tomorrow|today|بكرا|بكره|غدا|اليوم)$")&&MemberPlanChat.MentionedDate(q).HasValue,
            _ => false
        };
    }
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        if (account.Role != "user") return null;
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        AssistantReply New(string message, string kind = "clarification") => new()
        {
            Language = request.Language, Intent = Kind, Kind = kind, Message = message,
            Source = T("NEXUS published directory and live booking rules", "دليل NEXUS وقواعد الحجز الفعلية")
        };
        State? previous = null;
        if (draft?.Kind == Kind)
            try { previous = JsonSerializer.Deserialize<State>(draft.Payload); } catch (JsonException) { }
        if (confirmed)
        {
            if (draft?.Ready!=true || previous?.ReviewedTotal is not decimal total)
                return new(New(T("No reviewed request is ready.","\u0644\u0627 \u064a\u0648\u062c\u062f \u0637\u0644\u0628 \u062c\u0627\u0647\u0632 \u0644\u0644\u062a\u0623\u0643\u064a\u062f.")));
            var authDb=services.GetRequiredService<NexusDbContext>();
            if(!await authDb.Users.AsNoTracking().AnyAsync(u=>u.Id==account.Id&&u.Status=="active"&&u.Role=="user"&&u.SecurityStamp==stamp,ct))
                throw new UnauthorizedAccessException();
            int id; string kind;
            try
            {
                if(previous.Type=="workspace"&&previous.WorkspaceToken is {Length:>0} token)
                {
                    var quote=services.GetRequiredService<WorkspaceReservationService>().Read(token,account.Id,stamp);
                    var saved=await services.GetRequiredService<IBookingWorkflowService>().CreateAsync(account.Id,quote.Request,ct,quote.Review);
                    id=saved.Id;kind="spaces";
                }
                else if(previous.Type=="expert"&&previous.TargetId is >0&&previous.Date.HasValue&&previous.Start.HasValue&&previous.Topic is {Length:>=3} topic)
                {
                    var saved=await services.GetRequiredService<ConsultationWorkflowService>().CreateAsync(account.Id,new CreateConsultationRequest{
                       ExpertId=previous.TargetId.Value,SessionDate=previous.Date.Value,SessionTime=previous.Start.Value,Mode=previous.Mode!,SpaceId=previous.VenueId,Topic=topic},ct,total,true,actorStamp:stamp);
                    id=saved.Id;kind="sessions";
                }
                else return new(New(T("The reviewed request is incomplete.","\u0627\u0644\u0637\u0644\u0628 \u063a\u064a\u0631 \u0645\u0643\u062a\u0645\u0644.")));
            }
            catch(Exception ex) when(ex is BookingRuleException or ConsultationRuleException or ValidationException or DbUpdateConcurrencyException)
            {
                return new(New(T("Availability or price changed, or the request is no longer valid. Review again; no new booking was created.","\u0644\u0645 \u064a\u0639\u062f \u0627\u0644\u062d\u062c\u0632 \u0645\u062a\u0627\u062d\u0627 \u0623\u0648 \u062a\u063a\u064a\u0631 \u0627\u0644\u0633\u0639\u0631. \u0631\u0627\u062c\u0639 \u0627\u0644\u0637\u0644\u0628 \u0645\u0646 \u062c\u062f\u064a\u062f.")));
            }
            var result=New(T("Your reservation request was saved. No payment was made.","\u062a\u0645 \u062d\u0641\u0638 \u0637\u0644\u0628 \u0627\u0644\u062d\u062c\u0632. \u0644\u0645 \u064a\u062a\u0645 \u0627\u0644\u062f\u0641\u0639."),"account");
            result.Cards.Add(new(T("Reservation #","\u0637\u0644\u0628 \u062d\u062c\u0632 #")+id.ToString(CultureInfo.InvariantCulture),T("Saved successfully","\u062a\u0645 \u0627\u0644\u062d\u0641\u0638 \u0628\u0646\u062c\u0627\u062d"),total.ToString("0.00",CultureInfo.InvariantCulture)+" JOD",new(T("Booking details","\u062a\u0641\u0627\u0635\u064a\u0644 \u0627\u0644\u062d\u062c\u0632"),$"/Users/Bookings/Details/{id}?kind={kind}")){Facts=[new(T("Payment","\u0627\u0644\u062f\u0641\u0639"),T("Unpaid","\u063a\u064a\u0631 \u0645\u062f\u0641\u0648\u0639"))]});
            if(previous.ReviewedCode is {Length:>0} code)
            { result.Message+=T(" Use the verified code "+code+" during checkout; it was not consumed. The final amount is rechecked at payment."," استخدم رمز الخصم "+code+" عند الدفع؛ لم يستخدم بعد، والإجمالي النهائي يتحقق وقت الدفع."); }
            return new(result);
        }
        var q = Clean(request.Prompt);
        var command = CommandKind(request.Prompt);
        var discountFollowup=previous is not null&&IsDiscountFollowup(request.Prompt)&&(command is null or "choose");
        if (command is null && !discountFollowup && (previous is null || !Answers(previous, q) && !DateCorrection(q) && CorrectedCity(q) is null)) return null;
        var state = discountFollowup?previous!:command is not null ? new State(command) : previous!;
        if(command is null)q=FieldText(q);
        if(IsDiscountFollowup(request.Prompt))state=state with {DiscountRequested=true,PreferredCode=RequestedCode(q)??state.PreferredCode,ReviewedCode=null,ReviewedDiscount=null};
        if(state.Type=="choose" && previous?.Missing=="discount_type" && Has(q,WorkspaceWords)!=Has(q,ExpertWords))
            state=state with {Type=Has(q,WorkspaceWords)?"workspace":"expert",Missing=""};
        var correctedCity=CorrectedCity(q); if(correctedCity is not null)state=state with {City=correctedCity,TargetId=null,Options=null}; var missing = state.Missing;
        var date = CorrectedDate(q) ?? MemberPlanChat.MentionedDate(q);
        var (start,end) = ReadTimes(q, state.Type=="expert");
        var budget = Budget(q, missing=="budget");
        var unlimited=NoLimit(q)||q.EndsWith(" no limit",StringComparison.OrdinalIgnoreCase)||q.EndsWith(" بدون ميزانيه",StringComparison.OrdinalIgnoreCase); if(unlimited && budget.HasValue)state=state with {Budget=null,BudgetGiven=false}; else if (unlimited) state = state with { Budget = null, BudgetGiven = true };
        else if (budget.HasValue) state = state with { Budget = budget, BudgetGiven = true };
        state = state with {
            City = correctedCity ?? MemberCostJourney.FindCity(q)?.Name ?? state.City,
            Date = date ?? state.Date, TargetId = OptionSelection(state,q) ?? ExactId(q, state.Type) ?? state.TargetId,
            People = People(q, missing=="people") ?? state.People,
            UnitType = UnitType(q) ?? state.UnitType,
            Topic = Topic(q, missing=="topic") ?? state.Topic,
            Mode = Mode(q) ?? state.Mode, Daily = Daily(q) ?? (state.Type=="workspace"&&start.HasValue?false:state.Daily),
            Start = start ?? state.Start, End = end ?? state.End
        };
        if (state.Daily == true) state = state with { Start = null, End = null };
        AssistantActionResult Ask(string field, string en, string arabic, params string[] examples)
        {
            var reply = New(T(en,arabic)); reply.Suggestions.AddRange(examples);
            if(field=="hours"){reply.InputKind="company-hours";reply.Suggestions.Clear();}
            else if(field=="time"){reply.InputKind="session-start";reply.Suggestions.Clear();}
            return new(reply, new AssistantActionDraft(Kind, JsonSerializer.Serialize(state with { Missing = field }), Ready:false));
        }
        var db = services.GetRequiredService<NexusDbContext>();
        if (!await db.Users.AsNoTracking().AnyAsync(u=>u.Id==account.Id && u.Status=="active" && u.Role=="user" && u.SecurityStamp==stamp, ct))
            return new(New(T("Sign in again to prepare a booking.", "سجلي الدخول من جديد لتجهيز الحجز.")));
        if (await PlatformAvailability.ReservationsPausedAsync(db, ct))
            return new(New(T("New reservations are paused. I cannot prepare an available booking right now.", "الحجوزات الجديدة متوقفة حالياً. لا أستطيع تجهيز حجز متاح الآن.")));
        if(state.Type=="choose")return Ask("discount_type","Do you want a discounted workspace or an expert session?","بدك حجز مساحة بخصم، ولا جلسة مع خبير بخصم؟",T("Workspace","مساحة"),T("Expert session","جلسة خبير"));
        var directory = services.GetRequiredService<WorkspaceDirectoryService>();
        var publicSpaces = await directory.Active.OrderBy(s=>s.Id).Take(201).Select(s=>new SpaceTarget(s.Id,s.Name,s.City)).ToListAsync(ct);
        var experts = services.GetRequiredService<ExpertDirectoryService>();
        IReadOnlyList<ExpertResponse> profiles = [];
        if (state.Type == "workspace")
        {
            var named = publicSpaces.Where(s=>NameMentioned(q,s.Name)).ToArray();
            if(named.Length>1) return Ask("space","More than one workspace name matches. Send its numeric ID (#id).","تطابق أكثر من اسم مساحة. أرسلي رقم المساحة (#id).",named.Select(s=>" #"+s.Id).ToArray());
            if(named.Length==1) state=state with {TargetId=named[0].Id,City=named[0].City}; if(named.Length==0 && !state.TargetId.HasValue && Has(q,@"(?:named|called|اسمها|اسم المساحه)\s+")) return Ask("space","I could not match that named workspace exactly. Send its numeric ID (#id).","لم أطابق اسم المساحة بشكل مؤكد. أرسلي رقم المساحة (#id).");
            if(state.TargetId.HasValue)
            {
                var target=await directory.Active.Where(s=>s.Id==state.TargetId).Select(s=>new SpaceTarget(s.Id,s.Name,s.City)).SingleOrDefaultAsync(ct);
                if(target is null) return Ask("space","That workspace is not published or available. Send a published workspace ID.","المساحة غير منشورة أو غير متاحة. أرسلي رقم مساحة منشورة.");
                if(state.City is not null && !state.City.Equals(target.City,StringComparison.OrdinalIgnoreCase)) return Ask("city","The selected workspace is in a different city. Please specify its actual city or start a new request.","المساحة المختارة بمحافظة مختلفة. حددي محافظتها أو ابدئي طلباً جديداً.");
                state=state with {City=target.City};
            }
            if(state.City is null) return Ask("city","Which governorate should I search?","بأي محافظة أبحث؟",T("Irbid","إربد"),T("Amman","عمان"),T("Ajloun","عجلون"));
            if(!state.People.HasValue) return Ask("people","How many people need the workspace?","كم شخص سيستخدم المساحة؟","1","2","4");
            if(state.UnitType is null)
                return Ask("type","Which type do you prefer?","أي نوع مساحة تفضلين؟",T("Desk","مكتب"),T("Meeting room","غرفة اجتماع"),T("Private room","غرفة خاصة"),T("Any","أي نوع"));
        }
        else
        {
            profiles=await experts.GetPublicAsync(null,null,null,ct);
            var named=profiles.Where(e=>NameMentioned(q,e.Name)).ToArray();
            if(named.Length>1) return Ask("expert","More than one expert name matches. Send the expert's numeric ID (#id).","تطابق أكثر من خبير. أرسلي رقم الخبير (#id).",named.Select(e=>"#"+e.Id).ToArray());
            if(named.Length==1) state=state with {TargetId=named[0].Id}; if(named.Length==0 && !state.TargetId.HasValue && Has(q,@"(?:named|called|اسمه|اسم الخبير)\s+")) return Ask("expert","I could not match that expert name exactly. Send the numeric ID (#id).","لم أطابق اسم الخبير بشكل مؤكد. أرسلي رقم الخبير (#id).");
            if(state.TargetId.HasValue && await experts.GetPublicAsync(state.TargetId.Value,ct) is null)
                return Ask("expert","That expert is not published. Send a published expert ID.","الخبير غير منشور. أرسلي رقم خبير منشور.");
            if(state.Topic is null) return Ask("topic","Which specialty do you need?","ما التخصص الذي تريدين جلسة فيه؟","SQL",".NET","UI/UX","Angular");
            if(state.Mode is null) return Ask("mode","Online or in person?","جلسة أونلاين أم حضورية؟",T("Online","أونلاين"),T("In person","حضوري"));
            if(state.Mode=="space" && state.City is null) return Ask("city","Which governorate should the in-person session be in?","في أي محافظة تريدين الجلسة الحضورية؟",T("Amman","عمان"),T("Irbid","إربد"));
        }
        var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        var rates=await WorkspaceBookingRules.RatesAsync(db,ct);
        if(!state.Date.HasValue || state.Date.Value<today || state.Date.Value>today.AddDays(rates.AdvanceDays))
            return Ask("date",$"Which date within the next {rates.AdvanceDays} days? Use day/month or tomorrow.",$"أي تاريخ خلال {rates.AdvanceDays} يوم؟ اكتبي اليوم/الشهر أو بكرا.",T("Tomorrow","بكرا"));
        if(state.Type=="workspace" && (!state.Daily.HasValue || state.Daily==false && (!state.Start.HasValue || !state.End.HasValue || state.Start>=state.End)))
            return Ask("hours","Full day, or exact start and end in 24-hour time (e.g. 09:00-11:00)?","يوم كامل، أم وقت بداية ونهاية بصيغة 24 ساعة (مثلاً 09:00-11:00)؟",T("Full day","يوم كامل"),"09:00-11:00");
        if(state.Type=="expert" && !state.Start.HasValue)
            return Ask("time","What start time in 24-hour format? Sessions last one hour.","ما وقت البداية بصيغة 24 ساعة؟ الجلسة ساعة واحدة.","10:00","17:00");
        if(!state.BudgetGiven)
            return Ask("budget","What is your maximum total in JOD, including fees? Or say no limit.","ما الحد الأعلى للمبلغ بالدينار شاملاً الرسوم؟ أو اكتبي بدون ميزانية.", "20 JOD",T("No limit","بدون ميزانية"));
        var loyalty=services.GetRequiredService<LoyaltyService>();
        var discountOffers=state.DiscountRequested?await loyalty.GetOffersAsync(account.Id,ct):[];
        var personalCodes=state.DiscountRequested?await db.Coupons.AsNoTracking().Where(c=>c.UserId==account.Id&&c.Status=="unused").Select(c=>new{c.Code,c.OfferId}).ToListAsync(ct):[];
        async Task<OfferValidationResponse?> BestDiscount(string kind,decimal total,decimal net,int? spaceId,int? expertId)
        {
            if(!state.DiscountRequested||total<=0)return null;
            // Limit to this member's current eligible catalog and validate each candidate against the exact quote.
            var relevant=discountOffers.Where(o=>o.IsActive&&(o.AppliesTo==kind||o.AppliesTo=="any")&&
                (!o.SpaceId.HasValue||o.SpaceId==spaceId)&&(!o.ExpertId.HasValue||o.ExpertId==expertId)&&total>=o.MinSpend).ToArray();
            var codes=state.PreferredCode is {Length:>0} specified ? new[]{specified}:relevant.Where(o=>o.Audience!="reward"&&o.State=="available"&&o.Code!=null).Select(o=>o.Code!)
                .Concat(personalCodes.Where(c=>relevant.Any(o=>o.Id==c.OfferId)).Select(c=>c.Code)).Distinct(StringComparer.OrdinalIgnoreCase).Take(25).ToArray();
            OfferValidationResponse? best=null;
            foreach(var code in codes)
            {
                try
                {
                    var validated=await loyalty.ValidateCodeAsync(account.Id,new ValidateOfferRequest{Code=code,Kind=kind,Amount=total,SpaceId=spaceId,ExpertId=expertId},ct);
                    if(validated.ProviderType=="owner"&&validated.Discount>Math.Max(0,net))continue;
                    if(best is null||validated.Discount>best.Discount)best=validated;
                }
                catch(LoyaltyRuleException){}
            }
            return best;
        }
        AssistantCard AddDiscountFacts(AssistantCard card,decimal total,OfferValidationResponse discount)
            => card with { Facts=[..(card.Facts??[]),
                new(T("Before discount","قبل الخصم"),total.ToString("0.00")+" JOD"),
                new(T("Estimated discount","الخصم المتوقع"),discount.Discount.ToString("0.00")+" JOD"),
                new(T("Code at checkout","رمز الخصم عند الدفع"),discount.Code)] };
        if(state.Type=="workspace") return await WorkspaceAsync();
        return await ExpertAsync();

        async Task<AssistantActionResult> WorkspaceAsync()
        {
            var reply=New("", "booking-preview");
            var candidates=state.TargetId is int selectedId ? directory.Active.Where(s=>s.Id==selectedId) : directory.Active.Where(s=>s.City==state.City);
            var ids=await candidates.OrderBy(s=>s.DailyPrice).ThenBy(s=>s.Id).Take(40).Select(s=>s.Id).ToListAsync(ct);
            var reservation=services.GetRequiredService<WorkspaceReservationService>();
            var found=new List<(WorkspaceReviewPage Review, WorkspaceSelection Selection, string UnitType,OfferValidationResponse? Discount)>(); var presented=new List<int>(); string? chosenToken=null; decimal? chosenTotal=null; OfferValidationResponse? chosenDiscount=null;
            foreach(var id in ids)
            {
                var schedule=new WorkspaceSchedule{Date=state.Date,DurationType=state.Daily==true?"daily":"hourly",StartTime=state.Start,EndTime=state.End};
                var workspace=await directory.DetailsAsync(id,schedule,ct);
                if(workspace?.ScheduleValid!=true)continue;
                var available=workspace.Units.Where(x=>x.Available && (state.UnitType=="any" || state.UnitType=="room" && x.Type!="desk" || x.Type==state.UnitType)).ToList();
                var sets=available.Where(u=>u.Type!="desk" && u.Capacity>=state.People!.Value).Select(u=>new[]{u}).ToList();
                var desks=available.Where(u=>u.Type=="desk").OrderBy(u=>u.Price).ThenBy(u=>u.Id).Take(state.People!.Value).ToArray();
                if(desks.Length==state.People.Value && desks.Length<=20) sets.Add(desks);
                foreach(var group in sets.OrderBy(g=>g.Sum(u=>u.Price)).Take(3))
                {
                    var selection=new WorkspaceSelection{SpaceId=id,BookingDate=state.Date!.Value,DurationType=schedule.DurationType,StartTime=schedule.StartTime,EndTime=schedule.EndTime,People=state.People!.Value,UnitIds=group.Select(u=>u.Id).ToList()};
                    try
                    {
                        var review=await reservation.ReviewAsync(account.Id,stamp,selection,ct);
                        var discount=await BestDiscount("space",review.Price.Total,review.Price.Base+review.Price.Addons-review.Price.Commission,selection.SpaceId,null);
                        if(state.DiscountRequested&&discount is null)continue;
                        if(!state.Budget.HasValue || (discount?.PayableAmount??review.Price.Total)<=state.Budget.Value)
                            found.Add((review,selection,group[0].Type,discount));
                    }
                    catch(Exception e) when(e is BookingRuleException or ValidationException){ /* Candidate unavailable; never invent a successful quote. */ }
                }
            }
            foreach(var piece in found.OrderBy(x=>x.Discount?.PayableAmount??x.Review.Price.Total).ThenBy(x=>x.Selection.SpaceId).GroupBy(x=>x.Selection.SpaceId).Select(g=>g.First()).Take(3))
            {
                var (review,selection,type,discount)=piece; presented.Add(selection.SpaceId);chosenToken=review.Token;chosenTotal=review.Price.Total;chosenDiscount=discount;
                var link=QueryHelpers.AddQueryString("/Spaces/Spaces/Details",new Dictionary<string,string?>
                {
                    ["id"]=selection.SpaceId.ToString(CultureInfo.InvariantCulture),["date"]=selection.BookingDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
                    ["durationType"]=selection.DurationType,["startTime"]=selection.StartTime?.ToString("HH:mm"),["endTime"]=selection.EndTime?.ToString("HH:mm"),
                    ["unitIds"]=string.Join(',',selection.UnitIds),["people"]=selection.People.ToString(CultureInfo.InvariantCulture),["type"]=type
                });
                var when=selection.DurationType=="daily"?T("Full day","يوم كامل"):$"{selection.StartTime:HH:mm}-{selection.EndTime:HH:mm}";
                reply.Cards.Add(new(review.Name,review.Location,
                    (discount?.PayableAmount??review.Price.Total).ToString("0.00",CultureInfo.InvariantCulture)+" JOD",new(T("Review selected booking","\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u062d\u062c\u0632"),link)){
                    Facts=[new(T("Date","\u0627\u0644\u062a\u0627\u0631\u064a\u062e"),selection.BookingDate.ToString("dd/MM/yyyy")),new(T("Time","\u0627\u0644\u0648\u0642\u062a"),when),
                    new(T("People","\u0627\u0644\u0623\u0634\u062e\u0627\u0635"),selection.People.ToString(CultureInfo.InvariantCulture)),new(T("Units","\u0627\u0644\u0648\u062d\u062f\u0627\u062a"),string.Join(", ",review.Units)),
                    new(T("Approval","\u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629"),review.Instant?T("Instant","\u0641\u0648\u0631\u064a\u0629"):T("Owner review","\u0645\u0648\u0627\u0641\u0642\u0629 \u0627\u0644\u0645\u0627\u0644\u0643"))]});
                if(discount is not null)reply.Cards[^1]=AddDiscountFacts(reply.Cards[^1],review.Price.Total,discount);
            }
            if(reply.Cards.Count==0)
            {
                reply.Message=T("I could not verify a workspace matching that exact date, group, type and budget. Change the details or browse workspaces. Nothing was booked.",
                    "لم أجد مساحة متاحة تطابق التاريخ والعدد والنوع والميزانية. عدّلي التفاصيل أو تصفحي المساحات. لم يتم أي حجز.");
                reply.Actions.Add(new(T("Browse workspaces","تصفح المساحات"),"/Spaces/Spaces"));
            }
            else reply.Message=T("I checked the selected space(s), availability and total with fees (without optional paid extras). Open a review card to continue and explicitly confirm on the booking page. No request or payment has been created; prices and availability are rechecked there. You can also ask to change the date or choose the first/second/third option.",
                "تحققت من المساحات والتوفر والسعر شاملاً الرسوم (دون الإضافات المدفوعة الاختيارية). افتحي بطاقة المراجعة لإكمال الحجز وتأكيده في صفحة الحجز. لم يتم إنشاء طلب أو دفع؛ السعر والتوفر يُفحصان مجدداً. يمكنك أيضاً تغيير التاريخ أو اختيار الخيار الأول أو الثاني أو الثالث.");
            if(presented.Count==1)
            {
                reply.Message=T("Review the reservation. Confirm action submits the request; payment is separate.","\u0631\u0627\u062c\u0639 \u0627\u0644\u062a\u0641\u0627\u0635\u064a\u0644 \u062b\u0645 \u0623\u0643\u062f \u0627\u0644\u0625\u062c\u0631\u0627\u0621 \u0644\u0625\u0631\u0633\u0627\u0644 \u0627\u0644\u0637\u0644\u0628. \u0627\u0644\u062f\u0641\u0639 \u0645\u0646\u0641\u0635\u0644.");
                if(state.DiscountRequested)reply.Message+=T(" The displayed amount is estimated after the verified discount. The request is saved before discount; use the code at checkout, where eligibility is rechecked."," المبلغ المعروض متوقع بعد الخصم. الطلب يُحفظ قبل الخصم؛ استخدم الرمز عند الدفع ليتم التحقق من الأهلية وقتها.");
                return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with {TargetId=presented[0],WorkspaceToken=chosenToken,ReviewedTotal=chosenTotal,ReviewedCode=chosenDiscount?.Code,ReviewedDiscount=chosenDiscount?.Discount,Missing="review"}),Ready:true));
            }
            if(presented.Count>1)
            {
                reply.Message=T("Choose one verified option to review before sending the request.","\u0627\u062e\u062a\u0631 \u0623\u062d\u062f \u0627\u0644\u062e\u064a\u0627\u0631\u0627\u062a \u0644\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u062a\u0641\u0627\u0635\u064a\u0644 \u0642\u0628\u0644 \u0625\u0631\u0633\u0627\u0644 \u0627\u0644\u0637\u0644\u0628.");
                reply.Suggestions=presented.Select((x,n)=>T("Option ","\u0627\u0644\u062e\u064a\u0627\u0631 ")+(n+1)).ToList();
            }
            return new(reply, new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with {Missing="review",Options=presented.ToArray()}),Ready:false));
        }

        async Task<AssistantActionResult> ExpertAsync()
        {
            var reply=New("","booking-preview");
            if(state.TargetId.HasValue)
            {
                var named=await experts.GetPublicAsync(state.TargetId.Value,ct);
                profiles=named is null?[]:[named];
            }
            // Specialty evidence is based on published title/skills only, not generated guesses.
            var topic=state.Topic!;
            profiles=profiles.Where(e=>MemberExpertJourney.KnownSpecialty(topic) is not null
                ? MemberExpertJourney.SupportsKnownTopic(e,topic)
                : Has(Clean(e.Title+" "+string.Join(' ',e.Skills)),@"(?<![\p{L}\d])"+Regex.Escape(Clean(topic))+@"(?![\p{L}\d])")).ToArray();
            if(state.Mode=="online" && state.City is not null)
                profiles=profiles.Where(e=>string.Equals(e.City,state.City,StringComparison.OrdinalIgnoreCase)).ToArray();
            var feeRate=await ConsultationWorkflowService.ReadRateAsync(db,"consultation_user_fee",6m,ct);
            var ids=profiles.Select(e=>e.Id).ToArray();
            var locations=state.Mode=="space"?await (from a in db.ExpertAvailability.AsNoTracking()
                join space in directory.Active on a.SpaceId equals (int?)space.Id
                where ids.Contains(a.ExpertId)&&a.Mode=="space"&&space.City==state.City
                select new{a.ExpertId,SpaceId=space.Id,space.Name,space.City}).Distinct().ToListAsync(ct):null;
            var choices=new List<(ExpertResponse Expert,decimal Total,int? SpaceId,string? Location,OfferValidationResponse? Discount)>(); var presented=new List<int>();int? chosenVenue=null;decimal? chosenTotal=null;OfferValidationResponse? chosenDiscount=null;
            foreach(var e in profiles.OrderBy(e=>e.HourlyRate).ThenBy(e=>e.Id).Take(40))
            {
                var total=e.HourlyRate+Math.Round(e.HourlyRate*feeRate/100m,2);
                if(!state.DiscountRequested&&state.Budget.HasValue && total>state.Budget.Value)continue;
                if(state.Mode=="online")
                {
                    var slots=await experts.GetSlotsAsync(e.Id,state.Date!.Value,1,"online",null,false,ct);
                    if(slots.Any(s=>!s.Taken&&s.Time==state.Start)){var discount=await BestDiscount("consultation",total,e.HourlyRate-e.HourlyRate*await ConsultationWorkflowService.ReadRateAsync(db,"consultation_commission",10m,ct)/100m,null,e.Id);if((!state.DiscountRequested||discount is not null)&&(!state.Budget.HasValue||(discount?.PayableAmount??total)<=state.Budget.Value))choices.Add((e,total,null,null,discount));}
                }
                else if(locations is not null)
                    foreach(var loc in locations.Where(x=>x.ExpertId==e.Id).Take(20))
                    {
                        var slots=await experts.GetSlotsAsync(e.Id,state.Date!.Value,1,"space",loc.SpaceId,false,ct);
                        if(slots.Any(s=>!s.Taken&&s.Time==state.Start)){var discount=await BestDiscount("consultation",total,e.HourlyRate-e.HourlyRate*await ConsultationWorkflowService.ReadRateAsync(db,"consultation_commission",10m,ct)/100m,loc.SpaceId,e.Id);if((!state.DiscountRequested||discount is not null)&&(!state.Budget.HasValue||(discount?.PayableAmount??total)<=state.Budget.Value))choices.Add((e,total,loc.SpaceId,loc.Name+" · "+loc.City,discount));}
                    }
            }
            foreach(var choice in choices.OrderBy(x=>x.Discount?.PayableAmount??x.Total).ThenBy(x=>x.Expert.Id).ThenBy(x=>x.SpaceId).GroupBy(x=>x.Expert.Id).Select(g=>g.First()).Take(3))
            {
                presented.Add(choice.Expert.Id);chosenVenue=choice.SpaceId;chosenTotal=choice.Total;chosenDiscount=choice.Discount; var link=QueryHelpers.AddQueryString("/Home/Experts",new Dictionary<string,string?>
                {
                    ["expert"]=choice.Expert.Id.ToString(CultureInfo.InvariantCulture),["date"]=state.Date!.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
                    ["time"]=state.Start!.Value.ToString("HH:mm"),["topic"]=MemberExpertJourney.KnownSpecialty(topic) // Don't put a private user description in the URL.
                });
                var desc=choice.Expert.Title+"\n"+$"{state.Date:yyyy-MM-dd} · {state.Start:HH:mm} · "+(state.Mode=="online"?T("Online","أونلاين"):choice.Location);
                reply.Cards.Add(new(choice.Expert.Name,choice.Expert.Title,(choice.Discount?.PayableAmount??choice.Total).ToString("0.00",CultureInfo.InvariantCulture)+" JOD",
                    new(T("Review expert request","\u0645\u0631\u0627\u062c\u0639\u0629 \u0637\u0644\u0628 \u0627\u0644\u062c\u0644\u0633\u0629"),link)){Facts=[new(T("Date","\u0627\u0644\u062a\u0627\u0631\u064a\u062e"),state.Date!.Value.ToString("dd/MM/yyyy")),
                    new(T("Time","\u0627\u0644\u0648\u0642\u062a"),$"{state.Start:HH:mm} - {state.Start!.Value.AddHours(1):HH:mm}"),
                    new(T("Mode","\u0627\u0644\u0646\u0648\u0639"),state.Mode=="online"?T("Online","\u0623\u0648\u0646\u0644\u0627\u064a\u0646"):choice.Location??T("In person","\u062d\u0636\u0648\u0631\u064a")),
                    new(T("Specialty","\u0627\u0644\u062a\u062e\u0635\u0635"),topic),new(T("Approval","\u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629"),T("Expert review","\u0645\u0648\u0627\u0641\u0642\u0629 \u0627\u0644\u062e\u0628\u064a\u0631"))]});
                if(choice.Discount is not null)reply.Cards[^1]=AddDiscountFacts(reply.Cards[^1],choice.Total,choice.Discount);
            }
            if(reply.Cards.Count==0)
            {
                reply.Message=T("No verified published expert matches the exact specialty, requested slot, mode and budget. Nothing was booked. Try a different time or specialty.",
                    "لم أجد خبيراً منشوراً يطابق التخصص والموعد وطريقة الجلسة والميزانية. لم يتم أي حجز. جربي وقتاً أو تخصصاً آخر.");
                reply.Actions.Add(new(T("Browse experts","تصفح الخبراء"),"/Home/Experts"));
            }
            else reply.Message=state.Mode=="online"
                ? T("I verified an available one-hour online session and estimated total including the service fee. Open the card to review the preselected date and time, add or check the session topic, and explicitly request the session. Nothing was booked or paid.",
                    "تحققت من توفر جلسة أونلاين لمدة ساعة ومن الإجمالي المتوقع شاملاً الرسوم. افتحي البطاقة لمراجعة الموعد المحدد وإضافة أو تأكيد موضوع الجلسة وإرسال الطلب بنفسك. لم يتم حجز أو دفع.")
                : T("I verified the in-person slot and listed its venue and total. Open the expert card, select In person and the named workspace, then the exact time; review and request the session yourself. Nothing was booked or paid.",
                    "تحققت من الموعد الحضوري وذكرت المكان والإجمالي. افتحي بطاقة الخبير واختاري حضوري ثم المساحة المذكورة والوقت المحدد وراجعي وأرسلي الطلب بنفسك. لم يتم حجز أو دفع.");
            if(presented.Count==1)
            {
                reply.Message=T("Review the session. Confirm action submits the request; payment is separate.","\u0631\u0627\u062c\u0639 \u0627\u0644\u062a\u0641\u0627\u0635\u064a\u0644 \u062b\u0645 \u0623\u0643\u062f \u0627\u0644\u0625\u062c\u0631\u0627\u0621 \u0644\u0625\u0631\u0633\u0627\u0644 \u0627\u0644\u0637\u0644\u0628. \u0627\u0644\u062f\u0641\u0639 \u0645\u0646\u0641\u0635\u0644.");
                if(state.DiscountRequested)reply.Message+=T(" The displayed amount is estimated after the verified discount. The request is saved before discount; use the code at checkout, where eligibility is rechecked."," المبلغ المعروض متوقع بعد الخصم. الطلب يُحفظ قبل الخصم؛ استخدم الرمز عند الدفع ليتم التحقق من الأهلية وقتها.");
                return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with {TargetId=presented[0],VenueId=chosenVenue,ReviewedTotal=chosenTotal,ReviewedCode=chosenDiscount?.Code,ReviewedDiscount=chosenDiscount?.Discount,Missing="review"}),Ready:true));
            }
            if(presented.Count>1)
            {
                reply.Message=T("Choose one verified option to review before sending the request.","\u0627\u062e\u062a\u0631 \u0623\u062d\u062f \u0627\u0644\u062e\u064a\u0627\u0631\u0627\u062a \u0644\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u062a\u0641\u0627\u0635\u064a\u0644 \u0642\u0628\u0644 \u0625\u0631\u0633\u0627\u0644 \u0627\u0644\u0637\u0644\u0628.");
                reply.Suggestions=presented.Select((x,n)=>T("Option ","\u0627\u0644\u062e\u064a\u0627\u0631 ")+(n+1)).ToList();
            }
            return new(reply, new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with {Missing="review",Options=presented.ToArray()}),Ready:false));
        }
    }


}
