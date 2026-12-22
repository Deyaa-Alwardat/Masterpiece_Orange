using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class MemberExpertJourney
{
    private static string Clean(string value)=>Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(value)).Replace('ة','ه').Replace('ى','ي'),
        @"[٠-٩۰-۹]", m => ((char)('0'+CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]))).ToString());
    private static bool Has(string text,string p)=>Regex.IsMatch(text,p,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static bool HasExpert(string q)=>Has(q,@"خبير|خبراء|استشاري|مختص|expert|consultant|specialist");
    private static readonly string Clock=@"(?:الساعه|عالساعه|ساعه|عال|at\s+)\s*(?<pre>am\b|pm\b)?\s*(?<h>\d{1,2})(?::(?<m>\d{2}))?\s*(?<part>صباح[ا]?|مسا[ءا]*|ص(?!\p{L})|م(?!\p{L})|am\b|pm\b)?";
    private static readonly string ShortDate=@"(?<![\d/])(?<d>\d{1,2})\s*/\s*(?<m>\d{1,2})(?:\s*/\s*(?<y>\d{4}))?(?![\d/])";
    internal static bool WantsSearch(AssistantRequest request)
    {
        var q=Clean(request.Prompt);
        if(Has(q,@"جلساتي|حجزي|حجوزاتي|الخبير اللي حجزت|my (?:existing |current )?(?:session|booking)|الغاء|الغي|ارجع مصاريي"))return false;
        return HasExpert(q) && Has(q,@"بدي|بدنا|دور|لاق|شوف|اقترح|رشح|متاح|فاضي|في خبير|وين|ابحث|looking for|need|find|recommend|available|who") ||
            request.PreviousIntent=="member_expert_search" && (Has(q,Clock)||Has(q,ShortDate)||Has(q,@"\b\d{4}-\d{2}-\d{2}\b|بكرا|غدا|اليوم|tomorrow|today"));
    }

    internal static bool IsClarificationReply(string prompt,ExpertSearchDraft? draft)
    {
        if(draft is null)return false;
        var q=Clean(prompt).Trim(' ','.','!','?','؟');
        if(q.Length is <2 or >120 || Has(q,@"حجز|مكان|مساح|دفع|محفظ|رصيد|ملف حسابي|الغي|الغاء|refund|wallet|balance|workspace|cancel")) return false;
        return draft.Missing=="date" ? Has(q,ShortDate)||Has(q,@"\d{4}-\d{2}-\d{2}|بكرا|غدا|اليوم|tomorrow|today")
            : draft.Missing=="specialty" && Has(q,@"\p{L}") && !Has(q,@"^(?:كم|قديش|وين|ليش|كيف|شو|what|how|where)\b");
    }

    private static bool BroadSpecialty(string input) => Has(Clean(input),@"^(?:(?:بدي|بدنا|بديلي|في|شوفلي|اقترحلي|رشحلي|دورلي|ابي|looking for|find|recommend|need)\s+)?(?:(?:خبير|استشاري|مختص|خبراء|an expert|expert|consultant)\s*)?(?:(?:ب|في)\s*)?(?:علم\s+(?:ال)?حاسوب|علوم\s+(?:ال)?حاسوب|حاسوب|كمبيوتر|computer\s+(?:sci\w*|sin\w*|scien\w*)|computing|تقنيه|تكنولوجيا|برمجه|programming|software|software engineering)?\s*[؟?!.]*$");

    private static AssistantReply ClarifySpecialty(AssistantReply reply,bool ar, DateOnly? date,TimeOnly? time)
    {
        reply.Kind="clarification";
        reply.Message=ar?"خبير بأي تخصص؟ مثل SQL، .NET، أو تصميم واجهات UI/UX. أو احكيلي شو بدك تعمل وأنا بساعدك تحدد التخصص.":"Which specialty do you need, for example SQL, .NET, or UI/UX design? You can also describe what you want help with.";
        reply.Suggestions=ar?["SQL",".NET","تصميم واجهات UI/UX"]:["SQL",".NET","UI/UX design"];
        reply.ExpertSearch=new(date,time,null,"specialty");
        return reply;
    }

    private sealed record Domain(string Title,string Pattern,string[] Evidence);
    private static readonly Domain[] Domains=[
        new("UI/UX",@"\bui\s*[/&-]?\s*ux\b|\b(?:ui|ux)\b|واجهات المستخدم|تجربه المستخدم|تصميم واجهات|figma",
            ["ui/ux","ux design","ui design","user experience","user interface","figma","تصميم واجهات","تجربة المستخدم"]),
        new(".NET / C#",@"\.net\b|\bc\#|aspnet|asp\.net|dotnet|دوت نت",
            [".net","asp.net","c#","dotnet"]),
        new("SQL",@"\bsql\b|قاعده بيانات|قواعد البيانات",[ "sql","database","قواعد البيانات" ]),
        new("Angular",@"\bangular\b|انجولار|انغولار",[ "angular","انجولار","انغولار" ]),
    ];
    internal static string? KnownSpecialty(string text) => Specialty(text)?.Title;
    private static Domain? Specialty(string text)=>Domains.FirstOrDefault(d=>Has(Clean(text),d.Pattern));
    internal static bool SupportsKnownTopic(ExpertResponse expert, string topic) => Specialty(topic) is { } domain && Supports(expert, domain);
    private static bool Supports(ExpertResponse e,Domain d)
    {
        var fields=Clean(e.Title+" "+string.Join(' ',e.Skills));
        return d.Evidence.Any(t=>Has(fields,@"(?<![\p{L}\d])"+Regex.Escape(Clean(t))+@"(?![\p{L}\d])"));
    }

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db,OllamaExpertMatcher matcher,User account,string stamp,AssistantRequest request,ExpertSearchDraft? draft,CancellationToken ct)
    {
        if(account.Role!="user")throw new UnauthorizedAccessException();
        bool ar=request.Language=="ar"; string T(string en,string le)=>ar?le:en;
        var reply=new AssistantReply{Intent="member_expert_search",Source=T("Published expert profiles and verified calendar","ملفات الخبراء المنشورة ومواعيدهم المسجّلة")};
        void Directory()=>reply.Actions.Add(new(T("Browse experts","فتح دليل الخبراء"),"/pages/experts.html"));
        var q=Clean(request.Prompt);var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        var prev=request.PreviousIntent=="member_expert_search"?request.PreviousQuestions.Reverse().ToArray():[];
        var responding=IsClarificationReply(request.Prompt,draft);
        var domain=Specialty(q)??(responding && draft?.Specialty is not null?Domains.FirstOrDefault(x=>x.Title==draft.Specialty):null)
            ??(!BroadSpecialty(q)?prev.Select(Specialty).FirstOrDefault(x=>x is not null):null);
        var specific=responding && draft?.Missing=="date" && draft.Specialty is { } stored?stored:request.Prompt;
        var stripped=Regex.Replace(Regex.Replace(Regex.Replace(Clean(specific),ShortDate," "),Clock," "),
            @"\b\d{4}-\d{2}-\d{2}\b|(?:\b|^)(?:بتاريخ|تاريخ|يوم|بكرا|غدا|اليوم|في|متاح|فاضي|اونلاين|حضوري|online|tomorrow|today)\b"," ");
        stripped=Regex.Replace(stripped,@"\s+"," ").Trim(' ','?','؟','.');
        var wantsAny=Has(q,@"اي تخصص|مش فارقه|any specialty|any expert|بدون تحديد تخصص");
        bool broad=domain is null&&!wantsAny&&BroadSpecialty(stripped);
        var slash=Regex.Match(q,ShortDate);
        var iso=Regex.Match(q,@"\b\d{4}-\d{2}-\d{2}\b");
        DateOnly? date=null;
        bool invalid=false;
        if(iso.Success)
        {
            if(DateOnly.TryParseExact(iso.Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d))date=d;
            else invalid=true;
        }
        else if(slash.Success)
        {
            var day=int.Parse(slash.Groups["d"].Value);
            var month=int.Parse(slash.Groups["m"].Value);
            var year=slash.Groups["y"].Success?int.Parse(slash.Groups["y"].Value):today.Year;
            if(year>=1&&month is >=1 and <=12&&day>=1&&day<=DateTime.DaysInMonth(year,month))date=new(year,month,day);
            else invalid=true;
        }
        else if(Has(q,@"بعد بكر[اه]|day after tomorrow"))date=today.AddDays(2);
        else if(Has(q,@"بكر[اه]|غدا|\btomorrow\b"))date=today.AddDays(1);
        else if(Has(q,@"اليوم|\btoday\b"))date=today;
        if(responding && !date.HasValue && !invalid)date=draft?.Date;
        if(invalid)
        {
            reply.Kind="clarification";reply.Message=T("That date isn't valid. Please send day/month or a full date.","التاريخ مش صحيح. اكتبي يوم/شهر أو تاريخ كامل.");return reply;
        }
        if(date is {} selected && selected<today)
        {
            reply.Kind="clarification";reply.Message=T($"The date {selected:dd/MM/yyyy} has already passed. What future date did you mean?",
                $"تاريخ {selected:dd/MM/yyyy} مرّ. قصدك أي تاريخ جاي؟ ما رح أختار سنة ثانية من عندي.");return reply;
        }
        if(date.HasValue)
        {
            var window=(await WorkspaceBookingRules.RatesAsync(db,ct)).AdvanceDays;
            if(date.Value>today.AddDays(window))
            {
                reply.Kind="clarification";reply.Message=T($"That date is beyond the current {window}-day booking window. Choose a closer date.",
                    $"هالتاريخ خارج فترة الحجز المتاحة، وهي {window} يوم. اختاري موعد أقرب.");return reply;
            }
        }
        var clock=Regex.Match(q,Clock);TimeOnly? time=null;
        if(clock.Success)
        {
            var h=int.Parse(clock.Groups["h"].Value);var min=clock.Groups["m"].Success?int.Parse(clock.Groups["m"].Value):0;
            var part=clock.Groups["part"].Success?clock.Groups["part"].Value:clock.Groups["pre"].Value;
            if(h>23||min>59||part.Length>0&&(h<1||h>12))
            {reply.Kind="clarification";reply.Message=T("What time do you mean? Use a time like 10:00.","الساعة مش واضحة، اكتبي مثلًا 10:00.");return reply;}
            if(part is "am" or "ص" or "صباح" or "صباحا")h=h%12;
            else if(part.Length>0)h=h%12+12;
            time=new(h,min);
        }
        if(responding && !time.HasValue)time=draft?.Time;
        if(broad) return ClarifySpecialty(reply,ar,date,time);
        if(time.HasValue&&!date.HasValue)
        {
            reply.Kind="clarification";reply.Message=T("Which date should I check for that time?","بأي تاريخ أدور على خبير لهالساعة؟");
            reply.ExpertSearch = new(null,time,domain?.Title??(stripped.Length<=120?stripped:null),"date");
            return reply;
        }
        var directory=new ExpertDirectoryService(db);
        var publicProfiles=await directory.GetPublicAsync(null,null,null,ct);
        if(domain is not null)publicProfiles=publicProfiles.Where(p=>Supports(p,domain)).ToArray();
        else if(!wantsAny)
        {
            var meaningful=Regex.Replace(stripped,@"^(?:(?:بدي|بدنا|في|رشحلي|اقترحلي|شوفلي|دورلي|وين|looking for|find|recommend|need)\s+)?(?:خبير|خبراء|مختص|استشاري|an expert|expert|consultant)\s*","").Trim('?','؟',' ','.');
            if(meaningful.Length<3)
            {
                return ClarifySpecialty(reply,ar,date,time);
            }
            try
            {
                var match=await matcher.MatchAsync(account.Id,stamp,new ExpertMatchPrompt{Prompt=meaningful.Length<12?"Expert search: "+meaningful:meaningful,Language=request.Language},ct,assistantOnly:true);
                publicProfiles=match.Matches.Select(m=>m.Expert).ToArray();
            }
            catch(PlannerAiException)
            {
                reply.Kind="clarification";reply.Message=T("I couldn't verify a specialty match just now. You can browse the published expert directory.","ما قدرت أتحقق من تطابق التخصص هسا. بتقدري تشوفي ملفات الخبراء المنشورة.");Directory();return reply;
            }
        }

        if(publicProfiles.Count==0)
        {
            reply.Message=domain is null?T("I didn't find a verified published match.","ما لقيت خبير منشور يناسب الطلب اللي وصفتيه.")
                :T($"I didn't find a published expert with verified {domain.Title} listed as a specialty.",
                    $"ما لقيت خبير منشور ومذكور {domain.Title} ضمن تخصصه حاليًا. ما رح أقترح تخصص ثاني على إنه نفس المطلوب.");
            Directory();return reply;
        }
        if(date is {} dayToCheck)
        {
            bool onlyOnline=Has(q,@"اونلاين|اون لاين|عن بعد|online");
            bool onlySpace=Has(q,@"حضوري|وجاهي|in person|onsite")&&!onlyOnline;
            var publishedSpaceIds=await new WorkspaceDirectoryService(db).Active.Select(x=>x.Id).ToListAsync(ct);
            var publicIds=publicProfiles.Select(x=>x.Id).ToArray();
            var venues=await db.ExpertAvailability.AsNoTracking()
                .Where(x=>publicIds.Contains(x.ExpertId)&&x.Mode=="space"&&x.SpaceId!=null&&publishedSpaceIds.Contains(x.SpaceId.Value))
                .Select(x=>new{x.ExpertId,x.SpaceId}).Distinct().ToListAsync(ct);
            var found=new List<(ExpertResponse Expert,ExpertSlotResponse Slot,string Mode)>();
            foreach(var e in publicProfiles)
            {
                void Add(IEnumerable<ExpertSlotResponse> slots,string mode)
                {
                    foreach(var s in slots.Where(s=>!s.Taken&&(!time.HasValue||s.Time==time.Value)).OrderBy(s=>s.Time).Take(4))
                        if(!found.Any(x=>x.Expert.Id==e.Id&&x.Slot.Time==s.Time&&x.Mode==mode))found.Add((e,s,mode));
                }
                if(!onlySpace) Add(await directory.GetSlotsAsync(e.Id,dayToCheck,1,"online",null,false,ct),T("Online","أونلاين"));
                if(!onlyOnline)
                    foreach(var venue in venues.Where(v=>v.ExpertId==e.Id))
                        Add(await directory.GetSlotsAsync(e.Id,dayToCheck,1,"space",venue.SpaceId,false,ct),T("In person","حضوري"));
            }
            var stampText=$"{dayToCheck:yyyy-MM-dd}"+(time.HasValue?$" {time:HH:mm}":"");
            if(found.Count==0)reply.Message=T($"No verified available expert slots for {stampText} (Amman time). Try a different date or time.",
                $"ما لقيت موعد خبير متاح في {stampText} بتوقيت عمّان. جرّبي تاريخ أو ساعة ثانية.");
            else reply.Message=T($"These published slots match {stampText} (Amman time). Availability can change before booking.",
                $"لقيت هالمواعيد المتاحة في {stampText} بتوقيت عمّان. التوفّر ممكن يتغيّر لحد تأكيد الحجز.");
            foreach(var x in found.OrderBy(x=>x.Slot.Time).ThenBy(x=>x.Expert.Id).Take(5))
                reply.Cards.Add(new(x.Expert.Name,$"{x.Slot.Date:yyyy-MM-dd} · {x.Slot.Time:HH:mm} · {x.Mode}",x.Expert.HourlyRate.ToString("0.00",CultureInfo.InvariantCulture)+" JOD",new(T("Expert profile","ملف الخبير"),"/pages/experts.html?expert="+x.Expert.Id)));
        }
        else
        {
            reply.Message=domain is null?T("These published profiles match the specialty you asked for.","هاي ملفات الخبراء المنشورة اللي تطابق التخصص اللي طلبتيه.")
                :T($"These published profiles list {domain.Title}. Tell me a date and time to check availability.",$"هاي ملفات الخبراء المنشورة اللي عندهم {domain.Title}. إذا بدك موعد، احكيلي اليوم والساعة.");
            foreach(var e in publicProfiles.Take(3))
                reply.Cards.Add(new(e.Name,e.Title,e.HourlyRate.ToString("0.00",CultureInfo.InvariantCulture)+" JOD",new(T("Expert profile","ملف الخبير"),"/pages/experts.html?expert="+e.Id)));
        }
        Directory();return reply;
    }
}

