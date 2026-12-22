using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class MemberCostJourney
{
    private static string Clean(string text) => PlatformGuide.Clean(text).Replace('ة','ه').Replace('ى','ي');
    private static string Money(decimal amount) => amount.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
    private static string Pct(decimal value) => value.ToString("0.##",CultureInfo.InvariantCulture)+"%";
    private static bool Has(string text,string expression)=>Regex.IsMatch(text,expression,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    internal static bool IsFeeQuestion(string prompt)
    {
        var q=Clean(prompt);
        return !Has(q,@"محفظ|رصيد|wallet|balance") &&
            (Has(q,@"نسب[هه]|نسبه|عمول|رسوم|اخذت|اخدت|اقتطاع|commission|fees?|percent") &&
             Has(q,@"منص|نكسس|nexus|platform|رسوم\s+(?:الحجز|الخدمه)|booking fee|service fee") ||
             Has(q,@"^(?:و\s*)?(?:طيب\s+)?(?:كم\s+)?(?:النسبه|العموله|الرسوم|what about the fee)[\s؟?!.]*$"));
    }

    internal static bool HasNewPeriod(string prompt) => Has(Clean(prompt),
        @"اليوم|لليوم|امس|مبارح|بكرا|شهر|اسبوع|اخر\s+[0-9٠-٩]+|من البدايه|كل الفتره|بتاريخ|today|yesterday|month|week|all time|\d{4}-\d{2}-\d{2}");

    internal static bool IsPublicPrice(string prompt)
    {
        var q=Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt));
        if (Has(q,@"محفظ|رصيد|دفعت|اندفع|لازم ادفع|حجوزاتي|حجزي|جلساتي|paid|wallet|my booking|\bex[-–]|\bb[-–]|\bs[-–]")) return false;
        return Has(q,@"سعر|اسعار|تكلف|بطلع|بكلف|قديش\s+(?:المكتب|الغرفه|الساعه)|كم\s+(?:المكتب|الغرفه|الساعه)|price|cost|rates?|how much") &&
            Has(q,@"خدم|اضاف|مشروب|قهو|شاي|بروجكتور|ساعه|ساعتين|مكتب|غرف|مساح|مكان|add.?ons?|services?|coffee|workspace|room|desk|hours?");
    }

    internal static bool WantsNearbySpaces(string prompt)
    {
        var q=Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt));
        bool directory=Has(q,@"(?:مساح|مكان\s+اشتغل|مكان\s+شغل|workspace|co.?work)");
        return directory && Has(q,@"اقرب|قريب|قرب|حوالي|حولي|جنبي|بجانبي|بمنطقتي|near(?:by|est)?|closest|around\s+me|near\s+me");
    }

    internal static bool WantsLocationExplanation(string prompt)
    {
        var q=Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt));
        bool source=Has(q,@"كيف\s+(?:عرفت|عرفتي|حددت|جبت|بتعرف)|من\s+وين\s+(?:عرفت|عرفتي|جبت|اجاك)|ليش\s+(?:افتكرت|حسبت|قلت|افترضت)|how\s+(?:did|do)\s+you\s+(?:know|find)|where did you get|are you tracking|بتتبع");
        return source && (FindCity(prompt) is not null || Has(q,@"اني|انني|موقع|مكاني|gps|location|where i am|tracking"));
    }

    internal static AssistantReply LocationExplanation(AssistantRequest request, bool priorHadBooking)
    {
        var ar=request.Language=="ar";
        return new AssistantReply { Intent="spaces", Kind="clarification",
            Message=ar
                ? (priorHadBooking ? "ما بعرف وين إنتِ وما استخدمت موقع جهازك. المكان اللي ظهر كان عنوان المساحة بحجزك، مش موقعك. بأي منطقة بدك أدور؟" :
                    "ما بعرف موقعك الحالي وما بقرأ موقع جهازك. بقدر أدور بالمنطقة اللي بتحكيلي عنها. بأي منطقة بدك أدور؟")
                : (priorHadBooking ? "I don't know where you are and didn't use your device location. That was your booked workspace's address, not your location. Which area should I search?" :
                    "I don't know your current location or read your device's location. I can search an area you tell me. Which area should I search?"),
            Suggestions=ar?["في عمّان","في إربد","في الزرقاء"]:["In Amman","In Irbid","In Zarqa"],
            Source=ar?"دليل المساحات المنشورة في NEXUS":"NEXUS public workspace directory",
        };
    }

    private static string CityClean(string text)=>Regex.Replace(Clean(text).Replace("اء","ا"),@"\s+"," ").Trim();
    internal static JordanGovernorate? FindCity(string prompt)
    {
        var s=CityClean(prompt);
        return JordanGovernorates.All.FirstOrDefault(g=>g.Cities.Append(g.Key).Any(alias=>
            Has(s,@"(?<![\p{L}\d])"+(Has(alias,@"[\u0600-\u06ff]")?@"ب?":"")+Regex.Escape(CityClean(alias))+@"(?![\p{L}\d])")));
    }
    internal static string CityLabel(JordanGovernorate g,bool ar)=>ar?g.Cities.FirstOrDefault(x=>Has(x,@"[\u0600-\u06ff]"))??g.Name:g.Name;

    internal static async Task<AssistantReply> FeePolicyAsync(NexusDbContext db,bool ar,CancellationToken ct)
    {
        var ws=await WorkspaceBookingRules.RatesAsync(db,ct);
        var ex=await ConsultationWorkflowService.ReadRateAsync(db,"consultation_user_fee",6m,ct);
        var r=new AssistantReply { Intent="member_fee_policy", Source=ar?"إعدادات التسعير الحالية في NEXUS":"Current NEXUS pricing settings"};
        r.Message=ar
            ? $"رسوم الخدمة عليك بالحجوزات الجديدة: {Pct(ws.UserFee)} لحجز المساحة على السعر الأساسي مع الإضافات المدفوعة، و{Pct(ex)} لجلسة الخبير على سعرها الأساسي. إذا السؤال عن دفعة قديمة، بعرض الرسم المحفوظ فيها بدل ما أعيد حسابه بنسبة اليوم."
            : $"Current customer fee: {Pct(ws.UserFee)} on a workspace reservation's base and paid add-ons; {Pct(ex)} on an expert session's base rate. Earlier payments keep their saved charges.";
        r.Suggestions=ar?["كم أخذت المنصة من دفعاتي هالشهر؟"]:["What were my booking fees this month?"];
        return r;
    }

    internal static async Task<AssistantReply> CatalogAsync(NexusDbContext db,AssistantRequest request,bool usePrevious,CancellationToken ct)
    {
        var ar=request.Language=="ar";string T(string en,string le)=>ar?le:en;
        var r=new AssistantReply{Intent="member_catalog",Source=T("Published NEXUS workspace prices","الأسعار المنشورة في NEXUS")};
        var q=Clean(request.Prompt);
        var latestCity=FindCity(request.Prompt);
        var city=latestCity??(usePrevious?request.PreviousQuestions.Reverse().Select(FindCity).FirstOrDefault(x=>x is not null):null);
        var activeQuery=new WorkspaceDirectoryService(db).Active;
        var publicSpaces=await activeQuery.OrderBy(s=>s.Name).ThenBy(s=>s.Id).ToListAsync(ct);
        bool Named(string name,string text)=>Has(Clean(text),@"(?<![\p{L}\d])"+Regex.Escape(Clean(name))+@"(?![\p{L}\d])");
        var chosen=publicSpaces.Where(s=>Named(s.Name,request.Prompt)).ToList();
        if(chosen.Count==0&&latestCity is null&&usePrevious)
            chosen=publicSpaces.Where(s=>request.PreviousQuestions.Reverse().Any(x=>Named(s.Name,x))).ToList();
        var choices=chosen.Count>0
            ? chosen : city is null?publicSpaces:publicSpaces.Where(s=>city.Cities.Contains(s.City,StringComparer.OrdinalIgnoreCase)).ToList();
        if(choices.Count==0)
        {
            r.Message=city is null?T("There are no published workspace prices right now.","ما في حاليًا مساحات منشورة أقدر أجيب أسعارها.")
                :T($"There are no published workspaces in {CityLabel(city,false)}.",$"ما في حاليًا مساحة منشورة في {CityLabel(city,true)}.");
            return r;
        }
        if(choices.Count!=1)
        {
            r.Kind="clarification";r.Message=T("Which workspace do you mean? Add-on and unit prices vary by workspace.",
                "أي مساحة قصدك؟ أسعار الحجز والإضافات بتختلف من مكان لمكان.");
            r.Suggestions=choices.Take(5).Select(s=>s.Name).ToList();
            return r;
        }
        var space=choices[0];
        var addons=await (from link in db.SpaceServices.AsNoTracking()
                          join service in db.Services.AsNoTracking() on link.ServiceId equals service.Id
                          where link.SpaceId==space.Id&&service.Kind=="addon"&&service.Code!=WorkspaceBookingRules.ComplimentaryWaterCode
                          orderby service.Name select new {service.Name,link.Price}).ToListAsync(ct);
        var units=await db.Units.AsNoTracking().Where(x=>x.SpaceId==space.Id&&!x.IsBlocked).ToListAsync(ct);
        var linkTo=new AssistantLink(T("Open workspace","فتح المساحة"),"/Spaces/Spaces/Details/"+space.Id);
        bool estimate=Has(q,@"ساعه|ساعتين|\bhour");
        bool addonAsk=Has(q,@"خدم|اضاف|مشروب|قهو|شاي|بروجكتور|add.?ons?|services?|coffee");
        if (estimate)
        {
            var kind=Has(q,@"اجتماع|meeting|team")?"team":Has(q,@"خاصه|خاص|private")?"private":
                Has(q,@"غرف|room")?"rooms":"desk";
            var eligible=units.Where(x=>kind=="rooms"?x.UnitType is "private" or "team":x.UnitType==kind).ToList();
            var hours=Has(q,@"ساعتين|\btwo hours\b")?2m:1m;
            var number=Regex.Match(q,@"(?<n>[0-9٠-٩۰-۹]{1,2})\s*(?:ساع[هات]+|hours?)");
            if(number.Success && int.TryParse(string.Concat(number.Groups["n"].Value.Select(c=>(char)('0'+CharUnicodeInfo.GetDecimalDigitValue(c)))),out var parsed))hours=parsed;
            if (hours is <=0 or > 24)
            {
                r.Kind="clarification";r.Message=T("Choose a duration from one to 24 hours.","حدّدي مدة من ساعة إلى 24 ساعة.");return r;
            }
            if(eligible.Count==0)
            {
                r.Message=T($"No published prices for that unit type at {space.Name}.",$"ما في أسعار منشورة لهالنوع في {space.Name}.");
                r.Actions.Add(linkTo);return r;
            }
            var rates=await WorkspaceBookingRules.RatesAsync(db,ct);
            var unit=eligible.OrderBy(x=>x.HourlyPrice??space.HourlyPrice).ThenBy(x=>x.Id).First();
            // Match checkout cent rounding and the workspace fee without claiming a confirmed booking date.
            var baseValue=WorkspaceBookingRules.Money((unit.HourlyPrice??space.HourlyPrice)*hours);
            var fee=WorkspaceBookingRules.Money(baseValue*rates.UserFee/100m);
            var total=WorkspaceBookingRules.Money(baseValue+fee);
            var unitLabel=kind=="desk"?T("one desk","مكتب واحد"):T("one room","غرفة واحدة");
            r.Message=T($"At {space.Name}, {unitLabel} for {hours:0.##} hour(s) starts at {Money(total)} including {Money(fee)} in service fees. Extras are not included; check availability for your exact date and time.",
                $"في {space.Name}، {unitLabel} لمدة {hours:0.##} ساعة بيبدأ من {Money(total)}، شامل رسوم الخدمة {Money(fee)}. هاد تقدير بدون إضافات، والتوفّر حسب التاريخ والوقت.");
            r.Cards.Add(new(space.Name,T("Price estimate, not a reservation","تقدير سعر، مش حجز"),Money(total),linkTo)
            { Facts=[new(T("Base price","السعر الأساسي"),Money(baseValue)),new(T($"Customer fee ({Pct(rates.UserFee)})",$"رسوم الخدمة ({Pct(rates.UserFee)})"),Money(fee))] });
            return r;
        }
        if(addonAsk)
        {
            var water=await db.Services.AsNoTracking().AnyAsync(s=>s.Code==WorkspaceBookingRules.ComplimentaryWaterCode&&s.Kind=="addon",ct);
            var facts=addons.Select(x=>new AssistantFact(x.Name,Money(x.Price))).ToList();
            if(water)facts.Add(new(T("Bottled water","مي"),T("Included with the booking","مجانًا مع الحجز")));
            r.Message=T($"These are the listed booking add-ons at {space.Name}. They are separate from the workspace rental and checkout fee.",
                $"هاي أسعار الإضافات المسجّلة في {space.Name}. هي غير سعر حجز المكتب أو الغرفة، ورسوم الخدمة بتظهر عند مراجعة السعر.");
            if(facts.Count==0) r.Message=T($"No add-on prices are published at {space.Name}.",$"ما في أسعار إضافات منشورة لـ{space.Name}.");
            if(facts.Count>0) r.Cards.Add(new(space.Name,T("Booking extras","إضافات الحجز"),null,linkTo){ Facts=facts });
            else r.Actions.Add(linkTo);
            r.Suggestions=ar?["إذا حجزت مكتب ساعة، كم بطلع علي؟"]:["How much is one hour at a desk?"];
            return r;
        }
        string Daily()=>units.Count==0?Money(space.DailyPrice):Money(units.Min(x=>x.DailyPrice??space.DailyPrice));
        string Hourly()=>units.Count==0?Money(space.HourlyPrice):Money(units.Min(x=>x.HourlyPrice??space.HourlyPrice));
        r.Message=T($"Published base reservation prices at {space.Name} start at {Hourly()} per hour or {Daily()} per day, before fees and extras.",
            $"أسعار الحجز الأساسية في {space.Name} بتبدأ من {Hourly()} بالساعة أو {Daily()} باليوم، قبل الرسوم والإضافات.");
        r.Actions.Add(linkTo);return r;
    }
}

