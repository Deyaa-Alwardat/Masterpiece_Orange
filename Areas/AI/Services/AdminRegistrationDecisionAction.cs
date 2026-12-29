using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Conversational registration-document decisions only. The existing admin review service
// remains the authority for snapshot, authorization, concurrency, audit and notification.
internal static class AdminRegistrationDecisionAction
{
    internal const string Kind = "admin_registration_decision";
    private sealed record Draft(int Id, string Decision, string? Reason = null, string? Token = null);
    private static string Normalize(string value) => PlatformGuide.Clean(string.Concat(value.Select(c =>
        c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c))).Trim();
    private static string? Decision(string q)
    {
        if (Regex.IsMatch(q, @"^(?:(?:please|لو سمحت|بدي|يلا)\s+)*(?:approve|accept|وافق(?:لي)?|اقبل|اعتمد|ابروف)(?:\s|$)", RegexOptions.IgnoreCase)) return "approved";
        if (Regex.IsMatch(q, @"^(?:(?:please|لو سمحت|بدي|يلا)\s+)*(?:reject|decline|ارفض(?:لي)?|رفض|ريجكت)(?:\s|$)", RegexOptions.IgnoreCase)) return "rejected";
        return null;
    }
    private static int[] References(string q) => Regex.Matches(q, @"(?:\bapp\s*[-#:]?\s*|(?:الطلب|طلب|application|رقم)\s*(?:رقم\s*)?)([0-9]+)|^\s*([0-9]+)\s*[.!?؟]*$", RegexOptions.IgnoreCase)
        .Select(x => int.TryParse(x.Groups[1].Success ? x.Groups[1].Value : x.Groups[2].Value, out var id) ? id : 0).Where(id => id > 0).Distinct().ToArray();
    internal static bool Matches(string prompt) {
        var q = Normalize(prompt);
        return Decision(q) != null && (References(q).Length > 0 || Regex.IsMatch(q, @"\b(?:registration|verification|documents?|application)\b|(?:التسجيل|توثيق|وثائق|مستندات|الطلب|طلب)", RegexOptions.IgnoreCase));
    }
    private static string? Reason(string raw) {
        var m = Regex.Match(raw, @"(?:\b(?:because|reason)\b|السبب|بسبب|لانه|لأن|سبب الرفض)\s*[:：]?\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? prior, bool confirmed, CancellationToken ct)
    {
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        var db = services.GetRequiredService<NexusDbContext>();
        var service = services.GetRequiredService<AdminApprovalsService>();
        bool ar = request.Language == "ar";
        string T(string en, string a) => ar ? a : en;
        AssistantReply Reply(string message, string kind = "account") => new() {
            Intent = "approvals", Kind = kind, Language = ar ? "ar" : "en",
            Source = T("NEXUS authorized registration review", "مراجعة التسجيل المعتمدة في NEXUS"),
            Title = T("Registration decision", "قرار توثيق التسجيل"), Message = message };
        AssistantLink Link(int id) => new(T("Open original verification evidence", "فتح وثائق التوثيق الأصلية"), $"/Admin/Approvals/Details/{id}");
        Draft? draft = null;
        if (prior?.Kind == Kind) {
            try { draft = JsonSerializer.Deserialize<Draft>(prior.Payload); } catch (JsonException) { return new(Reply(T("Review state is invalid. Start again.", "حالة المراجعة غير صالحة. ابدأ من جديد."))); }
        }
        if (confirmed)
        {
            if (draft is null || draft.Id < 1 || draft.Decision is not ("approved" or "rejected") || string.IsNullOrWhiteSpace(draft.Token))
                return new(Reply(T("No valid registration preview. Start again.", "لا توجد مراجعة تسجيل صالحة. ابدأ من جديد.")));
            try {
                // ConfirmAsync re-authenticates, locks, rechecks the protected snapshot/hash and commits atomically.
                await service.ConfirmAsync(account.Id, stamp, draft.Token, ct);
                var result = await service.DetailsAsync(account.Id, stamp, draft.Id, ct);
                if (result?.Record?.Status != draft.Decision)
                    return new(Reply(T("Decision submitted; reopen the review to verify the result.", "تم إرسال القرار؛ افتح الطلب للتحقق من النتيجة.")));
                var message = draft.Decision == "approved" ? T($"APP-{draft.Id} registration evidence approved.", $"تمت الموافقة على توثيق التسجيل APP-{draft.Id}.")
                    : T($"APP-{draft.Id} registration evidence rejected.", $"تم رفض توثيق التسجيل APP-{draft.Id}.");
                var r = Reply(message + T(" This records the administrator's decision, not AI authentication. The standard workflow records an audit entry and an in-app notification.", " هذا قرار المسؤول وليس إثبات صحة الوثيقة بالذكاء الاصطناعي؛ النظام يسجل القرار ويبلغ صاحب الطلب."), "action-result");
                r.Actions.Add(Link(draft.Id)); return new(r);
            } catch (Exception ex) when (ex is DbUpdateConcurrencyException or KeyNotFoundException or AdminOperationException)
            {
                var r = Reply(T("This verification or review changed or is no longer eligible. No new decision was confirmed. Reopen the current request.", "تغير الطلب أو انتهت صلاحية المراجعة. لم يتم تأكيد قرار جديد؛ افتح الطلب الحالي."));
                r.Actions.Add(Link(draft.Id)); return new(r);
            }
        }
        var q = Normalize(request.Prompt); var decision = Decision(q);
        var ids = References(q);
        if (ids.Length > 1) return new(Reply(T("Choose exactly one APP reference.", "اختار رقم APP واحد فقط."), "clarification"));
        if (decision == null && draft is null) return null;
        if (decision != null) draft = new Draft(ids.SingleOrDefault(), decision, Reason(request.Prompt));
        else if (ids.Length == 1 && draft is {Id: 0}) draft = draft with { Id = ids[0] };
        else if (draft is { Decision: "rejected", Id: > 0, Reason: null } && Reason(request.Prompt) is { } reason) draft = draft with { Reason = reason };
        else return null;
        if (draft is null) return null;
        if (draft.Id == 0)
        {
            var pending = await service.ListAsync(account.Id, stamp, new AdminApprovalsQuery { Tab = "pending", Kind = "verification", Page=1 }, ct);
            var r = Reply(T("Select one pending registration verification request.", "اختار طلب توثيق تسجيل واحد معلق."), "clarification");
            foreach (var item in pending.Records.Take(6)) {
                r.Suggestions.Add($"APP-{item.Id}");
                r.Cards.Add(new AssistantCard($"APP-{item.Id}", T($"Submitted {item.Submitted:yyyy-MM-dd}", $"تاريخ التقديم {item.Submitted:yyyy-MM-dd}"),T("Pending","معلق"),Link(item.Id)));
            }
            r.Actions.Add(new AssistantLink(T("Verification queue","طلبات التوثيق"),"/Admin/Approvals?tab=pending&kind=verification"));
            return new(r,new AssistantActionDraft(Kind,JsonSerializer.Serialize(draft),false));
        }
        var page = await service.DetailsAsync(account.Id, stamp, draft.Id, ct);
        if (page?.Record is null || page.Record.Kind != "verification" || page.Record.IsRemoval || !page.CanReview)
        {
            var r=Reply(T("This is not an eligible pending registration-document verification. Use its dedicated review page; no decision was made.", "هذا ليس طلب توثيق تسجيل معلقاً قابلاً للمراجعة. استخدم صفحة الطلب المخصصة؛ ما تم اتخاذ أي قرار."));
            r.Actions.Add(Link(draft.Id)); return new(r);
        }
        var role=await (from a in db.ApprovalRequests.AsNoTracking() join u in db.Users.AsNoTracking() on a.SubmittedBy equals u.Id where a.Id==draft.Id select u.Role).SingleOrDefaultAsync(ct);
        if(role is not ("owner" or "expert" or "company")) return new(Reply(T("This applicant is not an eligible provider role.", "دور صاحب الطلب لا ينطبق عليه توثيق مقدمي الخدمات.")));
        if (draft.Decision=="approved"){
            bool valid;
            try { VerificationDocumentRules.Resolve(role,page.Files.Select(f=>f.DocumentType??"").ToArray(),null,page.Files.Count,page.PortfolioUrl!=null); valid=true; }
            catch(InvalidOperationException){valid=false;}
            if(!valid||!page.CanApprove){
                var r=Reply(T("The registration evidence or approval eligibility does not meet the platform checks. I cannot prepare approval. Inspect the original documents or request corrected evidence.", "الوثائق أو أهلية الموافقة لا تجتاز شروط المنصة. ما بقدر أجهز الموافقة؛ راجع الوثائق الأصلية أو اطلب التصحيح."));
                r.Actions.Add(Link(draft.Id)); return new(r);
            }
        } else if (string.IsNullOrWhiteSpace(draft.Reason) || draft.Reason.Trim().Length<3 || draft.Reason.Length>200 || draft.Reason.Any(char.IsControl)) {
            var r=Reply(T("Specify a rejection reason, 3–200 characters, beginning with 'Reason:'. No decision was made.", "اكتب سبب الرفض من 3 إلى 200 حرف، وابدأ بـ «السبب:». ما تم اتخاذ قرار."),"clarification");
            r.Actions.Add(Link(draft.Id)); return new(r,new AssistantActionDraft(Kind,JsonSerializer.Serialize(draft with {Reason=null}),false));
        }
        try {
            var review=await service.ReviewAsync(account.Id,stamp,new ReviewAdminApproval{Token=page.EditToken??"",Decision=draft.Decision,Note=draft.Reason},ct);
            if(string.IsNullOrWhiteSpace(review.ConfirmToken)) throw new DbUpdateConcurrencyException();
            var r=Reply(draft.Decision=="approved"
                ? T($"Review APP-{draft.Id}: approval of registration verification. Confirm only after you personally reviewed the original documents, ownership/identity, issuer and validity; AI text comparison does not verify these. The applicant will receive a decision notification. Nothing has changed.", $"مراجعة APP-{draft.Id}: الموافقة على توثيق التسجيل. أكّد فقط بعد فحصك الشخصي للوثائق الأصلية والملكية/الهوية والجهة المصدرة والصلاحية؛ مقارنة النص بالذكاء الاصطناعي لا تثبت ذلك. سيصل إشعار لصاحب الطلب. لم يتغير شيء.")
                : T($"Review APP-{draft.Id}: reject registration verification. Your supplied reason will be recorded and sent to the applicant. Nothing has changed.", $"مراجعة APP-{draft.Id}: رفض توثيق التسجيل. سيتم تسجيل السبب الذي كتبته وإرساله لصاحب الطلب. لم يتغير شيء."),"action-preview");
            r.Actions.Add(Link(draft.Id));
            r.Cards.Add(new AssistantCard($"APP-{draft.Id}",T("Registration verification", "توثيق التسجيل"),draft.Decision=="approved"?T("Approve","موافقة"):T("Reject","رفض"),Link(draft.Id)));
            return new(r,new AssistantActionDraft(Kind,JsonSerializer.Serialize(draft with{Token=review.ConfirmToken})));
        } catch (Exception ex) when(ex is DbUpdateConcurrencyException or AdminOperationException or KeyNotFoundException or System.ComponentModel.DataAnnotations.ValidationException){
            var r=Reply(T("Review could not be prepared. Reopen the latest request.", "تعذر تجهيز المراجعة. افتح آخر نسخة من الطلب."));
            r.Actions.Add(Link(draft.Id)); return new(r);
        }
    }
}

