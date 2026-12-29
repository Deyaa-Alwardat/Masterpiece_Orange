using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// The model does not execute actions. Only this allow-list of role-specific server workflows may do so.
// Pending confirmations are kept in protected account-bound conversation state and a short-lived,
// single-use server registry. A process restart invalidates old confirmations.
public sealed record AssistantActionDraft(string Kind, string Payload, bool Ready = true)
{
    public Guid ConfirmationId { get; init; }
}
internal sealed record AssistantActionResult(AssistantReply Reply, AssistantActionDraft? Draft = null);

internal static class AssistantActionRouter
{
    private sealed record Pending(Guid Id, string Kind, string Role, string Stamp, DateTime Expiry);
    private static readonly ConcurrentDictionary<int, Pending> PendingActions = new();
    private static string Clean(string prompt) => PlatformGuide.Clean(prompt).Trim(' ', '.', '!', '?', '؟');
    private static bool IsConfirmation(string q) => q is "confirm" or "confirm action" or "تاكيد" or "تاكيد التنفيذ" or "تأكيد" or "تأكيد التنفيذ" || Regex.IsMatch(q, @"^(?:confirm this action|(?:\u062a\u0627\u0643\u064a\u062f|\u062a\u0623\u0643\u064a\u062f|\u0627\u0643\u062f|\u0623\u0643\u062f|\u0646\u0641\u0630)\s+(?:\u0627\u0644\u0627\u062c\u0631\u0627\u0621|\u0627\u0644\u0625\u062c\u0631\u0627\u0621|\u0627\u0644\u062a\u0646\u0641\u064a\u0630|\u0627\u0644\u0639\u0645\u0644\u064a\u0647|\u0627\u0644\u0639\u0645\u0644\u064a\u0629))$", RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static bool IsDecline(string q) => q is "الغاء التنفيذ" or "إلغاء التنفيذ" or "الغي التنفيذ" or "الغ التنفيذ" or "لا تنفذ" or "no" or "cancel action" or "do not execute" or "لا" or "الغ" or "الغي العملية" or "الغاء العملية" or "لا تنفذ" or "تراجع" || Regex.IsMatch(q,@"^(?:(?:لا|خلص|طيب)\s+)*(?:الغي(?:لي)?|ألغي(?:لي)?|الغاء|إلغاء|الغ|تراجع عن|cancel)\s+(?:العملي[هة]|الاجراء|الإجراء|action)$|^لا\s+خلص$|^(?:لا\s+)?(?:غيرت\s+رايي|غيرت\s+رأيي|غيرت\s+راي|changed my mind)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) || Regex.IsMatch(q, @"^(?:\u0627\u0644\u063a\u0627\u0621|\u0625\u0644\u063a\u0627\u0621|\u0627\u0644\u063a\u064a|\u0627\u0644\u063a)\s+(?:\u0627\u0644\u0627\u062c\u0631\u0627\u0621|\u0627\u0644\u0625\u062c\u0631\u0627\u0621)$",RegexOptions.CultureInvariant);
    private static bool IsVagueConfirmation(string q) => q is "yes" or "ok" or "okay" or "نعم" or "اه" or "تمام" or "موافق" or "اوك" || Regex.IsMatch(q, @"^(?:\u0627\u0643\u064a\u062f|\u0623\u0643\u064a\u062f|\u0627\u0647\s+\u0627\u0643\u064a\u062f|\u0645\u0627\u0634\u064a|\u064a\u0644\u0627|\u062a\u0645\u0627\u0645\s+\u0643\u0645\u0644|\u0643\u0645\u0644|\u062e\u0644\u0635|sure|sounds good|go ahead|continue)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool IsGreeting(string text) => OllamaPlatformAssistant.IsGreeting(OllamaPlatformAssistant.NormalizeRepeatedArabic(text))
        || Regex.IsMatch(Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)), @"^(?:السلام عليكم(?: ورحمة الله(?: وبركاته)?)?|سلام عليكم|مرحبا|اهلا|هلا|صباح الخير|مسا الخير|hello|hi|hey|good morning|good evening)$", RegexOptions.IgnoreCase);
    internal static void Revoke(User account, AssistantActionDraft? draft)
    {
        if (draft is not { Ready: true } || !PendingActions.TryGetValue(account.Id, out var pending) || pending.Id != draft.ConfirmationId) return;
        ((ICollection<KeyValuePair<int, Pending>>)PendingActions).Remove(new(account.Id, pending));
    }
    // New chat or abandoned preview: invalidate only this authenticated account's pending consent.
    internal static void RevokeCurrent(User account)
    {
        if (PendingActions.TryGetValue(account.Id, out var pending) && pending.Role == account.Role && pending.Stamp == account.SecurityStamp)
            ((ICollection<KeyValuePair<int, Pending>>)PendingActions).Remove(new(account.Id, pending));
    }
    private static bool Consume(User account, string stamp, AssistantActionDraft draft)
    {
        if (!draft.Ready || draft.ConfirmationId == Guid.Empty || !PendingActions.TryGetValue(account.Id, out var pending)
            || pending.Id != draft.ConfirmationId || pending.Kind != draft.Kind || pending.Role != account.Role
            || pending.Stamp != stamp || pending.Expiry <= DateTime.UtcNow) return false;
        return ((ICollection<KeyValuePair<int, Pending>>)PendingActions).Remove(new(account.Id, pending));
    }
    private static AssistantActionResult Message(AssistantRequest request, string en, string ar, AssistantActionDraft? draft = null) =>
        new(new AssistantReply { Intent = "action", Kind = "clarification", Source = "NEXUS", Language = request.Language,
            Message = request.Language == "ar" ? ar : en }, draft);

    internal static async Task<AssistantActionResult?> TryHandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? prior, CancellationToken ct)
    {
        var q = Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(request.Prompt));
        var role = account.Role;
        string[] allowed = role switch
        {
            "user" => ["member_cancel", "member_saved_item", "member_booking_prepare", "member_extras", "member_plan_booking"],
            "company" => ["company_event", "company_event_offers", "company_team_booking"],
            "expert" => ["expert_availability", "expert_session_action", "provider_promotion"],
            "owner" => ["owner_booking_decision", "owner_venue_offer", "provider_promotion", "owner_space_create", "owner_space_submit", "owner_unit_create"],
            "admin" => ["admin_document_review", "admin_registration_decision"],
            _ => []
        };
        if (prior is not null && !allowed.Contains(prior.Kind)) prior = null;

        if (prior is not null && IsDecline(q))
        {
            Revoke(account, prior);
            return Message(request, "Action discarded. Nothing was changed.", "تم التراجع عن العملية. ما تغير أي شيء.");
        }
        if (prior is { Ready: true } && IsVagueConfirmation(q))
        {
            var clarification = Message(request, "Please type Confirm action to execute the displayed action, or Cancel action to discard it.",
                "اكتب تأكيد التنفيذ لتنفيذ العملية المعروضة، أو إلغاء العملية للتراجع.", prior);
            clarification.Reply.Kind = "action-preview";
            clarification.Reply.Suggestions = request.Language=="ar" ? ["تأكيد التنفيذ", "إلغاء العملية"] : ["Confirm action", "Cancel action"];
            return clarification;
        }
        var confirmed = prior is not null && IsConfirmation(q);
        if (confirmed && !Consume(account, stamp, prior!))
            return Message(request, "This confirmation is incomplete, expired or already used. Start the request again; nothing was changed by this message.",
                "التأكيد ناقص أو انتهت صلاحيته أو استُخدم سابقاً. ابدا الطلب من جديد، ما تغير شيء بسبب هذه الرسالة.");

        string? matched = role switch
        {
            "user" when MemberCancellationAction.Matches(request.Prompt) => "member_cancel",
            "user" when MemberSavedItemAction.Matches(request.Prompt) => "member_saved_item",
            "user" when prior?.Kind=="member_booking_prepare" && MemberBookingPreparationAction.IsDiscountFollowup(request.Prompt) => "member_booking_prepare",
            "user" when MemberBookingPreparationAction.Matches(request.Prompt) => "member_booking_prepare",
            "user" when MemberExtraActions.Matches(request.Prompt) => "member_extras",
            "user" when MemberBookingStatusAction.Matches(request.Prompt) => "member_booking_status",
            "company" when CompanyEventOffersAction.Matches(request.Prompt) => "company_event_offers",
            "company" when CompanyVenueAction.Matches(request.Prompt) => "company_event",
            "company" when CompanyTeamBookingPreparationAction.Matches(request.Prompt) => "company_team_booking",
            "owner" when OwnerUnitCreationAction.Matches(request.Prompt) => "owner_unit_create",
            "owner" when OwnerSpaceCreationAction.MatchesSubmit(request.Prompt) => "owner_space_submit",
            "owner" when OwnerSpaceCreationAction.Matches(request.Prompt) => "owner_space_create",
            "expert" or "owner" when ProviderPromotionAction.Matches(request.Prompt) => "provider_promotion",
            "expert" when ExpertSessionAction.Matches(request.Prompt) => "expert_session_action",
            "expert" when ExpertAvailabilityAction.Matches(request.Prompt) => "expert_availability",
            "owner" when OwnerVenueOfferAction.Matches(request.Prompt) => "owner_venue_offer",
            "owner" when OwnerReservationAction.Matches(request.Prompt) => "owner_booking_decision",
            "admin" when AdminFinancialQueueAssistant.Match(request.Prompt) is not null => "admin_financial_queue",
            "admin" when AdminRegistrationDecisionAction.Matches(request.Prompt) => "admin_registration_decision",
            "admin" when AdminDocumentReviewAction.Matches(request.Prompt) => "admin_document_review",
            "admin" when AdminPendingApprovalsAction.Matches(request.Prompt) => "admin_pending",
            _ => null
        };
        if (!confirmed && prior is { Ready: true })
        {
            // A new question must not be interpreted as consent. The old preview is discarded.
            Revoke(account, prior);
            // A labelled promotion edit may reuse the protected fields, but never the old consent.
            prior = (prior.Kind == "provider_promotion" && ProviderPromotionAction.IsEdit(request.Prompt) || prior.Kind=="member_booking_prepare"&&MemberBookingPreparationAction.IsDiscountFollowup(request.Prompt) || prior.Kind=="expert_availability"&&ExpertAvailabilityAction.IsEdit(request.Prompt))
                ? prior with { Ready = false, ConfirmationId = Guid.Empty } : null;
        }
        if (!confirmed && matched is not null && prior?.Kind != matched) prior = null;
        var kind = confirmed ? prior?.Kind : matched ?? prior?.Kind;
        if (kind is null) return null;

        var result = kind switch
        {
            "member_cancel" when role == "user" => await MemberCancellationAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "member_saved_item" when role == "user" => await MemberSavedItemAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "member_booking_status" when role == "user" => await MemberBookingStatusAction.HandleAsync(services, account, stamp, request, null, false, ct),
            "member_booking_prepare" when role == "user" => await MemberBookingPreparationAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "member_plan_booking" when role == "user" => await MemberPlanBookingAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "member_extras" when role == "user" => await MemberExtraActions.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "company_event" when role == "company" => await CompanyVenueAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "company_event_offers" when role == "company" => await CompanyEventOffersAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "company_team_booking" when role == "company" => await CompanyTeamBookingPreparationAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "expert_availability" when role == "expert" => await ExpertAvailabilityAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "expert_session_action" when role == "expert" => await ExpertSessionAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "owner_booking_decision" when role == "owner" => await OwnerReservationAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "owner_venue_offer" when role == "owner" => await OwnerVenueOfferAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "owner_unit_create" when role=="owner" => await OwnerUnitCreationAction.HandleAsync(services,account,stamp,request,prior,confirmed,ct),
            "owner_space_create" when role=="owner" => await OwnerSpaceCreationAction.HandleAsync(services,account,stamp,request,prior,confirmed,ct),
            "owner_space_submit" when role=="owner" => await OwnerSpaceCreationAction.SubmitAsync(services,account,stamp,request,prior,confirmed,ct),
            "provider_promotion" when role is "owner" or "expert" => await ProviderPromotionAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "admin_registration_decision" when role == "admin" => await AdminRegistrationDecisionAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "admin_document_review" when role == "admin" => await AdminDocumentReviewAction.HandleAsync(services, account, stamp, request, prior, confirmed, ct),
            "admin_financial_queue" when role == "admin" => await AdminFinancialQueueAssistant.HandleAsync(services, account, stamp, request, ct),
            "admin_pending" when role == "admin" => await AdminPendingApprovalsAction.HandleAsync(services, account, stamp, request, null, false, ct),
            _ => null
        };
        if (result is null) return null;
        if (confirmed && result.Draft is { Ready: true })
            return Message(request, "The action needs a new preview. Start the request again.", "العملية بحاجة لمراجعة جديدة. ابدا الطلب من جديد.");
        if (result.Draft is { Ready: true } prepared)
        {
            // No confirmation of arbitrary types or oversized payloads. The signed token is not a database command.
            if (!allowed.Contains(prepared.Kind) || prepared.Payload.Length > 8000)
                return Message(request, "I couldn't safely prepare that action. Use the service page instead.", "ما قدرت أجهز العملية بأمان. استخدم صفحة الخدمة.");
            var id = Guid.NewGuid();
            var now = DateTime.UtcNow;
            foreach (var entry in PendingActions.Where(x => x.Value.Expiry <= now))
                ((ICollection<KeyValuePair<int, Pending>>)PendingActions).Remove(entry);
            if (PendingActions.Count >= 10000)
                return Message(request, "The confirmation service is busy. Try again in a moment.", "خدمة التأكيد مشغولة، حاول بعد قليل.");
            PendingActions[account.Id] = new(id, prepared.Kind, role, stamp, now.AddMinutes(5));
            result.Reply.Kind = "action-preview";
            result.Reply.Suggestions = request.Language=="ar" ? ["تأكيد التنفيذ", "إلغاء العملية"] : ["Confirm action", "Cancel action"];
            return result with { Draft = prepared with { ConfirmationId = id } };
        }
        return result;
    }
}

