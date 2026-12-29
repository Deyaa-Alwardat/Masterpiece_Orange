using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class MemberExpertJourney
{
    private static string Clean(string value)=>Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(value)).Replace('ة','ه').Replace('ى','ي'),
        @"[٠-٩۰-۹]", m => ((char)('0'+CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]))).ToString());
    private static bool Has(string text,string p)=>Regex.IsMatch(text,p,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static bool HasExpert(string q)=>Has(q,@"خبير|خبراء|استشاري|مختص|اكسبيرت|اكسبريت|اكسبرت|اكس\s*بيرت|expert|consultant|specialist");
    private static bool AsksAvailability(string q)=>Has(q,@"اوقات|مواعيد|موعد|متاح[هه]?|متوفر[هه]?|فاضي[هه]?|فراغ|جدول|ساعات الحجز|(?:في|اي|شو|امتى|متى)\s+وقت|schedule|availability|available|slots?|free times?");
    private static bool DifferentTopic(string q)=>Has(q,@"الغاء|الغي|كنسل|حذف الحجز|احذف حجز|حجوزاتي|حجزي|ادفع|دفع حجزي|محفظه|رصيدي|المفضله|احفظ|refund|cancel|my booking|my wallet|payment status|save favorite")||
        !HasExpert(q)&&Has(q,@"مساح[هةات]+|مكتب|مكاتب|غرف[هة]|سبيس|ديسك|workspace|room|desk|اعمل.*خطه|plan my");
    private const string ExpertIdentityPrefix="expert-id:";
    private static int? ReadExpertId(string? value)=>value?.StartsWith(ExpertIdentityPrefix,StringComparison.Ordinal)==true && int.TryParse(value.AsSpan(ExpertIdentityPrefix.Length),out var id)&&id>0?id:null;
    private static string ExpertIdentity(int id)=>ExpertIdentityPrefix+id;
    private static readonly string Clock=@"(?:الساعه|عالساعه|ساعه|عال|at\s+)\s*(?<pre>am\b|pm\b)?\s*(?<h>\d{1,2})(?::(?<m>\d{2}))?\s*(?<part>صباح[ا]?|مسا[ءا]*|ص(?!\p{L})|م(?!\p{L})|am\b|pm\b)?";
    private static readonly string ShortDate=@"(?<![\d/])(?<d>\d{1,2})\s*/\s*(?<m>\d{1,2})(?:\s*/\s*(?<y>\d{4}))?(?![\d/])";
    internal static bool WantsSearch(AssistantRequest request)
    {
        var q=Clean(request.Prompt);
        if(DifferentTopic(q))return false;
        if(Has(q,@"جلساتي|حجزي|حجوزاتي|الخبير اللي حجزت|my (?:existing |current )?(?:session|booking)|الغاء|الغي|ارجع مصاريي"))return false;
        return HasExpert(q) && (AsksAvailability(q) || Specialty(q) is not null || Has(q,@"بدي|اريد|بدنا|رشح|اقترح|ابحث|دور|مين|من|يعرف|بعرف|يساعد|يشرح|ممكن|وين|افضل|ارخص|شو|في|looking for|need|find|recommend|available|who")) ||
            Specialty(q) is not null&&Has(q,@"(?:حدا|حد|شخص|someone|tutor).{0,32}(?:يساعد|يشرح|يدرس|يفهم|help|explain|teach)") ||
            request.PreviousIntent=="member_expert_search" && (Has(q,Clock)||Has(q,ShortDate)||Has(q,@"\b\d{4}-\d{2}-\d{2}\b|بكرا|غدا|اليوم|tomorrow|today"));
    }

    private static bool Ordinal(string q)=>Has(q,@"(?<![\p{L}])(?:الاول[ي]?|الثاني[ه]?|الثالث[ه]?|اول واحد[ه]?|first|second|third)(?![\p{L}])");
    internal static bool IsClarificationReply(string prompt,ExpertSearchDraft? draft)
    {
        if(draft is null || AssistantActionRouter.IsGreeting(prompt))return false;
        var q=Clean(prompt).Trim(' ','.','!','?','؟');
        if(DifferentTopic(q))return false;
        if(draft.Missing is ("expert" or "date" or "budget") && AsksAvailability(q)&&!Ordinal(q)&&Specialty(q) is null)return true;
        if(draft.Missing is ("budget" or "date") && MemberWorkspaceRecommendation.Budget(prompt,draft.Missing=="budget").HasValue)return true;
        if(draft.Missing is ("budget" or "date") && !HasExpert(q) &&
            (Has(q,Clock)||MemberCostJourney.FindCity(prompt) is not null||Ordinal(q)||Has(q,@"سعره|كم سعر|سعر الجلسه|price|cost|available|availability|متاح|متوفر")))return true;
        if(q.Length is <2 or >120 || Has(q,@"حجز|مكان|مساح|دفع|محفظ|رصيد|ملف حسابي|الغي|الغاء|refund|wallet|balance|workspace|cancel")) return false;
        return draft.Missing=="date" ? Has(q,ShortDate)||Has(q,@"\d{4}-\d{2}-\d{2}|بكرا|غدا|اليوم|tomorrow|today")
            : draft.Missing is ("specialty" or "expert") && Has(q,@"\p{L}") && !Has(q,@"^(?:كم|قديش|وين|ليش|كيف|شو|what|how|where)\b");
    }

    private static bool BroadSpecialty(string input) => Has(Clean(input),@"^(?:(?:بدي|بدنا|بديلي|في|شوفلي|اقترحلي|رشحلي|دورلي|ابي|looking for|find|recommend|need)\s+)?(?:(?:خبير|استشاري|مختص|خبراء|an expert|expert|consultant)\s*)?(?:(?:ب|في)\s*)?(?:علم\s+(?:ال)?حاسوب|علوم\s+(?:ال)?حاسوب|حاسوب|كمبيوتر|computer\s+(?:sci\w*|sin\w*|scien\w*)|computing|تقنيه|تكنولوجيا|برمجه|programming|software|software engineering)?\s*[؟?!.]*$");

    private static AssistantReply ClarifySpecialty(AssistantReply reply,bool ar, DateOnly? date,TimeOnly? time,string? city = null)
    {
        reply.Kind="clarification";
        reply.Message=ar?"خبير بأي تخصص؟ مثل SQL، .NET، أو تصميم واجهات UI/UX. أو احكيلي شو بدك تعمل وأنا بساعدك تحدد التخصص.":"Which specialty do you need, for example SQL, .NET, or UI/UX design? You can also describe what you want help with.";
        reply.Suggestions=ar?["SQL",".NET","تصميم واجهات UI/UX"]:["SQL",".NET","UI/UX design"];
        reply.ExpertSearch=new(date,time,null,"specialty",city);
        return reply;
    }

    private sealed record Domain(string Title,string Pattern,string[] Evidence);
    private static readonly Domain[] Domains=[
        new("UI/UX",@"\bui\s*[/&-]?\s*ux\b|\b(?:ui|ux)\b|واجهات المستخدم|تجربه المستخدم|تصميم واجهات|figma",
            ["ui/ux","ux design","ui design","user experience","user interface","figma","تصميم واجهات","تجربة المستخدم"]),
        new(".NET / C#",@"\.net\b|\bc\#|aspnet|asp\.net|dotnet|دوت نت|سي شارب|سيشارب",
            [".net","asp.net","c#","dotnet"]),
        new("SQL",@"\bsql\b|اس\s*كيو\s*ال|اسكيوال|سيكول|داتا\s*(?:بيز|بيس)|قواعد بيانات|قاعده البيانات",[ "sql","database","mysql","postgresql","sql server","t-sql","قواعد البيانات" ]),
        new("Angular",@"\bangular\b|انغولار|انجولار|انجلر|انجلار|انجيولر|انقولار",[ "angular","انغولار","انجولار" ]),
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
        if(account.Role!="user"||account.Status!="active")throw new UnauthorizedAccessException();
        bool ar=request.Language=="ar"; string T(string en,string le)=>ar?le:en;
        var reply=new AssistantReply{Intent="member_expert_search",Source=T("Published expert profiles","ملفات الخبراء المنشورة")};
        void Directory()=>reply.Actions.Add(new(T("Browse experts","فتح دليل الخبراء"),"/Home/Experts"));
        var q=Clean(request.Prompt);var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        var prev=request.PreviousIntent=="member_expert_search"?request.PreviousQuestions.Reverse().ToArray():[];
        var responding=IsClarificationReply(request.Prompt,draft);
        if(request.PreviousIntent=="member_expert_search"&&Ordinal(q))
        {
            reply.Kind="clarification";reply.Message=T("Which expert? Please type the exact name, so I don't guess from the previous ranking.","أي خبير قصدك؟ اكتب اسمه بالضبط عشان ما أخمن من ترتيب النتائج السابق.");
            reply.ExpertSearch=draft;return reply;
        }
        var explicitCity = MemberCostJourney.FindCity(request.Prompt);
        var city = explicitCity ?? (responding ? JordanGovernorates.Find(draft?.City) : null)
            ?? (request.PreviousIntent == "member_expert_search" && !HasExpert(q)
                ? prev.Select(MemberCostJourney.FindCity).FirstOrDefault(x => x is not null) : null);

        var domain=Specialty(q)??(responding && draft?.Specialty is not null?Domains.FirstOrDefault(x=>x.Title==draft.Specialty):null)
            ??(!BroadSpecialty(q)?prev.Select(Specialty).FirstOrDefault(x=>x is not null):null);
        var specific=responding && draft?.Missing is ("date" or "budget") && draft.Specialty is { } stored&&ReadExpertId(stored) is null?stored:request.Prompt;
        var stripped=Regex.Replace(Regex.Replace(Regex.Replace(Clean(specific),ShortDate," "),Clock," "),
            @"\b\d{4}-\d{2}-\d{2}\b|(?:\b|^)(?:بتاريخ|تاريخ|يوم|بكرا|غدا|اليوم|في|متاح|فاضي|اونلاين|حضوري|online|tomorrow|today)\b"," ");
        stripped=Regex.Replace(stripped,@"\s+"," ").Trim(' ','?','؟','.');
        if (city is not null)
        {
            foreach (var alias in city.Cities.Append(city.Key).OrderByDescending(x => x.Length))
            {
                var cityAlias = Clean(alias);
                if (cityAlias.Length == 0) continue;
                stripped = Regex.Replace(stripped, @"(?<![\p{L}\d])(?:في\s+|ب\s*|in\s+|at\s+)?"+Regex.Escape(cityAlias)+@"(?![\p{L}\d])", " ", RegexOptions.IgnoreCase);
            }
            stripped = Regex.Replace(stripped, @"\s+", " ").Trim();
        }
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
        var directory=new ExpertDirectoryService(db);
        var publicProfiles=await directory.GetPublicAsync(null,null,null,ct);
        var named=publicProfiles.Where(p=>Has(q,@"(?<![\p{L}\d])"+Regex.Escape(Clean(p.Name))+@"(?![\p{L}\d])")).ToArray();
        var exactId=responding&&Specialty(q) is null?ReadExpertId(draft?.Specialty):null;
        if(named.Length==0&&responding&&request.PreviousIntent=="member_expert_search"&&!exactId.HasValue&&Specialty(q) is null)
        {
            // Older conversation tokens did not carry an ID. Only an exact, still-published
            // name from the user's own prior question can restore a selection; never a rank.
            foreach(var question in prev)
            {
                var text=Clean(question);
                var priorNamed=publicProfiles.Where(p=>Has(text,@"(?<![\p{L}\d])"+Regex.Escape(Clean(p.Name))+@"(?![\p{L}\d])")).ToArray();
                if(priorNamed.Length==1){exactId=priorNamed[0].Id;break;}
                if(HasExpert(text)&&Specialty(text) is not null)break;
            }
        }
        if(named.Length==0&&exactId.HasValue)named=publicProfiles.Where(p=>p.Id==exactId.Value).ToArray();
        if(named.Length>1)
        {
            reply.Kind="clarification";reply.Message=T("More than one published expert matches that name. Open the expert directory and choose the profile.","في أكثر من خبير منشور بنفس الاسم. افتحي دليل الخبراء وحددي الحساب.");
            reply.ExpertSearch=new(date,time,null,"expert",city?.Name);Directory();return reply;
        }
        var selectedExpert=named.SingleOrDefault();
        var availabilityAsk=AsksAvailability(q)||responding&&draft?.Missing=="expert";
        if(availabilityAsk&&selectedExpert is null&&Specialty(q) is null&&!wantsAny)
        {
            reply.Kind="clarification";
            reply.Message=T("Which expert should I check? Type the expert's full name as shown in the directory, or the specialty you need (for example SQL). I'll check actual available times for your date.","أكيد، أي خبير قصدك؟ اكتبي اسمه الكامل مثل ما هو ظاهر بدليل الخبراء، أو حددي تخصصه (مثل SQL)، وبشيّك الأوقات المتاحة فعليًا حسب التاريخ.");
            reply.ExpertSearch=new(date,time,null,"expert",city?.Name);
            Directory();return reply;
        }
        var searchSubject=selectedExpert is not null?ExpertIdentity(selectedExpert.Id):domain?.Title??(stripped.Length<=120?stripped:null);
        if(broad&&selectedExpert is null) return ClarifySpecialty(reply,ar,date,time,city?.Name);
        if(availabilityAsk&&selectedExpert is not null&&!date.HasValue)
        {
            reply.Kind="clarification";reply.Message=T($"Which date should I check for {selectedExpert.Name}?",$"تمام، لأي تاريخ بدك أشوف الأوقات المتاحة عند {selectedExpert.Name}؟");
            reply.ExpertSearch=new(null,time,searchSubject,"date",city?.Name);reply.Suggestions=ar?["اليوم","بكرا"]:["Today","Tomorrow"];return reply;
        }
        if(time.HasValue&&!date.HasValue)
        {
            reply.Kind="clarification";reply.Message=T("Which date should I check for that time?","بأي تاريخ أدور على خبير لهالساعة؟");
            reply.ExpertSearch = new(null,time,searchSubject,"date",city?.Name);
            return reply;
        }
        if(city is not null)publicProfiles=publicProfiles.Where(p=>city.Cities.Contains(p.City??"",StringComparer.OrdinalIgnoreCase)).ToArray();
        if(selectedExpert is not null)publicProfiles=publicProfiles.Where(p=>p.Id==selectedExpert.Id).ToArray();
        if(domain is not null && (selectedExpert is null||Specialty(q) is not null))publicProfiles=publicProfiles.Where(p=>Supports(p,domain)).ToArray();
        else if(selectedExpert is null&&!wantsAny)
        {
            var meaningful=Regex.Replace(stripped,@"^(?:(?:بدي|بدنا|في|رشحلي|اقترحلي|شوفلي|دورلي|وين|looking for|find|recommend|need)\s+)?(?:خبير|خبراء|مختص|استشاري|an expert|expert|consultant)\s*","").Trim('?','؟',' ','.');
            if(meaningful.Length<3)
            {
                return ClarifySpecialty(reply,ar,date,time,city?.Name);
            }
            try
            {
                var match=await matcher.MatchAsync(account.Id,stamp,new ExpertMatchPrompt{Prompt=meaningful.Length<12?"Expert search: "+meaningful:meaningful,Language=request.Language},ct,assistantOnly:true);
                publicProfiles=match.Matches.Select(m=>m.Expert).Where(e=>city is null || city.Cities.Contains(e.City??"",StringComparer.OrdinalIgnoreCase)).ToArray();
            }
            catch(PlannerAiException)
            {
                reply.Kind="clarification";reply.Message=T("I couldn't verify a specialty match just now. You can browse the published expert directory.","ما قدرت أتحقق من تطابق التخصص هسا. بتقدري تشوفي ملفات الخبراء المنشورة.");Directory();return reply;
            }
        }

        var budget=MemberWorkspaceRecommendation.Budget(request.Prompt,responding && draft?.Missing=="budget");
        if(!budget.HasValue && responding)
            budget=prev.Select(x=>MemberWorkspaceRecommendation.Budget(x,true)).FirstOrDefault(x=>x.HasValue);
        if(budget is <=0 or >100000m)
        {
            reply.Kind="clarification";reply.Message=T("Enter a positive session budget.", "أدخل ميزانية للجلسة أكبر من صفر.");return reply;
        }
        if(!budget.HasValue && MemberWorkspaceRecommendation.MentionsBudget(request.Prompt))
        {
            reply.Kind="clarification";reply.Message=T("What's your maximum total budget for a one-hour session in JOD?","كم الحد الأعلى لميزانيتك لجلسة ساعة واحدة بالدينار؟");
            reply.ExpertSearch=new(date,time,searchSubject,"budget",city?.Name);
            reply.Suggestions=["10 JOD","15 JOD","20 JOD"];return reply;
        }
        var customerFee=await ConsultationWorkflowService.ReadRateAsync(db,"consultation_user_fee",6m,ct);
        decimal Fee(ExpertResponse expert)=>Math.Round(expert.HourlyRate*customerFee/100m,2);
        decimal Total(ExpertResponse expert)=>expert.HourlyRate+Fee(expert);
        string Money(decimal amount)=>amount.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
        if(budget.HasValue)publicProfiles=publicProfiles.Where(e=>Total(e)<=budget.Value).ToArray();
        if(domain is not null&&selectedExpert is null)
        {
            // Same ranking policy as the directory match: specialty evidence first, then verified
            // reliable review statistics and completed sessions; neither price nor reviews override fit.
            var facts=await ReadReviewFactsAsync(db,publicProfiles.Select(e=>e.Id).ToArray(),ct);
            var profiles=publicProfiles.ToDictionary(e=>e.Id);
            var assessments=publicProfiles.Select(e=>new ExpertAssessment(e.Id,MatchFit(e,domain),e.Title,MatchingEvidence(e,domain))).ToArray();
            var ordered=ExpertRankingPolicy.Rank(assessments,profiles,facts).Select(a=>a.ExpertId).ToArray();
            // Keep additional eligible profiles for an actual calendar scan, while preferring ranked matches.
            publicProfiles=publicProfiles.OrderBy(e=>Array.IndexOf(ordered,e.Id) is var idx && idx>=0?idx:int.MaxValue)
                .ThenByDescending(e=>ExpertRankingPolicy.FitOrder(MatchFit(e,domain)))
                .ThenByDescending(e=>facts.GetValueOrDefault(e.Id,ExpertReviewFacts.Empty).ReliableRating)
                .ThenByDescending(e=>facts.GetValueOrDefault(e.Id,ExpertReviewFacts.Empty).CompletedSessions)
                .ThenBy(e=>e.HourlyRate).ThenBy(e=>e.Id).ToArray();
        }
        AssistantCard ProfileCard(ExpertResponse e,string detail,string availability)
        {
            var facts=new List<AssistantFact>{new(T("Base hourly rate","سعر الساعة الأساسي"),Money(e.HourlyRate)),
                new(T("Booking fee","رسوم الحجز"),Money(Fee(e))),new(T("Availability","التوفر"),availability)};
            if(city is not null)facts.Add(new(T("Profile city","محافظة الخبير"),MemberCostJourney.CityLabel(city,ar)));
            if(domain is not null)
            {
                var evidence=MatchingEvidence(e,domain);
                if(evidence.Length>0)facts.Add(new(T("Published specialty evidence","دليل التخصص المنشور"),string.Join(" · ",evidence)));
            }
            return new(e.Name,detail,Money(Total(e)),new(T("Expert profile","عرض الخبير"),"/Home/Experts?expert="+e.Id)){Facts=facts};
        }
        if (city is not null)
            reply.Source += T(" - verified profile city: " + city.Name, " - المدينة في الملف المنشور: " + MemberCostJourney.CityLabel(city,true));
        if(publicProfiles.Count==0)
        {
            if(budget.HasValue)
            {
                reply.Message=T($"No published matching expert fits your total {Money(budget.Value)} budget for one hour, including the customer fee.","ما لقيت خبير منشور مطابق ضمن ميزانية "+Money(budget.Value)+" لجلسة ساعة، شاملة رسوم الحجز.");
                Directory();return reply;
            }
            if (city is not null)
            {
                reply.Message = T($"I couldn't verify a published expert match in {city.Name} for those requirements.",
                    $"ما لقيت خبير منشور يطابق طلبك في {MemberCostJourney.CityLabel(city,true)}.");
                Directory(); return reply;
            }
            reply.Message=domain is null?T("I didn't find a verified published match.","ما لقيت خبير منشور يناسب الطلب اللي وصفتيه.")
                :T($"I didn't find a published expert with verified {domain.Title} listed as a specialty.",
                    $"ما لقيت خبير منشور ومذكور {domain.Title} ضمن تخصصه حاليًا. ما رح أقترح تخصص ثاني على إنه نفس المطلوب.");
            Directory();return reply;
        }
        if(date is {} dayToCheck)
        {
            reply.ExpertSearch=new(date,time,searchSubject,"date",city?.Name);
            bool onlyOnline=Has(q,@"اونلاين|اون لاين|عن بعد|online");
            bool onlySpace=Has(q,@"حضوري|وجاهي|in person|onsite")&&!onlyOnline;
            var publishedSpaces=new WorkspaceDirectoryService(db).Active;
            if(city is not null)publishedSpaces=publishedSpaces.Where(s=>city.Cities.Contains(s.City));
            var publicVenues=await publishedSpaces.Select(s=>new{s.Id,s.Name}).ToDictionaryAsync(x=>x.Id,x=>x.Name,ct);
            var publishedSpaceIds=publicVenues.Keys.ToList();
            reply.Source+=T(" · verified calendar"," · التقويم المتحقق منه");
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
                        Add(await directory.GetSlotsAsync(e.Id,dayToCheck,1,"space",venue.SpaceId,false,ct),T("In person","وجاهي")+" · "+publicVenues[venue.SpaceId!.Value]);
            }
            var stampText=$"{dayToCheck:yyyy-MM-dd}"+(time.HasValue?$" {time:HH:mm}":"");
            if(found.Count==0)reply.Message=T($"No verified available expert slots for {stampText} (Amman time). Try a different date or time.",
                $"ما لقيت موعد خبير متاح في {stampText} بتوقيت عمّان. جرّبي تاريخ أو ساعة ثانية.");
            else reply.Message=T($"These published slots match {stampText} (Amman time). Availability can change before booking.",
                $"لقيت هالمواعيد المتاحة في {stampText} بتوقيت عمّان. التوفّر ممكن يتغيّر لحد تأكيد الحجز.");
            if(selectedExpert is not null&&found.Count>0)
            {
                var windows=found.Where(x=>x.Expert.Id==selectedExpert.Id).OrderBy(x=>x.Slot.Time).ThenBy(x=>x.Mode).Take(6)
                    .Select(x=>$"{x.Slot.Time:HH:mm} · {x.Mode}").ToArray();
                if(windows.Length>0)reply.Cards.Add(ProfileCard(selectedExpert,selectedExpert.Title,$"{dayToCheck:yyyy-MM-dd} · "+string.Join(" | ",windows)));
            }
            else foreach(var x in found.GroupBy(x=>x.Expert.Id).Select(g=>g.OrderBy(x=>x.Slot.Time).ThenBy(x=>x.Mode).First())
                .OrderBy(x=>Array.FindIndex(publicProfiles.ToArray(),p=>p.Id==x.Expert.Id)).Take(3))
                reply.Cards.Add(ProfileCard(x.Expert,$"{x.Expert.Title} · {x.Mode}",$"{x.Slot.Date:yyyy-MM-dd} · {x.Slot.Time:HH:mm} Amman"));
        }
        else
        {
            reply.Message=domain is null?T("These published profiles match the specialty you asked for.","هاي ملفات الخبراء المنشورة اللي تطابق التخصص اللي طلبتيه.")
                :T($"These published profiles have relevant evidence for {domain.Title}. Tell me a date and time to check availability.",$"هاي ملفات الخبراء المنشورة اللي عندهم {domain.Title}. إذا بدك موعد، احكيلي اليوم والساعة.");
            reply.ExpertSearch = new(date, time, searchSubject, "date", city?.Name);
            foreach(var e in publicProfiles.Take(3))
                reply.Cards.Add(ProfileCard(e,e.Title,T("Not checked; choose a date/time","لم يتم تحديد موعد")));
        }
        if (reply.Cards.Count>0)
        {
            reply.Kind="recommendations";
            reply.Message += T(" Prices include the one-hour session and customer fee; no payment has been taken."," الأسعار تشمل جلسة ساعة ورسوم الحجز؛ لم يتم أي دفع.");
        }
        Directory();return reply;
    }

    private static string[] MatchingEvidence(ExpertResponse e,Domain d)
    {
        bool SupportsText(string text)=>d.Evidence.Any(t=>Has(Clean(text),@"(?<![\p{L}\d])"+Regex.Escape(Clean(t))+@"(?![\p{L}\d])"));
        return e.Skills.Prepend(e.Title).Where(SupportsText).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
    }

    private static string MatchFit(ExpertResponse e,Domain d)
    {
        // "Database" alone is related evidence for SQL, not proof of the exact skill.
        if(d.Title=="SQL"&&!Has(Clean(e.Title+" "+string.Join(' ',e.Skills)),@"\bsql\b|mysql|postgresql|sql server|t-sql"))return "related";
        return "direct";
    }

    private static async Task<IReadOnlyDictionary<int,ExpertReviewFacts>> ReadReviewFactsAsync(NexusDbContext db,int[] ids,CancellationToken ct)
    {
        if(ids.Length==0)return new Dictionary<int,ExpertReviewFacts>();
        var now=BookingTime.JordanNow;
        var today=DateOnly.FromDateTime(now);var cutoff=TimeOnly.FromDateTime(now).AddHours(-1);var sameDayEnded=now.Hour>=1;
        var ended=db.Consultations.AsNoTracking().Where(c=>ids.Contains(c.ExpertId)&&(c.PaymentStatus=="paid"||c.PaymentStatus=="refunded") &&
            (c.SessionDate<today || sameDayEnded&&c.SessionDate==today&&c.SessionTime<=cutoff));
        var reviews=await(from review in db.Reviews.AsNoTracking() join session in ended on review.ConsultationId equals session.Id
            where review.BookingId==null&&review.AuthorId==session.UserId&&review.Rating>=1&&review.Rating<=5&&(session.Status=="completed"||session.Status=="confirmed")
            select new {session.ExpertId,review.AuthorId,review.Rating}).ToListAsync(ct);
        var completed=await ended.Where(c=>c.Status=="completed").GroupBy(c=>c.ExpertId).Select(g=>new {Id=g.Key,Count=g.Count()}).ToDictionaryAsync(g=>g.Id,g=>g.Count,ct);
        var grouped=reviews.GroupBy(r=>r.ExpertId).ToDictionary(g=>g.Key,g=>g.ToArray());
        return ids.ToDictionary(id=>id,id=>{
            var rows=grouped.GetValueOrDefault(id);
            return new ExpertReviewFacts(rows?.Length>0?rows.Average(r=>(decimal)r.Rating):null,rows?.Length??0,rows?.Select(r=>r.AuthorId).Distinct().Count()??0,completed.GetValueOrDefault(id));
        });
    }
}


