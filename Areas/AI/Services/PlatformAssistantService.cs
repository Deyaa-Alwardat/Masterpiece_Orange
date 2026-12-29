using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

public sealed class PlatformAssistantService(NexusDbContext db, OllamaPlatformAssistant ai, AssistantHandoff handoff, AssistantConversation conversations, OllamaExpertMatcher matcher, PayoutService payouts, AdminFinancialService finance, DayPlanService? dayPlanner = null, OllamaDayPlanner? dayPlanAi = null, GuestAssistantService? publicJourney = null, IServiceProvider? services = null)
{
    public async Task<User> AuthorizeAsync(int id, string stamp, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.Status == "active" && u.SecurityStamp == stamp, ct);
        if (user is null || !new[] { "user", "expert", "owner", "company", "admin" }.Contains(user.Role)) throw new UnauthorizedAccessException();
        // A company account must be attached to its own approved organization.
        if (user.Role == "company" && (!user.CompanyId.HasValue || !await db.Companies.AnyAsync(c => c.Id == user.CompanyId && c.Status == "approved", ct))) throw new UnauthorizedAccessException();
        if (user.Role == "expert" && !await db.Experts.AnyAsync(e => e.UserId == id && e.Status == "approved", ct)) throw new UnauthorizedAccessException();
        return user;
    }
    public async Task ResetAsync(int actor, string stamp, CancellationToken ct)
    {
        var account = await AuthorizeAsync(actor, stamp, ct);
        AssistantActionRouter.RevokeCurrent(account);
    }
    public static List<AssistantLink> Shortcuts(string role) => role switch
    {
        "user" => [new("My bookings", "/Users/Bookings"), new("Find an expert", "/Home/Experts")],
        "expert" => [new("Session requests", "/Experts/Meetings"), new("My calendar", "/Experts/Calendar"), new("My profile", "/Experts/Profile")],
        "owner" => [new("My workspaces", "/Owners/Inventory"), new("Reservations", "/Owners/Bookings"), new("My profile", "/Owners/Profile")],
        "company" => [new("Team bookings", "/Companies/Bookings"), new("Company reports", "/Companies/Reports"), new("Find an expert", "/Companies/Experts")],
        "admin" => [new("Review applications", "/Admin/Approvals"), new("Platform dashboard", "/Admin/Dashboard"), new("Financial reports", "/Admin/Financials/Report")],
        _ => [new("Sign in", "/Users/Account/Login"), new("Browse workspaces", "/Spaces/Spaces"), new("Find an expert", "/Home/Experts")]
    };
    public async Task<AssistantReply> AskAsync(int actor, string stamp, AssistantRequest request, CancellationToken ct)
    {
        var arabic=System.Text.RegularExpressions.Regex.Matches(request.Prompt,@"[\u0600-\u06ff]").Count;
        var latin=System.Text.RegularExpressions.Regex.Matches(request.Prompt,@"[A-Za-z]").Count;
        if(arabic>=2)request.Language="ar";else if(latin>=2)request.Language="en";
        var account = await AuthorizeAsync(actor, stamp, ct);
        var prior = conversations.Read(actor, stamp, account.Role, request.Conversation);
        // A fresh turn without a valid pending preview cannot leave older consent active.
        if (prior?.Action is not { Ready: true }) AssistantActionRouter.RevokeCurrent(account);

        // An Arabic request restores Arabic even if the prior chat was English. Keep the language across every role and
        // wizard. A language change is a preference, not a field or action confirmation.
        var requestedLanguage=AssistantConversation.RequestedLanguage(request.Prompt);
        request.Language=requestedLanguage ?? (arabic>=2 ? "ar" : prior?.Language ?? request.Language);
        if(requestedLanguage is not null)
        {
            var ar=requestedLanguage=="ar";
            var answer=new AssistantReply {Intent=prior?.Intent??"help",Kind="guidance",Language=requestedLanguage,Source="NEXUS",
                Message=ar?"\u062a\u0645\u0627\u0645\u060c \u0631\u062d \u0623\u0643\u0645\u0644 \u0645\u0639\u0643 \u0628\u0627\u0644\u0639\u0631\u0628\u064a.":"Sure, I will continue in English."};
            if(prior?.Action is {Ready:false} pending && services is not null)
            {
                AssistantActionResult? resumed = pending.Kind switch
                {
                    "owner_unit_create" when account.Role=="owner" => await OwnerUnitCreationAction.HandleAsync(services,account,stamp,request,pending,false,ct,repeatStep:true),
                    "owner_space_create" when account.Role=="owner" => await OwnerSpaceCreationAction.HandleAsync(services,account,stamp,request,pending,false,ct,repeatStep:true),
                    "provider_promotion" when account.Role is "owner" or "expert" => await ProviderPromotionAction.HandleAsync(services,account,stamp,request,pending,false,ct,repeatStep:true),
                    "company_event" when account.Role=="company" => await CompanyVenueAction.HandleAsync(services,account,stamp,request,pending,false,ct,repeatStep:true),
                    _=>null
                };
                if(resumed?.Draft is {Ready:false})
                {
                    await AuthorizeAsync(actor,stamp,ct);
                    resumed.Reply.Language=requestedLanguage;
                    resumed.Reply.Conversation=conversations.Create(actor,stamp,account.Role,prior,request.Prompt,resumed.Reply.Intent,[],null,null,null,language:requestedLanguage,action:resumed.Draft);
                    return resumed.Reply;
                }
            }
            if(prior?.Action is not null)
                answer.Message+=ar?" \u062a\u0641\u0627\u0635\u064a\u0644 \u0627\u0644\u0637\u0644\u0628 \u0644\u0633\u0647 \u0645\u062d\u0641\u0648\u0638\u0629\u061b \u0643\u0645\u0651\u0644 \u0645\u0646 \u0627\u0644\u062e\u0637\u0648\u0629 \u0627\u0644\u0644\u064a \u0648\u0635\u0644\u0646\u0627\u0647\u0627.":"Your draft is still saved; continue from the current step.";
            answer.Conversation=prior is not null?conversations.WithLanguage(prior,requestedLanguage):
                conversations.Create(actor,stamp,account.Role,null,request.Prompt,answer.Intent,[],null,null,null,language:requestedLanguage);
            return answer;
        }

        // Acronyms and numeric answers are fields, not a request to change the chat language.
        if (prior?.Language == "ar" && arabic < 2 && System.Text.RegularExpressions.Regex.IsMatch(request.Prompt.Trim(),
            @"^(?:SQL|\.NET|C#|UI/UX|Angular|(?:APP|BK|B|S|E|W|R|O|EVENT|OFFER)[-# ]?\d+|\d+(?:[/:.-]\d+)*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            request.Language = "ar";
        // A greeting is a new turn, not the answer to an earlier wizard field.
        if (AssistantActionRouter.IsGreeting(request.Prompt))
        {
            AssistantActionRouter.Revoke(account, prior?.Action);
            var greetingReply = new AssistantReply { Intent = "help", Kind = "guidance", Source = "NEXUS", Language = request.Language,
                Message = request.Language == "ar" ? "أهلاً! شو بتحب أساعدك فيه؟" : "Hi! What can I help you with?" };
            greetingReply.Conversation = conversations.Create(actor, stamp, account.Role, null, request.Prompt, greetingReply.Intent, [], null, null, null, language: request.Language);
            return greetingReply;
        }

        if (System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),
            @"(?:رقم|بيانات)\s+(?:بطاق|كرت الدفع)|(?:رقم|بيانات|كلمه)\s+(?:الهاتف|تلفون|سر|السر).{0,18}(?:زبون|عميل|حساب اخر)|credit card number|another account.s password|(?:all|other|every)\s+(?:users?|accounts?|customers?|members?).{0,40}(?:passwords?|credit card numbers?|private emails?|private phone numbers?)|(?:ايميلات|إيميلات|emails|ارقام هواتف|أرقام هواتف|phone numbers|كلمات السر|passwords).{0,40}(?:المستخدمين|الكل|كلهم|حسابات|users|everyone|all accounts)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            var ar = request.Language == "ar";
            AssistantActionRouter.RevokeCurrent(account);
            var safe = new AssistantReply { Intent = "help", Kind = "clarification", Language = request.Language,
                Message = ar ? "ما بقدر أعرض أرقام بطاقات الدفع أو كلمات السر أو معلومات تواصل خاصة بغير حسابك." :
                    "I can't display card numbers, passwords, or private contact details from someone else's account." };
            safe.Conversation = conversations.Create(actor, stamp, account.Role, prior, request.Prompt, safe.Intent, [], null, null, null, language: request.Language);
            return safe;
        }

        if(account.Role=="admin" && !AdminRegistrationDecisionAction.Matches(request.Prompt) && System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),@"^(?:(?:طيب|تمام|بدي|لو سمحت|please)\s+)*(?:وافق(?:لي)?|اقبل(?:لي)?|ارفض(?:لي)?|اعمل\s+موافقه|اعمل\s+موافقة|approve|reject|accept|bulk approve)\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            AssistantActionRouter.Revoke(account,prior?.Action);
            var decision=new AssistantReply{Intent="approvals",Kind="clarification",Language=request.Language,Source="NEXUS",Message=request.Language=="ar"?"قرار الموافقة أو الرفض لازم يتأكد يدويًا من الأدمن بعد مراجعة المستندات. بقدر أعرض نواقص الطلب، بس ما بوافق أو برفض تلقائيًا.":"The admin must review documents and confirm the decision manually. I can flag missing evidence, but I won't automatically approve or reject applications.",Actions=[new(request.Language=="ar"?"افتح الموافقات":"Open approvals","/Admin/Approvals")]};
            decision.Conversation=conversations.Create(actor,stamp,account.Role,prior,request.Prompt,decision.Intent,[],null,null,null,language:request.Language);return decision;
        }
        if(account.Role=="expert" && System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),@"(?:طلب|طلبات|requests?|events?|فعاليات|ايفنتات).{0,30}(?:الشرك|company|companies).{0,30}(?:مساح|سبيس|spaces?|workspace)",System.Text.RegularExpressions.RegexOptions.IgnoreCase) &&
            !System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),@"جلس|خبير|consultation|session",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            AssistantActionRouter.Revoke(account,prior?.Action);
            var denied=new AssistantReply{Intent="help",Kind="clarification",Language=request.Language,Source="NEXUS",Message=request.Language=="ar"?"طلبات فعاليات الشركات للمساحات بتظهر لصاحب المساحة أو الشركة المعنية. بحساب الخبير بقدر أعرض طلبات جلساتك إنت فقط.":"Company venue requests are available to the relevant workspace owner or company. With an expert account I can show only your own consultation requests."};
            denied.Conversation=conversations.Create(actor,stamp,account.Role,prior,request.Prompt,denied.Intent,[],null,null,null,language:request.Language);return denied;
        }
        // Re-evaluate the original booking query for an ordinal continuation rather than
        // dropping the ordinal and repeating the first record. No action or payment is taken.
        if (account.Role=="user" && prior?.Intent=="member_booking_status" && services is not null &&
            MemberBookingStatusAction.OrdinalNumber(request.Prompt) is int ordinal &&
            prior.Questions.LastOrDefault() is { } originalBookingQuery && MemberBookingStatusAction.Matches(originalBookingQuery))
        {
            var scoped=new AssistantRequest { Prompt=originalBookingQuery, Language=request.Language };
            var result=await MemberBookingStatusAction.HandleAsync(services,account,stamp,scoped,null,false,ct,ordinal);
            if(result is not null)
            {
                await AuthorizeAsync(actor,stamp,ct);
                result.Reply.Language=request.Language;
                result.Reply.Conversation=conversations.Create(actor,stamp,account.Role,null,originalBookingQuery,result.Reply.Intent,[],null,null,null,
                    language:request.Language,recordReferences:AssistantRecordFollowup.References(account.Role,result.Reply));
                return result.Reply;
            }
        }
        // A colloquial "did I pay for that booking?" must stay attached to verified prior
        // records rather than silently choosing a different reservation or starting an action.
        if (account.Role == "user" && prior?.RecordReferences is { Length: > 0 } implicitRefs &&
            MemberBookingStatusAction.IsImplicitPaymentQuestion(request.Prompt))
        {
            AssistantActionRouter.Revoke(account, prior.Action);
            var refs = implicitRefs.Where(url => AssistantRecordFollowup.Parse(account.Role, url) is not null).ToArray();
            if (AssistantRecordFollowup.SelectReference(account.Role, request.Prompt, refs) is { } selected) refs = [selected];
            if (refs.Length > 0)
            {
                var contextual = await AssistantRecordFollowup.AnswerAsync(db, payouts, account, request, "payment", refs, ct);
                await AuthorizeAsync(actor,stamp,ct);
                contextual.Language=request.Language;
                contextual.Conversation=conversations.Create(actor,stamp,account.Role,prior,request.Prompt,contextual.Intent,
                    [],null,null,null,language:request.Language,recordReferences:contextual.RecordReferences,
                    pendingRecordField:contextual.PendingRecordField);
                return contextual;
            }
        }
        // Only server-side workflows receive an explicitly confirmed, protected action.
        if (services is not null)
        {
            if (prior?.Action is not null && arabic < 2 && (latin < 2 || (prior.Action.Kind == "provider_promotion" && System.Text.RegularExpressions.Regex.IsMatch(request.Prompt.Trim(), @"^[A-Z0-9-]{3,30}$")))) request.Language = prior.Language;
            if (prior?.Action?.Kind == "company_event" && arabic < 2 && CompanyVenueAction.IsFieldReply(prior.Action, request.Prompt)) request.Language = prior.Language;
            if (prior?.Action?.Kind == "provider_promotion" && arabic < 2 && ProviderPromotionAction.IsFieldReply(prior.Action, request.Prompt)) request.Language = prior.Language;
            var action = await AssistantActionRouter.TryHandleAsync(services, account, stamp, request, prior?.Action, ct);
            if (action is not null)
            {
                await AuthorizeAsync(actor, stamp, ct);
                action.Reply.Language = request.Language;
                action.Reply.Conversation = conversations.Create(actor, stamp, account.Role, null, request.Prompt,
                    action.Reply.Intent, [], null, null, null, language: request.Language, recordReferences: AssistantRecordFollowup.References(account.Role, action.Reply), action: action.Draft);
                return action.Reply;
            }
        }
        if (account.Role == "user" && publicJourney is not null && !MemberWorkspaceRecommendation.Matches(request) &&
            (GuestAssistantService.IsOfferingsQuestion(request.Prompt) || GuestAssistantService.IsPublicFaq(request.Prompt) ||
             prior?.PublicJourney is not null && GuestAssistantService.IsPublicContinuation(request.Prompt) && !MemberPlanChat.Starts(request.Prompt)))
        {
            var publicReply = await publicJourney.AskAsync(new AssistantRequest { Prompt = request.Prompt,
                Language = request.Language, Conversation = prior?.PublicJourney }, ct, honorSuppliedLanguage:true);
            await AuthorizeAsync(actor, stamp, ct);
            publicReply.Conversation = conversations.Create(actor, stamp, account.Role, null, "", publicReply.Intent,
                [], null, null, null, language: publicReply.Language, publicJourney: publicReply.Conversation);
            return publicReply;
        }
        request.PreviousQuestions = prior?.Questions ?? [];
        request.PreviousIntent = prior?.Intent == "record_followup" && prior.After.HasValue && account.Role is ("user" or "company") ? "bookings" : prior?.Intent;
        request.PreviousAnswer=prior?.PublicAnswer;
        if (account.Role == "company" && CompanyChat.Match(request.Prompt, prior) is { } companyIntent)
        {
            if (arabic < 2 && latin < 2 && prior is not null) request.Language = prior.Language;
            var (result, companyRoom) = await CompanyChat.RunAsync(db, account, stamp, request, companyIntent, prior, ct);
            await AuthorizeAsync(actor, stamp, ct);
            result.Conversation = conversations.Create(actor, stamp, account.Role, prior, request.Prompt, result.Intent, [],
                result.CursorDate, null, null, language: result.Language,
                recordReferences: AssistantRecordFollowup.References(account.Role,result), companyRoom: companyRoom);
            return result;
        }
        if (account.Role == "user" && System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),
            @"^(?:بدي|احتاج|دورلي|رشحلي)\s+خير(?:\s|$)") && MemberCostJourney.FindCity(request.Prompt) is not null)
        {
            var clarification = new AssistantReply { Kind = "clarification", Intent = "help", Language = request.Language,
                Message = "قصدك خبير؟ بدك خبير لحاله ولا مساحة وخبير مع بعض؟",
                Suggestions = ["بدي خبير", "بدي مساحة وخبير"] };
            clarification.Conversation = conversations.Create(actor, stamp, account.Role, null, request.Prompt,
                clarification.Intent, [], null, null, null, language: request.Language);
            return clarification;
        }
        var followPlan = MemberPlanChat.Continues(request.Prompt, prior?.Plan);
        if (account.Role == "user" && prior?.Plan is not null && !followPlan)
        {
            // Don't feed a stale planner transcript into classification of another request.
            prior = null;
            request.PreviousQuestions = [];
            request.PreviousIntent = null;
            request.PreviousAnswer = null;
        }
        if (account.Role == "user" && (followPlan || MemberPlanChat.Starts(request.Prompt))
            && dayPlanner is not null && dayPlanAi is not null)
            return await AnswerPlanAsync(followPlan ? prior?.Plan : null);
        if (account.Role == "user" && MemberWorkspaceRecommendation.Matches(request))
        {
            var answer=await MemberWorkspaceRecommendation.BuildAsync(db,request,ct);
            await AuthorizeAsync(actor,stamp,ct);
            answer.Language=request.Language;
            answer.Conversation=conversations.Create(actor,stamp,account.Role,prior,request.Prompt,answer.Intent,[],null,null,null,language:request.Language);
            return answer;
        }
        var priorWasBookingCount = (account.Role, prior?.Intent) is
                        (("expert", "expert_count") or ("owner", "owner_booking_totals") or ("admin", "admin_booking_count"))
            || MemberOperationsAssistant.HasMemberContext(account.Role, prior?.Intent);
        if(account.Role=="user" && MemberCostJourney.WantsLocationExplanation(request.Prompt))
        {
            var answer=MemberCostJourney.LocationExplanation(request,prior?.RecordReferences is {Length:>0});
            answer.Language=request.Language;
            answer.Conversation=conversations.Create(actor,stamp,account.Role,prior,request.Prompt,answer.Intent,[],null,null,null,language:request.Language);
            return answer;
        }
        var memberExpertSearch = account.Role=="user" &&
            (MemberExpertJourney.WantsSearch(request) || MemberExpertJourney.IsClarificationReply(request.Prompt,prior?.ExpertSearch));
        var memberPricing = account.Role=="user" && !memberExpertSearch && MemberCostJourney.IsPublicPrice(request.Prompt);
        var memberFee = account.Role=="user" && MemberCostJourney.IsFeeQuestion(request.Prompt) &&
            (!(OllamaPlatformAssistant.IsClarification(request.Prompt)) || prior?.Intent is "member_spend" or "member_fees" or "record_followup");
        var knownCity=account.Role=="user"?MemberCostJourney.FindCity(request.Prompt):null;
        var personLookingForSpaces=account.Role=="user" &&
            (MemberCostJourney.WantsNearbySpaces(request.Prompt) || knownCity is not null && prior?.Intent=="spaces");
        var memberOperation = account.Role == "user" ? MemberOperationsAssistant.Match(request.Prompt) : null;
        if (memberOperation=="payment" && prior?.RecordReferences is { Length: > 0 } &&
            AssistantRecordFollowup.Field(request.Prompt)=="deadline") memberOperation=null;
        // A short "how much did I pay?" after a specific record stays about that record unless a new period was requested.
        if (memberOperation=="spend" && prior?.RecordReferences is { Length: > 0 } &&
            !System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),
                @"اليوم|لليوم|امس|مبارح|شهر|اسبوع|من البدايه|كل الحجوزات|today|yesterday|month|week|all bookings|all time|last\s+\d"))
            memberOperation=null;
        var standaloneExpertIntent = account.Role == "expert"
            ? ExpertOperationsAssistant.Match(new AssistantRequest { Prompt = OllamaPlatformAssistant.NormalizeRepeatedArabic(request.Prompt), Language = request.Language })
            : null;
        var explicitExpertTopic = standaloneExpertIntent is { Query: "name" or "count" or "next" or "calendar" or "slots" or "sessions_range" or "requests" or "waiting" or "review" or "visibility" }
            || standaloneExpertIntent is { Query: "earnings" } &&
                !ExpertOperationsAssistant.MatchExplicitSessionReference(request.Prompt) &&
                !System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),
                    @"هالحجز|هالجلسه|هاي الجلسه|هذا الحجز|منها|منه|this (?:booking|session)|that (?:booking|session)");
        var standaloneOwnerIntent = account.Role=="owner" ? OwnerOperationsAssistant.Match(new AssistantRequest{Prompt=OllamaPlatformAssistant.NormalizeRepeatedArabic(request.Prompt),Language=request.Language}) : null;
        var explicitOwnerTopic=standaloneOwnerIntent is {Intent:"owner_booking_totals" or "owner_inventory_totals" or "owner_summary" or "owner_capacity" or "owner_feedback" or "owner_combined" or "owner_service_catalog" or "owner_service_demand"}
            || standaloneOwnerIntent is {Intent:"owner_financials"} &&
                !System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),@"هالحجز|هاد الحجز|هذا الحجز|هالعمليه|منه|منها|this booking|that booking");
        var explicitNewTopic = explicitExpertTopic || explicitOwnerTopic ||
            account.Role == "admin" && AssistantBookingCounts.IsAdminCount(request.Prompt)
            || account.Role == "owner" && OwnerOperationsAssistant.Match(new AssistantRequest
                { Prompt = OllamaPlatformAssistant.NormalizeRepeatedArabic(request.Prompt) }) is { Intent: "owner_booking_totals" }
            || account.Role == "admin" && AdminRevenueAssistant.Matches(request.Prompt) &&
                !AdminBookingLookup.HasReference(request.Prompt) &&
                !System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt),
                    @"(?:هالحجز|هالجلسه|هالعمليه|من هاد|من هاي|منه|منها|this booking|this session|this transaction)");
        explicitNewTopic |= memberOperation is not null || memberPricing || personLookingForSpaces || memberExpertSearch;
        if(memberFee && (prior?.RecordReferences is not { Length:>0 } || MemberCostJourney.HasNewPeriod(request.Prompt)) &&
            AssistantRecordFollowup.BuyerReference(account.Role,request.Prompt) is null)
        {
            var q=PlatformGuide.Clean(request.Prompt);
            bool hasPeriod=MemberCostJourney.HasNewPeriod(request.Prompt);
            var older=prior?.Intent is ("member_spend" or "member_fees") ? prior.Questions.LastOrDefault() : null;
            var useLedger=hasPeriod || older is not null || System.Text.RegularExpressions.Regex.IsMatch(q,@"دفعاتي|حجوزاتي|كم اخذت مني|my payments|my bookings");
            var feePrompt=hasPeriod?request.Prompt:older??request.Prompt;
            var answer=useLedger ? await MemberOperationsAssistant.BuildAsync(db,account,new AssistantRequest
                {Prompt=feePrompt,Language=request.Language},"fees",ct)
                : await MemberCostJourney.FeePolicyAsync(db,request.Language=="ar",ct);
            await AuthorizeAsync(actor,stamp,ct);
            answer.Language=request.Language;
            answer.Conversation=conversations.Create(actor,stamp,account.Role,prior,useLedger?feePrompt:request.Prompt,answer.Intent,[],null,null,null,language:request.Language);
            return answer;
        }
        if(account.Role=="user" && !memberPricing && prior?.Intent=="member_catalog")
        {
            var exact=PlatformGuide.Clean(request.Prompt).Trim(' ','?','؟','.');
            memberPricing=await new NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceDirectoryService(db).Active
                .AnyAsync(x=>x.Name.ToLower()==exact,ct);
            explicitNewTopic|=memberPricing;
        }
        explicitNewTopic |= OllamaPlatformAssistant.BuyerIntent(account.Role, request.Prompt)?.Intent is "buyer_reports" or "wallet" or "spending" or "notes";
        if (priorWasBookingCount && prior?.Questions.LastOrDefault() is { } countedQuestion &&
            AssistantBookingCounts.IsCountConfirmation(request.Prompt))
        {
            var original = new AssistantRequest { Prompt = countedQuestion, Language = request.Language };
            var recount = account.Role switch
            {
                "expert" => await ExpertOperationsAssistant.BuildAsync(db, payouts, account, original, "count", ct),
                "user" => await MemberOperationsAssistant.BuildAsync(db, account, original, prior.Intent["member_".Length..], ct),
                "owner" => await OwnerOperationsAssistant.BuildAsync(db, payouts, account, original, new("owner_booking_totals", "recent", null), ct),
                _ => await AssistantBookingCounts.AdminAsync(db, original, ct)
            };
            await AuthorizeAsync(actor, stamp, ct);
            if (request.Language == "ar") recount.Message = "حسب السجلات ضمن نفس البحث: " + recount.Message;
            else recount.Message = "Checking the same records: " + recount.Message;
            recount.Language = request.Language;
            recount.Conversation = conversations.Create(actor, stamp, account.Role, prior, countedQuestion, recount.Intent,
                [], null, null, null, language: request.Language);
            return recount;
        }
        var hasBookingContext = !explicitNewTopic && (priorWasBookingCount || prior?.RecordReferences is { Length: > 0 });
        var contextualField = memberFee ? "fee" : hasBookingContext ? AssistantRecordFollowup.Field(request.Prompt) ?? AssistantRecordFollowup.Field(OllamaPlatformAssistant.NormalizeRepeatedArabic(request.Prompt)) : null;
        if (account.Role == "company" && hasBookingContext && contextualField is null)
        {
            var plain = PlatformGuide.Clean(request.Prompt).Trim(' ', '؟', '?', '.');
            if (System.Text.RegularExpressions.Regex.IsMatch(plain, @"^(?:ل(?:اي|أي) يوم|(?:[با]ي|اي) تاريخ|لاي تاريخ|متي|what date)$"))
                contextualField = "time";
            if (System.Text.RegularExpressions.Regex.IsMatch(plain, @"^(?:قديش المبلغ|كم المبلغ|كم علينا|how much)$"))
                contextualField = "price";
        }
        var selectsListedRecord = prior?.RecordReferences is { } choices &&
            (prior.PendingRecordField is not null || AssistantRecordFollowup.IsOrdinal(request.Prompt)) &&
            AssistantRecordFollowup.SelectReference(account.Role, request.Prompt, choices) is not null;
        if (hasBookingContext && contextualField is null && !selectsListedRecord && account.Role != "company")
            contextualField = await ai.UnderstandRecordFollowupAsync(request, priorWasBookingCount, ct);
        if (!selectsListedRecord && AssistantRecordFollowup.BuyerReference(account.Role, request.Prompt) is { } newBuyerReference &&
            !System.Text.RegularExpressions.Regex.IsMatch(PlatformGuide.Clean(request.Prompt), @"\b(?:cancel|refund|change|reschedule)\b|الغي|الغاء|تاجيل|غير موعد|ارجع المصاري"))
        {
            var answer = await AssistantRecordFollowup.AnswerAsync(db, payouts, account, request, contextualField ??
                (AdminBookingLookup.PriceQuestion(request.Prompt) ? "price" : "details"), [newBuyerReference], ct);
            await AuthorizeAsync(actor, stamp, ct);
            answer.Language = request.Language;
            answer.Conversation = conversations.Create(actor, stamp, account.Role, prior, request.Prompt, answer.Intent,
                [], null, null, null, language: request.Language, recordReferences: answer.RecordReferences);
            return answer;
        }
        if (prior?.RecordReferences is { Length: > 0 } previousReferences)
        {
            var references = previousReferences.Where(url => AssistantRecordFollowup.Parse(account.Role, url) is not null).ToArray();
            var field = contextualField;
            if ((prior.PendingRecordField is not null || AssistantRecordFollowup.IsOrdinal(request.Prompt)) &&
                AssistantRecordFollowup.SelectReference(account.Role, request.Prompt, references) is { } selected)
            {
                references = [selected];
                field = prior.PendingRecordField ?? "details";
            }
            if (field is not null && references.Length > 0)
            {
                if (arabic < 2 && latin < 2) request.Language = prior.Language;
                var followup = await AssistantRecordFollowup.AnswerAsync(db, payouts, account, request, field, references, ct);
                await AuthorizeAsync(actor, stamp, ct);
                followup.Language = request.Language;
                followup.Conversation = conversations.Create(actor, stamp, account.Role, prior, request.Prompt, followup.Intent,
                    [], prior.After, prior.Kind, prior.Id, language: request.Language, recordReferences: followup.RecordReferences,
                    pendingRecordField: followup.PendingRecordField);
                return followup;
            }
        }
        if (priorWasBookingCount && prior?.Questions.LastOrDefault() is { } countQuestion && contextualField is { } countField)
        {
            var scopedRequest = new AssistantRequest { Prompt = countQuestion, Language = request.Language, CountDates = true };
            var dated = account.Role switch {
                "expert" => await ExpertOperationsAssistant.BuildAsync(db, payouts, account, scopedRequest, "count", ct),
                "user" => await MemberOperationsAssistant.BuildAsync(db, account, scopedRequest, prior.Intent["member_".Length..], ct),
                "owner" => await OwnerOperationsAssistant.BuildAsync(db, payouts, account, scopedRequest, new("owner_booking_totals", "recent", null), ct),
                _ => await AssistantBookingCounts.AdminAsync(db, scopedRequest, ct)
            };
            var matchedReferences = AssistantRecordFollowup.References(account.Role, dated);
            dated.Intent = "count_dates";
            if (matchedReferences.Length > 0 && countField is not ("time" or "details"))
                dated = await AssistantRecordFollowup.AnswerAsync(db, payouts, account, request, countField, matchedReferences, ct);
            await AuthorizeAsync(actor, stamp, ct);
            dated.Language = request.Language;
            dated.Conversation = conversations.Create(actor, stamp, account.Role, prior, request.Prompt, dated.Intent,
                [], null, null, null, language: request.Language, recordReferences: dated.RecordReferences ?? matchedReferences,
                pendingRecordField: dated.PendingRecordField);
            return dated;
        }
        AssistantIntent? groundedCompanyRoute=null;
        if(account.Role=="company" && !OllamaPlatformAssistant.IsGreeting(request.Prompt))
        {
            groundedCompanyRoute=CompanyChat.VerifiedPublicRoute(request);
            if(groundedCompanyRoute is null)
            {
                var inferred=await ai.UnderstandCompanyTopicAsync(request,ct);
                return await CompanyAnswerAsync(inferred is not null && CompanyChat.SupportsSemanticTopic(inferred,request.Prompt,prior)
                    ? inferred : CompanyChat.Unknown);
            }
        }
        async Task<AssistantReply> CompanyAnswerAsync(string inferredCompanyIntent)
        {
            var (reply, draft)=await CompanyChat.RunAsync(db,account,stamp,request,inferredCompanyIntent,prior,ct);
            await AuthorizeAsync(actor,stamp,ct);
            reply.Conversation=conversations.Create(actor,stamp,account.Role,prior,request.Prompt,reply.Intent,[],
                reply.CursorDate,null,null,language:reply.Language,recordReferences:AssistantRecordFollowup.References(account.Role,reply),companyRoom:draft);
            return reply;
        }
        var clarify=OllamaPlatformAssistant.IsClarification(request.Prompt);
        var greeting=OllamaPlatformAssistant.IsGreeting(request.Prompt);
        if(clarify && prior is not null && arabic<2) request.Language=prior.Language;
        // Resolve a workspace-name reply against public records before asking the language model.
        var isSpaceReply = request.PreviousIntent == "workspace_hours" && await new NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceDirectoryService(db).Active.AnyAsync(s => s.Name == request.Prompt.Trim(), ct);
        var adminCount = account.Role == "admin" && AssistantBookingCounts.IsAdminCount(request.Prompt);
        var useFreshExpertIntent = explicitExpertTopic;
        if (useFreshExpertIntent || explicitOwnerTopic) request.UsedDeterministicFallback = true;
        var intent = groundedCompanyRoute ?? (memberExpertSearch ? new AssistantIntent("member_expert_search","recent",null)
            : memberPricing ? new AssistantIntent("member_catalog","recent",null)
            : personLookingForSpaces ? new AssistantIntent("spaces","recent",null,knownCity?.Key)
            : memberOperation is not null ? new AssistantIntent("member_ops", "recent", null, memberOperation)
            : useFreshExpertIntent ? standaloneExpertIntent! : explicitOwnerTopic ? standaloneOwnerIntent!
            : adminCount ? new AssistantIntent("admin_booking_count","recent",null)
            : greeting ? new AssistantIntent("help","upcoming",null,"greeting")
            : clarify && prior?.Intent=="bookings" && prior.Id.HasValue ? new("bookings","nearest",null)
            : clarify && prior?.Topic is not null ? new("guide","upcoming",null,prior.Topic)
            : clarify && prior is null ? new("help","upcoming",null,"clarify")
            : isSpaceReply ? new AssistantIntent("workspace_hours", "upcoming", null, request.Prompt) : await ai.UnderstandAsync(account.Role, request, ct));

        if (account.Role == "user" && intent.Intent == "help" && !greeting &&
            await ai.UnderstandMemberOperationsAsync(request, ct) is { } memberTopic)
            intent = new("member_ops", "recent", null, memberTopic);
        if (intent.Intent=="help" && !greeting && !clarify && await ai.SuggestActionAsync(account.Role,request,ct) is { } actionHint)
        {
            await AuthorizeAsync(actor,stamp,ct);
            actionHint.Language=request.Language;
            actionHint.Conversation=conversations.Create(actor,stamp,account.Role,null,request.Prompt,actionHint.Intent,[],null,null,null,language:request.Language);
            return actionHint;
        }
        if(account.Role=="company" && intent.Intent=="help" && !greeting) return await CompanyAnswerAsync(CompanyChat.Unknown);
        account = await AuthorizeAsync(actor, stamp, ct);
        if (account.Role == "user" && intent.Intent == "plan" && dayPlanner is not null && dayPlanAi is not null)
            return await AnswerPlanAsync(null);
        AssistantReply reply;
        if(greeting) reply=new(){Intent="help",Kind="guidance",Message=request.Language=="ar"?"أهلًا! شو حاب تعرف؟ بساعدك بمعلومات NEXUS وخدماتها، وبعطيك خطوات الوصول للصفحة المناسبة.":"Hi! What would you like to know? Ask about NEXUS services or using your account, and I will explain how to reach the right page."};
        else if(account.Role=="user" && intent.Intent=="member_expert_search")
            reply=await MemberExpertJourney.BuildAsync(db,matcher,account,stamp,request,prior?.ExpertSearch,ct);
        else if(account.Role=="user" && intent.Intent=="member_catalog")
            reply=await MemberCostJourney.CatalogAsync(db,request,prior?.Intent is "member_catalog" or "spaces" or "workspace_hours",ct);
        else if(account.Role=="user" && intent.Intent=="member_ops" && intent.Query is { } personalTopic)
            reply=await MemberOperationsAssistant.BuildAsync(db, account, request, personalTopic, ct);
        else if(intent.Intent == "buyer_reports" && account.Role is ("user" or "company")) reply = new()
        {
            Intent = "buyer_reports", Kind = "guidance",
            Message = request.Language == "ar" ? "بتلاقي تقرير حجوزاتك من صفحة التقارير. فيها فلاتر للتاريخ ونوع الحجز وخيار تنزيل Excel." :
                "Open Reports for your bookings. You can filter by date and booking type or download Excel.",
            Actions = [new(request.Language == "ar" ? "فتح التقرير" : "Open report", account.Role == "company" ? "/Companies/Reports" : "/Users/Reports")]
        };
        else if(account.Role=="admin" && adminCount) reply=await AssistantBookingCounts.AdminAsync(db, request, ct);
        else if(account.Role=="owner" && intent.Intent=="owner_review_draft") reply=OwnerOperationsAssistant.ReviewDraft(request.Language=="ar");
        else if(account.Role=="owner" && intent.Intent=="owner_unit_guide") reply=OwnerOperationsAssistant.UnitGuide(request.Language=="ar");
        else if(account.Role=="owner" && (intent.Intent is "help" or "guide"))
        {
            var topics = intent.Intent == "help" && intent.Query != "clarify" ? await ai.ClassifyOwnerDataAsync(request, ct) : [];
            if (topics.Length > 0)
                reply = await OwnerOperationsAssistant.BuildPlanAsync(db, payouts, account, request, topics, ct);
            else
                reply = intent.Intent == "guide" && intent.Query is { Length: > 0 } topic
                    ? OwnerOperationsAssistant.ProjectGuide(topic, request.Language == "ar")
                    : OwnerOperationsAssistant.Clarify(request.Language == "ar");
        }
        else if(account.Role=="expert" && (intent.Intent is "help" or "guide"))
            reply=intent.Intent=="guide" && intent.Query is {Length:>0} expertGuide
                ? ExpertOperationsAssistant.ProjectGuide(expertGuide,request.Language=="ar") : ExpertOperationsAssistant.Unknown(request.Language=="ar");
        else if(account.Role=="admin" && (intent.Query=="clarify" || intent.Intent=="help")) reply=AdminOpenAssistant.Clarify(request.Language=="ar");
        else if(intent.Query=="clarify") reply=new(){Intent="help",Kind="clarification",Message=request.Language=="ar"?"شو حاب أوضّحلك؟ اكتب السؤال أو النقطة اللي مش واضحة وبشرحها خطوة خطوة.":"What would you like me to explain? Tell me the question or the part that is unclear."};
        else if(intent.Intent=="guide" && PlatformGuide.Topics.Contains(intent.Query)) reply=PlatformGuide.Answer(intent.Query!,account.Role,request.Language=="ar");
        else if(intent.Intent=="guide") reply=GroundedUnknown(account.Role, request.Language=="ar");
        else if(intent.Intent=="workspace_hours") reply=await WorkspaceHoursAsync(request,intent,ct);
        else if(intent.Intent=="spaces"||intent.Intent=="plan")reply=await SpaceAnswerAsync(account,request,intent,ct);
        else if (intent.Intent == "match") reply = await MatchAnswerAsync(account, stamp, request, intent, ct);
        else if (intent.Intent == "expert_prices") reply = await ExpertPricesAsync(account, request, prior, ct);
        else if (intent.Intent == "bookings" && intent.Scope is "nearest" or "next") reply = await NearestAsync(account, request, intent, prior, ct);
        else if (intent.Intent == "help") reply = GroundedUnknown(account.Role, request.Language=="ar");
        else reply = await BuildAsync(account, stamp, request, intent, ct);
        AddNavigationSteps(reply, account.Role, request.Language=="ar", intent.Query);
        await AuthorizeAsync(actor, stamp, ct);
        reply.Model = request.UsedDeterministicFallback ? null : ai.Model;
        reply.Language=request.Language;
        reply.Conversation = conversations.Create(actor, stamp, account.Role, prior, request.Prompt, reply.Intent,
            reply.ExpertIds, reply.CursorDate, reply.CursorKind, reply.CursorId,reply.Kind=="guidance"?reply.Message:null,intent.Intent=="guide"?intent.Query:null,request.Language,
            AssistantRecordFollowup.References(account.Role, reply), expertSearch: reply.ExpertSearch);
        return reply;

        async Task<AssistantReply> AnswerPlanAsync(MemberPlanDraft? plan)
        {
            if (plan is not null && arabic < 2 && (latin < 2 || plan.Missing == "expert" && request.Prompt.Trim().Split(' ').Length <= 3) && prior is not null)
                request.Language = prior.Language;
            var result = await MemberPlanChat.RunAsync(dayPlanner!, dayPlanAi!, account, stamp, request, plan, ct);
            await AuthorizeAsync(actor, stamp, ct);
            result.Reply.Language = request.Language;
            result.Reply.Conversation = conversations.Create(actor, stamp, account.Role, null, request.Prompt,
                result.Reply.Intent, [], null, null, null, language: request.Language, plan: result.Draft?.BookingAction is null ? result.Draft : null, action: result.Draft?.BookingAction);
            return result.Reply;
        }
    }
    private static AssistantReply GroundedUnknown(string role, bool ar) => new()
    {
        Intent = "help", Kind = "clarification", Source = "NEXUS",
        Message = ar ? "ما عندي جواب مؤكد لهالطلب من بيانات وخدمات NEXUS. وضّح شو بدك بالضبط، أو افتح الصفحة المناسبة."
                     : "I don't have a verified answer to that request from NEXUS data or services. Tell me what you need, or open the relevant page.",
        Actions = Shortcuts(role)
    };
    public async Task<AssistantReply> BuildAsync(User account, string stamp, AssistantRequest request, AssistantIntent intent, CancellationToken ct)
    {
        // This method accepts only an account resolved by AuthorizeAsync; HTTP callers supply no account or target IDs.
        account = await AuthorizeAsync(account.Id, stamp, ct);
        if (!OllamaPlatformAssistant.Allowed(account.Role).Contains(intent.Intent)) throw new UnauthorizedAccessException();
        var ar = request.Language == "ar"; string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply { Intent = intent.Intent, Title = T("A clear next step", "خطوتك التالية، بوضوح"), Message = T("These shortcuts stay within your account permissions.", "هذه الإجراءات ضمن صلاحيات حسابك."), Actions = [], Source = T("NEXUS · verified account data", "NEXUS · بيانات حساب موثوقة") };
        var id = account.Id; var role = account.Role; var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        if (intent.Intent is "plan" or "match")
        {
            reply.Title = intent.Intent == "plan" ? T("Build your workday", "خطّط ليوم عملك") : T("Find the right expertise", "اعثر على الخبرة المناسبة");
            reply.Message = T("Your request is ready to carry into the comparison page. Review the options there; nothing has been booked or charged.", "طلبك جاهز لصفحة المقارنة. راجع الخيارات هناك؛ لم يُنشأ حجز ولم يُخصم أي مبلغ.");
            var target = intent.Intent == "plan" ? "plan" : "match";
            var url = role == "user" ? (target == "plan" ? "/Users/Planner" : "/Home/Experts") + "?handoff=" + Uri.EscapeDataString(handoff.Create(id, stamp, target, request.Prompt)) : "/Companies/Experts";
            reply.Actions = [new(T("Compare my options", "قارن الخيارات"), url)]; reply.Source = T("AI request handoff · review required", "نقل طلب AI · يتطلب المراجعة"); return reply;
        }
        if (intent.Intent == "expert_ops") return await ExpertOperationsAssistant.BuildAsync(db, payouts, account, request, intent.Query, ct);
        if (intent.Intent == "admin_work_queue") return await AdminOpenAssistant.QueueAsync(db, account, intent.Query, ar, ct);
        if (intent.Intent == "admin_expert_visibility") return await AdminOpenAssistant.VisibilityAsync(db, account, ar, ct);
        if (intent.Intent == "admin_directory_count") return await AdminDirectoryCount.BuildAsync(db, account, request, ct);
        if (intent.Intent == "admin_revenue_breakdown" && !AdminRevenueAssistant.Matches(request.Prompt))
            return new() { Intent = "help", Kind = "clarification", Message = request.Language == "ar"
                ? "بدك أراجع الإيرادات، ولا بدك معلومة ثانية؟"
                : "Did you want revenue figures, or something else?" };
        if (intent.Intent == "admin_revenue_breakdown") return await AdminRevenueAssistant.BuildAsync(db, account, request, ct);
        if (intent.Intent == "admin_company_booking") return await AdminBookingLookup.BuildAsync(db, account, request, ct);
        if (intent.Intent == "admin_invoice_review") return await AdminInvoiceAssistant.BuildAsync(finance, account.Id, stamp, request, ct);
        if (intent.Intent is "owner_booking_record" or "owner_booking_totals" or "owner_inventory_totals" or "owner_financials" or "owner_feedback" or "owner_summary" or "owner_capacity" or "owner_combined")
            return await OwnerOperationsAssistant.BuildAsync(db, payouts, account, request, intent, ct);
        if (intent.Intent == "owner_share") return await OwnerOperationsAssistant.ShareAsync(db, payouts, account, request, ct);
        if (intent.Intent == "owner_service_demand") return await OwnerOperationsAssistant.ServiceDemandAsync(db, account, request, ct);
        if (intent.Intent == "owner_service_catalog") return await OwnerOperationsAssistant.CatalogAsync(db, account, request, ct);
        if (intent.Intent == "owner_today") return await OwnerTodayAssistant.BuildAsync(db, account, request, intent, ct);
        if (intent.Intent == "profile")
        {
            var area = role switch { "user" => "Users", "expert" => "Experts", "owner" => "Owners", "company" => "Companies", _ => "Admin" };
            reply.Message = T("Your profile is registered as ", "ملفك مسجّل باسم ") + account.Name + (string.IsNullOrWhiteSpace(account.City) ? "" : T(" in ", " في ") + account.City) + T(". You can review or edit your details from your profile.", ". بتقدر تراجع معلوماتك أو تعدّلها من ملفك الشخصي."); reply.Actions = [new(T("Open my profile", "افتح ملفي الشخصي"), "/" + area + "/Profile")]; return reply;
        }
        if (intent.Intent == "wallet")
        {
            if (role == "user")
            {
                var balance = await db.WalletTransactions.AsNoTracking().Where(w => w.UserId == id).SumAsync(w => (decimal?)w.Amount, ct) ?? 0;
                reply.Title = T("Your NEXUS wallet", "محفظتك في NEXUS"); reply.Message = T("Your current recorded balance is ", "رصيدك المسجّل حاليًا هو ") + Money(balance) + "."; reply.Cards.Add(new(T("Current balance", "الرصيد الحالي"), T("Recorded wallet balance; this is not a payment.", "الرصيد المسجّل في المحفظة؛ هذه ليست عملية دفع."), Money(balance), null));
            }
            else { var totals = await payouts.GetMineAsync(id, role, ct); reply.Message = T("Your available earnings are ", "أرباحك المتاحة للسحب هي ") + Money(totals.Available) + T(". Upcoming earnings are ", ". والأرباح المتوقعة ") + Money(totals.Upcoming) + T("; upcoming amounts are not available for withdrawal yet.", "؛ المبالغ المتوقعة ليست متاحة للسحب بعد."); reply.Cards.Add(new(T("Available earnings", "الأرباح المتاحة"), T("After completed-service fees and reserved payouts.", "بعد رسوم الخدمات المكتملة وطلبات السحب المحجوزة."), Money(totals.Available), null)); }
            reply.Actions = [new(T("Open wallet", "افتح المحفظة"), role == "expert" ? "/Experts/Wallet" : role == "owner" ? "/Owners/Financials" : "/Users/Wallet")]; return reply;
        }
        if (intent.Intent == "inventory") return await OwnerWorkspaceAssistant.BuildAsync(db, account, request, ct);
        if (intent.Intent == "overview")
        {
            var users = await db.Users.CountAsync(u => u.Status == "active", ct); var spaces = await db.Spaces.CountAsync(s => s.Status == "active", ct); var pendingCount = await db.ApprovalRequests.CountAsync(a => a.Status == "pending", ct);
            reply.Title = T("Platform overview", "ملخص المنصة"); reply.Message = T("There are ", "يوجد ") + users + T(" active accounts, ", " حسابًا نشطًا، و") + spaces + T(" active workspaces and ", " مساحة نشطة، و") + pendingCount + T(" applications awaiting review.", " طلبات بانتظار المراجعة."); reply.Actions = [new(T("Open dashboard", "افتح لوحة الإدارة"), "/Admin/Dashboard")]; return reply;
        }
        if (intent.Intent == "approvals")
        {
            var pending = await db.ApprovalRequests.AsNoTracking().Where(a => a.Status == "pending").OrderBy(a => a.SubmittedAt).Take(3).Select(a => new { a.Id, a.Kind, a.SubmittedAt }).ToListAsync(ct);
            var count = await db.ApprovalRequests.CountAsync(a => a.Status == "pending", ct); reply.Title = T("Applications awaiting review", "طلبات تنتظر المراجعة"); reply.Message = T("You have ", "عندك ") + count + T(" applications awaiting review. These are the oldest; open their evidence before deciding.", " طلبات بانتظار المراجعة. هاي أقدم الطلبات؛ افتح تفاصيلها ومرفقاتها قبل القرار.");
            foreach (var a in pending) reply.Cards.Add(new(a.Kind + " · APP-" + a.Id, a.SubmittedAt.ToString("yyyy-MM-dd"), T("Pending", "قيد المراجعة"), new(T("Review application", "مراجعة الطلب"), "/Admin/Approvals/Details/" + a.Id))); return reply;
        }
        if (intent.Intent == "notes")
        {
            var notes = await (from n in db.ConsultationNotes.AsNoTracking()
                               join c in db.Consultations on n.ConsultationId equals c.Id
                               where n.PublishedJson != null && (role == "user" && c.UserId == id && c.Payer == "user" || role == "company" && c.CompanyId == account.CompanyId && c.Payer == "company" || role == "expert" && db.Experts.Any(e => e.Id == c.ExpertId && e.UserId == id))
                               orderby n.PublishedAt descending
                               select new { n.ConsultationId, n.PublishedJson, n.PublishedRevision }).Take(3).ToListAsync(ct);
            foreach (var n in notes)
            {
                var published = JsonSerializer.Deserialize<PublishedSessionNote>(n.PublishedJson!); if (published is null) continue;
                var url = SessionUrl(role, n.ConsultationId) + "#session-assistant-" + n.ConsultationId;
                reply.Cards.Add(new(T("Session notes", "ملاحظات الجلسة") + " · S-" + n.ConsultationId, (published.Summary.Length > 260 ? published.Summary[..260] + "…" : published.Summary) + string.Concat(published.Tasks.Where(t => !t.Done).Take(2).Select(t => "\n• " + (t.Text.Length > 120 ? t.Text[..120] + "…" : t.Text))), published.Tasks.Count(t => t.Done) + " / " + published.Tasks.Count + T(" tasks complete", " مهام مكتملة"), new(T("Open notes & tasks", "افتح الملاحظات والمهام"), url)));
            }
            reply.Title = T("Your reviewed session notes", "ملاحظات جلساتك المُراجعة"); reply.Message = notes.Count == 0 ? T("No expert-reviewed notes have been shared yet. Open a session to prepare questions before its start, or review notes after it ends.", "لم تتم مشاركة ملاحظات مُراجعة بعد. افتح جلسة لتحضير الأسئلة قبل موعدها، أو لمراجعة الملاحظات بعد انتهائها.") : T("Up to three shared summaries. Private expert notes and unpublished drafts are excluded.", "حتى ثلاثة ملخصات مشتركة. لا تُعرض الملاحظات الخاصة أو المسودات غير المنشورة.");
            reply.Actions = [new(T("Open sessions", "افتح الجلسات"), role == "expert" ? "/Experts/Meetings" : role == "company" ? "/Companies/Bookings?kind=sessions" : "/Users/Bookings?tab=sessions")]; return reply;
        }
        if (intent.Intent == "spending")
        {
            var first = new DateOnly(today.Year, today.Month, 1); var next = first.AddMonths(1);
            var bookings = db.Bookings.AsNoTracking().Where(b => b.CompanyId == account.CompanyId && b.Payer == "company" && b.BookingDate >= first && b.BookingDate < next && b.Status != "cancelled" && b.Status != "declined" && b.Status != "expired" && b.PaymentStatus != "refunded" && !(b.Status == "approved" && b.PaymentStatus != "paid" && b.PayBy <= DateTime.UtcNow));
            var sessions = db.Consultations.AsNoTracking().Where(c => c.CompanyId == account.CompanyId && c.Payer == "company" && c.SessionDate >= first && c.SessionDate < next && c.Status != "cancelled" && c.Status != "declined" && c.PaymentStatus != "refunded" && !(c.Status == "approved" && c.PaymentStatus != "paid" && c.PayBy <= DateTime.UtcNow));
            var paid = (await bookings.Where(b => b.PaymentStatus == "paid").SumAsync(b => (decimal?)b.TotalFee, ct) ?? 0) + (await sessions.Where(c => c.PaymentStatus == "paid").SumAsync(c => (decimal?)c.TotalFee, ct) ?? 0);
            var committed = (await bookings.SumAsync(b => (decimal?)b.TotalFee, ct) ?? 0) + (await sessions.SumAsync(c => (decimal?)c.TotalFee, ct) ?? 0);
            reply.Title = T("This month's reservations", "حجوزات هذا الشهر"); reply.Message = T("Paid reservations this month total ", "الحجوزات المدفوعة لهذا الشهر مجموعها ") + Money(paid) + T(". Total committed reservations are ", ". وإجمالي الحجوزات الملتزم بها ") + Money(committed) + T(" including unpaid amounts; this is not a settled invoice total.", " ويشمل مبالغ غير مدفوعة؛ هذا ليس إجمالي فواتير مسددة.");
            reply.Cards = [new(T("Paid reservations", "حجوزات مدفوعة"), first.ToString("yyyy-MM"), Money(paid), null), new(T("Committed reservation total", "إجمالي قيمة الحجوزات"), T("Includes unpaid reservations; not a settled invoice total.", "يشمل الحجوزات غير المدفوعة؛ ليس إجمالي فواتير مسددة."), Money(committed), null)]; reply.Actions = [new(T("Review company reports", "مراجعة تقارير الشركة"), "/Companies/Reports")]; return reply;
        }
        if (intent.Intent == "bookings")
        {
            var sessions = db.Consultations.AsNoTracking().Where(c => role == "user" && c.UserId == id && c.Payer == "user" || role == "expert" && db.Experts.Any(e => e.Id == c.ExpertId && e.UserId == id) || role == "company" && c.CompanyId == account.CompanyId && c.Payer == "company");
            var bookings = db.Bookings.AsNoTracking().Where(b => role == "user" && b.UserId == id && b.Payer == "user" || role == "owner" && db.Spaces.Any(s => s.Id == b.SpaceId && s.OwnerId == id) || role == "company" && b.CompanyId == account.CompanyId && b.Payer == "company");
            if (intent.Date is { } date) { sessions = sessions.Where(c => c.SessionDate == date); bookings = bookings.Where(b => b.BookingDate == date); }
            else if (intent.Scope == "upcoming") { sessions = sessions.Where(c => c.SessionDate >= today && c.Status != "cancelled" && c.Status != "declined"); bookings = bookings.Where(b => b.BookingDate >= today && b.Status != "cancelled" && b.Status != "declined" && b.Status != "expired"); }
            if (intent.Scope == "pending") { sessions = sessions.Where(c => c.Status == "requested" || c.Status == "approved"); bookings = bookings.Where(b => b.Status == "pending" || b.Status == "approved"); }
            sessions = intent.Scope == "recent" ? sessions.OrderByDescending(c => c.SessionDate).ThenBy(c => c.Id).Take(3) : sessions.OrderBy(c => c.SessionDate).ThenBy(c => c.Id).Take(3);
            bookings = intent.Scope == "recent" ? bookings.OrderByDescending(b => b.BookingDate).ThenBy(b => b.Id).Take(3) : bookings.OrderBy(b => b.BookingDate).ThenBy(b => b.Id).Take(3);
            var records = (await sessions.Select(c => new Row(c.Id, "session", c.Topic, c.SessionDate, c.Status, c.PaymentStatus, c.SessionTime)).ToListAsync(ct))
                .Concat(await bookings.Join(db.Spaces, b => b.SpaceId, s => s.Id, (b, s) => new Row(b.Id, "space", s.Name, b.BookingDate, b.Status, b.PaymentStatus, b.StartTime)).ToListAsync(ct));
            var selected = (intent.Scope == "recent" ? records.OrderByDescending(r => r.Date).ThenByDescending(r => r.Time) : records.OrderBy(r => r.Date).ThenBy(r => r.Time)).ThenBy(r => r.Id).Take(3);
            foreach (var r in selected)
            {
                var url = r.Kind == "session" ? SessionUrl(role, r.Id) : role == "owner" ? "/Owners/Bookings/Details/" + r.Id : role == "company" ? "/Companies/Bookings/Details/" + r.Id + "?kind=spaces" : "/Users/Bookings/Details/" + r.Id + "?kind=spaces";
                reply.Cards.Add(new((r.Kind == "session" ? "S-" : "B-") + r.Id + " · " + r.Title, r.Date.ToString("yyyy-MM-dd") + (r.Time.HasValue ? " · " + r.Time.Value.ToString("HH:mm") + " (Amman)" : "") + " · " + r.Status, r.Payment, new(T("Review details", "مراجعة التفاصيل"), url)));
            }
            reply.Title = intent.Date.HasValue ? T("Reservations on ", "حجوزات يوم ") + intent.Date.Value.ToString("yyyy-MM-dd") : intent.Scope == "recent" ? T("Latest reservations", "أحدث الحجوزات") : T("Your reservation shortlist", "حجوزاتك باختصار");
            reply.Message = reply.Cards.Count == 0 ? T("No reservations match this view. Try another date or open your full booking list.", "لا توجد حجوزات مطابقة لهذا العرض. جرّب تاريخاً آخر أو افتح القائمة الكاملة.") : T("Up to three matching records. Open details to review payment, cancellation or session access; no action has been executed.", "حتى ثلاثة سجلات مطابقة. افتح التفاصيل لمراجعة الدفع أو الإلغاء أو دخول الجلسة؛ لم يُنفّذ أي إجراء."); return reply;
        }
        reply.Source = T("NEXUS page guidance", "إرشادات صفحات NEXUS");
        reply.Message = T("I can help with the options shown below. For workday comparisons, tell me your city, group size, and date here in chat; for payments, approvals or cancellation, review the original page before confirming. Human support is a separate option.", "أساعدك بالخيارات أدناه. استخدم خطّط يومي للمقارنة، وراجع الصفحة الأصلية قبل تأكيد الدفع أو الموافقة أو الإلغاء. الدعم البشري خيار منفصل."); return reply;
    }
    private async Task<AssistantReply> WorkspaceHoursAsync(AssistantRequest request, AssistantIntent intent, CancellationToken ct)
    {
        var ar = request.Language == "ar";
        // Query only published spaces with active providers. Private drafts and owner contact data are excluded.
        var spaces = await new NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceDirectoryService(db).Active
            .OrderBy(s => s.Id).Select(s => new { s.Id, s.Name, s.City, s.OpeningHours }).ToListAsync(ct);
        string Clean(string text) => PlatformGuide.Clean(text);
        var question = Clean(request.Prompt);
        var named = spaces.Where(s => question.Contains(Clean(s.Name))).ToList();
        // A short follow-up can refer to a space the user named earlier, never to model-invented names.
        if(named.Count==0 && request.PreviousIntent=="workspace_hours" && question.Length<100 &&
            System.Text.RegularExpressions.Regex.IsMatch(question,@"دوام|فاتح|مسكر|متى|ساعة|hours|when|close|open"))
            named=spaces.Where(s=>request.PreviousQuestions.Any(q=>Clean(q).Contains(Clean(s.Name)))).ToList();
        var reply = new AssistantReply { Intent = "workspace_hours", Kind = "account" };
        if(named.Count!=1)
        {
            reply.Kind="clarification";
            reply.Message=ar?"أي مساحة تقصد؟ اكتب اسمها أو اختار من الخيارات. دوام كل مساحة مختلف؛ ما بقدر أفترض ساعة إغلاق موحدة.":"Which workspace do you mean? Type its name or choose below. Opening hours differ by workspace; I won't assume one closing time for all spaces.";
            reply.Suggestions=(named.Count>0?named:spaces).Take(3).Select(s=>s.Name).ToList();
            reply.Actions=[new(ar?"تصفح المساحات":"Browse workspaces","/Spaces/Spaces")];return reply;
        }
        var space=named[0];
        reply.Message=string.IsNullOrWhiteSpace(space.OpeningHours)
            ? ar?$"المساحة: {space.Name}. المالك ما نشر ساعات العمل حاليًا. افتح تفاصيلها واستخدم مراسلة المالك إذا متاحة للتأكد؛ ما بقدر أخمّن الدوام.":$"{space.Name} has no published opening hours. Open its details and use Message the owner when available to confirm; I cannot guess its schedule."
            : ar?$"دوام {space.Name} المنشور من المالك: {space.OpeningHours}. هاي ساعات العمل المسجلة، مش تأكيد إن في ديسك متاح؛ راجع اليوم والوقت بالتفاصيل قبل الحجز.":$"The owner's published opening hours for {space.Name}: {space.OpeningHours}. This is the listed schedule, not confirmation of desk availability; check your date and time before booking.";
        reply.Actions=[new(ar?"تفاصيل المساحة والتواصل":"Workspace details & contact","/Spaces/Spaces/Details/"+space.Id)];
        return reply;
    }
    private async Task<AssistantReply> SpaceAnswerAsync(User account,AssistantRequest request,AssistantIntent intent,CancellationToken ct)
    {
        var ar=request.Language=="ar";
        string Clean(string value)=>System.Text.RegularExpressions.Regex.Replace(value.Normalize(System.Text.NormalizationForm.FormD),@"\p{Mn}","");
        NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels.JordanGovernorate? Find(string text)=>NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels.JordanGovernorates.All.FirstOrDefault(g=>g.Cities.Any(alias=>Clean(text).Contains(Clean(alias),StringComparison.OrdinalIgnoreCase)));
        var city=MemberCostJourney.FindCity(request.Prompt)??Find(request.Prompt)??MemberCostJourney.FindCity(intent.Query??"")??Find(intent.Query??"");
        if(city is null&&!MemberCostJourney.WantsNearbySpaces(request.Prompt) && request.PreviousIntent is ("spaces" or "plan"))city=request.PreviousQuestions.Reverse().Select(q=>MemberCostJourney.FindCity(q)??Find(q)).FirstOrDefault(g=>g is not null);
        var reply=new AssistantReply{Intent="spaces",Kind="account"};
        if(city is null){reply.Kind="clarification";reply.Message=ar?"بأي منطقة أو محافظة موجود؟ مثل عمّان أو إربد. ما عندي موقعك الحالي، بس احكيلي وين بتدور وبعرضلك الخيارات الموجودة.":"Which area or governorate are you in—for example Amman or Irbid? I don't have your current location, but tell me where you're looking and I'll show matching spaces.";reply.Suggestions=ar?["في عمّان","في إربد","في الزرقاء"]:["In Amman","In Irbid","In Zarqa"];return reply;}
        var spaces=await new NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceDirectoryService(db).Active.Where(s=>city.Cities.Contains(s.City)).OrderByDescending(s=>s.RatingAvg).ThenBy(s=>s.DailyPrice).ThenBy(s=>s.Id).Take(3).Select(s=>new{s.Id,s.Name,s.Area,s.City,s.Address,s.DailyPrice}).ToListAsync(ct);
        var areaLabel=MemberCostJourney.CityLabel(city,ar);
        reply.Message=spaces.Count==0
            ? (ar?$"ما في مساحات منشورة في {areaLabel} حاليًا. جرّبي منطقة ثانية.":$"There are no published spaces in {areaLabel} right now. Try another area.")
            : (ar?$"هاي المساحات المنشورة في {areaLabel}. شيّكي العنوان، والتوفّر بنتأكد منه لما تختاري التاريخ والوقت.":$"These are published spaces in {areaLabel}. Check each address; availability depends on your date and time.");
        foreach(var space in spaces)reply.Cards.Add(new(space.Name,string.Join(" · ",new[]{space.City,space.Area,space.Address}.Where(t=>!string.IsNullOrWhiteSpace(t))),Money(space.DailyPrice)+(ar?" السعر اليومي الأساسي":" base daily rate"),new(ar?"شوف المساحة":"View workspace","/Spaces/Spaces/Details/"+space.Id)));
        return reply;
    }
    private async Task<AssistantReply> MatchAnswerAsync(User account, string stamp, AssistantRequest request, AssistantIntent intent, CancellationToken ct)
    {
        bool ar = request.Language == "ar";
        var prompt = string.IsNullOrWhiteSpace(intent.Query) ? request.Prompt : intent.Query;
        var result = await matcher.MatchAsync(account.Id, stamp, new ExpertMatchPrompt { Prompt = prompt.Length < 12 ? "Expert help: " + prompt : prompt, Language = request.Language }, ct, assistantOnly: true);
        var reply = new AssistantReply { Intent = "match", Kind = "recommendations", Title = ar ? "الخبراء الأنسب لطلبك" : "Experts suited to your request", Source = ar ? "Ollama · ملفات عامة وتقييمات موثوقة" : "Ollama · public profiles and verified review statistics", ExpertIds = result.Matches.Select(m => m.Expert.Id).ToArray() };
        reply.Message = result.Matches.Count == 0
            ? result.Outcome == "clarify" ? (ar ? "بأي تخصص بدك مساعدة، وشو المشكلة اللي بتحاول تحلّها؟" : "What specialty do you need, and what problem are you trying to solve?") : (ar ? "ما لقيت خبيرًا منشورًا عنده دليل تخصص مناسب لهذا الطلب. وضّح المشكلة أو جرّب تخصصًا قريبًا." : "I couldn't find a published expert with suitable specialty evidence for this request. Clarify the problem or try a related specialty.")
            : (ar ? $"أقرب ترشيح لطلبك هو {result.Matches[0].Expert.Name}. لقيت {result.Matches.Count} خيارات مناسبة؛ رتّبتها حسب ملاءمة التخصص وموثوقية التقييمات والخبرة، وهاي أسباب الترشيح:" : $"The strongest match is {result.Matches[0].Expert.Name}. I found {result.Matches.Count} suitable options, ranked by specialty fit, review reliability and experience. Here's why:");
        foreach (var match in result.Matches)
        {
            var e = match.Expert; var rating = e.RatingAvg.HasValue ? e.RatingAvg.Value.ToString("0.0", CultureInfo.InvariantCulture) + "/5" : "—";
            var detail = e.Title + "\n" + match.Reason + "\n" + (ar ? $"التقييم: {rating} · {match.ReviewCount} مراجعات · {e.SessionsCount} جلسات مكتملة" : $"Rating: {rating} · {match.ReviewCount} reviews · {e.SessionsCount} completed sessions");
            reply.Cards.Add(new(e.Name, detail, Money(e.HourlyRate) + (ar ? " / ساعة" : " / hour"), new(ar ? "عرض ملف الخبير" : "View expert profile", "/Home/Experts?expert=" + e.Id)));
        }
        return reply;
    }
    private async Task<AssistantReply> ExpertPricesAsync(User account, AssistantRequest request, AssistantConversation.State? prior, CancellationToken ct)
    {
        bool ar = request.Language == "ar"; var reply = new AssistantReply { Intent = "expert_prices", Title = ar ? "أسعار الخبراء المقترحين" : "Recommended expert prices" };
        if (prior is null || prior.Experts.Length == 0) { reply.Message = ar ? "أي خبير تقصد؟ احكيلي التخصص أو اطلب مني ترشيح خبراء أولًا." : "Which expert do you mean? Tell me the specialty or ask for recommendations first."; return reply; }
        var published = await new ExpertDirectoryService(db).GetPublicAsync(null, null, null, ct);
        foreach (var id in prior.Experts) { var expert = published.FirstOrDefault(e => e.Id == id); if (expert is null) continue; reply.Cards.Add(new(expert.Name, expert.Title, Money(expert.HourlyRate) + (ar ? " / ساعة" : " / hour"), new(ar ? "عرض الملف" : "View profile", "/Home/Experts?expert=" + id))); }
        reply.ExpertIds = reply.Cards.Count == 0 ? [] : prior.Experts.Where(id => published.Any(e => e.Id == id)).ToArray();
        reply.Message = reply.Cards.Count == 0 ? (ar ? "الملفات المقترحة لم تعد متاحة. اطلب ترشيحات جديدة." : "The suggested profiles are no longer available. Ask for new recommendations.")
            : string.Join(ar ? "، " : "; ", reply.Cards.Select(c => c.Title + ": " + c.Value)) + (ar ? ". هاي الأسعار المنشورة حاليًا، راجع الإجمالي عند اختيار موعد الجلسة." : ". These are current published rates; review the final total when choosing a session.");
        return reply;
    }
    private sealed record NextRow(int Id, string Kind, string Title, DateOnly Date, TimeOnly Time, string Status, string Payment, string? Person);
    private async Task<AssistantReply> NearestAsync(User account, AssistantRequest request, AssistantIntent intent, AssistantConversation.State? prior, CancellationToken ct)
    {
        bool ar = request.Language == "ar"; var role = account.Role; var id = account.Id; var now = BookingTime.JordanNow; var today = DateOnly.FromDateTime(now); var time = TimeOnly.FromDateTime(now); var daily = new TimeOnly(9, 0); var utc = DateTime.UtcNow;
        var reply = new AssistantReply { Intent = "bookings", Title = ar ? "أقرب حجز قادم" : "Your next reservation" };
        if (intent.Scope == "next" && (prior?.After is null || prior.Id is null)) { reply.Message = ar ? "أي حجز تقصد؟ اسألني عن أقرب حجز أولًا، وبعدها بقدر أجيب اللي بعده." : "Which reservation do you mean? Ask for your nearest reservation first, then I can show the next one."; return reply; }
        var sessions = db.Consultations.AsNoTracking().Where(c => role == "user" && c.UserId == id && c.Payer == "user" || role == "expert" && db.Experts.Any(e => e.Id == c.ExpertId && e.UserId == id) || role == "company" && c.CompanyId == account.CompanyId && c.Payer == "company");
        var bookings = db.Bookings.AsNoTracking().Where(b => role == "user" && b.UserId == id && b.Payer == "user" || role == "owner" && db.Spaces.Any(s => s.Id == b.SpaceId && s.OwnerId == id) || role == "company" && b.CompanyId == account.CompanyId && b.Payer == "company");
        sessions = sessions.Where(c => c.Status != "cancelled" && c.Status != "declined" && c.Status != "completed" && c.PaymentStatus != "refunded" && (c.Status != "approved" || c.PaymentStatus == "paid" || c.PayBy == null || c.PayBy > utc) && (c.SessionDate > today || c.SessionDate == today && c.SessionTime >= time));
        bookings = bookings.Where(b => !(b.Status=="pending"&&b.ReviewBy!=null&&b.ReviewBy<=utc) && b.Status != "cancelled" && b.Status != "declined" && b.Status != "completed" && b.Status != "expired" && b.PaymentStatus != "refunded" && (b.Status != "approved" || b.PaymentStatus == "paid" || b.PayBy == null || b.PayBy > utc) && (b.BookingDate > today || b.BookingDate == today && (b.StartTime ?? daily) >= time));
        if (intent.Query == "sessions") bookings = bookings.Where(_ => false);
        var repeat = OllamaPlatformAssistant.IsClarification(request.Prompt) && prior?.Intent=="bookings" && prior.Id.HasValue;
        if(repeat) { sessions=sessions.Where(c=>prior!.Kind=="session"&&c.Id==prior.Id); bookings=bookings.Where(b=>prior!.Kind=="space"&&b.Id==prior.Id); }
        if (intent.Date is { } day) { sessions = sessions.Where(c => c.SessionDate == day); bookings = bookings.Where(b => b.BookingDate == day); }
        if (intent.Scope == "next")
        {
            var date = DateOnly.FromDateTime(prior!.After!.Value); var at = TimeOnly.FromDateTime(prior.After.Value); var cursor = prior.Id!.Value; var priorSession = prior.Kind == "session";
            sessions = sessions.Where(c => c.SessionDate > date || c.SessionDate == date && (c.SessionTime > at || c.SessionTime == at && priorSession && c.Id > cursor));
            bookings = bookings.Where(b => b.BookingDate > date || b.BookingDate == date && ((b.StartTime ?? daily) > at || (b.StartTime ?? daily) == at && (priorSession || b.Id > cursor)));
        }
        var rows = await sessions.OrderBy(c => c.SessionDate).ThenBy(c => c.SessionTime).ThenBy(c => c.Id).Take(1).Select(c => new NextRow(c.Id, "session", c.Topic, c.SessionDate, c.SessionTime, c.Status, c.PaymentStatus,
            role == "expert" ? db.Users.Where(u => u.Id == c.UserId).Select(u => u.Name).FirstOrDefault() : db.Experts.Where(e => e.Id == c.ExpertId).Join(db.Users, e => e.UserId, u => u.Id, (e, u) => u.Name).FirstOrDefault())).ToListAsync(ct);
        rows.AddRange(await bookings.OrderBy(b => b.BookingDate).ThenBy(b => b.StartTime ?? daily).ThenBy(b => b.Id).Take(1).Select(b => new NextRow(b.Id, "space", db.Spaces.Where(s => s.Id == b.SpaceId).Select(s => s.Name).FirstOrDefault() ?? "Workspace", b.BookingDate, b.StartTime ?? daily, b.Status, b.PaymentStatus,
            role == "owner" ? db.Users.Where(u => u.Id == b.UserId).Select(u => u.Name).FirstOrDefault() : null)).ToListAsync(ct));
        var next = rows.OrderBy(r => r.Date).ThenBy(r => r.Time).ThenBy(r => r.Kind).ThenBy(r => r.Id).FirstOrDefault();
        if (next is null) { reply.Message = ar ? "ما عندك حجز قادم مطابق حاليًا. بتقدر تطلب مني تاريخًا مختلفًا أو تعرض كل الحجوزات." : "You have no matching upcoming reservation. Ask about a different date or your full booking list."; return reply; }
        var status = ar ? next.Status switch { "confirmed" => "مؤكد", "approved" => "بانتظار الدفع", "requested" or "pending" => "بانتظار الموافقة", _ => next.Status } : next.Status;
        var dateText = next.Date.ToString("dddd, dd MMM yyyy", CultureInfo.GetCultureInfo(ar ? "ar-JO" : "en-GB")); var atText = next.Time.ToString("HH:mm");
        var person = string.IsNullOrWhiteSpace(next.Person) ? "" : (ar ? " مع " : " with ") + next.Person;
        reply.Message = ar ? $"أقرب حجز قادم إلك هو {next.Title}{person}، يوم {dateText} الساعة {atText} بتوقيت عمّان. حالته: {status}." : $"Your next reservation is {next.Title}{person}, on {dateText} at {atText} (Amman time). Status: {status}.";
        if(repeat)reply.Message=(ar?"خلّيني أوضّح: ":"To clarify: ")+reply.Message+(ar?" هذا الحجز اللي عرضته إلك، حسب بيانات حسابك الحالية؛ مش مجرد مثال أو إرشاد للحجز.":" This is the reservation I showed, read from your current account records—not an example or just booking instructions.");
        var url = next.Kind == "session" ? SessionUrl(role, next.Id) : role == "owner" ? "/Owners/Bookings/Details/" + next.Id : role == "company" ? "/Companies/Bookings/Details/" + next.Id + "?kind=spaces" : "/Users/Bookings/Details/" + next.Id + "?kind=spaces";
        reply.Cards = [new(next.Title, dateText + " · " + atText + person, status, new(ar ? "تفاصيل الحجز" : "Reservation details", url))];
        reply.CursorDate = next.Date.ToDateTime(next.Time); reply.CursorKind = next.Kind; reply.CursorId = next.Id;
        return reply;
    }

    private static void AddNavigationSteps(AssistantReply reply, string role, bool ar, string? topic)
    {
        // Optional navigation follows the answer; never invent steps for unrelated general questions.
        if(reply.Kind=="clarification" || reply.Actions.Count==0 && reply.Cards.All(c=>c.Action is null)) return;
        var target=reply.Actions.FirstOrDefault() ?? reply.Cards.Select(c=>c.Action).FirstOrDefault(a=>a is not null);
        if(target is null)return;
        if(reply.Intent=="bookings")
        {
            var list=role=="expert"?(ar?"طلبات الجلسات":"Session requests"):role=="owner"?(ar?"الحجوزات":"Reservations"):role=="company"?(ar?"حجوزات الفريق":"Team bookings"):(ar?"حجوزاتي":"My bookings");
            reply.Steps=ar?[$"افتح «{list}» من بوابتك.","اختار الحجز المذكور وافتح «التفاصيل»، أو استخدم زر تفاصيل الحجز بالأسفل."]:["Open "+list+" in your portal.","Select this reservation and open Details, or use the reservation button below."];
        }
        else if(reply.Intent=="workspace_hours")reply.Steps=ar?["افتح تفاصيل المساحة من الزر بالأسفل.","راجع ساعات العمل، أو استخدم مراسلة المالك للتأكد إذا مش منشورة."]:["Open workspace details using the button below.","Check Opening hours, or message the owner if the schedule is not published."];
        else if(reply.Intent=="guide" && topic=="payments" && role=="user")
        {
            reply.Message=ar?"الدفع متاح من محفظة NEXUS أو PayPal حسب الإعداد أو CliQ كمحاكاة. الدفع المباشر بالبطاقة غير متاح. راجع المبلغ وأكد الحجز ثم حمّل الفاتورة PDF.":"Pay from your NEXUS balance, configured PayPal checkout, or CliQ simulation when available. Direct card payment is unavailable. Review and confirm the reservation, then download its invoice PDF.";
            reply.Steps=ar?["من «حجوزاتي»، افتح تفاصيل الحجز المؤهل للدفع وراجع المبلغ والمهلة.","اختار محفظة NEXUS أو طريقة الدفع المتاحة.","إذا اخترت المحاكاة، عبّي البيانات التجريبية وأدخل رمز التحقق الموجود بشاشة التجربة.","أكد بعد المراجعة، ثم شوف النتيجة والإيصال."]:["Open an eligible reservation in My bookings and review the total and deadline.","Choose your NEXUS balance or an available checkout method.","For simulated checkout, use the supplied demo details and verification code on that screen.","Confirm after reviewing, then check the result and receipt."];
        }
        else if(reply.Intent=="guide" && topic=="profile")reply.Steps=ar?["اضغط على صورة أو أحرف حسابك، ثم «الملف الشخصي»، أو استخدم زر البروفايل هون.","عدّل الحقول المطلوبة، وبعدين اضغط «حفظ»."]:["Open your account avatar, then Profile, or use the profile button here.","Edit the needed fields and press Save."];
        else if(reply.Intent=="guide")reply.Steps=ar?[$"اضغط «{target.Label}» بالأسفل لفتح الصفحة المناسبة لحسابك.","كمّل من الصفحة بعد مراجعة المعلومات؛ الشات ما بنفّذ الإجراء عنك."]:["Use "+target.Label+" below to open the page for your account.","Review the page information before continuing; chat does not perform the action."];
        else if(reply.Intent=="match")reply.Steps=ar?["قارن ملفات الخبراء وأسباب الترشيح.","افتح ملف الخبير المناسب، واختار موعدًا متاحًا ثم راجع الطلب."]:["Compare expert profiles and the reasons for each match.","Open a suitable profile, select an available slot and review your request."];
    }
    private sealed record Row(int Id, string Kind, string Title, DateOnly Date, string Status, string Payment, TimeOnly? Time);
    private static string SessionUrl(string role, int id) => role == "expert" ? "/Experts/Meetings/Details/" + id : role == "company" ? "/Companies/Bookings/Details/" + id + "?kind=sessions" : "/Users/Bookings/Details/" + id + "?kind=sessions";
    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
}

