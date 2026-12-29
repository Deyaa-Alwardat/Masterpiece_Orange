using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Only verified member-specific services may perform a desk request. The other paths only read
// official published offers, personal points and saved plans; no checkout or redemption is triggered.
internal static class MemberExtraActions
{
    private const string Kind = "member_extras";
    private static string Clean(string prompt) => Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt)).Replace('ة','ه').Replace('ى','ي'),
        @"[\u0660-\u0669\u06f0-\u06f9]", m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
    private static bool Has(string q,string pattern) => Regex.IsMatch(q,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static string? Topic(string prompt)
    {
        var q=Clean(prompt);
        var savedPlan=Has(q,@"\b(?:my\s+plans?|saved\s+plans?|plan\s+history|previous\s+plans?)\b|خططي|\bخطي\b|خطه\s+محفوظه|الخطط\s+المحفوظ|خطط\s+محفوظه|سجل\s+(?:ال)?خطط|ماي\s+بلان|بلاناتي|بلاني|بلان\s+(?:محفوظ|قديم|سابق)|(?:ال)?خطه\s+(?:الي|اللي|السابقه|القديمه|المحفوظ)");
        var newPlan=MemberPlanChat.Starts(prompt)||Has(q,@"^(?:خططلي|خطلي|خطط\s+لي|خط\s+لي)\s+");
        if(newPlan&&!savedPlan)return null;
        if(savedPlan&&!Has(q,@"\b(?:create|make|generate|build|new)\b|اعمل|انشي|جهز|سوي|جديد"))return "plans";

        // Don't mistake general bullet points or meeting locations for loyalty points.
        var nonLoyalty=Has(q,@"نقاط?\s+(?:قوه|ضعف|القوه|الضعف)|(?:نقطه|نقط)\s+(?:التقاء|اجتماع|لقاء|التجمع)|\b(?:bullet|strengths?)\s+points?\b");
        if(!nonLoyalty&&(Has(q,@"\b(?:points?|rewards?|loyalty|my\s+pass)\b|نقاط|نقاطي|مكافات|مكافاه|الكوبونات\s+الخاصه")||
            Has(q,@"كم|معي|عندي|رصيد|اجمع|اكسب|استبدل|خصم|حسابي")&&Has(q,@"\bنقط(?:ه|ي|ات)?\b")))return "points";
        var explicitOffer=Has(q,@"\b(?:offers?|promotions?|coupons?)\b|عروض|عرض\s+خصم|خصومات|كوبون|اوفرز|اوفرات|(?:ال)?اوفر(?:ز|ات)|ديسكاونت|دسكاونت");
        var nonOffer=Has(q,@"لغيت|الغيت|الغاء|الغا|غرامه|استرجاع|عمول|رسوم|\b(?:cancel|refund|penalty|commission|fee)s?\b");
        if(explicitOffer||!nonOffer&&Has(q,@"\b(?:discounts?|خصم)\b"))return "offers";

        // A workspace with Wi-Fi or printing is a booking/search request, not a desk-service order.
        if(Has(q,@"(?:احجز(?:لي|\s+لي)?|احجز|بدي\s+احجز|book(?:\s+me)?|reserve(?:\s+me)?)\s+(?:a\s+|the\s+)?(?:مساحه|المساحه|مكتب|غرفه|مكان|خبير|جلسه|workspace|space|desk|room|expert|session)\b")||
            Has(q,@"(?:رشحلي|رشح\s+لي|دورلي|دور\s+لي|find|recommend)\s+(?:a\s+)?(?:مساحه|مكان|workspace|space|desk|room)\b"))return null;
        if(Has(q,@"خدمات\s+(?:المساحه|المنصه|الموقع)|(?:المساحه|المنصه|الموقع)\s+.*(?:ايش|شو)\s+خدمات|\b(?:workspace amenities|services at the workspace|platform services)\b")&&!Has(q,@"اطلب|تطلبلي|طلبلي|request\s+service|خدمات\s+المكتب"))return null;
        if(Has(q,@"\b(?:desk\s+services?|service\s+requests?|(?:book|request|order)\s+(?:a\s+|my\s+)?(?:desk\s+)?service|services?\s*#\s*\d+)\b|طلب(?:ات)?\s+(?:ال)?خدم|سيرف[سز]|(?:ال)?خدمات|خدمه|دعم\s+ال(?:طبع|واي|شاش)|صيانه|ضيافه"))return "services";
        if(Has(q,@"اطلب|تطلبلي|تطلب\s+لي|طلبلي|احجزلي|احجز\s+لي|جيبلي|جيب\s+لي|request|book|order|need\s+help|can\s+you")&&
           Has(q,@"(?:wi[ -]?fi|printing|printer|display|maintenance|hospitality|coffee|واي\s*فاي|انترنت|طباعه|طابعه|شاشه|صيانه|ضيافه|قهوه)"))return "services";
        return null;
    }
    internal static bool Matches(string prompt)=>Topic(prompt)is not null;
    private sealed record DeskState(int? ServiceId=null,int? BookingId=null,int? UnitId=null,string? ServiceName=null,string? SpaceName=null,string? UnitName=null,DateOnly? Date=null,TimeOnly? Start=null,TimeOnly? End=null,string[]? OfferCodes=null,int[]? RewardIds=null,int? RewardId=null,int? RewardCost=null,int? RewardCount=null,string? RewardTerms=null);
    private static bool IsOrder(string q)=>Has(q,@"(?:اقدم\s+طلب|قدملي\s+طلب|ابعث\s+طلب|ارسل\s+طلب|اعمل\s+طلب|اطلب|تطلبلي|تطلب\s+لي|طلبلي|احجز|book\s+(?:a\s+)?(?:desk\s+)?service|request\s+(?:a\s+)?(?:service|wi[ -]?fi|printing|display|hospitality|maintenance)|order|send\s+(?:a\s+)?(?:request|service)|need\s+help|request\s+service\s*#)");
    private static readonly (string Pattern,string Code)[] Aliases =
    [
        (@"\bwi[ -]?fi\b|واي\s*فاي|انترنت","desk_wifi"),
        (@"\b(?:printing|printer)\b|طباعه|طابعه","desk_printing"),
        (@"\bdisplay\b|شاشه","desk_display"),
        (@"\bmaintenance\b|صيانه","desk_maintenance"),
        (@"\bhospitality\b|ضيافه","desk_hospitality")
    ];
    private static List<DeskCatalogItem> SelectServices(IReadOnlyList<DeskCatalogItem> catalog,string q)
    {
        // An exact typed ID is one way to select; catalog names/codes and known translations are
        // matched only if those actual service rows are still present.
        var byId=Regex.Match(q,@"(?:service|خدمه|الخدمه)\s*#\s*(\d+)");
        if(byId.Success&&int.TryParse(byId.Groups[1].Value,out int id))return catalog.Where(x=>x.Id==id).ToList();
        return catalog.Where(item=>q.Contains(Clean(item.Name),StringComparison.Ordinal)||q.Contains(Clean(item.Code),StringComparison.Ordinal)||
            Aliases.Any(a=>a.Code==item.Code&&Has(q,a.Pattern))).ToList();
    }
    private static (int BookingId,int UnitId)? SelectDesk(string q)
    {
        var match=Regex.Match(q,@"(?:booking|حجز)\s*(?:b[-#]?\s*|#\s*)?(\d+)\s*[,;/]?\s*(?:unit|وحده|وحده\s+رقم)\s*#?\s*(\d+)");
        if(match.Success&&int.TryParse(match.Groups[1].Value,out var booking)&&int.TryParse(match.Groups[2].Value,out var unit)&&booking>0&&unit>0)return(booking,unit);
        return null;
    }
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services,User account,string stamp,
        AssistantRequest request,AssistantActionDraft? draft,bool confirmed,CancellationToken ct)
    {
        if(account.Role!="user")return null;
        var db=services.GetRequiredService<NexusDbContext>();
        if(!await db.Users.AsNoTracking().AnyAsync(u=>u.Id==account.Id&&u.Role=="user"&&u.Status=="active"&&u.SecurityStamp==stamp,ct))
            throw new UnauthorizedAccessException();
        var q=Clean(request.Prompt);
        bool ar=request.Language=="ar";
        string T(string en,string arabic)=>ar?arabic:en;
        string Amount(decimal value)=>value.ToString("0.##",CultureInfo.InvariantCulture)+" JOD";
        var topic=Topic(request.Prompt);
        DeskState? prior=null;
        if(draft?.Kind==Kind)
        {
            try{prior=JsonSerializer.Deserialize<DeskState>(draft.Payload);}catch(JsonException){}
        }
        AssistantReply Reply(string intent,string title,string message,string kind="account")=>new()
        {Title=title,Message=message,Intent="member_"+intent,Kind=kind,Language=request.Language,Source=T("NEXUS database","بيانات NEXUS")};
        AssistantLink ServiceLink()=>new(T("My desk services","خدمات المكتب"),"/Users/Services");
        AssistantActionResult ServiceAnswer(string message,string kind="clarification",DeskState? waiting=null)
        {
            var reply=Reply("desk_services",T("Desk services","خدمات المكتب"),message,kind);
            reply.Actions.Add(ServiceLink());
            return new(reply,waiting is null?null:new AssistantActionDraft(Kind,JsonSerializer.Serialize(waiting),Ready:false));
        }
        var loyalty=services.GetRequiredService<LoyaltyService>();
        int? Choice()
        {
            var m=Regex.Match(q,@"^(?:(?:رمز|كود|كوبون|المكافاه|مكافاه|اختار|اختاري|الخيار|option|coupon|reward)\s+)*(?<i>[1-5])[؟?! .]*$");
            return m.Success?int.Parse(m.Groups["i"].Value,CultureInfo.InvariantCulture)-1:null;
        }
        if(confirmed && prior?.RewardId is >0 && prior.RewardCost is >0 && prior.RewardCount.HasValue && prior.RewardTerms is {Length:>0})
        {
            try
            {
                var coupon=await loyalty.RedeemAsync(account.Id,prior.RewardId.Value,ct,prior.RewardCount,prior.RewardTerms);
                var done=Reply("points",T("Coupon issued","تم إصدار الكوبون"),T("Your reward is now a personal coupon. Enter this code at checkout; no booking or payment was made.","تم استبدال النقاط وإصدار كوبونك. استخدم هذا الرمز عند الدفع؛ ما تم حجز أو دفع."));
                done.Cards.Add(new(coupon.Title,T("Single-use personal coupon","كوبون شخصي للاستخدام مرة واحدة"),coupon.Code,new(T("My coupons","كوبوناتي"),"/Users/Pass?tab=coupons")){Facts=[new(T("Points used","النقاط المستبدلة"),prior.RewardCost.Value.ToString()),new(T("Code","رمز الكوبون"),coupon.Code),new(T("Expires","الصلاحية"),coupon.ExpiresAt?.ToString("dd/MM/yyyy")??T("No expiry","بدون تاريخ نهاية"))]});
                return new(done);
            }
            catch(LoyaltyRuleException){return new(Reply("points",T("Reward changed","المكافأة تغيرت"),T("This reward is no longer eligible; review your points and coupons. No coupon was issued by this attempt.","المكافأة لم تعد متاحة حسب الشروط الحالية. راجع نقاطك وكوبوناتك؛ لم يصدر كوبون بهذه المحاولة.")));}
        }
        async Task<AssistantActionResult> RewardPreview(int id)
        {
            var catalog=await loyalty.GetOffersAsync(account.Id,ct);
            var reward=catalog.SingleOrDefault(x=>x.Id==id && x.Audience=="reward" && x.IsActive && x.State=="available" && x.PointsCost>0);
            var offer=reward is null?null:await db.Offers.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.RecipientRole!="company",ct);
            if(reward is null || offer is null)return new(Reply("points",T("Reward unavailable","المكافأة غير متاحة"),T("That reward is not currently available on your account.","هاي المكافأة مش متاحة بحسابك حاليًا.")));
            var cost=reward.PointsCost!.Value; var balance=await db.PointsLedger.AsNoTracking().Where(x=>x.UserId==account.Id).SumAsync(x=>(int?)x.Points,ct)??0;
            var count=await db.Coupons.AsNoTracking().CountAsync(c=>c.UserId==account.Id&&c.OfferId==id,ct);
            var reply=Reply("points",T("Review reward","مراجعة استبدال النقاط"),T("Confirm only if you want to exchange points for this coupon. Nothing has been deducted yet.","إذا بدك تستبدل النقاط بهاي المكافأة، أكّد التنفيذ. لسه ما تم خصم أي نقطة."),"action-preview");
            reply.Cards.Add(new(reward.Title,T("Personal coupon","كوبون شخصي"),reward.DiscountType=="percent"?reward.DiscountValue.ToString("0.##")+"%":Amount(reward.DiscountValue),new(T("View rewards","عرض المكافآت"),"/Users/Pass?tab=rewards")){Facts=[new(T("Current points","رصيد النقاط"),balance.ToString()),new(T("Points cost","النقاط المطلوبة"),cost.ToString()),new(T("Remaining points","الرصيد بعد التأكيد"),(balance-cost).ToString())]});
            return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new DeskState(RewardId:id,RewardCost:cost,RewardCount:count,RewardTerms:LoyaltyService.RedemptionTerms(offer))),Ready:true));
        }
        if(!confirmed && prior?.RewardIds is {Length:>0} rewardsFromChat && Choice() is int rewardIndex && rewardIndex>=0 && rewardIndex<rewardsFromChat.Length)
            return await RewardPreview(rewardsFromChat[rewardIndex]);
        if(!confirmed && prior?.OfferCodes is {Length:>0} shownCodes && Choice() is int offerIndex && offerIndex>=0 && offerIndex<shownCodes.Length)
        {
            var code=shownCodes[offerIndex];var offer=(await loyalty.GetOffersAsync(account.Id,ct)).FirstOrDefault(x=>x.Code==code && x.IsActive && x.Audience!="reward" && x.State=="available");
            if(offer is null)return new(Reply("offers",T("Offer unavailable","العرض غير متاح"),T("That code is no longer available.","هاد الكود مش متاح حاليًا.")));
            var result=Reply("offers",T("Selected discount","الخصم المختار"),T("Use this code at checkout. Final eligibility depends on the selected reservation.","استخدم هاد الكود بمرحلة الدفع. الأهلية النهائية حسب الحجز المختار."));
            result.Cards.Add(new(offer.Title,T("Offer code","رمز الخصم"),code,new(T("View offers","عرض العروض"),"/Promotions")){Facts=[new(T("Discount","الخصم"),offer.DiscountType=="percent"?offer.DiscountValue.ToString("0.##")+"%":Amount(offer.DiscountValue)),new(T("Minimum spend","الحد الأدنى"),Amount(offer.MinSpend)),new(T("Expires","الصلاحية"),offer.ExpiresAt?.ToString("dd/MM/yyyy")??T("No expiry","بدون تاريخ نهاية"))]});
            result.Suggestions=[T("Book a workspace with a discount","بدي احجز مساحة بخصم"),T("Book an expert session with a discount","بدي احجز خبير بخصم")];
            return new(result);
        }
        if(!confirmed && topic=="offers" && Has(q,@"كوبون|coupons?") && !Has(q,@"عروض|عرض خصم|offers?|promotions?"))
        {
            var today=DateOnly.FromDateTime(BookingTime.JordanNow);
            var personal=await (from c in db.Coupons.AsNoTracking() join o in db.Offers.AsNoTracking() on c.OfferId equals o.Id
                where c.UserId==account.Id&&c.Status=="unused"&&(!c.ExpiresAt.HasValue||c.ExpiresAt>=today)&&o.IsActive&&(!o.ExpiresAt.HasValue||o.ExpiresAt>=today)
                select new{c.Code,c.ExpiresAt,o.Title}).OrderBy(x=>x.ExpiresAt).Take(5).ToListAsync(ct);
            if(personal.Count>0)
            {
                var response=Reply("points",T("My coupons","كوبوناتي الشخصية"),T("These are your unused personal codes. Enter a matching code at checkout.","هاي رموز الكوبونات الشخصية غير المستخدمة بحسابك. استخدم الرمز المناسب عند الدفع."));
                foreach(var c in personal)response.Cards.Add(new(c.Title,T("Coupon code","رمز الكوبون"),c.Code,new(T("My coupons","كوبوناتي"),"/Users/Pass?tab=coupons")){Facts=[new(T("Expires","الصلاحية"),c.ExpiresAt?.ToString("dd/MM/yyyy")??T("No expiry","بدون تاريخ نهاية"))]});
                return new(response);
            }
            var available=(await loyalty.GetOffersAsync(account.Id,ct)).Where(x=>x.Audience=="reward"&&x.State=="available"&&x.IsActive&&x.PointsCost>0).OrderBy(x=>x.PointsCost).Take(4).ToArray();
            if(available.Length==1 && Has(q,@"رمز|كود|code|استبدل|redeem|اعطيني"))return await RewardPreview(available[0].Id);
            var r=Reply("points",T("My coupons","كوبوناتي"),available.Length==0?T("You don't have an unused personal coupon or an available reward right now. Public offers are separate.","ما عندك كوبون شخصي غير مستخدم أو مكافأة متاحة حاليًا. العروض العامة إشي منفصل."):T("You don't have an unused coupon yet. Choose a reward to review the points cost before confirming.","ما عندك كوبون شخصي غير مستخدم لسه. اختار مكافأة وبعرض خصم النقاط قبل التأكيد."));
            for(int i=0;i<available.Length;i++){var x=available[i];r.Cards.Add(new((i+1)+". "+x.Title,T("Reward","مكافأة"),x.PointsCost+" "+T("points","نقطة"),new(T("View rewards","عرض المكافآت"),"/Users/Pass?tab=rewards")));}
            r.Suggestions=available.Select((x,i)=>T("Reward ","مكافأة ")+(i+1)).ToList();
            r.Actions.Add(new(T("Public offers","العروض العامة"),"/Promotions"));
            return new(r,available.Length==0?null:new AssistantActionDraft(Kind,JsonSerializer.Serialize(new DeskState(RewardIds:available.Select(x=>x.Id).ToArray())),Ready:false));
        }
        if(!confirmed&&topic=="offers")
        {
            var page=await services.GetRequiredService<PromotionService>().LoadAsync(account.Id,"user",stamp,ct);
            var scope=Has(q,@"expert|session|خبير|خبرا|خبراء|جلسه|استشاره")?"consultation":Has(q,@"workspace|desk|space|مساحه|مكتب|غرفه")?"space":null;
            var cards=page.Cards.Where(x=>x.State=="Available"&&(scope is null||x.Offer.AppliesTo=="any"||x.Offer.AppliesTo==scope)).ToList();
            var response=Reply("offers",T("Available offers","العروض المتاحة"),
                cards.Count==0?T("No currently available offers match this request.","ما في عروض متاحة حالياً حسب طلبك."):
                T($"I found {cards.Count} available published offer(s). Final eligibility is checked against your selected booking at checkout.",
                    $"لقيت {cards.Count} عرض متاح. أهلية الخصم النهائية تعتمد على الحجز وبتنحسب وقت الدفع."));
            int index=0; foreach(var card in cards.Take(3))
            {
                var offer=card.Offer;
                var facts=new List<AssistantFact>{new(T("Code","الكود"),offer.Code!),new(T("Provider","مقدم العرض"),card.Provider),
                  new(T("Minimum spend","الحد الأدنى"),Amount(offer.MinSpend)),new(T("Expires","الصلاحية"),offer.ExpiresAt?.ToString("dd MMM yyyy",CultureInfo.InvariantCulture)??T("No published expiry","لا تاريخ معلن"))};
                if(offer.MaxDiscount>0)facts.Add(new(T("Maximum discount","أقصى خصم"),Amount(offer.MaxDiscount)));
                response.Cards.Add(new((++index)+". "+offer.Title,T("Available • applies to "+offer.AppliesTo,"متاح • "+(offer.AppliesTo=="space"?"حجز مساحة":offer.AppliesTo=="consultation"?"جلسة خبير":"الحجوزات والجلسات")),
                    offer.DiscountType=="percent"?offer.DiscountValue.ToString("0.##",CultureInfo.InvariantCulture)+"%":Amount(offer.DiscountValue),
                    new(T("Offers & discounts","العروض والخصومات"),"/Promotions")){Facts=facts});
            }
            if(Has(q,@"كوبون|coupons?"))
            {
                var today=DateOnly.FromDateTime(BookingTime.JordanNow);
                var personal=await (from c in db.Coupons.AsNoTracking() join o in db.Offers.AsNoTracking() on c.OfferId equals o.Id
                    where c.UserId==account.Id&&c.Status=="unused"&&(!c.ExpiresAt.HasValue||c.ExpiresAt>=today)&&o.IsActive&&(!o.ExpiresAt.HasValue||o.ExpiresAt>=today)
                    select new{c.Code,c.ExpiresAt,o.Title}).OrderBy(x=>x.ExpiresAt).Take(5).ToListAsync(ct);
                response.Cards.Add(new(T("Personal unused coupons","كوبوناتي الشخصية غير المستخدمة"),personal.Count==0?T("No matching unused coupons are recorded.","ما عندك كوبونات شخصية غير مستخدمة تطابق البحث."):T("Showing up to five currently recorded coupons. Eligibility still depends on checkout.","هاي حتى خمسة كوبونات غير مستخدمة بالرصيد، والأهلية النهائية وقت الدفع."),null,new(T("My coupons","كوبوناتي"),"/Users/Pass?tab=coupons")){Facts=personal.Select(c=>new AssistantFact(c.Title,c.Code+" · "+(c.ExpiresAt?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??T("No expiry shown","بدون تاريخ انتهاء معلن")))).ToList()});
            }
            response.Suggestions=cards.Take(3).Select((x,i)=>T("Coupon ","رمز كوبون ")+(i+1)).ToList();
            response.Actions.Add(new(T("All offers","كل العروض"),"/Promotions"));
            return new(response,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new DeskState(OfferCodes:cards.Take(3).Select(c=>c.Offer.Code!).ToArray())),Ready:false));
        }
        if(!confirmed&&topic=="points")
        {
            // Use only points as currently recorded. Pass page reconciles new completed/refunded
            // activity; avoid invoking a mutating synchronization in a chat information request.
            var ledger=await db.PointsLedger.AsNoTracking().Where(x=>x.UserId==account.Id).Select(x=>new{x.Points,x.Reason}).ToListAsync(ct);
            var balance=ledger.Sum(x=>x.Points);
            var setting=await db.Settings.AsNoTracking().Where(x=>x.Name=="points_per_jod").Select(x=>x.Value).SingleOrDefaultAsync(ct);
            var rate=int.TryParse(setting,NumberStyles.Integer,CultureInfo.InvariantCulture,out int value)&&value>=0?value:10;
            var today=DateOnly.FromDateTime(BookingTime.JordanNow);
            var couponCount=await db.Coupons.CountAsync(c=>c.UserId==account.Id&&c.Status=="unused"&&(!c.ExpiresAt.HasValue||c.ExpiresAt>=today),ct);
            var rewardCatalog=await services.GetRequiredService<LoyaltyService>().GetOffersAsync(account.Id,ct);
            var rewards=rewardCatalog.Where(o=>o.Audience=="reward"&&o.IsActive&&(!o.ExpiresAt.HasValue||o.ExpiresAt>=today)&&o.PointsCost>0&&o.State=="available").ToList();
            // Reward responses alone don't filter target status; verify the provider before calling a reward available.
            var publishedRewardIds=await db.Offers.AsNoTracking().Where(o=>o.RecipientRole!="company"&&o.Audience=="reward"&&
              (!o.SpaceId.HasValue||db.Spaces.Any(s=>s.Id==o.SpaceId&&s.Status=="active"&&db.Users.Any(u=>u.Id==s.OwnerId&&u.Status=="active"))) &&
              (!o.ExpertId.HasValue||db.Experts.Any(e=>e.Id==o.ExpertId&&e.Status=="approved"&&db.Users.Any(u=>u.Id==e.UserId&&u.Status=="active"))))
              .Select(o=>o.Id).ToListAsync(ct);
            rewards=rewards.Where(x=>publishedRewardIds.Contains(x.Id)).OrderBy(x=>x.PointsCost).ToList();
            var response=Reply("points",T("My NEXUS points","نقاطي"),
                T("This is your recorded points balance. Open your Pass to reconcile newly completed or refunded activity before redeeming a reward.",
                   "هذا رصيد نقاطك المسجل حالياً. افتح صفحة النقاط لتحديث أي حجوزات مكتملة أو مسترجعة حديثاً قبل الاستبدال."));
            response.Cards.Add(new(T("Points balance","رصيد النقاط"),T("Personal rewards ledger","سجل مكافآتك الشخصي"),balance.ToString(CultureInfo.InvariantCulture)+" "+T("points","نقطة"),new(T("My Pass","نقاطي"),"/Users/Pass"))
                {Facts=[new(T("Earned","المكتسبة"),ledger.Where(x=>x.Reason=="earn").Sum(x=>x.Points).ToString(CultureInfo.InvariantCulture)),
                        new(T("Redeemed","المستبدلة"),(-ledger.Where(x=>x.Reason=="redeem").Sum(x=>x.Points)).ToString(CultureInfo.InvariantCulture)),
                        new(T("Unused coupons","كوبونات صالحة"),couponCount.ToString(CultureInfo.InvariantCulture)),
                        new(T("Earn rate","نسبة اكتساب النقاط"),rate.ToString(CultureInfo.InvariantCulture)+T(" points / JOD base fee"," نقطة لكل دينار من السعر الأساسي"))]});
            int rewardCardIndex=0; foreach(var reward in rewards.Take(4))
                response.Cards.Add(new((++rewardCardIndex)+". "+reward.Title,T("Eligible on recorded balance; conditions apply at redemption.","مؤهل حسب الرصيد المسجل؛ يتم التحقق عند الاستبدال."),
                    reward.PointsCost!.Value.ToString(CultureInfo.InvariantCulture)+" "+T("points","نقطة"),new(T("Review reward","مراجعة المكافأة"),"/Users/Pass?tab=rewards")));
            response.Steps.Add(T("Points are earned on completed, paid personal workspace bookings and consultations, based on the base fee; refunds can reverse points.",
                "تُكتسب النقاط من الحجوزات والجلسات الشخصية المدفوعة والمكتملة على السعر الأساسي؛ وقد تُعكس عند الاسترجاع."));
            response.Steps.Add(T("Rewards exchange points for single-use coupons. No points were spent here.","استبدال النقاط يعطي كوبوناً للاستخدام مرة واحدة. لم يتم خصم أي نقاط من الشات."));
            response.Actions.Add(new(T("View rewards","عرض المكافآت"),"/Users/Pass?tab=rewards"));
            response.Suggestions=rewards.Take(4).Select((x,i)=>T("Reward ","مكافأة ")+(i+1)).ToList();
            response.Actions.Add(new(T("My coupons","كوبوناتي"),"/Users/Pass?tab=coupons"));
            return new(response,rewards.Count==0?null:new AssistantActionDraft(Kind,JsonSerializer.Serialize(new DeskState(RewardIds:rewards.Take(4).Select(x=>x.Id).ToArray())),Ready:false));
        }
        if(!confirmed&&topic=="plans")
        {
            var history=await db.AiQueries.AsNoTracking().Where(x=>x.UserId==account.Id&&x.Purpose=="day_plan"&&x.Status=="completed")
                .OrderByDescending(x=>x.CreatedAt).ThenByDescending(x=>x.Id).Take(6).Select(x=>new{x.Id,x.InputJson}).ToListAsync(ct);
            var response=Reply("saved_plans",T("My saved plans","خططي المحفوظة"),T("These are your recent saved planning criteria, not confirmed reservations. Availability and prices are checked again when opened.",
                "هاي أحدث خططك المحفوظة، مش حجوزات مؤكدة. التوفر والأسعار بتنراجع مرة ثانية عند فتح الخطة."));
            foreach(var row in history)
            {
                try
                {
                    var form=JsonSerializer.Deserialize<DayPlanCriteria>(row.InputJson??"{}");
                    if(form is null)continue;
                    var facts=new List<AssistantFact>{new(T("Date","التاريخ"),form.Date.ToString("dd MMM yyyy",CultureInfo.InvariantCulture)),
                        new(T("People","الأشخاص"),form.People.ToString(CultureInfo.InvariantCulture)),new(T("City","المحافظة"),form.City??T("Any","أي محافظة"))};
                    if(form.MaxBudget.HasValue)facts.Add(new(T("Budget","الميزانية"),Amount(form.MaxBudget.Value)));
                    if(form.NeedExpert&&!string.IsNullOrWhiteSpace(form.ExpertTopic))facts.Add(new(T("Expert topic","تخصص الخبير"),form.ExpertTopic));
                    response.Cards.Add(new(T("Plan #","خطة رقم ")+row.Id,T("Saved criteria","معايير محفوظة"),null,
                        new(T("Open plan","عرض الخطة"),"/Users/Planner?id="+row.Id)){Facts=facts});
                }catch(JsonException){}
            }
            if(response.Cards.Count==0)response.Message=T("No readable saved plans yet. You can make a new plan from the planner.","لسا ما في خطط محفوظة قابلة للعرض. ممكن تنشئ خطة جديدة من الصفحة.");
            response.Actions.Add(new(T("Plan my day","خططي"),"/Users/Planner"));
            response.Suggestions.Add(T("Plan a day with a workspace and an expert","اعمل لي خطة اليوم مع مساحة وخبير"));
            return new(response);
        }

        // A draft may only accept explicit service/booking-unit fields, never an unrelated topic.
        if(!confirmed&&topic!="services"&&(prior is null||prior.OfferCodes is not null||prior.RewardIds is not null||prior.RewardId.HasValue))return null;
        var desks=services.GetRequiredService<DeskServiceRequestService>();
        if(confirmed)
        {
            if(draft?.Ready!=true||prior is not {ServiceId:>0,BookingId:>0,UnitId:>0,ServiceName:not null,SpaceName:not null,UnitName:not null,Date:not null})
                return ServiceAnswer(T("There is no reviewed service request to confirm.","ما في طلب خدمة تمت مراجعته للتأكيد."));
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(!await db.Users.AsNoTracking().AnyAsync(u=>u.Id==account.Id&&u.Role=="user"&&u.Status=="active"&&u.SecurityStamp==stamp,ct))
                throw new UnauthorizedAccessException();
            var eligible=(await desks.MemberChoicesAsync(account.Id,ct,prior.BookingId)).SingleOrDefault(c=>c.UnitId==prior.UnitId);
            var service=(await desks.CatalogAsync(ct)).SingleOrDefault(x=>x.Id==prior.ServiceId);
            if(eligible is null||service is null||eligible.SpaceName!=prior.SpaceName||eligible.UnitName!=prior.UnitName||eligible.Date!=prior.Date||
                eligible.Start!=prior.Start||eligible.End!=prior.End||service.Name!=prior.ServiceName)
                return ServiceAnswer(T("The reviewed booking or service has changed or is no longer eligible. Start again; nothing was submitted.",
                    "الحجز أو الخدمة تغيرت أو لم تعد متاحة. ابدأ الطلب من جديد؛ لم يتم إرساله."));
            var existing=await db.ServiceRequests.AsNoTracking().Where(x=>x.BookingId==eligible.BookingId&&x.UnitId==eligible.UnitId&&
                x.ServiceId==service.Id&&(x.Status=="open"||x.Status=="progress")).OrderByDescending(x=>x.Id).Select(x=>(int?)x.Id).FirstOrDefaultAsync(ct);
            if(existing.HasValue)return ServiceAnswer(T($"A matching active request #{existing.Value} already exists. No duplicate was created.",
                $"في طلب مطابق موجود بالفعل رقم {existing.Value}. ما تم إنشاء طلب مكرر."),"account");
            try
            {
                var created=await desks.CreateBatchAsync(account.Id,eligible.BookingId,eligible.UnitId,[service.Id],null,ct,memberActiveOnly:true);
                if(created.Count!=1||!await db.ServiceRequests.AsNoTracking().AnyAsync(x=>x.Id==created[0].Id&&x.BookingId==eligible.BookingId&&x.UnitId==eligible.UnitId&&
                   x.ServiceId==service.Id&&x.Status=="open",ct))
                    return ServiceAnswer(T("The request could not be verified and was not committed. Use the service page.","تعذر التحقق من الطلب ولم يتم حفظه. استخدم صفحة الخدمات."));
                await tx.CommitAsync(ct);
                return ServiceAnswer(T($"Request #{created[0].Id} was sent to the workspace owner; status: open. Nothing was charged by chat.",
                    $"تم إرسال طلب الخدمة رقم {created[0].Id} لصاحب المساحة؛ الحالة: مفتوح. لم يتم خصم مبلغ من الشات."),"account");
            }
            catch(InvalidOperationException){return ServiceAnswer(T("The service is no longer eligible. Check the service page.","الخدمة لم تعد متاحة. راجع صفحة الخدمات."));}
        }

        var catalog=await desks.CatalogAsync(ct);
        var choices=await desks.MemberChoicesAsync(account.Id,ct);
        var selected=SelectServices(catalog,q);
        var deskChoice=SelectDesk(q);
        var bareChoice=prior is { ServiceId:null } && catalog.Any(item=>q.Trim('?','؟','.','!')==Clean(item.Name)||q.Trim('?','؟','.','!')==Clean(item.Code)||Aliases.Any(a=>a.Code==item.Code&&Has(q.Trim('?','؟','.','!'),"^(?:"+a.Pattern+")$")));
        if(topic!="services"&&deskChoice is null&&!bareChoice)return null;
        var isField=bareChoice||Has(q,@"^(?:service|خدمه|الخدمه)\s*#\s*\d+$")||deskChoice.HasValue;
        var wantsHistory=Has(q,@"\b(?:my\s+service\s+requests?|service\s+request\s+history|service\s+history|service\s+request\s+status)\b|طلبات\s+(?:ال)?خدمات|سجل\s+(?:ال)?خدمات|حاله\s+(?:ال)?طلب|طلباتي|وين\s+وصلت|شو\s+صار|شو\s+وضع|حاله\s+(?:ال)?خدمه");
        if(wantsHistory)
        {
            var history=await desks.GetMineAsync(account.Id,ct,memberOnly:true);
            var response=Reply("desk_services",T("My service requests","طلبات خدماتي"),history.Count==0?T("No personal desk service requests found.","ما عندك طلبات خدمات شخصية."):T($"Latest {history.Count} personal service request(s).","هاي أحدث طلبات خدماتك الشخصية."));
            foreach(var item in history.Take(6))
            {
                var label=item.Status switch{"open"=>T("Open","مفتوح"),"progress"=>T("In progress","قيد التنفيذ"),"done"=>T("Completed","مكتمل"),_=>item.Status};
                response.Cards.Add(new(item.ServiceName,T("Request #","طلب رقم ")+item.Id+" • "+item.UnitLabel,label,ServiceLink()));
            }
            response.Actions.Add(ServiceLink());return new(response);
        }
        var wantsOrder=(IsOrder(q)||isField)&&!Has(q,@"^(?:don.t|do\s+not|never|لا\s+تطلب|لا\s+تحجز|how\b|كيف\b|طريقه\b|if\b|لو\b|اذا\b)");
        if(!wantsOrder)
        {
            var response=Reply("desk_services",T("Desk services","خدمات المكتب"),choices.Count==0?
                T("Desk services require an active, paid personal workspace booking. Here is the published service catalog.",
                    "خدمات المكتب تحتاج حجز مساحة شخصي مدفوع ونشط حالياً. هاي قائمة الخدمات المنشورة."):
                T("Choose a service for an active personal workspace booking. Sending a request does not charge payment.",
                    "اختار خدمة لحجز شخصي نشط. إرسال الطلب لا يخصم أي مبلغ."));
            foreach(var item in catalog.Take(5))
                response.Cards.Add(new(item.Name,T("Desk service catalog","خدمة مكتبية منشورة"),null,null));
            if(choices.Count>0)foreach(var item in catalog.Take(5))response.Suggestions.Add(T("Request service #","اطلب خدمة #")+item.Id);
            if(Has(q,@"history|status|سجل|حاله|طلباتي|طلب(?:ات)?\s+الخدمات"))
            {
                var history=await desks.GetMineAsync(account.Id,ct,memberOnly:true);
                foreach(var item in history.Take(4))
                    response.Cards.Add(new(item.ServiceName,T("Request #","طلب رقم ")+item.Id+" • "+item.UnitLabel,item.Status,ServiceLink()));
            }
            response.Actions.Add(ServiceLink());return new(response);
        }
        if(choices.Count==0)return ServiceAnswer(T("You need an active, paid personal workspace booking before requesting a desk service. Nothing was sent.",
            "لازم يكون عندك حجز مساحة شخصي مدفوع ونشط حالياً حتى تطلب خدمة. لم يتم إرسال طلب."));
        if(selected.Count==0&&isField&&prior?.ServiceId is int saved)selected=catalog.Where(x=>x.Id==saved).ToList();
        if(selected.Count!=1)
        {
            var result=ServiceAnswer(T("Choose one published desk service by its number. Nothing was sent.",
                "اختار خدمة مكتبية واحدة من القائمة برقمها. لم يتم إرسال طلب."),waiting:new DeskState());
            foreach(var item in catalog.Take(6))
            {result.Reply.Cards.Add(new(item.Name,T("Service #","خدمة رقم ")+item.Id,null,null));result.Reply.Suggestions.Add(T("Request service #","اطلب خدمة #")+item.Id);}
            return result;
        }
        var selectedService=selected[0];
        var eligibleDesk=deskChoice.HasValue?choices.SingleOrDefault(c=>c.BookingId==deskChoice.Value.BookingId&&c.UnitId==deskChoice.Value.UnitId):
            choices.Count==1?choices[0]:null;
        if(eligibleDesk is null)
        {
            var result=ServiceAnswer(T("Choose the specific unit from your eligible personal booking(s). Nothing was sent.",
                "اختار الوحدة المحددة من حجوزاتك الشخصية المؤهلة. لم يتم إرسال طلب."),waiting:new DeskState(ServiceId:selectedService.Id));
            foreach(var item in choices.Take(5))
            {
                var label=T("Booking","حجز")+" #"+item.BookingId+" "+T("Unit","وحدة")+" #"+item.UnitId;
                result.Reply.Cards.Add(new(item.SpaceName,item.UnitName+" • "+label,item.Date.ToString("dd MMM",CultureInfo.InvariantCulture),null));
                result.Reply.Suggestions.Add(label);
            }
            return result;
        }
        var preview=Reply("desk_services",T("Review service request","مراجعة طلب الخدمة"),
            T("Review this request before sending it to the workspace owner. Nothing was sent or charged yet.",
                "راجع طلب الخدمة قبل إرساله لصاحب المساحة. لم يتم إرساله أو خصم أي مبلغ."),"clarification");
        preview.Cards.Add(new(selectedService.Name,eligibleDesk.SpaceName+" • "+eligibleDesk.UnitName,null,null)
            {Facts=[new(T("Booking","الحجز"),"B-"+eligibleDesk.BookingId),new(T("Date","التاريخ"),eligibleDesk.Date.ToString("dd MMM yyyy",CultureInfo.InvariantCulture))]});
        preview.Actions.Add(ServiceLink());
        var prepared=new DeskState(selectedService.Id,eligibleDesk.BookingId,eligibleDesk.UnitId,selectedService.Name,eligibleDesk.SpaceName,eligibleDesk.UnitName,eligibleDesk.Date,eligibleDesk.Start,eligibleDesk.End);
        return new(preview,new AssistantActionDraft(Kind,JsonSerializer.Serialize(prepared)));
    }
}
