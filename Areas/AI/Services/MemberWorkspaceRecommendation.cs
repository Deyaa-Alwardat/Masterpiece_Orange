using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// SQL-backed public recommendation. No bookings, no payment and no claim of availability without
// the same date/time validation and availability query used by the normal workspace details page.
internal static class MemberWorkspaceRecommendation
{
    private const string Places = @"مساح[هةات]+|مكاتب|مكتب|غرف[هة]|غرف|سبيس|ديسك|ميتنج\s*روم|برايفت\s*روم|كوفوركنج|coworking|workspace|co.?work|meeting room|private room|\broom\b|\bdesk\b";
    private const string Expert = @"خبير|خبراء|استشار[هة]|اكسبيرت|اكسبريت|اكسبرت|اكس\s*بيرت|expert|consultation";
    private const string Find = @"رشح|اقترح|ابحث|دور|لقي|بدي|اريد|بدنا|وين|افضل|انسب|ارخص|اقل سعر|شو في|ايش في|(?<!\p{L})في+[ه]?(?!\p{L})|recommend|suggest|find|looking for|need|best|which|cheapest";
    private const string BudgetWords = @"ميزاني|ميزانيت|بميزاني|معي|بحدود|بسعر|ضمن|باقل من|اقل من|بحد اقصى|حد اقصى|ما يتجاوز|ما يزيد|budget|under|up to|at most|maximum|within|afford";
    private const string Currency = @"دينار[ا]?|دنانير|[دج]\s*[.\-]?\s*[دج]|jod|jd";
    private const string Amount = @"(?<![\d.-])(?<n>-?\d{1,6}(?:\.\d{1,2})?)(?![\d:/.])";
    private const string DatePattern = @"\b\d{4}-\d{2}-\d{2}\b|(?<![\d/])\d{1,2}/\d{1,2}(?:/\d{4})?(?![\d/])|بكرا|بكره|غدا|بعدين بكرا|بعد بكرا|اليوم|today|tomorrow";
    private const string TimeRange = @"(?<!\d)(?<start>\d{1,2}:\d{2})\s*(?:-|–|—|الى|لغاية|حتى|ل|to|until)\s*(?<end>\d{1,2}:\d{2})(?!\d)";
    private static string Clean(string text) => Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('ة','ه').Replace('ى','ي').Replace('٫','.').Replace("٬",""),
        @"[٠-٩۰-۹]",m=>((char)('0'+CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]))).ToString());
    private static bool H(string q,string p)=>Regex.IsMatch(q,p,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static string Money(decimal amount)=>amount.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
    private static bool Fresh(string q)=>(H(q,Places)&&H(q,Find+"|"+BudgetWords)||H(q,@"اشتغل|ادرس|مكان.{0,20}(?:شغل|دراس|عمل|ادرس|اشتغل)|need somewhere to work|place to work")&&H(q,Find)&&(MemberCostJourney.FindCity(q) is not null||H(q,DatePattern)||H(q,BudgetWords)))&&!H(q,Expert)&&
        !H(q,@"الغ|الغي|الغاء|احجز|حجزلي|كنسل|غير حجزي|حجوزاتي|المفضله|احفظ|ادفع|book for me|cancel|refund|save to|my bookings|payment status|how much did i pay");
    private static bool Ordinal(string q)=>H(q,@"(?<![\p{L}])(?:الاول[ي]?|الثاني[ه]?|الثالث[ه]?|اول واحد[ه]?|first|second|third)(?![\p{L}])");
    private static bool AskingAvailability(string q)=>H(q,@"متاح[ه]?|متوفر[ه]?|availability|available|free slot");
    private static bool Follow(string q) => q.Length<=140 && !H(q,Expert+"|الغ|احجز|حجوزاتي|ادفع|المفضله|cancel|refund|my booking|payment|book for me|create a plan|اعمل.*خطه")
        && (H(q,@"^\s*"+Amount+@"(?:\s*(?:"+Currency+@"))?[\s.!؟?]*$")||H(q,BudgetWords)||H(q,@"(?:خلينا|خليها|خلي الميزانيه|نزلها|زيدها)\s*-?\d")||H(q,DatePattern)||H(q,TimeRange)||Ordinal(q)||AskingAvailability(q)
            ||H(q,@"كم السعر|سعرها|السعر كم|كم تكلف|كم بتكلف|كم كلفه|كم حقها|كم بتطلع|cost|price|^(?:مساحه|workspace)\s+.+$")
            || MemberCostJourney.FindCity(q) is not null && !H(q,@"كيف|ليش|why|how|explain")
            || H(q,@"^(?:مكتب|غرفه|غرفه اجتماع|غرفه خاصه|desk|meeting room|private room|full day|يوم كامل|ساعتين|ساعة|ساعه|hourly|\d+ ساعت?|\d+ hours?)$"));
    internal static bool Matches(AssistantRequest request)
    {
        var q=Clean(request.Prompt);
        return Fresh(q) || request.PreviousIntent=="member_workspace_search"&&Follow(q);
    }
    internal static bool MentionsBudget(string text)=>H(Clean(text),BudgetWords);
    internal static decimal? Budget(string text,bool numericReply=false)=>ReadBudget(Clean(text),numericReply);
    private static decimal? ReadBudget(string q,bool numericReply)
    {
        var m=Regex.Match(q,@"(?:"+BudgetWords+@"|خلينا|خليها|خلي الميزانيه|نزلها|زيدها)[^\d:/.-]{0,22}"+Amount,RegexOptions.IgnoreCase);
        if(!m.Success)m=Regex.Match(q,Amount+@"\s*(?:"+Currency+@")(?!\p{L})",RegexOptions.IgnoreCase);
        if(!m.Success&&numericReply)m=Regex.Match(q,@"^\s*"+Amount+@"\s*[.!؟?]*$");
        return m.Success && decimal.TryParse(m.Groups["n"].Value,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n)?n:null;
    }
    private static DateOnly? ReadDate(string q,DateOnly today,out bool invalid)
    {
        invalid=false;
        var iso=Regex.Match(q,@"\b\d{4}-\d{2}-\d{2}\b");
        if(iso.Success){ if(DateOnly.TryParseExact(iso.Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))return date;invalid=true;return null;}
        var slash=Regex.Match(q,@"(?<![\d/])(?<d>\d{1,2})/(?<m>\d{1,2})(?:/(?<y>\d{4}))?(?![\d/])");
        if(slash.Success)
        {
            var day=int.Parse(slash.Groups["d"].Value);var month=int.Parse(slash.Groups["m"].Value);var year=slash.Groups["y"].Success?int.Parse(slash.Groups["y"].Value):today.Year;
            if(year>=1&&month is >=1 and <=12&&day>=1&&day<=DateTime.DaysInMonth(year,month))return new(year,month,day);
            invalid=true;return null;
        }
        if(H(q,@"بعد\s+بكر[اه]|day after tomorrow"))return today.AddDays(2);
        if(H(q,@"بكر[اه]|غدا|\btomorrow\b"))return today.AddDays(1);
        if(H(q,@"اليوم|\btoday\b"))return today;
        return null;
    }
    private static string? UnitKind(string q)=>H(q,@"اجتماع|ميتنج|meeting room|team room")?"team":
        H(q,@"خاص[ه]?|برايفت|private(?: room)?")?"private":H(q,@"غرف[هة]|\broom\b")?"rooms":
        H(q,@"مكتب|مكاتب|ديسك|\bdesk\b")?"desk":null;
    private static bool Fits(string? type,string unitType)=>type is null || type=="rooms"&&unitType is ("team" or "private") || type==unitType;
    private static string UnitLabel(string type,bool ar)=>type switch {"desk"=>ar?"مكتب":"Desk","team"=>ar?"غرفة اجتماع":"Meeting room","private"=>ar?"غرفة خاصة":"Private room",_=>ar?"وحدة عمل":"Workspace unit"};
    private sealed record Candidate(Space Space,int UnitId,string UnitName,string Type,int Capacity,decimal Base,decimal Fee,decimal Total);
    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db,AssistantRequest request,CancellationToken ct)
    {
        var ar=request.Language=="ar";string T(string en,string ara)=>ar?ara:en;
        var reply=new AssistantReply{Intent="member_workspace_search",Kind="recommendations",Title=T("Workspace recommendations","ترشيحات مساحات العمل"),Source=T("Published NEXUS directory and pricing","المساحات والأسعار المنشورة في NEXUS")};
        AssistantReply Ask(string en,string ara,params string[] suggestions){reply.Kind="clarification";reply.Message=T(en,ara);reply.Suggestions=suggestions.ToList();return reply;}
        AssistantReply AskHours(string en,string ara,bool fullDay){var r=Ask(en,ara);r.InputKind=fullDay?"company-hours":"workspace-hours";return r;}
        var latest=Clean(request.Prompt);
        if(request.PreviousIntent=="member_workspace_search"&&Ordinal(latest)&&!Fresh(latest))
            return Ask("Which workspace? Type its exact name with the word workspace so I don't guess from a previous list.",
                "أي مساحة قصدك؟ اكتب كلمة مساحة واسمها بالضبط عشان ما أخمن ترتيب النتائج السابقة.");
        // Only reuse the current recommendation thread. Never carry city or budget from unrelated topics.
        var parts=new List<string>{latest};
        if(request.PreviousIntent=="member_workspace_search"&&!Fresh(latest))
        {
            foreach(var prior in request.PreviousQuestions.Reverse())
            {
                var clean=Clean(prior);parts.Add(clean);
                if(Fresh(clean))break;
            }
        }
        JordanGovernorate[] CitiesIn(string text)=>JordanGovernorates.All.Where(g=>g.Cities.Append(g.Key).Any(alias=>H(text,@"(?<![\p{L}\d])"+(H(alias,@"[\u0600-\u06ff]")?@"[بفل]?":"")+Regex.Escape(Clean(alias))+@"(?![\p{L}\d])"))).ToArray();
        var mentionedCities=CitiesIn(latest);
        JordanGovernorate? correctedCity=null;
        if(mentionedCities.Length>1)
        {
            var correction=Regex.Match(latest,@"(?:قصدي|خليها|يعني)\s+(?<city>.+?)(?:\s+(?:مش|مو|وليس|not)\s+.*|$)");
            if(correction.Success&&CitiesIn(correction.Groups["city"].Value) is {Length:1} choices)correctedCity=choices[0];
            if(correctedCity is null)return Ask("Which one city should I search?","ذكرت أكثر من محافظة، أي وحدة بدك أبحث فيها؟",mentionedCities.Select(c=>MemberCostJourney.CityLabel(c,ar)).ToArray());
        }
        var city=correctedCity??parts.Select(MemberCostJourney.FindCity).FirstOrDefault(x=>x is not null);
        var noBudget=H(latest,@"بدون ميزانيه|بدون حد|اي سعر|ما عندي ميزانيه محدده|ما حددت ميزانيه|no budget limit|any price");
        var budget=noBudget?null:parts.Select((q,i)=>ReadBudget(q,!Fresh(q))).FirstOrDefault(x=>x.HasValue);
        if(city is null)return Ask("Which city or governorate should I search?","بأي محافظة بدك أدور على مساحة؟",T("Irbid","إربد"),T("Amman","عمّان"),T("Ajloun","عجلون"));
        if(!noBudget&&H(string.Join(" ",parts),BudgetWords+"|دينار|دنانير|\\bjod\\b|\\bjd\\b")&&!budget.HasValue)
            return Ask("What's your maximum total budget in JOD?","كم الحد الأعلى لميزانيتك بالدينار؟", "10 JOD","20 JOD","50 JOD");
        if(budget is <=0 or >100000m)return Ask("Enter a positive budget up to 100,000 JOD.","أدخل ميزانية أكبر من صفر وحتى 100,000 دينار.");
        var rates=await WorkspaceBookingRules.RatesAsync(db,ct);
        var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        DateOnly? date=null;
        foreach(var part in parts)
        {
            var found=ReadDate(part,today,out var invalid);
            if(invalid)return Ask("That date isn't valid. Use DD/MM/YYYY.","التاريخ غير صالح، اكتب يوم/شهر/سنة.");
            if(found.HasValue){date=found;break;}
        }
        if(date.HasValue&&(date.Value<today||date.Value>today.AddDays(rates.AdvanceDays)))
            return Ask($"Choose a future date within the {rates.AdvanceDays}-day booking window.",$"اختار تاريخًا قادمًا ضمن مدة الحجز المسموحة ({rates.AdvanceDays} يومًا).");
        if(!date.HasValue&&AskingAvailability(latest))return Ask("Which date should I check for availability?","على أي تاريخ بدك أتحقق من التوفر؟",T("Tomorrow","بكرا"));
        // A new full-day request replaces earlier hours, and a new exact range replaces an earlier full-day selection.
        var scheduleParts=new List<string>();
        foreach(var part in parts){scheduleParts.Add(part);if(H(part,@"يوم كامل|ليوم|full day|all day|daily|per day")||H(part,TimeRange))break;}
        TimeOnly? start=null,end=null;
        var range=scheduleParts.Select(x=>Regex.Match(x,TimeRange)).FirstOrDefault(x=>x.Success);
        if(range is not null)
        {
            if(!TimeOnly.TryParseExact(range.Groups["start"].Value,["H:mm","HH:mm"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var st) ||
                !TimeOnly.TryParseExact(range.Groups["end"].Value,["H:mm","HH:mm"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var et) || st>=et || st.Minute%30!=0 || et.Minute%30!=0)
                return AskHours("Choose start and end in 30-minute steps on the same day.","اختار وقت بداية ونهاية بنفس اليوم ضمن فواصل نصف ساعة.",false);
            start=st;end=et;
        }
        else if(scheduleParts.Any(q=>H(q,@"\d{1,2}:\d{2}|الساعه\s+\d|\bat\s+\d")))
            return AskHours("Choose the full time range.","حدد وقت البداية والنهاية.",false);
        var duration=scheduleParts.Select(x=>Regex.Match(x,@"(?<n>\d{1,2}(?:\.\d)?)\s*(?:ساع[ها][تايه]*|hours?)")).FirstOrDefault(x=>x.Success);
        var daily=scheduleParts.Any(q=>H(q,@"يوم كامل|ليوم|full day|all day|daily|per day")) && !start.HasValue;
        var hourly=!daily&&(start.HasValue||duration is not null||scheduleParts.Any(q=>H(q,@"ساعتين|ساعه|بالساعه|hourly|per hour|two hours|one hour")));
        decimal hours=1;
        if(hourly)
        {
            if(start.HasValue)hours=(decimal)(end!.Value-start.Value).TotalHours;
            else if(duration is not null)decimal.TryParse(duration.Groups["n"].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out hours);
            else if(scheduleParts.Any(q=>H(q,@"ساعتين|two hours")))hours=2;
            if(hours<=0||hours>24||hours*2!=decimal.Truncate(hours*2))return Ask("Use a duration of 0.5–24 hours in half-hour steps.","حدد مدة من نصف ساعة إلى 24 ساعة بفواصل نصف ساعة.");
            if(start.HasValue&&!date.HasValue)return Ask("Which date should I check for that time?","على أي تاريخ أتحقق من هالوقت؟",T("Tomorrow","بكرا"));
            if(date.HasValue&&!start.HasValue)return AskHours("What start and end time should I check?","شو وقت البداية والنهاية؟",false);
        }
        if(date.HasValue&&!daily&&!hourly)return AskHours("Do you want the whole day or specific hours?","بدك يوم كامل ولا ساعات محددة؟",true);
        var type=parts.Select(UnitKind).FirstOrDefault(x=>x is not null);
        int people=1;
        var headcount=parts.Select(x=>Regex.Match(x,@"(?<n>\d{1,3})\s*(?:اشخاص|شخص|افراد|people|persons?|attendees?|guests?)")).FirstOrDefault(x=>x.Success);
        if(headcount is not null)people=int.Parse(headcount.Groups["n"].Value);
        if(people is <1 or >100)return Ask("Enter a group size from 1 to 100.","حدد عدد الأشخاص من 1 إلى 100.");
        var directory=new WorkspaceDirectoryService(db);
        var spaces=await directory.Active.Where(s=>city.Cities.Contains(s.City)).OrderBy(s=>s.Id).ToListAsync(ct);
        var named=spaces.Where(s=>H(latest,@"(?<![\p{L}\d])"+Regex.Escape(Clean(s.Name))+@"(?![\p{L}\d])")).ToList();
        if(named.Count>0)spaces=named;
        var ids=spaces.Select(s=>s.Id).ToArray();
        List<Unit> publishedUnits=date.HasValue?[]:await db.Units.AsNoTracking().Where(u=>ids.Contains(u.SpaceId)&&!u.IsBlocked).ToListAsync(ct);
        var candidates=new List<Candidate>();
        foreach(var space in spaces)
        {
            IReadOnlyList<WorkspaceUnit> units;
            if(date.HasValue)
            {
                var page=await directory.DetailsAsync(space.Id,new WorkspaceSchedule{Date=date,DurationType=hourly?"hourly":"daily",StartTime=start,EndTime=end},ct);
                if(page is null||!page.ScheduleValid)continue;
                units=page.Units.Where(u=>u.Available).ToList();
            }
            else
            {
                units=publishedUnits.Where(u=>u.SpaceId==space.Id).Select(u=>new WorkspaceUnit(u.Id,u.Code,u.Name,u.UnitType,u.Zone,u.Capacity,
                    hourly?u.HourlyPrice??space.HourlyPrice:u.DailyPrice??space.DailyPrice,false)).ToList();
            }
            var options=units.Where(u=>u.Capacity>=people&&Fits(type,u.Type)).Select(u=>{
                var baseCost=WorkspaceBookingRules.Money(u.Price*(hourly?hours:1m));var fee=WorkspaceBookingRules.Money(baseCost*rates.UserFee/100m);
                return new Candidate(space,u.Id,u.Name??u.Code,u.Type,u.Capacity,baseCost,fee,WorkspaceBookingRules.Money(baseCost+fee));
            }).Where(x=>x.Total>=0&&(!budget.HasValue||x.Total<=budget.Value)).OrderBy(x=>x.Total).ThenBy(x=>x.UnitId).ToList();
            if(options.Count>0)candidates.Add(options[0]); // one suitable rentable unit, not an invented package
        }
        var durationLabel=hourly?T($"{hours:0.##} hour(s)",$"{hours:0.##} ساعة"):T("one full day","يوم كامل");
        var cityLabel=MemberCostJourney.CityLabel(city,ar);
        var scope=budget.HasValue?T($" within {Money(budget.Value)}",$" ضمن {Money(budget.Value)}"):"";
        var ranked=candidates.OrderBy(c=>c.Total).ThenByDescending(c=>c.Space.RatingAvg??0).ThenBy(c=>c.Space.Id).Take(3).ToArray();
        if(ranked.Length==0)
        {
            reply.Message=T($"No published {(date.HasValue?"available ":"")}single-unit matches in {cityLabel}{scope} for {people} person(s), {durationLabel}. Try another budget, date or room type.",
            $"ما لقيت وحدة {(date.HasValue?"متاحة ":"")}من المساحات المنشورة في {cityLabel}{scope} بتناسب {people} شخص لمدة {durationLabel}. جرب ميزانية أو تاريخ أو نوع غرفة مختلف.");
        }
        else
        {
            reply.Message=T($"Best price matches in {cityLabel}{scope} for {people} person(s), {durationLabel}. Prices include the customer fee, without paid extras. "+
                (date.HasValue?"Availability was checked for your requested slot and can change before booking.":"Date and time are not checked yet; these are estimates."),
                $"أفضل الخيارات حسب السعر في {cityLabel}{scope} لـ {people} شخص لمدة {durationLabel}. السعر يشمل رسوم الحجز بدون الإضافات المدفوعة. "+
                (date.HasValue?"تم التحقق من التوفر للموعد المحدد، وقد يتغير قبل الحجز.":"هذه تقديرات؛ لسه ما فحصت توفر تاريخ ووقت الحجز."));
            foreach(var x in ranked)
            {
                var url="/Spaces/Spaces/Details/"+x.Space.Id;
                if(date.HasValue)
                {
                    url+=$"?date={date.Value:yyyy-MM-dd}&durationType={(hourly?"hourly":"daily")}&unitId={x.UnitId}&book=true";
                    if(hourly)url+=$"&startTime={start!.Value:HH:mm}&endTime={end!.Value:HH:mm}";
                }
                reply.Cards.Add(new(x.Space.Name,UnitLabel(x.Type,ar)+" · "+x.UnitName+" · "+cityLabel,Money(x.Total),new(T("View workspace","عرض المساحة"),url))
                {Facts=[new(T("Capacity","السعة"),T($"{x.Capacity} person(s)",$"{x.Capacity} شخص")),
                    new(T("Duration","المدة"),durationLabel),new(T("Base price","السعر الأساسي"),Money(x.Base)),new(T("Booking fee","رسوم الحجز"),Money(x.Fee)),
                    new(T("Availability","التوفر"),date.HasValue?T($"{date:yyyy-MM-dd}"+(hourly?$" · {start:HH:mm}-{end:HH:mm}":""),$"متاحة بتاريخ {date:yyyy-MM-dd}"+(hourly?$" · {start:HH:mm}-{end:HH:mm}":"")):T("Not checked","لم يحدد موعد"))]});
            }
        }
        reply.Actions.Add(new(T("Browse workspaces","تصفح المساحات"),"/Spaces/Spaces?city="+city.Key));
        return reply;
    }
}




