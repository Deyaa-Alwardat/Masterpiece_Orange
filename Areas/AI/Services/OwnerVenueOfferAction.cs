using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class OwnerVenueOfferAction
{
    private const string Kind = "owner_venue_offer";
    private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private sealed record Draft(int RequestId = 0, int SpaceId = 0, string? Brief = null, int[]? Rooms = null,
        decimal? Price = null, int? Validity = null, int[]? Services = null, string? Notes = null, string Field = "request", string? Review = null);
    private static string Clean(string s) => Regex.Replace(PlatformGuide.Clean(s), @"[\u0660-\u0669\u06f0-\u06f9]",
        m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
    private static bool Has(string s, string pattern) => Regex.IsMatch(s, pattern, Opt);
    private static bool Command(string q) => !Has(q, @"(?:^|\s)(?:how|why|if|كيف|ليش|شو|هل|اذا|ما)(?:\s|$)|don't|do not")
        && Has(q, @"(?:send|submit|create|prepare|make|offer|quote|اعمل|قدم|ابعث|ابعت|ارسل|جهز|انشئ|بدي|اعطيني).*(?:\boffer\b|\bquote\b|(?<!\p{L})(?:عرض|اوفر)(?!\p{L}))|^(?:offer|quote|عرض|اوفر)\s+(?:for\s+)?(?:event|E[-#])");
    private static bool List(string q) => Has(q, @"event requests?|venue requests?|event offers?|tenders?|(?:my|submitted|sent|previous) offers?|(?:العروض|الاوفرز) (?:اللي |الي )?(?:قدمت|ارسلت|بعت|بعث)|(?:شو|في|ورجيني|جيبلي|اعرض).*?(?:الايفنتات|الايفينتات|الاحداث|الفعاليات)|طلبات (?:الايفنت|ايفنت|الفعاليات|فعاليات|الشركات)|طلبات.*(?:ايفنت|ايفينت|احداث)|(?:شو|ورجيني|جيبلي|اعرض|هات|في|كم).*?(?:تندر|ايفنتات|فعاليات|عروض الشركات|طلبات الشركات)")
        && !Has(q, @"^(?:how|why|explain|كيف|ليش|اشرح)\s") && !Command(q);
    internal static bool Matches(string prompt)
    {
        var q = Clean(prompt);
        return List(q) || Command(q);
    }
    private static int[] Ids(string q, string prefix)
    {
        // Only a dedicated ID list is accepted; never pull numbers out of unrelated messages.
        if (!Has(q, @"^(?:" + prefix + @"\s*[-#]?\s*)?\d+(?:\s*[,،+و]\s*(?:" + prefix + @"\s*[-#]?\s*)?\d+)*\s*[.!؟?]?$")) return [];
        return Regex.Matches(q, @"\d+").Select(x => int.TryParse(x.Value, out var id) ? id : 0).Where(x => x > 0).Distinct().ToArray();
    }
    private static int CommandId(string q) => Regex.Match(q, @"(?:\bE\s*[-#]|\bevent\s+#?|طلب\s*[-#]?)\s*(\d+)", Opt) is { Success: true } m
        && int.TryParse(m.Groups[1].Value,out var id) ? id : 0;
    private static bool None(string q) => Has(q, @"^(?:none|no extras|no services|no notes|without extras|بدون|بدون خدمات|بدون ملاحظات|ما في خدمات|ما في ملاحظات|لا يوجد)$");
    private static string Name(WorkspaceUnit u) => u.Name ?? u.Code;
    private static string Money(decimal n) => n.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
    private static string Schedule(CompanyVenueRequest req) => $"{req.VisitDate:dd/MM/yyyy}"+(req.EndDate.HasValue&&req.EndDate!=req.VisitDate?$" – {req.EndDate:dd/MM/yyyy}":"")
        +(req.Starts.HasValue?$" · {req.Starts:HH:mm}–{req.Ends:HH:mm}":" · Full day");
    private static WorkspaceUnit[] Eligible(WorkspaceDetailsPage page, CompanyVenueRequest req) => page.Units.Where(u => u.Available && (u.Type is "private" or "team") && (!req.SingleRoom || u.Capacity >= req.People)).ToArray();
    private static bool ValidRooms(WorkspaceUnit[] rooms, CompanyVenueRequest req, int[] ids) => ids.Length is >=1 and <=20 && ids.All(id=>rooms.Any(u=>u.Id==id)) &&
        (req.SingleRoom ? ids.Length==1 : rooms.Where(u=>ids.Contains(u.Id)).Sum(u=>u.Capacity)>=req.People);
    private static string Signature(CompanyVenueRequest req, WorkspaceDetailsPage page, Draft d, WorkspacePrice price) =>
        JsonSerializer.Serialize(new { Brief=CompanyVenueQuoteService.BriefVersion(req), page.Space.Id, page.Space.Name, page.Space.OpeningHours, Rooms=Eligible(page,req).Where(x=>d.Rooms!.Contains(x.Id)).OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Name,x.Code,x.Capacity,x.Type}), Services=page.Addons.Where(x=>d.Services!.Contains(x.Id)).OrderBy(x=>x.Id), Price=price });
    
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp, AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        if (account.Role!="owner") return null;
        var quotes=services.GetRequiredService<CompanyVenueQuoteService>();
        var db=services.GetRequiredService<NexusDbContext>();
        var q=Clean(request.Prompt);
        var ar=request.Language=="ar";
        string T(string en,string arabic)=>ar?arabic:en;
        AssistantReply Reply(string message,string type="clarification")=>new(){Intent=Kind,Kind=type,Language=request.Language,Source=T("NEXUS event requests","طلبات الفعاليات في NEXUS"),Message=message};
        AssistantLink Link(int? id=null,int? space=null)=>new(T("Event requests","طلبات الفعاليات"),"/Owners/VenueQuotes"+(id.HasValue?$"?id={id}"+(space.HasValue?$"&spaceId={space}":""):""));
        AssistantActionResult Result(AssistantReply r,Draft? d=null,bool ready=false)
        {
            r.Actions.Add(Link(d?.RequestId>0?d.RequestId:null,d?.SpaceId>0?d.SpaceId:null));
            return new(r,d is null?null:new AssistantActionDraft(Kind,JsonSerializer.Serialize(d),ready));
        }
        Draft? data=null;
        if(draft?.Kind==Kind) {try{data=JsonSerializer.Deserialize<Draft>(draft.Payload);}catch(JsonException){}}
        if(confirmed && (draft is not {Ready:true}||data?.Review is null)) return null;
        if(!confirmed && !List(q) && !Command(q) && (draft is not {Ready:false}||data is null)) return null;
        if(!confirmed && (List(q)||Command(q)&&(!Has(q,@"^\d+$"))))
        {
            var onlyList=List(q);
            data=onlyList?null:new Draft(RequestId:CommandId(q));
            if(onlyList || data!.RequestId==0)
            {
                var queue=await quotes.OwnerPageAsync(account.Id,stamp,null,null,ct);
                var open=queue!.Requests.Where(x=>queue.EligibleRequestIds.Contains(x.Id)).ToArray();
                var offeredIds=queue.Requests.Select(x=>x.Id).ToArray();
                var myOffers=onlyList?await db.CompanyVenueOffers.AsNoTracking().Where(x=>x.OwnerId==account.Id&&offeredIds.Contains(x.RequestId)).OrderByDescending(x=>x.CreatedAt).ThenByDescending(x=>x.Id).ToListAsync(ct):[];
                var submittedOnly=onlyList&&Has(q,@"(?:my|submitted|sent|previous) offers?|(?:العروض|الاوفرز) (?:اللي |الي )?(?:قدمت|ارسلت|بعت|بعث)");
                var eligibleOnly=onlyList&&!submittedOnly&&Has(q,@"(?:لسا|لسه|بعده|بقدر اقدم|مفتوح|open|eligible|can submit)"); var listed=onlyList?queue.Requests.Where(x=>submittedOnly?myOffers.Any(o=>o.RequestId==x.Id):eligibleOnly?queue.EligibleRequestIds.Contains(x.Id):queue.EligibleRequestIds.Contains(x.Id)||myOffers.Any(o=>o.RequestId==x.Id)).ToArray():open;
                if(listed.Length==0)
                {
                    var empty=Reply(onlyList?T("There are no matching upcoming event requests or submitted offers.","ما في فعاليات أو عروض مرسلة مطابقة حالياً."):
                        T("There are no open events eligible for your spaces right now. I cannot suggest an unavailable event.","حالياً ما في فعالية مفتوحة ومساحتك مؤهلة إلها. ما بقدر أقترح طلب غير متاح."));
                    empty.Suggestions.Add(T("My submitted event offers","شو العروض اللي قدمتها للفعاليات؟"));
                    empty.Suggestions.Add(T("My workspace bookings","شو حجوزاتي اليوم؟"));
                    empty.Kind="account";
                    return new(empty);
                }
                var r=Reply(onlyList?T($"{listed.Length} matching requests in the latest list (up to 60). Your submitted offers and their actual status are shown below. Only upcoming events are included; no new offer was sent.",$"في {listed.Length} طلب مطابق ضمن القائمة الأحدث (حتى 60). حالة عروضك المرسلة موضحة تحت. القائمة للفعاليات القادمة فقط، وما انرسل أي عرض جديد.")
                    :T("Choose an eligible event from the options below. Nothing was sent.","اختار الفعالية المناسبة من القائمة. لسا ما انرسل عرض."));
                foreach(var req in listed.Take(12))
                {
                    var facts=new List<AssistantFact>();
                    if(onlyList)
                    {
                        var own=myOffers.Where(o=>o.RequestId==req.Id).ToArray();
                        if(own.Length==0) facts.Add(new(T("Your offer","عرضك"),T("Not submitted yet","لسا ما قدمت عرض")));
                        foreach(var offer in own.Take(6))
                        {
                            var state=req.WithdrawnAt.HasValue?T("Request withdrawn","الطلب مسحوب"):req.AcceptedOfferId==offer.Id?T("Accepted","مقبول"):req.BookingId.HasValue?T("Another offer accepted","تم اختيار عرض آخر"):offer.ExpiresAt<=DateTime.UtcNow?T("Expired","انتهت الصلاحية"):T("Submitted · awaiting company decision","تم الإرسال · بانتظار قرار الشركة");
                            facts.Add(new($"O-{offer.Id}",state+" · "+Money(offer.Total)));
                        }
                    }
                    r.Cards.Add(new($"E-{req.Id} · {req.Title}",$"{req.City} · {Schedule(req)}",T($"{req.People} people",$"{req.People} شخص"),Link(req.Id)){Facts=facts});
                    if(!onlyList) r.Suggestions.Add($"E-{req.Id}");
                }
                if(!onlyList&&open.Length>0){r.InputKind="select";r.InputOptions=open.Select(x=>new AssistantFact($"E-{x.Id} · {x.Title} · {x.City} · {Schedule(x)} · {x.People}",$"E-{x.Id}")).ToList();} if(onlyList)r.Kind="account"; return Result(r,onlyList||open.Length==0?null:data);
            }
        }
        else if(!confirmed && data is not null)
        {
            // A new unrelated query must fall through, never become a partial quote.
            if(Has(q,@"^(?:how|why|what|where|when|who|show|list|tell|can|كيف|ليش|شو|وين|متى|مين|احكي|ورجيني|جيبلي)\s+") || q.EndsWith("?") || q.EndsWith("؟")) return null;
            switch(data.Field)
            {
                case "request": var reqIds=Ids(q,"(?:e|event|طلب)"); if(reqIds.Length!=1)return null; data=data with{RequestId=reqIds[0]}; break;
                case "space": var spaces=Ids(q,"(?:w|space|مساحة)"); if(spaces.Length!=1)return null; data=data with{SpaceId=spaces[0]}; break;
                case "rooms": var roomIds=Ids(q,"(?:r|room|غرفة)"); if(roomIds.Length==0)return null; data=data with{Rooms=roomIds}; break;
                case "price":
                    var amount=Regex.Match(q,@"^(?:price\s*|سعر\s*|بـ?)?(\d{1,7}(?:\.\d{1,2})?)\s*(?:jod|jd|دينار(?: اردني)?)?$",Opt);
                    if(!amount.Success || !decimal.TryParse(amount.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var p))return null;
                    data=data with{Price=p};break;
                case "validity":
                    var h=Regex.Match(q,@"^(\d{1,2})\s*(?:hours?|hrs?|h|ساع[هة]|ساعات)?$",Opt);
                    if(!h.Success||!int.TryParse(h.Groups[1].Value,out var hours))return null;
                    data=data with{Validity=hours};break;
                case "services": var ids=None(q)?Array.Empty<int>():Ids(q,"(?:s|service|خدمة)");if(ids.Length==0&&!None(q))return null;data=data with{Services=ids};break;
                case "notes":
                    if(!None(q)&&(!Has(q,@"^(?:notes?|includes?|ملاحظات?|يشمل)\s*[:：]")&&(q.Length>650||Has(q,@"^(?:احجز|وافق|ارفض|الغي|الغاء|ادفع|احذف|اعمل|بدي|book|approve|decline|cancel|pay|delete|create)\b"))))return null;
                    data=data with {Notes=None(q)?"":Regex.Replace(request.Prompt,@"^[^:：]*[:：]\s*","").Trim()};break;
                default:return null;
            }
        }
        if(data is null||data.RequestId<1)return null;
        try
        {
            await using var tx=confirmed?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
            var page=await quotes.OwnerPageAsync(account.Id,stamp,data.RequestId,data.SpaceId>0?data.SpaceId:null,ct);
            if(page?.Request is not {} req||req.BookingId.HasValue||req.WithdrawnAt.HasValue||page.Spaces.Count==0)
                return Result(Reply(T("This request is no longer open and eligible for your workspaces. Nothing was sent.","الطلب مش مفتوح أو ما في مساحة عندك مؤهلة له حاليا. ما انرسل عرض.")));
            var brief=CompanyVenueQuoteService.BriefVersion(req);
            if(data.Brief is not null&&data.Brief!=brief)return Result(Reply(T("The event details changed. Start again with the latest brief. Nothing was sent.","تفاصيل الفعالية تغيرت. ارجع اختار الطلب من جديد. ما انرسل عرض.")));
            data=data with{Brief=brief};
            if(data.SpaceId==0&&page.Spaces.Count==1)data=data with{SpaceId=page.Spaces[0].Id};
            if(page.SelectedSpace is not {} space || !page.Spaces.Any(x=>x.Id==data.SpaceId) || space.Space.Id!=data.SpaceId)
            {
                if(confirmed)return Result(Reply(T("The selected workspace is no longer eligible. Nothing was sent.","المساحة المختارة مش مؤهلة حاليا. ما انرسل عرض.")));
                var r=Reply(T($"Choose an eligible workspace for E-{req.Id} ({req.City}, {Schedule(req)}, {req.People} people).",$"اختار مساحة مؤهلة لطلب E-{req.Id} ({req.City}، {Schedule(req)}، {req.People} شخص)."));
                foreach(var item in page.Spaces){r.Cards.Add(new($"W-{item.Id} · {item.Name}",item.City,null,Link(req.Id,item.Id)));r.Suggestions.Add($"W-{item.Id}");}
                r.InputKind="select";r.InputOptions=page.Spaces.Select(x=>new AssistantFact($"W-{x.Id} · {x.Name}",$"W-{x.Id}")).ToList(); return Result(r,data with{Field="space",SpaceId=0,Rooms=null,Services=null,Review=null});
            }
            var rooms=Eligible(space,req);
            if(!space.ScheduleValid||rooms.Length==0||(!req.SingleRoom&&rooms.Sum(x=>x.Capacity)<req.People))
                return Result(Reply(T("No eligible set of rooms is currently available for this event's entire schedule. Nothing was sent.","ما في غرف مؤهلة ومتاحة لكل فترة الفعالية حاليا. ما انرسل عرض.")));
            if(data.Rooms is null||!ValidRooms(rooms,req,data.Rooms))
            {
                if(confirmed)return Result(Reply(T("The selected rooms are no longer available or sufficient. Start again. Nothing was sent.","الغرف المختارة تغير توفرها أو سعتها ما بتكفي. ابدأ من جديد. ما انرسل عرض.")));
                var r=Reply(T($"E-{req.Id} · {req.Title}: {req.City}, {Schedule(req)}. Needs: {req.Needs}. Choose "+(req.SingleRoom?"one room":"rooms (comma-separated)")+$" for {req.People} people.",$"E-{req.Id} · {req.Title}: {req.City}، {Schedule(req)}. المتطلبات: {req.Needs}. اختار "+(req.SingleRoom?"غرفة واحدة":"الغرف (الأرقام مفصولة بفاصلة)")+$" تتسع لـ {req.People} شخص."));
                foreach(var room in rooms.Take(20)){r.Cards.Add(new($"R-{room.Id} · {Name(room)}",T($"Capacity: {room.Capacity}",$"السعة: {room.Capacity}"),null,null));r.Suggestions.Add($"R-{room.Id}");}
                if(req.SingleRoom){r.InputKind="select";r.InputOptions=rooms.Select(x=>new AssistantFact($"R-{x.Id} · {Name(x)} · {x.Capacity}",$"R-{x.Id}")).ToList();} return Result(r,data with{Field="rooms",Rooms=null});
            }
            if(data.Price is null or <0.01m or >1000000m)
                return confirmed?null:Result(Reply(T("What's your base quote in JOD, per event day? Send the amount only, e.g. 150.","كم السعر الأساسي للعرض بالدينار لكل يوم فعالية؟ ابعث الرقم مثلا 150.")),data with{Field="price",Price=null});
            if(data.Validity is null or <1 or >72)
                return confirmed?null:Result(Reply(T("How many hours should this offer remain valid (1–72)? It cannot extend past the event start.","كم ساعة بدك يضل العرض صالح (1–72)؟ ما بقدر يتجاوز بداية الفعالية.")),data with{Field="validity",Validity=null});
            if(data.Services is null&&space.Addons.Count==0)data=data with{Services=[]};
            if(data.Services is null||data.Services.Length>20||!data.Services.All(id=>space.Addons.Any(x=>x.Id==id)))
            {
                if(confirmed)return Result(Reply(T("Selected add-ons changed. Nothing was sent.","الخدمات المختارة تغيرت. ما انرسل عرض.")));
                var r=Reply(T("Choose optional add-ons by S- reference, separated by commas, or reply None.","اختار الخدمات الإضافية بأرقام S- مفصولة بفاصلة، أو اكتب بدون."));
                foreach(var item in space.Addons.Take(20)){r.Cards.Add(new($"S-{item.Id} · {item.Name}","",Money(item.Price),null));r.Suggestions.Add($"S-{item.Id}");}r.Suggestions.Add(T("None","بدون"));
                return Result(r,data with{Field="services",Services=null});
            }
            if(data.Notes is null||data.Notes.Length>650)
            {
                if(confirmed)return null;
                var r=Reply(T("Any inclusions or notes to send with your offer? Write Notes: followed by your text, or None.","بدك تضيف ملاحظات أو تفاصيل مشمولة بالعرض؟ احكيلي النص، أو اكتب بدون."));
                r.Suggestions.Add(T("None","بدون"));return Result(r,data with{Field="notes",Notes=null});
            }
            var booking=new CreateBookingRequest{CompanyId=req.CompanyId,PersonalBooking=false,SpaceId=data.SpaceId,BookingDate=req.VisitDate,DurationType=req.Starts.HasValue?"hourly":"daily",StartTime=req.Starts,EndTime=req.Ends,UnitIds=data.Rooms.ToList(),ServiceIds=data.Services.ToList(),People=req.People};
            var units=await db.Units.AsNoTracking().Where(u=>u.SpaceId==data.SpaceId&&data.Rooms.Contains(u.Id)).ToListAsync(ct);
            var rates=await WorkspaceBookingRules.RatesAsync(db,ct);
            WorkspaceBookingRules.ValidateSchedule(booking,space.Space,rates.AdvanceDays);
            var price=WorkspaceBookingRules.Calculate(space.Space,units,booking,space.Addons.Where(a=>data.Services.Contains(a.Id)).Sum(a=>a.Price),rates with{UserFee=WorkspaceBookingRules.VenueOfferServiceFeeRate},data.Price);
            var signature=Signature(req,space,data,price);
            var roomNames=string.Join(", ",rooms.Where(x=>data.Rooms.Contains(x.Id)).Select(x=>Name(x)));
            var serviceNames=string.Join(", ",space.Addons.Where(x=>data.Services.Contains(x.Id)).Select(x=>x.Name));
            if(!confirmed)
            {
                var review=Reply(T("Review your exact event offer. Confirm action to send it or Cancel action to discard. No booking or payment will be created; the rooms are not held. Validity is capped at event start.","راجع تفاصيل العرض بالضبط. اكتب تأكيد الإجراء للإرسال أو إلغاء الإجراء للتراجع. ما رح ينشأ حجز أو دفع، والغرف مش محجوزة. صلاحية العرض لحد بداية الفعالية كحد أقصى."),"action-preview");
                review.Cards.Add(new($"E-{req.Id} · {req.Title}",space.Space.Name,Money(price.Total)+" / "+T("day","يوم"),Link(req.Id,data.SpaceId)){Facts=[
                    new(T("Schedule","الموعد"),Schedule(req)),new(T("Rooms","الغرف"),roomNames),
                    new(T("Base per day","السعر الأساسي لليوم"),Money(price.Base)),new(T("Add-ons","الخدمات"),string.IsNullOrEmpty(serviceNames)?T("None","بدون"):serviceNames+" · "+Money(price.Addons)),
                    new(T("Company fee","رسوم الشركة"),Money(price.Service)),new(T("Total per day","إجمالي اليوم"),Money(price.Total)),new(T("All days","كل الأيام"),Money(price.Total*req.DayCount)),
                    new(T("Validity (hours, up to)","الصلاحية بالساعات (حد أقصى)"),data.Validity.Value.ToString()),new(T("Notes","ملاحظات"),string.IsNullOrEmpty(data.Notes)?T("None","بدون"):data.Notes)]});
                return Result(review,data with{Field="review",Review=signature},true);
            }
            if(data.Review!=signature)return Result(Reply(T("The request, selected rooms, services or price changed. Start again and review the latest details. Nothing was sent.","الطلب أو الغرف أو الخدمات أو السعر تغيروا. ابدأ من جديد وراجع التفاصيل. ما انرسل عرض.")));
            await quotes.SubmitOfferAsync(account.Id,stamp,new VenueOfferForm{RequestId=req.Id,SpaceId=data.SpaceId,BriefVersion=brief,UnitIds=booking.UnitIds,ServiceIds=booking.ServiceIds,BasePrice=data.Price.Value,ValidHours=data.Validity.Value,Included=data.Notes},ct);
            var offer=await db.CompanyVenueOffers.AsNoTracking().SingleOrDefaultAsync(o=>o.RequestId==req.Id&&o.SpaceId==data.SpaceId&&o.OwnerId==account.Id,ct);
            if(offer is null||offer.BasePrice!=price.Base||offer.Total!=price.Total||offer.Fee!=price.Service||offer.AddonPrice!=price.Addons||offer.Commission!=price.Commission
                ||offer.UnitIds!=JsonSerializer.Serialize(data.Rooms)||offer.ServiceIds!=JsonSerializer.Serialize(data.Services)||offer.Included!=data.Notes)throw new DbUpdateConcurrencyException();
            await tx!.CommitAsync(ct);
            var result=Reply(T($"Offer O-{offer.Id} for E-{req.Id} sent. The company can compare it now. Total per day: {Money(offer.Total)}. No rooms are held, no booking or payment was created.",$"انرسل العرض O-{offer.Id} للطلب E-{req.Id}. الشركة بتقدر تقارنه مع العروض الثانية. إجمالي اليوم: {Money(offer.Total)}. الغرف مش محجوزة، وما تم إنشاء حجز أو دفع."),"action-result");
            result.Actions.Add(Link(req.Id,data.SpaceId));return new(result);
        }
        catch(Exception ex) when(ex is DbUpdateConcurrencyException or BookingRuleException or ValidationException or KeyNotFoundException)
        {
            return Result(Reply(T("The offer could not be confirmed. Reopen the event request and review its latest details before trying again.","ما قدرنا نأكد العرض. افتح طلب الفعالية وراجع أحدث التفاصيل قبل ما تحاول مرة ثانية.")));
        }
    }
}