using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// This assistant drafts the existing provider promotion form; only the service publishes.
internal static class ProviderPromotionAction
{
    private const string Kind = "provider_promotion";
    private static bool Has(string s,string pattern) => Regex.IsMatch(s,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    private static string Clean(string s) => OllamaPlatformAssistant.NormalizeRepeatedArabic(s).Trim();
    private static string Digits(string s) => Regex.Replace(s,@"[\u0660-\u0669\u06f0-\u06f9]", m=>CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Replace('٫','.');
    internal static bool Matches(string prompt)
    {
        var q=PlatformGuide.Clean(Clean(prompt)).Replace('\u0629','\u0647').Trim(' ','\u061f','?','!','.');
        q=Regex.Replace(q,@"(?<!\p{L})([ات]نش)(?=\s*لي\b|\s*لنا\b)","$1ئ");
        // Start only on an actual publication/drafting request, never on a plain title
        // containing words such as "New Year Offer", or a question about venue quotes.
        if(Has(q,@"(?:\u0627\u064a\u0641\u0646\u062a|\u0641\u0639\u0627\u0644\u064a\u0647|\u062a\u0646\u062f\u0631|event|tender|venue request)"))return false;
        if(Has(q,@"^(?:\u0634\u0648|\u0643\u064a\u0641|\u0644\u064a\u0634|\u0643\u0645|\u0648\u064a\u0646|\u0647\u0644|what|how|where|why|cancel|delete|\u062d\u0630\u0641|\u0627\u0644\u063a\u0627\u0621|\u0627\u0644\u063a\u064a|\u0644\u0627)\b"))return false;
        return Has(q,@"^(?:(?:\u0628\u062f\u064a|\u0628\u062f\u0646\u0627|\u0645\u0645\u0643\u0646|\u0644\u0648 \u0633\u0645\u062d\u062a|please|i want(?: you)? to|i need(?: you)? to|we want to)\s+)?(?:(?:\u0627\u0646\u0634(?:\u0626|\u0621|\u0627|\u064a)|\u062a\u0646\u0634(?:\u0626|\u0621|\u0627|\u064a)|\u0627\u0646\u0634\u0631|\u062a\u0646\u0634\u0631|\u0646\u0634\u0631|\u0627\u0639\u0645\u0644|\u062a\u0639\u0645\u0644|\u0633\u0648\u064a|\u062a\u0633\u0648\u064a|\u062c\u0647\u0632|\u062a\u062c\u0647\u0632|\u062d\u0636\u0631|\u062a\u062d\u0636\u0631|\u0636\u064a\u0641|\u062a\u0636\u064a\u0641|\u0627\u0636\u064a\u0641)(?:\s*\u0644\u064a|\s*\u0644\u0646\u0627|\u064a)?|create|publish|make|draft|prepare|start|add)\s+(?:a\s+|an\s+|new\s+)?(?:\u0639\u0631\u0636|\u062e\u0635\u0645|\u0627\u0648\u0641\u0631|\u062f\u064a\u0633\u0643\u0627\u0648\u0646\u062a|offer|promotion|discount)(?!\p{L})")
            || Has(q,@"^(?:\u0628\u062f\u064a|\u0628\u062f\u0646\u0627|i want|i need|we need)\s+(?:a\s+|an\s+)?(?:\u0639\u0631\u0636|\u062e\u0635\u0645|\u0627\u0648\u0641\u0631|offer|promotion|discount)(?!\p{L})")
            || Has(q,@"^(?:new offer|new promotion|new discount)$");
    }

    private sealed record Brief(int? Provider=null,string? Title=null,string? Code=null,string? Description=null,
        bool DescriptionSet=false,string? Audience=null,string? Type=null,decimal? Value=null,decimal? Min=null,
        decimal? Cap=null,DateOnly? Expiry=null,int? Per=null,int? Total=null);

    private static string? Next(Brief b) => b.Provider is null?"provider":b.Title is null?"title":b.Code is null?"code":
        !b.DescriptionSet?"description":b.Audience is null?"audience":b.Type is null?"type":b.Value is null?"value":
        b.Min is null?"min":b.Type=="percent"&&b.Cap is null?"cap":b.Expiry is null?"expiry":b.Per is null?"per":b.Total is null?"total":null;
    private static string? Label(string s) => s.Trim().ToLowerInvariant() switch
    {
        "workspace" or "space" or "provider" or "المساحة" or "مساحة" => "provider",
        "title" or "name" or "عنوان" or "العنوان" or "اسم العرض" => "title",
        "code" or "promo code" or "كود" or "الكود" or "رمز" => "code",
        "description" or "وصف" or "الوصف" => "description",
        "audience" or "recipient" or "الجمهور" or "المستفيد" => "audience",
        "type" or "discount type" or "نوع الخصم" => "type",
        "value" or "discount" or "discount value" or "قيمة الخصم" or "الخصم" => "value",
        "min" or "minimum spend" or "الحد الأدنى" or "الحد الادنى" => "min",
        "cap" or "maximum discount" or "سقف الخصم" => "cap",
        "expiry" or "date" or "expires" or "تاريخ الانتهاء" or "انتهاء" => "expiry",
        "per" or "uses per customer" or "لكل عميل" => "per",
        "total" or "total uses" or "إجمالي الاستخدام" or "اجمالي الاستخدام" => "total",
        _=>null
    };
    private static bool OtherTopic(string q) => Has(q,@"(?:[?؟]$|^(?:شو|كيف|ليش|وين|هل|what|how|where|why|show|list|جيب(?:لي)?|ورجي(?:ني)?|اعرض(?:لي)?|افتح|مرحبا|hello|hi)\b|(?:حجز|حجوز|booking|reservation|تندر|event|ايفنت|إيفنت|جلساتي|مواعيدي|availability|توفري))");
    internal static bool IsEdit(string prompt) { var colon=prompt.IndexOfAny([':', '：']);return colon>0&&Label(prompt[..colon])!=null; }
    internal static bool IsFieldReply(AssistantActionDraft? draft,string prompt)
    {
        if(draft is not { Kind: Kind, Ready: false } || Matches(prompt))return false;
        try
        {
            var b=JsonSerializer.Deserialize<Brief>(draft.Payload);
            if(b is null||Next(b) is null)return false;
            if(IsEdit(prompt)||Has(prompt,@"^(?:\u0627\u0633\u0645\u0647|\u0627\u0633\u0645\u0647\u0627|\u0627\u0633\u0645 \u0627\u0644\u0639\u0631\u0636|\u0627\u0644\u0639\u0646\u0648\u0627\u0646|\u0643\u0648\u062f\u0647|\u0627\u0644\u0643\u0648\u062f|title is|code is)\s+"))return true;
            return !Has(prompt.Trim(),@"(?:[\u061f?]$|^(?:\u0634\u0648|\u0643\u064a\u0641|\u0644\u064a\u0634|\u0648\u064a\u0646|\u0643\u0645|what|how|where|why|show|list|cancel|book|approve|decline)\b)");
        }
        catch(JsonException){return false;}
    }

    private static bool No(string q) => Has(q,@"^(?:0|none|skip|no description|no limit|unlimited|no cap|بدون|بدون وصف|ما في|مافي|لا يوجد|بلا|بدون سقف|غير محدود|بلا حد|بدون حد|ما في حد|مفتوح|لا حد)$");
    private static decimal? Money(string q)
    {
        var s=Regex.Replace(Digits(q),@"\s*(?:%|٪|jod|دينار(?:ات)?|بالمية|بالمئة)\s*$","",RegexOptions.IgnoreCase).Trim();
        return decimal.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var d)&&d>=0&&d<=999999.99m&&decimal.Round(d,2)==d?d:null;
    }
    private static int? Integer(string q,int lo,int hi) =>
        int.TryParse(Regex.Replace(Digits(q),@"\s*(?:مرة|مرات|uses?)\s*$","",RegexOptions.IgnoreCase).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var i)&&i>=lo&&i<=hi?i:null;
    private static DateOnly? Date(string q)
    {
        var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        q=Digits(q).Trim();
        DateOnly d;
        if(q is "today" or "اليوم" or "هسا") d=today;
        else if(q is "tomorrow" or "بكرا" or "بكرة" or "غدا" or "غداً") d=today.AddDays(1);
        else if(!DateOnly.TryParseExact(q,["yyyy-MM-dd","d/M/yyyy","dd/MM/yyyy"],CultureInfo.InvariantCulture,DateTimeStyles.None,out d))return null;
        return d>=today&&d<=today.AddYears(1)?d:null;
    }
    private static Brief? Apply(Brief b,string field,string value,PromotionPage page)
    {
        var raw=value.Trim(); var q=raw.ToLowerInvariant();
        switch(field)
        {
            case "provider":
                var choices=page.Providers.Where(p=>p.Name.Equals(raw,StringComparison.OrdinalIgnoreCase)||p.Id.ToString()==raw||("#"+p.Id)==raw).ToList();
                return choices.Count==1 ? b with {Provider=choices[0].Id}:null;
            case "title":return raw.Length is >=3 and <=100? b with {Title=raw}:null;
            case "code":return Has(raw,@"^[A-Za-z0-9-]{3,30}$")?b with {Code=raw.ToUpperInvariant()}:null;
            case "description":return raw.Length<=300?b with {DescriptionSet=true,Description=No(q)?null:raw}:null;
            case "audience":
                if(q is "both" or "everyone" or "all" or "للجميع" or "للكل" or "الكل" or "الجميع" or "الاثنين" or "الاثنتين" or "افراد وشركات" or "أفراد وشركات" or "مستخدمين وشركات")return b with {Audience="both"};
                if(q is "user" or "individuals" or "individuals only" or "افراد" or "أفراد" or "مستخدمين" or "للمستخدمين" or "للأفراد" or "للافراد" or "الافراد" or "الأفراد")return b with {Audience="user"};
                if(q is "company" or "companies" or "companies only" or "شركة" or "شركات" or "الشركات" or "للشركات")return b with {Audience="company"};
                return null;
            case "type":
                if(q is "percent" or "percentage" or "%" or "نسبة" or "نسبة مئوية" or "بالمية")return b with {Type="percent",Value=null,Cap=null};
                if(q is "fixed" or "fixed amount" or "مبلغ" or "مبلغ ثابت" or "ثابت" or "دينار")return b with {Type="fixed",Value=null,Cap=0};
                return null;
            case "value":
                var v=Money(q); return v is >0 && (b.Type!="percent"||v<=80)?b with {Value=v}:null;
            case "min":
                var min=No(q)?0:Money(q);return min.HasValue&&(b.Type!="fixed"||(min>0&&b.Value<=min*0.8m))?b with {Min=min}:null;
            case "cap":var cap=No(q)?0:Money(q);return cap.HasValue?b with {Cap=cap}:null;
            case "expiry":var expiry=Date(q);return expiry.HasValue?b with {Expiry=expiry}:null;
            case "per":var per=q is "مرة واحدة" or "مرة وحده" or "مرة وحدة" or "مرة" or "once"?1:Integer(q,1,1000);return per.HasValue&&(b.Total is null or 0||b.Total>=per)?b with {Per=per}:null;
            case "total":var total=No(q)?0:Integer(q,0,1000000);return total.HasValue&&(total==0||total>=b.Per)?b with {Total=total}:null;
            default:return null;
        }
    }

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services,User account,string stamp,AssistantRequest request,AssistantActionDraft? draft,bool confirmed,CancellationToken ct,bool repeatStep=false)
    {
        if(account.Role is not ("owner" or "expert"))return null;
        bool ar=request.Language=="ar";
        string T(string en,string a)=>ar?a:en;
        AssistantReply Reply(string message,string kind="clarification")=>new(){Title=T("Create a promotion","إنشاء عرض خصم"),Message=message,Kind=kind,Language=request.Language,Intent="action",Source="NEXUS"};
        AssistantActionResult Pending(AssistantReply reply,Brief b,bool ready=false)=>new(reply,new(Kind,JsonSerializer.Serialize(b),ready));
        var service=services.GetRequiredService<PromotionService>();
        var db=services.GetRequiredService<NexusDbContext>();
        PromotionPage page;
        try {page=await service.LoadAsync(account.Id,account.Role,stamp,ct);}
        catch(LoyaltyRuleException){return new(Reply(T("An active provider account is required.","لازم حساب مقدم خدمة فعال.")));}
        if(page.Providers.Count==0)return new(Reply(T("You need an active workspace or approved expert profile before publishing an offer.","لازم تكون مساحتك فعالة أو ملفك كخبير موافق عليه قبل نشر العرض.")));
        var same=draft?.Kind==Kind;
        Brief b=new();
        if(same)
        {
            try{b=JsonSerializer.Deserialize<Brief>(draft!.Payload)??new();}
            catch(JsonException){return new(Reply(T("Start a new promotion draft.","ابدأ مسودة عرض جديدة.")));}
        }
        if(account.Role=="expert")
        {
            if(page.Providers.Count!=1)return new(Reply(T("I cannot identify a single approved expert profile. Open your offers page.","مش قادر أحدد ملف خبير واحد معتمد. افتح صفحة العروض.")));
            b=b with {Provider=page.Providers[0].Id};
        }
        if(confirmed && (!same||draft?.Ready!=true||Next(b)!=null))return new(Reply(T("The draft is incomplete. Nothing was published.","المسودة ناقصة. ما نشرت إشي.")));
        string q=request.Prompt.Trim(); string? error=null;
        if(!confirmed && !repeatStep && !Matches(q) && same)
        {
            var colon=q.IndexOfAny([':', '：']);
            var key=colon>0?Label(q[..colon]):null;
            var named=Regex.Match(q,@"^(?<key>\u0627\u0633\u0645\u0647|\u0627\u0633\u0645\u0647\u0627|\u0627\u0633\u0645 \u0627\u0644\u0639\u0631\u0636|\u0627\u0644\u0639\u0646\u0648\u0627\u0646|\u0643\u0648\u062f\u0647|\u0627\u0644\u0643\u0648\u062f|title is|code is)\s*[:\uff1a]?\s+(.+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(named.Success)key=Has(named.Groups["key"].Value,@"\u0643\u0648\u062f|code")?"code":"title";
            var perCorrection=Regex.Match(q,@"^(?:per(?: customer)?|\u0644\u0643\u0644 \u0639\u0645\u064a\u0644|\u0645\u0631\u0627\u062a \u0644\u0643\u0644 \u0639\u0645\u064a\u0644|\u062d\u062f \u0627\u0644\u0639\u0645\u064a\u0644)\s*[:\uff1a]?\s+([0-9\u0660-\u0669\u06f0-\u06f9]+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(perCorrection.Success)key="per";
            if(key==null&&OtherTopic(q)&&(!(Next(b) is "title" or "description") || Has(q,@"(?:[?؟]$|^(?:شو|كيف|ليش|وين|هل|what|how|where|why|show|list|جيب(?:لي)?|ورجي(?:ني)?|اعرض(?:لي)?|افتح|مرحبا|hello|hi|احجز|ألغي|الغاء|وافق|ارفض|cancel|book|approve|decline)\b)")))return null;
            key??=Next(b);
            if(key==null)return null;
            if(account.Role=="expert"&&key=="provider")return new(Reply(T("Expert promotions are tied to your approved profile.","عرض الخبير مرتبط بملفك المعتمد.")));
            var answer=perCorrection.Success?perCorrection.Groups[1].Value:named.Success?named.Groups[1].Value:colon>0&&Label(q[..colon])!=null?q[(colon+1)..]:q; var updated=Apply(b,key,answer,page); if(updated is null && key is not ("title" or "description" or "code" or "provider")) updated=Apply(b,key,Clean(answer),page);
            if(updated is null)error=key;
            else b=updated;
        }
        else if(!confirmed&&!repeatStep&&Matches(q)&&same) b=new(Provider:account.Role=="expert"?page.Providers[0].Id:null);
        if(!confirmed&&!same&&!Matches(q))return null;
        // Re-validate all completed fields after edits; never rely upon assumed defaults from the form.
        if(b.Provider.HasValue && !page.Providers.Any(p=>p.Id==b.Provider))b=b with {Provider=null};
        if(b.Code!=null && (await db.Offers.AnyAsync(x=>x.Code==b.Code,ct)||await db.Coupons.AnyAsync(x=>x.Code==b.Code,ct)))
        {error="code";b=b with {Code=null};}
        if(b.Type=="fixed"&&b.Min.HasValue&&b.Value.HasValue&&(b.Min<=0||b.Value>b.Min*0.8m)){error="min";b=b with {Min=null};}
        if(b.Type=="percent"&&b.Value>80){error="value";b=b with {Value=null};}
        if(b.Expiry.HasValue&&Date(b.Expiry.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))==null){error="expiry";b=b with {Expiry=null};}
        if(b.Total>0&&b.Total<b.Per){error="total";b=b with {Total=null};}
        string? field=error??Next(b);
        if(field!=null)
        {
            if(confirmed)return new(Reply(T("The offer no longer passes current rules. Nothing was published. Start again.","العرض ما عاد يحقق الشروط الحالية. ما تم النشر. ابدأ من جديد.")));
            var r=Reply((error==null?"":T("That value is invalid or unavailable. ","القيمة غير صالحة أو غير متاحة. "))+ (field switch {
                "provider"=>T("Which workspace should this offer apply to? Choose the exact name or ID below.","لأي مساحة بدك العرض؟ اختار الاسم أو الرقم من القائمة."),
                "title"=>T("What should the offer title be (3–100 characters)?","شو اسم العرض؟ (3–100 حرف)"),
                "code"=>T("Choose a unique promo code, 3–30 English letters, digits or hyphens.","اختار كود خصم فريد، 3–30 حرف إنجليزي أو رقم أو شرطة."),
                "description"=>T("Write an optional description (up to 300 characters), or say skip.","اكتب وصف للعرض (اختياري، لحد 300 حرف) أو احكي بدون وصف."),
                "audience"=>T("Who can use it? Individuals, companies or both?","مين يقدر يستخدمه؟ أفراد، شركات أو الكل؟"),
                "type"=>T("Percentage discount or fixed amount in JOD?","خصم نسبة مئوية أو مبلغ ثابت بالدينار؟"),
                "value"=>b.Type=="percent"?T("What percentage (0.01–80%)?","كم نسبة الخصم؟ (0.01–80%)"):T("What discount amount in JOD?","كم مبلغ الخصم بالدينار؟"),
                "min"=>b.Type=="fixed"?T("Minimum spend in JOD? The discount cannot exceed 80% of it.","كم الحد الأدنى للإنفاق بالدينار؟ الخصم لازم ما يتجاوز 80% منه."):T("Minimum spend in JOD? Enter 0 for none.","كم الحد الأدنى للإنفاق بالدينار؟ اكتب 0 إذا بدون حد."),
                "cap"=>T("Maximum discount in JOD? Enter 0 for no cap.","كم أقصى مبلغ للخصم بالدينار؟ اكتب 0 إذا بدون سقف."),
                "expiry"=>T("Expiry date (YYYY-MM-DD or tomorrow), within one year?","متى بينتهي العرض؟ اكتب التاريخ YYYY-MM-DD أو بكرا، خلال سنة."),
                "per"=>T("Maximum uses per customer or company (1–1000)?","كم مرة لكل عميل أو شركة؟ (1–1000)"),
                _=>T("Total uses? Enter 0 for unlimited; otherwise at least the per-customer limit.","كم إجمالي مرات الاستخدام؟ 0 لغير محدود، أو رقم ما يقل عن حد العميل.")
            }));

            var order = new List<string>();
            if(account.Role=="owner")order.Add("provider");
            order.AddRange(["title","code","description","audience","type","value","min"]);
            if(b.Type!="fixed")order.Add("cap");
            order.AddRange(["expiry","per","total"]);
            int stepNumber=Math.Max(1,order.IndexOf(field)+1);
            r.Message=T($"Step {stepNumber}: ","\u0627\u0644\u062e\u0637\u0648\u0629 "+stepNumber+": ")+r.Message+T(" Nothing is published yet."," \u0644\u0633\u0647 \u0645\u0627 \u062a\u0645 \u0646\u0634\u0631 \u0627\u0644\u0639\u0631\u0636.");

            if(field=="provider")
            {r.Suggestions=page.Providers.Take(3).Select(p=>"#"+p.Id).ToList();foreach(var p in page.Providers)r.Cards.Add(new(p.Name,T("Workspace","مساحة"),"#"+p.Id,null));}
            if(field=="audience")r.Suggestions=ar?["أفراد","شركات","الكل"]:["individuals","companies","both"];
            if(field=="type")r.Suggestions=ar?["نسبة","مبلغ ثابت"]:["percentage","fixed amount"];
            if(field=="description")r.Suggestions=ar?["بدون وصف"]:["skip"];
            if(field=="cap"||field=="total"||(field=="min"&&b.Type=="percent"))r.Suggestions=["0"];
            return Pending(r,b);
        }
        var form=new PromotionForm {SpaceId=account.Role=="owner"?b.Provider:null,Title=b.Title!,Code=b.Code!,Description=b.Description,
            RecipientRole=b.Audience!,DiscountType=b.Type!,DiscountValue=b.Value!.Value,MinSpend=b.Min!.Value,
            MaxDiscount=b.Cap??0,ExpiresAt=b.Expiry,PerUserLimit=b.Per!.Value,TotalLimit=b.Total!.Value};
        try {Validator.ValidateObject(form,new(form),true);}
        catch(ValidationException){return new(Reply(T("The form is invalid. Start a new draft; nothing was published.","الفورم غير صالح. ابدأ مسودة جديدة؛ ما نشرت إشي.")));}
        var provider=page.Providers.Single(p=>p.Id==b.Provider);
        if(!confirmed)
        {
            var r=Reply(T("Review your promotion. Discounts reduce your earnings; NEXUS fees and commissions do not change. Nothing is published until you confirm.","راجع عرض الخصم. الخصم من أرباحك، ورسوم وعمولات NEXUS ما بتتغير. ما بنشر إشي قبل تأكيدك."),"action-preview");
            var facts=new List<AssistantFact>{
                new(T("Service","الخدمة"),provider.Name), new(T("Promo code","الكود"),form.Code),
                new(T("Description","الوصف"),form.Description??T("None","بدون")),
                new(T("Audience","الجمهور"),form.RecipientRole=="both"?T("Individuals and companies","أفراد وشركات"):form.RecipientRole=="user"?T("Individuals only","أفراد فقط"):T("Companies only","شركات فقط")),
                new(T("Minimum spend","الحد الأدنى"),form.MinSpend.ToString("0.00")+" JOD"),
                new(T("Expiry","الانتهاء"),form.ExpiresAt!.Value.ToString("yyyy-MM-dd")),
                new(T("Uses per customer","مرات لكل عميل"),form.PerUserLimit.ToString()),
                new(T("Total uses","إجمالي الاستخدام"),form.TotalLimit==0?T("Unlimited","غير محدود"):form.TotalLimit.ToString())};
            if(form.DiscountType=="percent")facts.Add(new(T("Maximum discount","سقف الخصم"),form.MaxDiscount==0?T("No cap","بدون سقف"):form.MaxDiscount.ToString("0.00")+" JOD"));
            r.Cards.Add(new(form.Title,T("Promotion preview","معاينة العرض"),form.DiscountValue.ToString("0.##")+(form.DiscountType=="percent"?"%":" JOD"),null){Facts=facts});
            r.Suggestions=ar?["تأكيد التنفيذ","إلغاء التنفيذ"]:["Confirm action","Cancel action"];
            return Pending(r,b,true);
        }
        try
        {
            await service.CreateAsync(account.Id,account.Role,stamp,form,ct);
            var saved=await db.Offers.AsNoTracking().SingleOrDefaultAsync(o=>o.Code==form.Code&&o.CreatedByProviderUserId==account.Id&&o.IsActive,ct);
            var r=Reply(saved!=null?T($"Your promotion #{saved.Id} is published with code {form.Code}.",$"تم نشر عرضك رقم {saved.Id} بكود {form.Code}."):T("The publish operation returned, but I couldn't verify it. Check your offers page before retrying.","عملية النشر رجعت، بس ما قدرت أتأكد من الحفظ. افتح عروضك قبل المحاولة مرة ثانية."),saved!=null?"action-result":"clarification");
            r.Actions.Add(new(T("Manage offers","إدارة العروض"),"/Promotions")); return new(r);
        }
        catch(Exception ex) when(ex is LoyaltyRuleException or ValidationException)
        {return new(Reply(T("The promotion was rejected by current rules. Nothing was published. Review the offer form.","النظام رفض العرض حسب الشروط الحالية. ما تم النشر؛ راجع الفورم.")));}
        catch(Exception ex) when(ex is SqlException or DbUpdateException)
        {return new(Reply(T("I couldn't verify publication. Check your existing offers before retrying.","ما قدرت أتأكد من النشر. شيك على عروضك الحالية قبل إعادة المحاولة.")));}
    }
}
