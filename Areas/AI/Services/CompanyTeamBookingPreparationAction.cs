using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.Data.SqlClient;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Read-only preparation, never an arbitrary model tool or a reservation transaction.
// Native company review pages recheck availability and obtain separate confirmation.
internal static class CompanyTeamBookingPreparationAction
{
    private const string Kind = "company_team_booking";
    private const RegexOptions Rx = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string WorkspaceWords = @"\b(?:workspace|space|desk|office|room)s?\b|مساح[هة]|مساحات|مكتب|غرف[هة]|سبيس|ديسك|مكان\s+(?:اشتغل|للعمل|للشغل|شغل)|فريق|تيم|موظفين|موظف|مكاتب|\bteam\b";
    private const string ExpertWords = @"\b(?:expert|consultant|consultation|session)s?\b|خبير|خبيره|خبراء|استشار[هة]|جلس[هة]|اكسبيرت";
    private static string Clean(string text) => Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('ى','ي').Replace('ة','ه').Replace("\u0640",""),
        @"[\u0660-\u0669\u06f0-\u06f9]", m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
    private static bool Has(string s, string pattern) => Regex.IsMatch(s, pattern, Rx);
    private static bool Excluded(string q) => Has(q, @"^(?:كيف|ليش|لماذا|هل|كم|متي|متى|وين|اين|شو|ما|what|how|why|when|where|can i)\b|(?:الغ|الغي|الغاء|احذف|cancel|refund|دفع|ادفع|payment|pay|محفظه|wallet|مفضله|favorite|قائم[هة] الحجوزات|my bookings|مش هسا|مش هسه|بس لاحقا|بس بعدين|اعطيني الاسعار|اعطيني السعر|اسعار بس|prices only|not now)");
    private static string? CommandKind(string input)
    {
        var q = Clean(input);
        if (Excluded(q) || MemberPlanChat.Starts(q) || Has(q,@"(?:ايفنت|فعاليه|فعاليات|تندر|مناقصه|venue offer|\bevent\b|\btender\b)")) return null; if (Has(q,@"^(?:ممكن|مكن|بنفع)\s+احجز(?:\s|$)") && Has(q,@"[؟?]$")) return null;
        bool space = Has(q, WorkspaceWords), expert = Has(q, ExpertWords);
        if (space == expert) return null;
        const string polite = @"^(?:(?:please|can you|could you|would you|i want to|i need to|ممكن|مكن|بنفع|بتقدر(?:ي)?|تقدر(?:ي)?|انا|بدي|منك|ياك|اياك|اريد|لو سمحت(?:ي)?|من فضلك|بليز)\s+)*";
        // Direct reservation requests, including colloquial feminine and joined pronoun variants.
        bool starts = Has(q, polite + @"(?:book|reserve|prepare|set up|(?:ت|ا)?حجز(?:يلي|لي|ي| لي)?|جهز(?:يلي|لي|ي| لي)?|رتب(?:يلي|لي|ي| لي)?)(?:\s+|$)");
        // 'Make me ...' is too broad by itself; require the explicit booking noun.
        starts |= Has(q, polite + @"(?:make(?: me)?|(?:ت|ا)عمل(?:يلي|لي|ي| لي)?|سو[يي](?:لي| لي)?|احضر(?:لي| لي)?)(?:\s+(?:لي|الي|me))?\s+(?:حجز(?:ا)?|(?:a\s+)?(?:booking|reservation))(?=\s|$)");
        if (!starts && !Has(q, @"^(?:بدي|اريد|i want|i need)\s+(?:حجز|a booking|a reservation)(?=\s|$)")) return null;
        return space ? "workspace" : "expert";
    }
    internal static bool Matches(string prompt) => CommandKind(prompt)=="workspace" && !Has(Clean(prompt),@"(?:ايفنت|ايفنتات|فعاليه|فعاليات|تندر|مناقصه|venue offer|\bevent\b|\btender\b)");

    private sealed record State(string Type, string Missing = "", string? City = null, int? TargetId = null,
        string? Topic = null, int? People = null, string? UnitType = null, DateOnly? Date = null,
        bool? Daily = null, TimeOnly? Start = null, TimeOnly? End = null, string? Mode = null,
        decimal? Budget = null, bool BudgetGiven = false, int[]? Options = null, int? DeskCount=null, int? RoomCount=null, string? RoomType=null, string? WorkspaceToken=null, decimal? ReviewedTotal=null,int? PrivateCount=null,int? MeetingCount=null);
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
        if (MemberPlanChat.People(q) is { } n) return n; var team=Regex.Match(q,@"(?:فريق|تيم|team)(?:\s+(?:من|of))?\s+(?<n>\d{1,3})\b|(?<n>\d{1,3})\s*(?:موظف(?:ين)?|employees?|staff)\b",Rx);if(team.Success&&int.TryParse(team.Groups["n"].Value,out n)&&n is >=1 and <=100)return n; if (Has(q, @"(?<!\p{L})(?:ل\s*)?شخص\s+واحد(?!\p{L})")) return 1; if (Has(q, @"(?<!\p{L})(?:ل\s*)?(?:شخصين|شخصان)(?!\p{L})")) return 2;
        if (Has(q, @"^(?:solo|one|just me|لحالي|لوحدي|شخص واحد)$")) return 1; if (Has(q, @"^(?:two|شخصين|شخصان|اثنين|اثنان)$")) return 2;
        return bare && int.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n is >= 1 and <= 100 ? n : null;
    }
    private const string DeskWord=@"(?:desks?|مكتب(?:ين|ان)?|مكاتب|ديسك(?:ين|ات)?)";
    private const string RoomWord=@"(?:rooms?|غرف(?:ه|ة|تين|تان)?)";
    private static string? SpecificRoom(string q)
    {
        if(Has(q,@"\b(?:meeting|team|conference)\s+rooms?\b|غرف(?:ه|تين|تان)?\s+اجتماع|غرف(?:ه|تين|تان)?\s+للفريق|غرف(?:ه|تين|تان)?\s+تيم"))return "team";
        if(Has(q,@"\bprivate\s+rooms?\b|غرف(?:ه|تين|تان)?\s+خاص(?:ه|تين)?"))return "private";
        return null;
    }
    private static (int Desk,int Private,int Meeting)? ExactCombination(string q)
    {
        const string pattern=@"(?<n>\d{1,2})\s+(?<kind>مكاتب|مكتب|غرف خاصه|غرفه خاصه|غرف اجتماع|غرفه اجتماع|desks?|private rooms?|meeting rooms?)";
        var parts=Regex.Matches(q,pattern,Rx);
        if(parts.Count==0||!Has(q,@"^"+pattern+@"(?:\s*[,،+]\s*"+pattern+@")*$"))return null;
        int desk=0,priv=0,meeting=0;
        foreach(Match m in parts){int n=int.Parse(m.Groups["n"].Value,CultureInfo.InvariantCulture);var k=m.Groups["kind"].Value;if(Has(k,@"مكتب|مكاتب|desk"))desk+=n;else if(Has(k,@"خاصه|private"))priv+=n;else meeting+=n;}
        return (desk,priv,meeting);
    }
    private static string? UnitType(string q)
    {
        if(ExactCombination(q).HasValue)return "exact"; bool desks=Has(q,DeskWord),rooms=Has(q,RoomWord);
        if(desks&&rooms)return "mixed";
        if(desks)return "desk";
        if(rooms)return SpecificRoom(q)??"room";
        if(Has(q,@"^(?:any|any type|whatever fits|اي نوع|اي اشي|لا يهم)$"))return "any";
        return null;
    }
    private static int? CountUnits(string q,bool desks)
    {
        var noun=desks?DeskWord:RoomWord;
        var m=Regex.Match(q,@"(?<![\p{L}\d])(?<n>\d{1,3})\s*"+noun+@"(?![\p{L}\d])",Rx);
        if(m.Success&&int.TryParse(m.Groups["n"].Value,out int n)&&n>0)return n;
        if(Has(q,desks?@"مكتبين|مكتبان|ديسكين":@"غرفتين|غرفتان"))return 2;
        if(Has(q,noun+@"\s*(?:واحد|واحده|وحده)\b"))return 1;
        if(Has(q,@"(?:ثلاثه?|three)\s+"+noun))return 3;
        if(Has(q,@"(?:اربعه?|four)\s+"+noun))return 4;
        if(Has(q,@"(?:خمسه?|five)\s+"+noun))return 5;
        return null;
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
        if(Has(q,ExpertWords+@"|ايفنت|فعاليه|تندر|مناقصه|\bevent\b|\btender\b|فاتوره|فواتير|invoice|تقرير"))return false; if(s.Missing is not ("space" or "type" or "review" or "people")&&Has(q,WorkspaceWords))return false;
        return s.Missing switch
        {
            "city" => MemberCostJourney.FindCity(q) is not null && q.Length <= 65,
            "people" => (People(q,true).HasValue||Has(q,@"^\d{1,6}$")) && q.Length<=60,
            "type" => UnitType(q) is not null && q.Length<=120,
            "date" => MemberPlanChat.MentionedDate(q).HasValue && q.Length<=80,
            "hours" => Daily(q).HasValue || ReadTimes(q,s.Type=="expert").Start.HasValue,
            "alternatives" => (MemberPlanChat.MentionedDate(q).HasValue || UnitType(q)=="any" || Daily(q).HasValue || ReadTimes(q,false).Start.HasValue) && q.Length<=100,
            "mode" => Mode(q) is not null && q.Length<=60,
            "time" => ReadTimes(q,true).Start.HasValue && q.Length<=65,
            "topic" => Topic(q,true) is not null,
            "budget" => NoLimit(q) || Has(q,@"^(?:company budget|ميزانيه الشركه|حسب ميزانيه الشركه)$") || Budget(q,true).HasValue,
            "space" => ExactId(q,s.Type).HasValue,
            "review" => DateCorrection(q)||OptionSelection(s,q).HasValue||Has(q,@"^(?:\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}(?:/\d{4})?|tomorrow|today|بكرا|بكره|غدا|اليوم)$")&&MemberPlanChat.MentionedDate(q).HasValue,
            _ => false
        };
    }
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services,User account,string stamp,
        AssistantRequest request,AssistantActionDraft? draft,bool confirmed,CancellationToken ct)
    {
        if(account.Role!="company")return null;
        bool ar=request.Language=="ar";
        string T(string en,string arabic)=>ar?arabic:en;
        AssistantReply Reply(string message,string kind="clarification")=>new()
        {
            Language=request.Language,Intent=Kind,Kind=kind,Message=message,
            Source=T("NEXUS company booking rules and actual availability","قواعد حجز الشركة والتوفر الفعلي من NEXUS")
        };
        State? previous=null;
        if(draft?.Kind==Kind)try{previous=JsonSerializer.Deserialize<State>(draft.Payload);}catch(JsonException){}
        if(confirmed)
        {
            if(draft?.Ready!=true || previous?.WorkspaceToken is not {Length:>0} token || previous.ReviewedTotal is not decimal total)
                return new(Reply(T("No valid reviewed booking is ready.","لا يوجد حجز جاهز للتأكيد.")));
            var authDb=services.GetRequiredService<NexusDbContext>();
            try
            {
                var company=await services.GetRequiredService<CompanyBookingService>().AccessAsync(account.Id,stamp,ct);
                if(company?.CanBook!=true)return new(Reply(T("An approved company account is required.","يلزم حساب شركة معتمدة.")));
                var quote=services.GetRequiredService<WorkspaceReservationService>().Read(token,account.Id,stamp,"company",company.CompanyId);
                if(quote.Review.Price.Total!=total || previous.Budget.HasValue&&total>previous.Budget.Value)
                    return new(Reply(T("The reviewed total changed. Review again.","تغيّر المبلغ. راجع الحجز من جديد.")));
                await using var tx=await authDb.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
                await authDb.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={account.Id}",ct);
                var impact=await services.GetRequiredService<CompanyBookingService>().BudgetImpactAsync(account.Id,stamp,quote.Request.BookingDate,total,ct);
                if(impact is null||impact.HasLimit&&impact.OverBy>0)
                    return new(Reply(T("The company budget changed; nothing was booked.","تغيّرت ميزانية الشركة؛ لم يتم الحجز.")));
                var booking=await services.GetRequiredService<IBookingWorkflowService>().CreateAsync(account.Id,quote.Request,ct,quote.Review);
                await tx.CommitAsync(ct);
                var receipt=await services.GetRequiredService<CompanyBookingService>().ReceiptAsync(account.Id,stamp,booking.Id,ct);
                if(receipt?.Receipt is null)return new(Reply(T("The booking was submitted but receipt verification was unavailable. Check your bookings; do not repeat.","تم إرسال الحجز لكن تعذر التحقق من الإيصال. راجع حجوزاتك ولا تكرر الطلب.")));
                var done=Reply(T($"Booking B-{booking.Id} was saved. No payment was taken.",$"تم حفظ الحجز B-{booking.Id}. لم يتم الدفع."),"action-result");
                var facts=new List<AssistantFact>{new(T("Status","الحالة"),T(booking.Status,booking.Status=="pending"?"بانتظار الموافقة":booking.Status=="confirmed"?"مؤكد":booking.Status)),new(T("Total","الإجمالي"),booking.TotalFee.ToString("0.00",CultureInfo.InvariantCulture)+" JOD"),new(T("Invoice","الفاتورة"),receipt.InvoiceId.HasValue?$"#{receipt.InvoiceId}":T("Issued after approval","تصدر بعد الموافقة"))};
                done.Cards.Add(new($"B-{booking.Id}",receipt.SpaceName??"",null,new(T("View booking","عرض الحجز"),$"/Companies/Bookings/Details/{booking.Id}?kind=spaces")){Facts=facts});
                return new(done);
            }
            catch(Exception e)when(e is BookingRuleException or ValidationException or DbUpdateConcurrencyException)
            {return new(Reply(T("The review expired or availability, price or eligibility changed. Nothing was booked by this request.","انتهت المراجعة أو تغير التوفر أو السعر أو الأهلية. لم يتم الحجز بهذا الطلب.")));}
            catch(Exception e)when(e is SqlException or DbUpdateException)
            {return new(Reply(T("The result could not be verified. Check your bookings before retrying.","تعذر التحقق من النتيجة. افحص حجوزاتك قبل إعادة المحاولة.")));}
        }
        var q=Clean(request.Prompt);
        bool starts=Matches(request.Prompt);
        if(!starts && (previous is null || !Answers(previous,q)&&!DateCorrection(q)))return null;
        var state=starts?new State("workspace"):previous!;
        if(!starts)q=FieldText(q);
        var missing=state.Missing;
        var unitText=Regex.Replace(q,@"(?:مش|مو|ليس|بدون|not|no)\s+(?:(?:a|an|any|the)\s+)?(?:"+DeskWord+"|"+RoomWord+@")(?!\p{L})","",Rx);
        var type=missing=="alternatives"&&Has(unitText,@"^(?:any type|اي نوع)\s+\d")?"any":UnitType(unitText);
        var deskCount=CountUnits(unitText,true);
        var roomCount=CountUnits(unitText,false); if(type=="mixed"&&deskCount.HasValue&&!roomCount.HasValue&&Has(unitText,@"غرفه(?!\p{L})|\b(?:a |one )room\b"))roomCount=1; if(type=="mixed"&&roomCount.HasValue&&!deskCount.HasValue&&Has(unitText,@"مكتب(?!\p{L})|\b(?:a |one )desk\b"))deskCount=1;
        var date=CorrectedDate(q)??MemberPlanChat.MentionedDate(q);
        var (start,end)=ReadTimes(q,false);
        var budget=Budget(q,missing=="budget");
        var unlimited=NoLimit(q)||Has(q,@"^(?:company budget|ميزانيه الشركه|حسب ميزانيه الشركه)$");
        if(unlimited&&budget.HasValue)state=state with{Budget=null,BudgetGiven=false};
        else if(unlimited)state=state with{Budget=null,BudgetGiven=true};
        else if(budget.HasValue)state=state with{Budget=budget,BudgetGiven=true};
        // New explicit type replaces the prior choice; counts from the old type never leak.
        if(type is not null && type!=state.UnitType)state=state with
        {
            DeskCount=type is "desk" or "mixed"?deskCount:null,
            RoomCount=type is "room" or "mixed" or "team" or "private"?roomCount:null,
            RoomType=type is "mixed"?SpecificRoom(unitText):null,PrivateCount=null,MeetingCount=null
        };
        state=state with{
            City=MemberCostJourney.FindCity(q)?.Name??state.City,
            Date=date??state.Date,TargetId=OptionSelection(state,q)??ExactId(q,"workspace")??state.TargetId,
            People=People(q,missing=="people")??state.People,UnitType=type??state.UnitType,
            DeskCount=deskCount??state.DeskCount,RoomCount=roomCount??state.RoomCount,
            RoomType=type=="mixed"?SpecificRoom(unitText)??state.RoomType:state.RoomType,
            Daily=Daily(q)??(start.HasValue?false:state.Daily),Start=start??state.Start,End=end??state.End
        };
        if(missing=="alternatives")state=state with{Options=null,WorkspaceToken=null,ReviewedTotal=null};
        if(ExactCombination(unitText) is {} exact) state=state with{UnitType="exact",DeskCount=exact.Desk,PrivateCount=exact.Private,MeetingCount=exact.Meeting,RoomCount=null,RoomType=null}; if(state.Daily==true)state=state with{Start=null,End=null};
        AssistantActionResult Ask(string field,string en,string arabic,params string[] suggestions)
        {
            var reply=Reply(T(en,arabic));reply.Suggestions.AddRange(suggestions);
            if(field=="city"){reply.InputKind="select";reply.InputContext="city";reply.InputOptions=JordanGovernorates.All.Select(g=>new AssistantFact(MemberCostJourney.CityLabel(g,ar),MemberCostJourney.CityLabel(g,ar))).ToList();}
            else if(field=="people"){reply.InputKind="people-number";reply.InputContext="1|100";}
            else if(field=="type"){reply.InputKind="team-units";reply.InputOptions=[new(T("Desks","مكاتب"),"desk"),new(T("Private rooms","غرف خاصة"),"private"),new(T("Meeting rooms","غرف اجتماع"),"team"),new(T("Any suitable type","أي نوع مناسب"),"any")];}
            else if(field=="hours"){reply.InputKind="company-hours";}
            else if(field=="budget"){reply.InputKind="company-budget";}
            else if(suggestions.Length>0 && field is ("date")){reply.InputKind="select";reply.InputContext=field;reply.InputOptions=suggestions.Select(v=>new AssistantFact(v,v)).ToList();}
            return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with{Missing=field}),Ready:false));
        }
        var db=services.GetRequiredService<NexusDbContext>();
        var owner=await (from u in db.Users.AsNoTracking()
                         join c in db.Companies.AsNoTracking() on u.CompanyId equals (int?)c.Id
                         where u.Id==account.Id&&u.Role=="company"&&u.Status=="active"&&u.SecurityStamp==stamp&&c.Status=="approved"
                         select new{c.Id,c.Name,c.MonthlyBudget}).SingleOrDefaultAsync(ct);
        if(owner is null)return new(Reply(T("An active approved company account is required to prepare a team booking.","لازم تكون الشركة معتمدة والحساب نشط لتجهيز حجز الفريق.")));
        if(await PlatformAvailability.ReservationsPausedAsync(db,ct))
            return new(Reply(T("New reservations are paused. No request was created.","الحجوزات الجديدة متوقفة حالياً. لم يتم إنشاء طلب.")));
        var directory=services.GetRequiredService<WorkspaceDirectoryService>();
        var known=await directory.Active.OrderBy(s=>s.Id).Take(201).Select(s=>new SpaceTarget(s.Id,s.Name,s.City)).ToListAsync(ct);
        var named=known.Where(s=>NameMentioned(q,s.Name)).ToArray();
        if(named.Length>1)return Ask("space","More than one workspace matches. Send its numeric ID (#id).","تطابق أكثر من اسم مساحة، حددي رقم المساحة.",named.Select(s=>"#"+s.Id).ToArray());
        if(named.Length==1)state=state with{TargetId=named[0].Id,City=named[0].City};
        if(named.Length==0&&!state.TargetId.HasValue&&Has(q,@"(?:named|called|اسمها|اسم المساحه)\s+"))
            return Ask("space","I could not verify that workspace name. Send its numeric ID.","لم أتمكن من مطابقة اسم المساحة، أرسلي رقمها.");
        if(state.TargetId is int targetId)
        {
            var target=await directory.Active.Where(s=>s.Id==targetId).Select(s=>new SpaceTarget(s.Id,s.Name,s.City)).SingleOrDefaultAsync(ct);
            if(target is null)return Ask("space","That workspace isn't published. Choose a published workspace ID.","المساحة غير منشورة. اختاري رقم مساحة منشورة.");
            if(state.City is not null&&!state.City.Equals(target.City,StringComparison.OrdinalIgnoreCase))
                return Ask("city","The selected workspace is in another city. Specify its actual city or start a new request.","المساحة المختارة بمحافظة مختلفة. حددي محافظتها الفعلية أو ابدئي طلباً جديداً.");
            state=state with{City=target.City};
        }
        if(state.City is null)return Ask("city","Which governorate should I check for the team?","بأي محافظة بدك حجز الفريق؟",T("Irbid","إربد"),T("Amman","عمان"),T("Ajloun","عجلون"));
        if(!state.People.HasValue)return Ask("people","Enter the number of team members (1–100).","اكتب عدد أفراد الفريق (1–100).");
        if(state.UnitType is null)return Ask("type","Select the unit types and quantities you need, or any suitable combination.","اختار نوع الوحدات وعدد كل نوع، أو خلّي النظام يقترح الأنسب.");
        if(state.DeskCount.GetValueOrDefault()+state.RoomCount.GetValueOrDefault()+state.PrivateCount.GetValueOrDefault()+state.MeetingCount.GetValueOrDefault()>20 || state.UnitType=="exact" && state.DeskCount.GetValueOrDefault()+state.PrivateCount.GetValueOrDefault()+state.MeetingCount.GetValueOrDefault()==0)
            return Ask("type","The platform allows up to 20 units per booking. Choose a smaller combination.","الحجز الواحد يسمح بـ20 وحدة كحد أقصى. حددي عدد وحدات أقل.");
        var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        var rules=await WorkspaceBookingRules.RatesAsync(db,ct);
        if(!state.Date.HasValue||state.Date<today||state.Date>today.AddDays(rules.AdvanceDays))
            {
            var ask=Ask("date","Choose the booking date on the calendar.","اختار تاريخ الحجز من التقويم.");
            ask.Reply.InputKind="expert-date";ask.Reply.InputContext=today.ToString("yyyy-MM-dd")+"|"+today.AddDays(rules.AdvanceDays).ToString("yyyy-MM-dd");return ask;
        }
        if(!state.Daily.HasValue||state.Daily==false&&(!state.Start.HasValue||!state.End.HasValue||state.Start>=state.End))
            return Ask("hours","Choose a full day or your preferred start and end. Workspace hours and availability are checked next.","اختار يوم كامل أو وقت البداية والنهاية. بعدها بنتحقق من ساعات المساحات وتوفرها.");
        // No mandatory budget question.
        var companyPages=services.GetRequiredService<CompanyBookingService>();
        var reservation=services.GetRequiredService<WorkspaceReservationService>();
        var candidates=state.TargetId is int selectedId?directory.Active.Where(s=>s.Id==selectedId):directory.Active.Where(s=>s.City==state.City);
        var ids=await candidates.OrderBy(s=>s.DailyPrice).ThenBy(s=>s.Id).Take(40).Select(s=>s.Id).ToListAsync(ct);
        var results=new List<(WorkspaceReviewPage Review,WorkspaceSelection Selection,CompanyBudgetImpact Impact,WorkspaceUnit[] Units)>();
        decimal? cheapest=null;
        int countMatches=0;
        foreach(var id in ids)
        {
            var schedule=new WorkspaceSchedule{Date=state.Date,DurationType=state.Daily==true?"daily":"hourly",StartTime=state.Start,EndTime=state.End};
            var workspace=await directory.DetailsAsync(id,schedule,ct);
            if(workspace?.ScheduleValid!=true)continue;
            var units=state.UnitType=="exact"?BestExactUnits(workspace.Units,state.People!.Value,state.DeskCount??0,state.PrivateCount??0,state.MeetingCount??0):BestUnits(workspace.Units,state.People!.Value,state.UnitType!,state.DeskCount,state.RoomCount,state.RoomType);
            if(units.Length==0)continue;
            var selection=new WorkspaceSelection{SpaceId=id,BookingDate=state.Date!.Value,DurationType=schedule.DurationType,
                StartTime=schedule.StartTime,EndTime=schedule.EndTime,People=state.People.Value,UnitIds=units.Select(u=>u.Id).ToList()};
            try
            {
                var review=await reservation.ReviewAsync(account.Id,stamp,selection,ct,"company",owner.Id);
                var impact=await companyPages.BudgetImpactAsync(account.Id,stamp,selection.BookingDate,review.Price.Total,ct);
                if(impact is null)continue;countMatches++;
                cheapest=!cheapest.HasValue||review.Price.Total<cheapest.Value?review.Price.Total:cheapest;
                if(state.Budget.HasValue&&review.Price.Total>state.Budget.Value||impact.HasLimit&&impact.OverBy>0)continue;
                results.Add((review,selection,impact,units));
            }
            catch(Exception e)when(e is BookingRuleException or ValidationException){ /* The existing review declined the candidate; no fabricated availability. */ }
        }
        var reply=Reply("","booking-preview");var presented=new List<int>();string? reviewedToken=null; decimal? reviewedTotal=null;
        string Money(decimal n)=>n.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
        foreach(var result in results.OrderBy(x=>x.Review.Price.Total).ThenBy(x=>x.Selection.SpaceId).Take(3))
        {
            var(review,selection,impact,units)=result;
            presented.Add(selection.SpaceId);reviewedToken=review.Token;reviewedTotal=review.Price.Total;
            // Existing GET recognizes only one unitId; list the remaining verified names for manual selection.
            var link=QueryHelpers.AddQueryString("/Companies/Booking",new Dictionary<string,string?>
            {
                ["space"]=selection.SpaceId.ToString(CultureInfo.InvariantCulture),["date"]=selection.BookingDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
                ["durationType"]=selection.DurationType,["startTime"]=selection.StartTime?.ToString("HH:mm"),["endTime"]=selection.EndTime?.ToString("HH:mm"),
                ["unitId"]=selection.UnitIds[0].ToString(CultureInfo.InvariantCulture),["people"]=selection.People.ToString(CultureInfo.InvariantCulture)
            })+"#availability";
            var when=selection.DurationType=="daily"?T("Full day","يوم كامل"):$"{selection.StartTime:HH:mm}-{selection.EndTime:HH:mm}";
            var unitList=string.Join(", ",units.Select(u=>$"{u.Name??u.Code} ({u.Capacity})"));
            var detail=$"{review.Location}\n{selection.BookingDate:yyyy-MM-dd} · {when} · {selection.People} "+T("people","أشخاص")+"\n"
                +T("Units: ","الوحدات: ")+unitList+"\n"+T("Total capacity: ","السعة الإجمالية: ")+units.Sum(u=>u.Capacity)+"\n"
                +T("Service fee: ","رسوم المنصة: ")+Money(review.Price.Service);

            reply.Cards.Add(new(review.Name,review.Location,Money(review.Price.Total),new(T("Open company booking","فتح حجز الشركة"),link)){Facts=[
                new(T("Date","التاريخ"),selection.BookingDate.ToString("dd/MM/yyyy")),new(T("Time","الوقت"),when),
                new(T("People","عدد الأشخاص"),selection.People.ToString()),new(T("Units","الوحدات"),unitList),
                new(T("Capacity","السعة"),units.Sum(u=>u.Capacity).ToString()),new(T("Service fee","رسوم الخدمة"),Money(review.Price.Service)),

                new(T("Approval","الموافقة"),review.Instant?T("Instant, invoice issued","فورية، تصدر فاتورة"):T("Owner review, invoice after approval","مراجعة صاحب المساحة ثم الفاتورة"))]});
        }
        if(presented.Count==1 && reviewedToken is not null && reviewedTotal.HasValue)
        {
            reply.Message=T("Review the exact team reservation. Confirm action sends the reservation; invoice follows the existing approval rules. Nothing has been booked or paid yet.","راجعي تفاصيل حجز الفريق، ثم أكدي الإجراء لإرسال الحجز. الفاتورة حسب شروط الموافقة الحالية، لسه ما انحجز ولا اندفع شيء.");
            return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with{Missing="review",TargetId=presented[0],WorkspaceToken=reviewedToken,ReviewedTotal=reviewedTotal}),Ready:true));
        }
        if(presented.Count>1)
        {
            reply.InputKind="select";reply.InputContext="workspace";
            reply.InputOptions=presented.Select((id,index)=>new AssistantFact(reply.Cards[index].Title+" · "+reply.Cards[index].Value,"#"+id)).ToList();
            reply.Message=T("Choose a verified workspace to review the exact team reservation before confirmation. Nothing is booked or paid.","اختاري مساحة من الخيارات المتاحة لمراجعة حجز الفريق قبل التأكيد. لم يتم الحجز أو الدفع.");
            return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with{Missing="review",Options=presented.ToArray()}),Ready:false));
        }
        reply.Message=reply.Cards.Count>0
            ? T("I verified the team capacity, exact schedule, available units and total including the configured service fee (without optional paid extras), and checked the company's monthly budget. Open the existing booking form to review the listed units; multi-unit options require manually selecting the additional units. Nothing is reserved or paid.",
                "تحققت من سعة الفريق والموعد والوحدات المتاحة والإجمالي شاملاً رسوم المنصة المحددة (دون الإضافات المدفوعة الاختيارية)، ومن ميزانية الشركة الشهرية. افتحي نموذج الحجز لمراجعة الوحدات المذكورة؛ إذا اخترنا أكثر من وحدة، اختاري الوحدات الإضافية يدوياً. لم يتم الحجز أو الدفع.")
            : countMatches>0
                ? T($"Available combinations were found, but none fits the entered limit and company monthly budget. Lowest verified quote: {Money(cheapest!.Value)}. Nothing was booked.",
                    $"وجدت وحدات متاحة لكن لم أجد خياراً ضمن ميزانية الطلب وميزانية الشركة الشهرية. أقل عرض متحقق منه: {Money(cheapest!.Value)}. لم يتم الحجز.")
                : T("I could not verify a sufficient available combination for these exact requirements in the checked workspaces. Change the date, capacity or unit type. Nothing was booked.",
                    "لم أجد في المساحات التي فحصتها وحدات متاحة تكفي الشروط بالموعد المحدد. غيّري التاريخ أو السعة أو نوع الوحدات. لم يتم الحجز.");
        if(reply.Cards.Count==0)
        {
            var alternatives=new List<(WorkspaceReviewPage Review,WorkspaceSelection Selection,WorkspaceUnit[] Units,string Choice,string Reason)>();
            async Task AddAlternative(DateOnly day,bool any,string choice,string reason,TimeOnly? altStart=null,TimeOnly? altEnd=null)
            {
                if(alternatives.Count>=3)return;
                var schedule=new WorkspaceSchedule{Date=day,DurationType=altStart.HasValue?"hourly":state.Daily==true?"daily":"hourly",StartTime=altStart??state.Start,EndTime=altEnd??state.End};
                foreach(var id in ids)
                {
                    ct.ThrowIfCancellationRequested();
                    var workspace=await directory.DetailsAsync(id,schedule,ct);
                    if(workspace?.ScheduleValid!=true)continue;
                    var group=any?BestUnits(workspace.Units,state.People!.Value,"any",null,null,null):
                        state.UnitType=="exact"?BestExactUnits(workspace.Units,state.People!.Value,state.DeskCount??0,state.PrivateCount??0,state.MeetingCount??0):
                        BestUnits(workspace.Units,state.People!.Value,state.UnitType!,state.DeskCount,state.RoomCount,state.RoomType);
                    if(group.Length==0)continue;
                    var selection=new WorkspaceSelection{SpaceId=id,BookingDate=day,DurationType=schedule.DurationType,StartTime=schedule.StartTime,EndTime=schedule.EndTime,People=state.People.Value,UnitIds=group.Select(u=>u.Id).ToList()};
                    try{
                        var review=await reservation.ReviewAsync(account.Id,stamp,selection,ct,"company",owner.Id);
                        var impact=await companyPages.BudgetImpactAsync(account.Id,stamp,day,review.Price.Total,ct);
                        if(impact is null||impact.HasLimit&&impact.OverBy>0||state.Budget.HasValue&&review.Price.Total>state.Budget.Value)continue;
                        alternatives.Add((review,selection,group,choice,reason));return;
                    }catch(Exception e)when(e is BookingRuleException or ValidationException){}
                }
            }
            if(state.UnitType!="any")await AddAlternative(state.Date!.Value,true,T("Any","أي نوع"),T("Same date, different unit combination","نفس التاريخ، وحدات مختلفة"));
            for(var delta=1;delta<=7&&alternatives.Count<3;delta++)
            {
                var day=state.Date!.Value.AddDays(delta);
                if(day>today.AddDays(rules.AdvanceDays))break;
                await AddAlternative(day,false,day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),T("Same units, different date","نفس الوحدات، بتاريخ آخر"));
                if(alternatives.Count<3&&state.UnitType!="any"&&!alternatives.Any(x=>x.Selection.BookingDate==day))await AddAlternative(day,true,T("Any type ","أي نوع ")+day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),T("Different units and date","وحدات وتاريخ مختلفان"));
            }
            if(alternatives.Count<3)
            {
                // If the whole day is not possible, check shorter real windows; for hourly requests preserve duration.
                var duration=state.Daily==true?TimeSpan.FromHours(2):state.End!.Value-state.Start!.Value;
                foreach(var startHour in new[]{9,12,15,18,10,14,8,16}){
                    if(alternatives.Count>=3)break;
                    var st=new TimeOnly(startHour,0);if(st.ToTimeSpan()+duration>=TimeSpan.FromDays(1))continue;
                    var et=st.Add(duration);if(state.Daily==false&&st==state.Start&&et==state.End)continue;
                    var time=$"{st:HH:mm}-{et:HH:mm}";
                    var n=alternatives.Count;
                    await AddAlternative(state.Date!.Value,false,time,T("Same units, different hours","نفس الوحدات، وقت مختلف"),st,et);
                    if(alternatives.Count==n&&state.UnitType!="any")await AddAlternative(state.Date!.Value,true,T("Any type ","أي نوع ")+time,T("Different units and hours","وحدات ووقت مختلفان"),st,et);
                }
            }
            if(alternatives.Count>0)
            {
                reply.Kind="clarification";
                reply.Message=T("No exact match. I checked these available alternatives for the same team size. Choose one to review it; nothing is booked.","ما لقيت تطابق كامل. هاي بدائل تحققت من توفرها لنفس عدد الأشخاص. اختار الأنسب لمراجعته؛ ما انحجز شيء.");
                reply.InputKind="select";reply.InputContext="alternatives";
                foreach(var alt in alternatives)
                {
                    var when=alt.Selection.DurationType=="daily"?T("Full day","يوم كامل"):$"{alt.Selection.StartTime:HH:mm}-{alt.Selection.EndTime:HH:mm}";
                    var names=string.Join(", ",alt.Units.Select(u=>$"{u.Name??u.Code} ({u.Capacity})"));
                    reply.Cards.Add(new(alt.Review.Name,alt.Reason,Money(alt.Review.Price.Total),null){Facts=[new(T("Date","التاريخ"),alt.Selection.BookingDate.ToString("dd/MM/yyyy")),new(T("Time","الوقت"),when),new(T("Units","الوحدات"),names),new(T("Capacity","السعة"),alt.Units.Sum(u=>u.Capacity).ToString())]});
                }
                reply.InputOptions=alternatives.Select(a=>new AssistantFact(a.Selection.BookingDate.ToString("dd/MM/yyyy")+" · "+(a.Selection.DurationType=="daily"?T("Full day","يوم كامل"):$"{a.Selection.StartTime:HH:mm}-{a.Selection.EndTime:HH:mm}")+" · "+a.Reason+" · "+Money(a.Review.Price.Total),a.Choice)).ToList();
                return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with{Missing="alternatives",Options=null,WorkspaceToken=null,ReviewedTotal=null}),Ready:false));
            }
            reply.Message+="\n"+T("I also checked up to seven days and different suitable units where possible, but found no verified match. Choose another date or unit type.","شيّكت كمان الأيام السبعة القادمة وترتيب وحدات مختلف إذا أمكن، وما لقيت خيار متاح. اختار تاريخ أو نوع وحدات مختلف.");
            reply.InputKind="expert-date";reply.InputContext=today.ToString("yyyy-MM-dd")+"|"+today.AddDays(rules.AdvanceDays).ToString("yyyy-MM-dd");
            return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with{Missing="alternatives",Options=null,WorkspaceToken=null,ReviewedTotal=null}),Ready:false));
        }
        return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(state with{Missing="review",Options=presented.ToArray()}),Ready:false));
    }

    // Capacity-bounded knapsack, using the actual visible available units. No synthetic inventory;
    // at most 20 distinct units. The selected set is always passed through the real review service.
    private sealed record UnitSet(decimal Cost,WorkspaceUnit[] Units);
    private static WorkspaceUnit[] BestExactUnits(IReadOnlyList<WorkspaceUnit> all,int people,int desks,int privateRooms,int meetingRooms)
    {
        if(people is <1 or >100||desks<0||privateRooms<0||meetingRooms<0||desks+privateRooms+meetingRooms is <1 or >20)return [];
        var combined=new Dictionary<int,UnitSet>{{0,new(0,[])}};
        foreach(var (type,count) in new[]{("desk",desks),("private",privateRooms),("team",meetingRooms)})
        {
            if(count==0)continue;
            var pool=all.Where(u=>u.Available&&u.Capacity>0&&u.Type==type).GroupBy(u=>u.Capacity).SelectMany(g=>g.OrderBy(u=>u.Price).ThenBy(u=>u.Id).Take(count)).ToArray();
            var best=new Dictionary<(int Count,int Cap),UnitSet>{{(0,0),new(0,[])}};
            foreach(var unit in pool)foreach(var entry in best.ToArray()){
                if(entry.Key.Count>=count)continue;
                var next=(entry.Key.Count+1,Math.Min(people,entry.Key.Cap+unit.Capacity));var cost=entry.Value.Cost+unit.Price;
                if(!best.TryGetValue(next,out var old)||cost<old.Cost)best[next]=new(cost,[..entry.Value.Units,unit]);
            }
            var exact=best.Where(x=>x.Key.Count==count).ToArray();
            if(exact.Length==0)return [];
            var merged=new Dictionary<int,UnitSet>();
            foreach(var left in combined)foreach(var right in exact){
                var cap=Math.Min(people,left.Key+right.Key.Cap);var cost=left.Value.Cost+right.Value.Cost;
                if(!merged.TryGetValue(cap,out var old)||cost<old.Cost)merged[cap]=new(cost,[..left.Value.Units,..right.Value.Units]);
            }
            combined=merged;
        }
        return combined.TryGetValue(people,out var result)?result.Units:[];
    }
    internal static WorkspaceUnit[] BestUnits(IReadOnlyList<WorkspaceUnit> all,int people,string type,int? deskCount,int? roomCount,string? roomType)
    {
        if(people<1||people>100||deskCount<0||roomCount<0||deskCount.GetValueOrDefault()+roomCount.GetValueOrDefault()>20)return [];
        var pool=all.Where(u=>u.Available&&u.Capacity>0&&
            (type=="any"||type=="mixed"&&(u.Type=="desk"||roomType is null||u.Type==roomType)||type=="room"&&u.Type!="desk"||u.Type==type)).GroupBy(u=>new{u.Type,u.Capacity}).SelectMany(g=>g.OrderBy(u=>u.Price).ThenBy(u=>u.Id).Take(20)).OrderBy(u=>u.Price).ThenBy(u=>u.Id).Take(200).ToArray();
        // All states cap capacity at the requested headcount; desk/room counts only matter where explicitly constrained.
        bool trackCounts=type=="mixed"||deskCount.HasValue||roomCount.HasValue;
        var best=new Dictionary<(int Count,int Desks,int Capacity),UnitSet>{{(0,0,0),new(0,[])}};
        foreach(var unit in pool)
        {
            foreach(var entry in best.ToArray())
            {
                var(k,path)=entry;
                if(k.Count>=20||k.Capacity>=people&&(!deskCount.HasValue||k.Desks==deskCount.Value)&&(!roomCount.HasValue||k.Count-k.Desks==roomCount.Value)&&(type!="mixed"||k.Desks>0&&k.Count-k.Desks>0))continue;
                var dc=k.Desks+(trackCounts&&unit.Type=="desk"?1:0);var count=k.Count+1;
                if(trackCounts&&(deskCount.HasValue&&dc>deskCount.Value||roomCount.HasValue&&count-dc>roomCount.Value))continue;
                var next=(count,dc,Math.Min(people,k.Capacity+unit.Capacity));decimal total=path.Cost+unit.Price;
                if(!best.TryGetValue(next,out var old)||total<old.Cost)
                    best[next]=new(total,[..path.Units,unit]);
            }
        }
        return best.Where(x=>x.Key.Count>0&&x.Key.Capacity>=people&&
              (!deskCount.HasValue||x.Key.Desks==deskCount.Value)&&
              (!roomCount.HasValue||x.Key.Count-x.Key.Desks==roomCount.Value)&&
              (type!="mixed"||x.Key.Desks>0&&x.Key.Count-x.Key.Desks>0))
            .OrderBy(x=>x.Value.Cost).ThenBy(x=>x.Key.Count).Select(x=>x.Value.Units).FirstOrDefault()??[];
    }
}