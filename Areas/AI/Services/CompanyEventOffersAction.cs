using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Only authorized company event requests and recorded provider quotes. Never charges payment.
internal static class CompanyEventOffersAction
{
    private const string Kind = "company_event_offers";
    private const string Page = "/Companies/VenueQuotes";
    private sealed record State(int? EventId = null, int? OfferId = null, string? Fingerprint = null, bool Compare = false);
    private static string Clean(string p) => Regex.Replace(PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(p)),
        @"[\u0660-\u0669\u06f0-\u06f9]", m=>CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim(' ','?','؟','!','.');
    private static bool Has(string s,string pattern)=>Regex.IsMatch(s,pattern,RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));
    private const string Event = @"(?:ايفنت|ايفينت|إيفنت|فعاليات|فعالية|فعالياتنا|فعاليتي|ايفنتات|الايفنت|الايفنتات|event(?:s)?|venue request(?:s)?|طلب الفعالية|طلبات الفعاليات)";
    private const string Offer = @"(?:اوفرز|اوفر|أوفرز|أوفر|الاوفرز|الاوفر|عروض|عرض|العروض|العرض|offers?)";
    private static bool Accept(string q)=>Has(q,@"(?:^|\s)(?:اقبل|أقبل|وافق|اعتمد|اختار|اختر|اقبلي|وافقي|accept|choose|select|approve)(?:\s|$)");
    private static bool Compare(string q)=>Has(q,@"قارن|مقارنة|ارخص|أرخص|اغلى|أغلى|افضل|أفضل|انسب|أنسب|compare|cheapest|best|lowest");
    internal static bool Matches(string prompt)
    {
        var q=Clean(prompt);
        if(CompanyVenueAction.Matches(prompt)||Has(q,@"خصم|خصومات|كوبون|discount|coupon|promo|تخفيض|عروض المساحات العامة|public offers"))return false;
        if(Has(q,@"^(?:كيف|ليش|شو يعني|what is|how (?:do|can)|why)\b")&&!Has(q,@"وصل|عندي|عنا|لدينا|received|our|my"))return false;
        if(Has(q,@"\b(?:event|evt|offer)[-#]\d+\b"))return true;
        if(Has(q,@"^(?:\u0634\u0648|\u0627\u064a\u0634|\u0645\u0627|\u0647\u0644)\s+(?:\u0641\u064a\s+|\u0639\u0646\u062f\u064a\s+|\u0639\u0646\u0627\s+)?(?:\u0627\u0644)?\u0639\u0631\u0648\u0636(?:\s+(?:\u0627\u0644\u0644\u064a \u0648\u0635\u0644\u062a\u0646\u064a|\u0627\u0644\u0644\u064a \u0648\u0635\u0644\u062a\u0646\u0627|\u0648\u0635\u0644\u062a\u0646\u064a|\u0648\u0635\u0644\u062a\u0646\u0627|\u0627\u0644\u0645\u062a\u0627\u062d\u0629|\u0627\u0644\u0645\u062a\u0627\u062d\u0647|\u0644\u0644\u0641\u0639\u0627\u0644\u064a\u0627\u062a|\u0644\u0644\u0627\u064a\u0641\u0646\u062a\u0627\u062a|\u0644\u0643\u0644 \u0627\u064a\u0641\u0646\u062a))?$")) return true;
        // Read-only offer queries allow casual wording, loanwords and context switches.
        if(Has(q,@"^(?:(?:\u0634\u0648|\u0627\u064a\u0634|\u0645\u0627|\u0647\u0644|\u0643\u0645|\u0627\u0639\u0631\u0636|\u0648\u0631\u062c\u064a\u0646\u064a|\u0641\u0631\u062c\u064a\u0646\u064a|\u062c\u064a\u0628\u0644\u064a|\u0627\u0639\u0637\u064a\u0646\u064a|show|list|what|any|how many)\s+)?(?:(?:\u0641\u064a|\u0639\u0646\u062f\u064a|\u0639\u0646\u0627|the|our|my|received)\s+)?(?:\u0627\u0644)?(?:\u0639\u0631\u0648\u0636|\u0627\u0648\u0641\u0631\u0632|\u0627\u0648\u0641\u0631|offers?)(?:\s+(?:\u0627\u0644\u0644\u064a\s+)?(?:\u0648\u0635\u0644\u062a\u0646\u064a|\u0648\u0635\u0644\u062a\u0646\u0627|\u0648\u0635\u0644\u062a|\u0639\u0646\u062f\u064a|\u0639\u0646\u0627|received|available|\u0644\u0643\u0644 \u0627\u064a\u0641\u0646\u062a|\u0644\u0644\u0641\u0639\u0627\u0644\u064a\u0627\u062a))?$"))return true;
        if(Has(q,Event)&&
            (Has(q,@"^(?:\u0634\u0648|\u0627\u064a\u0634|\u0643\u0645|\u0643\u064a\u0641|\u0648\u064a\u0646|\u0627\u0639\u0631\u0636(?:\u0644\u064a)?|\u062c\u064a\u0628(?:\u0644\u064a)?|\u0648\u0631\u062c\u064a(?:\u0646\u064a)?|\u0641\u0631\u062c\u064a(?:\u0646\u064a)?|\u0639\u0646\u062f\u064a|\u0639\u0646\u0627|show|list|what|which|how many|my|our)\b")||Has(q,"^"+Event+"$"))&&
            !Has(q,@"\u0627\u0646\u0634\u0626|\u0627\u0646\u0634\u0627\u0621|\u0627\u0636\u064a\u0641|create|publish|new event|\u0627\u0644\u063a\u0627\u0621|\u0627\u0644\u063a|withdraw|edit"))return true;
        return Has(q,Offer)&&Compare(q)||Has(q,Offer)&&Has(q,@"وصل|ورد|تلق|عندي|عنا|شركتنا|لنا|مقدم|received|our|my|"+Event)||Has(q,Offer)&&Accept(q);
    }
    private static int? Id(string q,string pattern)
    {
        var m=Regex.Match(q,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
        return m.Success&&int.TryParse(m.Groups[1].Value,out var id)&&id>0?id:null;
    }
    private static string Link(int id)=>$"{Page}/Index/{id}";
    private static string Money(decimal value)=>value.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
    private static string Fingerprint(CompanyVenueRequest req,CompanyVenueOffer offer)=>Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new { Brief=CompanyVenueQuoteService.BriefVersion(req), req.AcceptedOfferId, req.BookingId, req.WithdrawnAt,
            Offer=offer })));
    private static bool Open(CompanyVenueRequest req)=>req.WithdrawnAt is null&&req.BookingId is null&&req.AcceptedOfferId is null&&req.VisitDate>=DateOnly.FromDateTime(BookingTime.JordanNow);
    private static bool Eligible(CompanyVenueRequest req,CompanyVenueOffer offer)=>Open(req)&&offer.ExpiresAt>DateTime.UtcNow&&offer.Capacity>=req.People;
    private static string Dates(CompanyVenueRequest r)=>r.EndDate.HasValue&&r.EndDate!=r.VisitDate
        ? $"{r.VisitDate:yyyy-MM-dd} – {r.EndDate:yyyy-MM-dd}" : $"{r.VisitDate:yyyy-MM-dd}";

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services,User account,string stamp,AssistantRequest request,AssistantActionDraft? draft,bool confirmed,CancellationToken ct)
    {
        if(account.Role!="company")return null;
        var q=Clean(request.Prompt);
        bool ar=request.Language=="ar";
        string T(string en,string arabic)=>ar?arabic:en;
        AssistantReply Reply(string msg,string kind="account")=>new(){Intent=Kind,Kind=kind,Language=request.Language,Message=msg,Source="NEXUS database",Actions=[new(T("Event requests","طلبات الفعاليات"),Page)]};
        AssistantActionResult Result(string msg,string kind="account")=>new(Reply(msg,kind));
        AssistantActionResult With(AssistantReply reply,State state,bool ready=false)=>new(reply,new(Kind,JsonSerializer.Serialize(state),ready));
        State? prior=null;
        if(draft?.Kind==Kind)
            try{prior=JsonSerializer.Deserialize<State>(draft.Payload);}catch(JsonException){return Result(T("Start again; the previous selection is invalid.","ابدأ من جديد، الاختيار السابق غير صالح."),"clarification");}
        var eventId=Id(q,@"(?:event|evt|venue request|ايفنت|إيفنت|الايفنت|فعالية|طلب(?: الفعالية)?)\s*(?:رقم\s*)?[-#]?\s*(\d+)(?!\d)");
        var offerId=Id(q,@"(?:offer|اوفر|الاوفر|أوفر|عرض|العرض)\s*(?:رقم\s*)?[-#]?\s*(\d+)(?!\d)");
        var bare=Id(q,@"^(\d+)$");
        var choose=Accept(q)||confirmed;
        var comparing=Compare(q); var shortFollowup=prior?.EventId.HasValue==true && comparing && Has(q,@"^(?:مين|شو|ايش|which|what).{0,24}(?:افضل|انسب|ارخص|best|cheapest).{0,16}$") || Has(q,@"^(?:مين|شو فيهم|شو وصل|كم سعر|كم أسعار|كم الاسعار|كم الأسعار|احدث|أحدث|آخر واحد|اخر واحد|latest|prices?|how much|which one|ارخصهم|أرخصهم|افضلهم|أفضلهم|انسبهم|أنسبهم|قارنهم|قارن|compare|cheapest|best|مين الارخص|مين الأرخص|مين الافضل|مين الأفضل)$");
        if(!confirmed&&prior is not null&&!Matches(request.Prompt)&&!bare.HasValue&&!shortFollowup&&!(choose&&Has(q,@"^(?:اقبل|أقبل|وافق|اعتمد|اختار|اختر|accept|choose|select|approve)\s*(?:هاد|هذا|هاظ|this|it)?$")))return null;
        if(confirmed){eventId=prior?.EventId;offerId=prior?.OfferId;}
        else
        {
            if(bare.HasValue)
            {
                if(prior?.EventId.HasValue==true)offerId=bare;else eventId=bare;
            }
            if(offerId.HasValue||choose||comparing||!Matches(request.Prompt))
                eventId??=prior?.EventId;
            if(choose&&offerId is null&&prior?.OfferId.HasValue==true)offerId=prior.OfferId;
        }
        var quotes=services.GetRequiredService<CompanyVenueQuoteService>();
        try
        {
            var list=await quotes.CompanyPageAsync(account.Id,stamp,null,ct);
            if(list is null)return Result(T("Company event requests are unavailable.","طلبات الفعاليات غير متاحة الآن."));
            if(eventId is null&&offerId.HasValue)
            {
                // Resolve only within the company's own authorized requests, not globally.
                var matched=new List<int>();
                foreach(var r in list.Requests)
                {
                    var details=await quotes.CompanyPageAsync(account.Id,stamp,r.Id,ct);
                    if(details?.Offers.Any(c=>c.Offer.Id==offerId)==true) matched.Add(r.Id);
                }
                if(matched.Count==1)eventId=matched[0];
                else return Result(T("I cannot verify that offer belongs to your company. Specify its event ID and offer ID.","ما قدرت أتحقق إن العرض تابع لشركتك. اكتب رقم الايفنت ورقم العرض."),"clarification");
            }
            if(eventId is null&&list.Requests.Count==1&&(Has(q,Offer)||choose||comparing))eventId=list.Requests[0].Id;
            if(eventId is null&&Has(q,@"(?:آخر|اخر|احدث|أحدث|latest|most recent)")&&list.Requests.Count>0) eventId=list.Requests[0].Id;
            if(eventId is null)
            {
                var reply=Reply(list.Requests.Count==0?T("Your company has no event requests yet.","شركتك ما عندها طلبات فعاليات لسه."):
                    T("These are your company's latest event requests. Select an event number to see its real offers.","هاي أحدث طلبات الايفنتات لشركتك. اختار رقم الايفنت عشان تشوف العروض الفعلية."));

                var wantsOffers = Has(q,Offer);
                foreach(var r in list.Requests.Take(8))
                {
                    var status=r.WithdrawnAt.HasValue?T("Withdrawn","\u0645\u0633\u062d\u0648\u0628"):r.BookingId.HasValue?T("Booked","\u0645\u062d\u062c\u0648\u0632"):Open(r)?T("Open","\u0645\u0641\u062a\u0648\u062d"):T("Past or closed","\u0633\u0627\u0628\u0642 \u0623\u0648 \u0645\u063a\u0644\u0642");
                    var facts = new List<AssistantFact> {new(T("Attendees","\u0639\u062f\u062f \u0627\u0644\u062d\u0636\u0648\u0631"),r.People.ToString()),new(T("Room setup","\u062a\u0631\u062a\u064a\u0628 \u0627\u0644\u063a\u0631\u0641"),r.SingleRoom?T("One room","\u063a\u0631\u0641\u0629 \u0648\u0627\u062d\u062f\u0629"):T("Multiple rooms allowed","\u0639\u062f\u0629 \u063a\u0631\u0641 \u0645\u0645\u0643\u0646\u0629"))};
                    string detail = $"{r.City} \u00b7 {Dates(r)}";
                    if(wantsOffers)
                    {
                        var eventPage=await quotes.CompanyPageAsync(account.Id,stamp,r.Id,ct);
                        if(eventPage?.Request is not null)
                        {
                            var eventOffers=eventPage.Offers.OrderByDescending(x=>Eligible(r,x.Offer)).ThenBy(x=>x.Offer.Total).Take(3).ToArray();
                            facts.Add(new(T("Received offers","\u0627\u0644\u0639\u0631\u0648\u0636 \u0627\u0644\u0645\u0633\u062a\u0644\u0645\u0629"),eventPage.Offers.Count.ToString(CultureInfo.InvariantCulture)));
                            foreach(var item in eventOffers)
                                facts.Add(new($"OFFER-{item.Offer.Id} \u00b7 {item.SpaceName}",Money(item.Offer.Total*r.DayCount)));
                            if(eventPage.Offers.Count==0)detail += T(" \u00b7 No offers yet"," \u00b7 \u0644\u0627 \u062a\u0648\u062c\u062f \u0639\u0631\u0648\u0636 \u0628\u0639\u062f");
                        }
                        else facts.Add(new(T("Received offers","\u0627\u0644\u0639\u0631\u0648\u0636 \u0627\u0644\u0645\u0633\u062a\u0644\u0645\u0629"),T("Unavailable","\u063a\u064a\u0631 \u0645\u062a\u0627\u062d\u0629 \u0644\u0644\u062a\u062d\u0642\u0642")));
                    }
                    reply.Cards.Add(new($"EVENT-{r.Id} \u00b7 {r.Title}",detail,status,new(T("View event","\u0639\u0631\u0636 \u0627\u0644\u0641\u0639\u0627\u0644\u064a\u0629"),Link(r.Id))) { Facts=facts });
                    reply.Suggestions.Add($"EVENT-{r.Id}");
                    reply.InputOptions.Add(new AssistantFact(r.Title,$"EVENT-{r.Id}"));
                }


                if(wantsOffers && list.Requests.Count>0)
                    reply.Message=T($"Received offer summaries for {list.Requests.Take(8).Count()} latest events. Each card shows the visible offer count, and up to three provider prices. Select an event to see its complete offers.",
                        $"\u0647\u0627\u064a \u0645\u0644\u062e\u0635\u0627\u062a \u0627\u0644\u0639\u0631\u0648\u0636 \u0627\u0644\u0645\u0633\u062a\u0644\u0645\u0629 \u0644\u0623\u062d\u062f\u062b {list.Requests.Take(8).Count()} \u0641\u0639\u0627\u0644\u064a\u0627\u062a. \u0643\u0644 \u0643\u0627\u0631\u062f \u0641\u064a\u0647 \u0639\u062f\u062f \u0627\u0644\u0639\u0631\u0648\u0636 \u0627\u0644\u0638\u0627\u0647\u0631\u0629 \u0648\u0623\u0633\u0639\u0627\u0631 \u0623\u0648\u0644 3 \u0639\u0631\u0648\u0636. \u0627\u062e\u062a\u0627\u0631\u064a \u0627\u0644\u0641\u0639\u0627\u0644\u064a\u0629 \u0644\u062a\u0634\u0648\u0641\u064a \u0643\u0644 \u0639\u0631\u0648\u0636\u0647\u0627.");

                if(reply.InputOptions.Count>0){reply.InputKind="select";reply.InputContext="event";}
                return With(reply,new State(Compare:comparing));
            }
            var page=await quotes.CompanyPageAsync(account.Id,stamp,eventId,ct);
            if(page?.Request is not { } req)return Result(T("I cannot find that event under your company.","ما لقيت هاد الايفنت بحساب شركتك."),"clarification");
            var selected=offerId.HasValue?page.Offers.SingleOrDefault(x=>x.Offer.Id==offerId):null;
            if(offerId.HasValue&&selected is null)return Result(T("That offer is not visible for this event. Nothing changed.","هاد العرض مش موجود للايفنت. ما تغير إشي."),"clarification");
            AssistantCard Card(VenueOfferCard item)
            {
                var o=item.Offer;
                var status=req.AcceptedOfferId==o.Id?T("Accepted","مقبول"):Eligible(req,o)?T("Current offer","عرض ساري"):T("Unavailable or expired","غير متاح أو منتهي");
                return new($"OFFER-{o.Id} · {item.SpaceName}",status,Money(o.Total*req.DayCount),new(T("Review offer","راجع العرض"),Link(req.Id)))
                {
                    Facts=[new(T("Capacity","السعة"),o.Capacity.ToString()),new(T("Rooms","الغرف"),string.IsNullOrWhiteSpace(o.Rooms)?T("Not recorded","غير مسجل"):o.Rooms),
                        new(T("Extras","الخدمات"),string.IsNullOrWhiteSpace(o.Addons)?T("None recorded","لا يوجد مسجل"):o.Addons),
                        new(T("Included","يشمل"),string.IsNullOrWhiteSpace(o.Included)?T("Not specified","غير محدد"):o.Included),
                        new(T("Expiry (Jordan time)","ينتهي بتوقيت الأردن"),o.ExpiresAt.AddHours(3).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)),
                        new(T("Days","الأيام"),req.DayCount.ToString())]
                };
            }
            if(confirmed)
            {
                if(selected is null||prior?.Fingerprint is null||!Eligible(req,selected.Offer)||Fingerprint(req,selected.Offer)!=prior.Fingerprint)
                    return Result(T("The event or quote changed or expired. Review it again; nothing was booked.","الايفنت أو العرض تغيّر أو انتهى. راجعه مرة ثانية، ما صار حجز."),"clarification");
                var bookingId=await quotes.AcceptAsync(account.Id,stamp,req.Id,selected.Offer.Id,ct);
                var saved=await quotes.CompanyPageAsync(account.Id,stamp,req.Id,ct);
                if(saved?.Request?.AcceptedOfferId!=selected.Offer.Id||saved.Request.BookingId!=bookingId)
                    return Result(T("I could not verify the final booking. Check your event before retrying.","ما قدرت أتأكد من نتيجة الحجز. افتح الايفنت قبل ما تعيد الطلب."),"clarification");
                var done=Reply(T($"Offer OFFER-{selected.Offer.Id} accepted for EVENT-{req.Id}. Booking B-{bookingId} was created. No payment was made.",
                    $"تم قبول العرض OFFER-{selected.Offer.Id} للايفنت EVENT-{req.Id} وإنشاء الحجز B-{bookingId}. ما تم دفع أي مبلغ."),"action-result");
                done.Actions=[new(T("View bookings and invoices","الحجوزات والفواتير"),Link(req.Id))];
                return new(done);
            }
            if(choose)
            {
                if(selected is null)
                {
                    var options=page.Offers.Where(c=>Eligible(req,c.Offer)).Take(8).ToList();
                    var ask=Reply(T("Tell me which exact offer you want to accept. I won't choose or commit it for you.",
                        "حدد رقم العرض اللي بدك تقبله. ما رح أختار أو أعتمده عنك."),"clarification");
                    ask.Cards.AddRange(options.Select(Card));
                    ask.Suggestions=options.Select(c=>$"Accept OFFER-{c.Offer.Id}").ToList();
                    if(options.Count>0){ask.InputKind="select";ask.InputContext="offer";ask.InputOptions=options.Select(c=>new AssistantFact(c.SpaceName+" · "+Money(c.Offer.Total*req.DayCount),$"Accept OFFER-{c.Offer.Id}")).ToList();}
                    return With(ask,new(req.Id));
                }
                if(!Eligible(req,selected.Offer))return Result(T("This offer cannot be accepted now. Nothing changed.","هاد العرض غير قابل للقبول هسا. ما تغير إشي."),"clarification");
                var review=Reply(T($"Review acceptance for EVENT-{req.Id}: {req.Title}, {Dates(req)}, {req.People} attendees. The total is {Money(selected.Offer.Total*req.DayCount)}. Confirming creates a booking and invoice if availability and prices still pass server checks. It does not pay.",
                    $"راجع قبول العرض للايفنت EVENT-{req.Id}: {req.Title}، {Dates(req)}، {req.People} أشخاص. الإجمالي {Money(selected.Offer.Total*req.DayCount)}. التأكيد ينشئ حجز وفاتورة إذا التوفر والأسعار لسه صحيحة، وما بدفع."),"action-preview");
                review.Cards.Add(Card(selected));review.Actions=[new(T("Review event","راجع الايفنت"),Link(req.Id))];
                return With(review,new(req.Id,selected.Offer.Id,Fingerprint(req,selected.Offer)),true);
            }
            var offers=page.Offers.OrderByDescending(c=>Eligible(req,c.Offer)).ThenBy(c=>c.Offer.Total).ThenBy(c=>c.Offer.Id).ToList();
            var active=offers.Where(c=>Eligible(req,c.Offer)).ToList();
            var compare=comparing||prior?.Compare==true;
            var msg=offers.Count==0?T($"No offers have arrived for EVENT-{req.Id} ({req.Title}), so there is nothing to compare yet.",$"لسه ما وصل عروض لـ EVENT-{req.Id} ({req.Title})، فما في عروض نقارن بينها حالياً."):
                T($"{offers.Count} visible offers for EVENT-{req.Id}; {active.Count} currently eligible by recorded capacity and expiry. Final availability is checked on acceptance.",
                    $"في {offers.Count} عروض ظاهرة للايفنت EVENT-{req.Id}؛ {active.Count} سارية حسب السعة والتاريخ المسجل. التوفر النهائي بنفحصه عند القبول.");
            if(compare&&active.Count>0)
            {
                var cheapest=active[0];
                msg+=T($" Lowest recorded total among current visible offers: OFFER-{cheapest.Offer.Id} ({Money(cheapest.Offer.Total*req.DayCount)}). Compare included services and capacity too.",
                    $" أقل إجمالي مسجل بين العروض السارية الظاهرة: OFFER-{cheapest.Offer.Id} ({Money(cheapest.Offer.Total*req.DayCount)}). هذا الخيار الأقل سعراً، وسعته بتكفي العدد المطلوب وعرضه لسه ساري. راجع الخدمات المشمولة الظاهرة قبل الاختيار؛ التوفر بنفحصه عند القبول.");
            }
            if(compare&&offers.Count>0&&active.Count==0)msg+=T(" None is currently eligible, so I cannot recommend one for acceptance."," ولا عرض حالياً مؤهل للقبول، فما بقدر أوصي بعرض منتهي أو غير مناسب."); var result=Reply(msg);
            result.Actions=[new(T("View all offers","عرض كل العروض"),Link(req.Id))];
            result.Cards.AddRange((selected is null?offers.Take(8):[selected]).Select(Card));
            result.Suggestions=active.Take(4).Select(c=>$"Accept OFFER-{c.Offer.Id}").ToList();
            if(active.Count>0){result.InputKind="select";result.InputContext="offer";result.InputOptions=active.Take(8).Select(c=>new AssistantFact(c.SpaceName+" · "+Money(c.Offer.Total*req.DayCount),$"Accept OFFER-{c.Offer.Id}")).ToList();}
            return With(result,new(req.Id,offerId,Compare:compare));
        }
        catch(UnauthorizedAccessException){return Result(T("I cannot access those company records.","ما عندي صلاحية على هاي البيانات."),"clarification");}
        catch(BookingRuleException){return Result(T("The booking rules no longer allow this offer. Check the event and available offers before trying again.","شروط الحجز ما بتسمح بقبول العرض هسا. راجع الايفنت والعروض قبل ما تعيد المحاولة."),"clarification");}
        catch(Exception ex)when(ex is SqlException or DbUpdateException)
        {return Result(T("I couldn't verify the result. Check your event page before repeating any action.","ما قدرت أتأكد من النتيجة. راجع صفحة الايفنت قبل ما تعيد أي إجراء."),"clarification");}
    }
}


