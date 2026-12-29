using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Read-only structural review of the same evidence presented in the authenticated approval page.
// Never infer the document's contents, authenticity, or eligibility from its declared category.
internal static class AdminDocumentReviewAction
{
    private const string DraftKind = "admin_document_review";
    private static string Clean(string text) => PlatformGuide.Clean(text).Replace('ة','ه').Replace('ى','ي');
    private static bool Has(string s, string pattern) => Regex.IsMatch(s, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static bool Matches(string prompt)
    {
        var q = Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt));
        if (Has(q, @"(?:\u0645\u064a\u0646|\u0643\u0644|\u062c\u0645\u064a\u0639|who|which applicants).{0,35}(?:\u0634\u0631\u0648\u0637|\u0645\u0633\u062a\u0648\u0641|\u0645\u062d\u0642\u0642|requirements|eligible)")) return true;
        if (Has(q, @"^(?:كيف|شو يعني|what is|how (?:do|to)|explain)\b")) return false;
        return Has(q, @"(?:وثائق|وثيقه|مستند|ملفات|مرفقات|اوراق|ورق التسجيل|ورق|ديكومنت|دوكيومنت|دكيومنت|دوكمنت|دكومنت|document|evidence|attachment|paperwork|proof)")
            && Has(q, @"(?:افحص|فحص|قارن|مقارنه|راجع|مراجعه|حلل|تحقق|مطابق|محقق|مطابقه|شروط|مستوفي|مكتمل|ناقص|كامل|تاكد|مستوف|check|review|compare|assess|verify|requirements?|complete|missing|eligible)")
            || Has(q, @"\bapp\s*[-#:]?\s*\d+") && Has(q, @"(?:محقق|مستوفي|شروط|مطابق|ناقص|مكتمل|requirements?|eligible)");
    }

    private static int[] References(string prompt)
    {
        var normalized = string.Concat(prompt.Select(c => c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c));
        var matches = Regex.Matches(Clean(normalized), @"(?:\bapp\s*[-#:]?\s*|(?:طلب|application|رقم|number)\s*(?:(?:رقم|number|#)\s*)?)([0-9]+)|^\s*(?:اه|تمام|طيب)?\s*([0-9]+)\s*[.!?؟]*\s*$", RegexOptions.IgnoreCase);
        return matches.Cast<Match>().Select(m => int.TryParse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, out var id) ? id : 0).Where(id => id > 0).Distinct().ToArray();
    }

    private enum ContentCheck { NotOpened, Match, Different, Inconclusive, Unsupported, Limit, Unreadable }

    // Deliberately an advisory signal check: an embedded text layer can be forged, a real document
    // may use different language, and actual ownership, expiry, issuer and authenticity need a human.
    // No document text is returned, logged, stored, or transmitted to the assistant/model.
    private static readonly (string Type, string Heading, string Context)[] ContentSignals = [
        ("Property ownership deed", @"\b(?:title deed|property ownership deed|land ownership certificate|ownership certificate)\b|سند (?:ملكيه|تسجيل)|شهاده ملكيه", @"\b(?:owner|parcel|property|land registry|plot)\b|(?:المالك|قطعه|حوض|العقار|دائره الاراضي)"),
        ("Lease contract", @"\b(?:lease agreement|lease contract|tenancy agreement|rental agreement)\b|عقد (?:ايجار|استئجار)", @"\b(?:tenant|lessor|lessee|landlord|rent)\b|(?:المؤجر|المستاجر|الايجار|بدل الايجار)"),
        ("Business licence", @"\b(?:business licen[cs]e|trade licen[cs]e|professional licen[cs]e|operating licen[cs]e)\b|رخصه (?:مهن|مهنيه|تجاريه|تشغيل)", @"\b(?:licen[cs]e number|municipality|activity|licen[cs]ing authority|valid until)\b|(?:رقم الرخصه|البلديه|النشاط|تاريخ الانتهاء|امانه)"),
        ("CV", @"\b(?:curriculum vitae|resume|résumé|cv)\b|سيره ذاتيه", @"\b(?:work experience|employment history|education|qualifications|professional experience|skills)\b|(?:الخبرات|المؤهلات|التعليم|المهارات|الخبره المهنيه)"),
        ("Portfolio", @"\b(?:professional portfolio|work portfolio|portfolio)\b|(?:ملف اعمال|معرض اعمال)", @"\b(?:projects|case studies|selected work|work samples|project gallery)\b|(?:المشاريع|نماذج الاعمال|دراسه حاله|اعمالي)"),
        ("Professional certificate", @"\b(?:professional certificate|certificate of (?:achievement|completion|qualification|attendance|training)|certification)\b|شهاده (?:مهنيه|اكمال|اجتياز|تدريب|حضور)", @"\b(?:awarded|certifies|certified|issued by|completed|credential|training|qualification)\b|(?:منحت|تشهد|اجتاز|اكمل|صادره عن|المؤهل)"),
        ("Commercial registration", @"\b(?:commercial registration|certificate of incorporation|company registration|business registration)\b|(?:سجل تجاري|شهاده تسجيل شركه|شهاده تسجيل تجاري)", @"\b(?:registration number|registrar|company name|registered office|registered on|incorporated)\b|(?:رقم التسجيل|رقم السجل|اسم الشركه|مراقب الشركات|راس المال)"),
        ("Tax certificate", @"\b(?:tax certificate|tax registration certificate|tax clearance certificate)\b|شهاده (?:ضريبيه|التسجيل الضريبي|براءه ذمه ضريبيه)", @"\b(?:tax identification|taxpayer|tax number|tax authority|income tax|sales tax)\b|(?:الرقم الضريبي|المكلف|دائره الضريبه|ضريبه الدخل|ضريبه المبيعات)"),
        ("Chamber of commerce card", @"\b(?:chamber of commerce (?:card|certificate|membership)|commerce chamber membership)\b|(?:بطاقه غرفه تجاره|شهاده غرفه التجاره|عضويه غرفه التجاره)", @"\b(?:member|membership number|chamber|valid until|registration number)\b|(?:رقم العضويه|عضو|الغرفه|تاريخ الانتهاء)")
    ];

    internal static string CheckContentText(string declaredType, string text)
    {
        // Expose only a fixed result to tests/caller, never content or matched text.
        var normalized = Regex.Replace(Clean(text), @"\s+", " ");
        if (normalized.Count(char.IsLetter) < 25) return nameof(ContentCheck.Inconclusive);
        if (declaredType == "Other" || !ContentSignals.Any(s => s.Type == declaredType)) return nameof(ContentCheck.Inconclusive);
        var matches = ContentSignals.Where(s => Has(normalized, s.Heading) && Has(normalized, s.Context)).Select(s => s.Type).ToArray();
        return matches.Length == 1
            ? (matches[0] == declaredType ? nameof(ContentCheck.Match) : nameof(ContentCheck.Different))
            : nameof(ContentCheck.Inconclusive);
    }

    private static ContentCheck InspectContent(Stream stream, string mime, string declaredType, CancellationToken ct)
    {
        if (mime != "application/pdf") return ContentCheck.Unsupported;
        // Avoid copying documents or processing arbitrarily large inputs. We read no more than
        // five pages of a 2 MiB file and use at most 24,000 characters; no OCR or network.
        if (!stream.CanSeek || stream.Length > 2 * 1024 * 1024) return ContentCheck.Limit;
        try
        {
            ct.ThrowIfCancellationRequested();
            stream.Position = 0;
            using var pdf = UglyToad.PdfPig.PdfDocument.Open(stream, new UglyToad.PdfPig.ParsingOptions { UseLenientParsing = false });
            if (pdf.NumberOfPages < 1 || pdf.NumberOfPages > 5) return ContentCheck.Limit;
            var content = new System.Text.StringBuilder();
            for (int i = 1; i <= pdf.NumberOfPages; i++)
            {
                ct.ThrowIfCancellationRequested();
                var page = pdf.GetPage(i);
                var extracted = UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor.ContentOrderTextExtractor.GetText(page, false);
                if (extracted.Length > 24000 - content.Length) return ContentCheck.Limit;
                content.AppendLine(extracted);
            }
            return Enum.Parse<ContentCheck>(CheckContentText(declaredType, content.ToString()));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            // Corrupt, protected or unsupported PDF: do not include parser error/document bytes in
            // an answer or log. This alone is not a failed eligibility decision.
            return ContentCheck.Unreadable;
        }
    }

    internal static async Task<AssistantActionResult?> HandleAsync(
        IServiceProvider services, User account, string stamp, AssistantRequest request,
        AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        var q = Clean(request.Prompt);
        bool explicitIntent = Matches(request.Prompt);
        bool exactFollowup = Has(q, @"^\s*(?:اه|تمام|طيب|رقم|طلب|application)?\s*(?:app\s*[-#:]?\s*)?[٠-٩۰-۹0-9]+\s*[.!?؟]*\s*$");
        bool contextFollowup = Has(q.Trim(), @"^(?:طيب\s+|يعني\s+)?(?:شو (?:ناقص|الناقص|المطلوب|الشروط)|شو وضع الوثائق|محقق الشروط|مستوفي الشروط|هل (?:الوثائق|المستندات|الطلب) (?:كامله|كامل|مكتمل|مطابق)|what(?:'s| is) missing|is it complete|are the requirements met)[؟?!.]*$");
        bool followup = draft?.Kind == DraftKind && (exactFollowup || contextFollowup);
        if (!explicitIntent && !followup) return null;
        if (account.Role != "admin") throw new UnauthorizedAccessException();

        bool ar = request.Language == "ar" || Has(request.Prompt, "[\u0600-\u06ff]");
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply { Intent = "approvals", Kind = "account", Language = ar ? "ar" : "en",
            Source = T("NEXUS database and protected verification files", "قاعدة بيانات NEXUS والوثائق المحمية"),
            Title = T("Registration document review", "فحص وثائق التسجيل") };
        var approvals = services.GetRequiredService<AdminApprovalsService>();
        var ids = References(request.Prompt);
        bool batch = !exactFollowup && ids.Length == 0 && Has(q, @"(?:\u0645\u064a\u0646|\u0643\u0644|\u062c\u0645\u064a\u0639|\u0627\u0644\u0637\u0644\u0628\u0627\u062a|\u0627\u0644\u0645\u062a\u0642\u062f\u0645\u064a\u0646|who|which applicants|all applications|all requests)") &&
            Has(q, @"(?:\u0634\u0631\u0648\u0637|\u0645\u0633\u062a\u0648\u0641|\u0645\u062d\u0642\u0642|\u0645\u0633\u062a\u0646\u062f|\u0648\u062b\u0627\u0626\u0642|requirements|eligible|documents|evidence)");
        if (batch)
        {
            var pending = await approvals.ListAsync(account.Id,stamp,new NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels.AdminApprovalsQuery { Tab="pending", Page=1 },ct);
            var targets = pending.Records.Where(r=>!r.IsRemoval).Take(4).ToArray();
            var eligibleCount = 0; var missingCount = 0; var manualCount = 0;
            foreach(var target in targets)
            {
                var child = await HandleAsync(services,account,stamp,new AssistantRequest { Prompt=$"Review document requirements APP-{target.Id}", Language=ar ? "ar" : "en" },null,false,ct);
                var status = child?.Reply.Cards.FirstOrDefault(c=>c.Title==T("Requirements result","\u0646\u062a\u064a\u062c\u0629 \u0627\u0644\u0634\u0631\u0648\u0637"));
                var result = status?.Value ?? T("Needs manual review","\u0628\u062d\u0627\u062c\u0629 \u0645\u0631\u0627\u062c\u0639\u0629");
                if(result==T("Meets preliminary checks","\u0645\u0633\u062a\u0648\u0641\u064a \u0645\u0628\u062f\u0626\u064a\u0627\u064b")) eligibleCount++;
                else if(result==T("Does not meet requirements","\u063a\u064a\u0631 \u0645\u0633\u062a\u0648\u0641\u064a")) missingCount++;
                else manualCount++;
                var reference = $"APP-{target.Id}";
                var roleTitle = child?.Reply.Title;
                if (string.IsNullOrEmpty(roleTitle) || !roleTitle.StartsWith(reference + " \u00b7 ", StringComparison.Ordinal))
                    roleTitle = reference + " \u00b7 " + (target.Kind switch {
                        "space" => T("Space owner", "\u0635\u0627\u062d\u0628 \u0645\u0633\u0627\u062d\u0629"),
                        "expert" => T("Expert", "\u062e\u0628\u064a\u0631"),
                        "company" => T("Company", "\u0634\u0631\u0643\u0629"),
                        _ => T("Verification request", "\u0637\u0644\u0628 \u062a\u062d\u0642\u0642")
                    });
                reply.Cards.Add(new AssistantCard(roleTitle, status?.Detail ?? T("Open the request to check evidence.","\u0627\u0641\u062a\u062d \u0627\u0644\u0637\u0644\u0628 \u0644\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u0625\u062b\u0628\u0627\u062a\u0627\u062a."), result,
                    new AssistantLink(T("Review request","\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u0637\u0644\u0628"),$"/Admin/Approvals/Details/{target.Id}")));
            }
            reply.Title=T("Registration requirements overview","\u0645\u0644\u062e\u0635 \u062a\u062d\u0642\u0642 \u0634\u0631\u0648\u0637 \u0627\u0644\u062a\u0633\u062c\u064a\u0644");
            reply.Message=T($"Reviewed {targets.Length} latest applications: {eligibleCount} meet preliminary checks, {missingCount} do not meet the requirements, {manualCount} need manual review. Authenticity and final approval remain with the administrator.",
                $"\u0641\u062d\u0635\u062a \u0623\u062d\u062f\u062b {targets.Length} \u0637\u0644\u0628\u0627\u062a: {eligibleCount} \u0645\u0633\u062a\u0648\u0641\u064a\u0629 \u0645\u0628\u062f\u0626\u064a\u0627\u064b\u060c {missingCount} \u063a\u064a\u0631 \u0645\u0633\u062a\u0648\u0641\u064a\u0629\u060c {manualCount} \u0628\u062d\u0627\u062c\u0629 \u0645\u0631\u0627\u062c\u0639\u0629 \u064a\u062f\u0648\u064a\u0629. \u0635\u062d\u0629 \u0627\u0644\u0648\u062b\u0627\u0626\u0642 \u0648\u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629 \u0627\u0644\u0646\u0647\u0627\u0626\u064a\u0629 \u0645\u0646 \u0645\u0633\u0624\u0648\u0644\u064a\u0629 \u0627\u0644\u0623\u062f\u0645\u0646.");
            if(pending.Total>targets.Length) reply.Message+=T(" Open the approvals list for the remaining requests."," \u0627\u0641\u062a\u062d \u0642\u0627\u0626\u0645\u0629 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0627\u062a \u0644\u0628\u0627\u0642\u064a \u0627\u0644\u0637\u0644\u0628\u0627\u062a.");
            reply.Actions.Add(new AssistantLink(T("Open approvals","\u0639\u0631\u0636 \u0643\u0644 \u0627\u0644\u0637\u0644\u0628\u0627\u062a"),"/Admin/Approvals?tab=pending"));
            return new AssistantActionResult(reply);
        }
        if (ids.Length == 0 && !exactFollowup && (explicitIntent || contextFollowup) &&
            draft?.Kind == DraftKind && int.TryParse(draft.Payload, out var selected) && selected > 0)
            ids = [selected];
        if (ids.Length != 1)
        {
            // ListAsync authenticates even when we do not yet have a target.
            var pending = await approvals.ListAsync(account.Id, stamp, new NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels.AdminApprovalsQuery { Tab = "pending", Page = 1 }, ct);
            reply.Kind = "clarification";
            foreach (var item in pending.Records.Where(r => !r.IsRemoval).Take(5))
                reply.Suggestions.Add($"APP-{item.Id}");
            reply.Message = T("Which application should I review? Please send one exact APP reference from the approvals page.",
                "أي طلب بدك أفحص؟ ابعثلي رقم طلب واحد بالضبط بصيغة APP من صفحة الموافقات.");
            reply.Actions.Add(new AssistantLink(T("Open approvals", "فتح الموافقات"), "/Admin/Approvals"));
            return new AssistantActionResult(reply, new AssistantActionDraft(DraftKind, "", false));
        }

        int id = ids[0];
        var page = await approvals.DetailsAsync(account.Id, stamp, id, ct);
        if (page?.Record is null)
        {
            reply.Kind = "clarification";
            reply.Message = T($"APP-{id} was not found. Check the exact reference and try again.", $"ما لقيت الطلب APP-{id}. تأكد من رقم الطلب وجرب مرة ثانية.");
            reply.Actions.Add(new AssistantLink(T("Open approvals", "فتح الموافقات"), "/Admin/Approvals"));
            return new AssistantActionResult(reply, new AssistantActionDraft(DraftKind, "", false));
        }
        var link = new AssistantLink(T("Open authenticated review", "فتح صفحة المراجعة"), $"/Admin/Approvals/Details/{id}");
        reply.Actions.Add(link);
        if (page.Record.IsRemoval) {
            reply.Message = T("This is a workspace removal request, not registration verification. Review it using its dedicated workflow.",
                "هذا طلب إزالة مساحة، مش طلب توثيق تسجيل. راجعه من صفحته المخصصة.");
            return new AssistantActionResult(reply);
        }
        var db = services.GetRequiredService<NexusDbContext>();
        // Read the applicant's role only. Do not include applicant identity, contacts, filenames,
        // portfolio URL, document text or metadata that can expose private personal details.
        var applicantRole = await (from a in db.ApprovalRequests.AsNoTracking()
                                   join u in db.Users.AsNoTracking() on a.SubmittedBy equals u.Id
                                   where a.Id == id select u.Role).SingleOrDefaultAsync(ct);
        var role = page.Record.Kind switch { "space" => "owner", "expert" => "expert", "company" => "company", "verification" => applicantRole, _ => null };
        if (role is not ("owner" or "expert" or "company"))
        {
            reply.Message = T("No applicable provider-registration document rules were found for this request.", "ما لقيت شروط توثيق تسجيل مناسبة لنوع هذا الطلب.");
            return new AssistantActionResult(reply);
        }
        string[] allowed = role switch {
            "owner" => ["Property ownership deed", "Lease contract", "Business licence", "Other"],
            "expert" => ["CV", "Portfolio", "Professional certificate"],
            _ => ["Commercial registration", "Tax certificate", "Chamber of commerce card", "Other"]
        };
        string Label(string type) => ar ? type switch {
            "Property ownership deed" => "سند ملكية", "Lease contract" => "عقد إيجار", "Business licence" => "رخصة مهن",
            "CV" => "سيرة ذاتية", "Portfolio" => "ملف أعمال", "Professional certificate" => "شهادة مهنية",
            "Commercial registration" => "سجل تجاري", "Tax certificate" => "شهادة ضريبية", "Chamber of commerce card" => "بطاقة غرفة تجارة",
            "Other" => "وثيقة أخرى مسموحة", _ => "نوع غير معروف"
        } : allowed.Contains(type) ? type : "Unrecognized category";
        bool portfolio = page.PortfolioUrl != null && role == "expert";
        var types = page.Files.Select(f => f.DocumentType ?? "").ToArray();
        bool structure;
        try { VerificationDocumentRules.Resolve(role, types, null, page.Files.Count, portfolio); structure = true; }
        catch (InvalidOperationException) { structure = false; }
        var access = new List<(string Type, bool Accessible, ContentCheck Content)>();
        var docs = services.GetRequiredService<PrivateApprovalDocuments>();
        foreach (var file in page.Files.Take(6))
        {
            var opened = await docs.OpenAsync(account.Id, stamp, file.Id, ct);
            var content = ContentCheck.NotOpened;
            if (opened.HasValue)
            {
                await using var stream = opened.Value.Content;
                content = InspectContent(stream, opened.Value.MimeType, file.DocumentType ?? "", ct);
            }
            access.Add((file.DocumentType ?? "", opened.HasValue, content));
        }
        bool eachAccessible = access.Count == page.Files.Count && access.All(f => f.Accessible);
        string roleLabel = role switch { "owner" => T("Space owner", "صاحب مساحة"), "expert" => T("Expert", "خبير"), _ => T("Company", "شركة") };
        reply.Title = $"APP-{id} · {roleLabel}";
        reply.Message = structure && eachAccessible
            ? T("Declared document categories meet the platform rules and all uploaded files passed protected access/type checks. This does NOT mean the document contents, authenticity or eligibility are verified.",
                "أنواع الوثائق المصرّح عنها مستوفية لشروط المنصة، وكل الملفات المرفوعة متاحة واجتازت فحص نوع الملف. لكن هذا لا يعني أن المحتوى أو صحة الوثائق أو الأهلية تم التحقق منها.")
            : T("The evidence does not fully pass the structural/access checks. Review the missing or inaccessible items below before any decision.",
                "الوثائق ما اجتازت فحص الشروط أو الوصول بالكامل. راجع العناصر الناقصة أو غير المتاحة قبل اتخاذ القرار.");
        if (page.Files.Count > 6)
            reply.Message += T(" More than six uploads exist; excess files were not opened.", " يوجد أكثر من ستة ملفات؛ لم يتم فتح الملفات الزائدة.");

        void Requirement(string title, params string[] accepted)
        {
            bool submitted = types.Any(t => accepted.Contains(t));
            bool available = access.Any(f => f.Accessible && accepted.Contains(f.Type));
            reply.Cards.Add(new AssistantCard(title,
                available ? T("Declared category and file access checked; content still needs review.", "تم التحقق من النوع المصرّح عنه وإمكانية فتح الملف؛ المحتوى يحتاج مراجعة.")
                    : submitted ? T("Declared, but no accessible matching file.", "النوع مرفوع لكن الملف المطابق غير متاح.")
                    : T("No matching category submitted.", "ما في وثيقة من النوع المطلوب."),
                available ? T("Present", "موجود") : submitted ? T("Unverified", "غير متاح") : T("Missing", "ناقص"), link));
        }
        int totalProofs = page.Files.Count + (portfolio ? 1 : 0);
        reply.Cards.Add(new AssistantCard(T("Evidence count", "عدد الوثائق"),
            T("Platform permits one to three evidence items; all uploaded files require an allowed category.", "المنصة تسمح بواحدة إلى ثلاث وثائق؛ كل ملف مرفوع يحتاج نوعاً مسموحاً."),
            $"{totalProofs}/3", link));
        if (role == "owner") {
            Requirement(T("Property ownership deed or lease contract", "سند ملكية أو عقد إيجار"), "Property ownership deed", "Lease contract");
            Requirement(T("Business licence", "رخصة مهن"), "Business licence");
        } else if (role == "expert") {
            if (portfolio) reply.Cards.Add(new AssistantCard(T("Expert portfolio link", "رابط ملف أعمال الخبير"),
                T("Valid HTTPS link recorded; linked content was not opened or verified.", "رابط HTTPS صالح مسجل؛ لم يتم فتح محتواه أو التحقق منه."), T("Declared", "موجود"), link));
            else Requirement(T("At least one CV, portfolio or professional certificate", "سيرة ذاتية أو ملف أعمال أو شهادة مهنية واحدة على الأقل"), allowed);
        } else {
            Requirement(T("At least one allowed company verification document", "وثيقة توثيق واحدة على الأقل من الأنواع المسموحة للشركات"), allowed);
        }
        int consistent = access.Count(f => f.Content == ContentCheck.Match);
        int possibleMismatch = access.Count(f => f.Content == ContentCheck.Different);
        int uncertain = access.Count - consistent - possibleMismatch;
        var verdict = !structure ? T("Does not meet requirements","\u063a\u064a\u0631 \u0645\u0633\u062a\u0648\u0641\u064a") :
            !eachAccessible || possibleMismatch>0 || uncertain>0 || portfolio ? T("Needs manual review","\u0628\u062d\u0627\u062c\u0629 \u0645\u0631\u0627\u062c\u0639\u0629") :
            T("Meets preliminary checks","\u0645\u0633\u062a\u0648\u0641\u064a \u0645\u0628\u062f\u0626\u064a\u0627\u064b");
        var reasons = !structure ? T("Required evidence categories or count are missing/invalid.","\u0623\u0646\u0648\u0627\u0639 \u0627\u0644\u0648\u062b\u0627\u0626\u0642 \u0627\u0644\u0645\u0637\u0644\u0648\u0628\u0629 \u0623\u0648 \u0639\u062f\u062f\u0647\u0627 \u063a\u064a\u0631 \u0645\u0633\u062a\u0648\u0641\u064d.") :
            !eachAccessible ? T("One or more files cannot be accessed.","\u0628\u0639\u0636 \u0627\u0644\u0645\u0644\u0641\u0627\u062a \u063a\u064a\u0631 \u0642\u0627\u0628\u0644\u0629 \u0644\u0644\u0641\u062a\u062d.") :
            possibleMismatch>0 ? T("A document may not match its declared category.","\u0642\u062f \u062a\u0648\u062c\u062f \u0648\u062b\u064a\u0642\u0629 \u0644\u0627 \u062a\u0637\u0627\u0628\u0642 \u0646\u0648\u0639\u0647\u0627.") :
            uncertain>0 || portfolio ? T("File content or linked portfolio could not be fully checked.","\u0645\u062d\u062a\u0648\u0649 \u0627\u0644\u0645\u0644\u0641 \u0623\u0648 \u0631\u0627\u0628\u0637 \u0627\u0644\u0623\u0639\u0645\u0627\u0644 \u064a\u062d\u062a\u0627\u062c \u062a\u062d\u0642\u0642 \u064a\u062f\u0648\u064a.") :
            T("Required categories, file access and local text signals match; authenticity remains unverified.","\u0627\u0644\u0641\u0626\u0627\u062a \u0627\u0644\u0645\u0637\u0644\u0648\u0628\u0629 \u0648\u0627\u0644\u0645\u0644\u0641\u0627\u062a \u0648\u0625\u0634\u0627\u0631\u0627\u062a \u0627\u0644\u0646\u0635 \u0645\u062a\u0637\u0627\u0628\u0642\u0629\u061b \u0623\u0635\u0627\u0644\u0629 \u0627\u0644\u0645\u0633\u062a\u0646\u062f\u0627\u062a \u063a\u064a\u0631 \u0645\u0624\u0643\u062f\u0629.");

        // This is the same authoritative state used by the Admin details page, not a
        // second independent approval policy. Document checks remain advisory.
        var issue = page.ApprovalIssue;
        if (page.Record.Status != "pending")
        {
            verdict = T("Needs manual review","\u0628\u062d\u0627\u062c\u0629 \u0645\u0631\u0627\u062c\u0639\u0629");
            reasons = T("This request is no longer pending; review its recorded decision.", "\u0647\u0630\u0627 \u0627\u0644\u0637\u0644\u0628 \u0644\u0645 \u064a\u0639\u062f \u0645\u0639\u0644\u0642\u064b\u0627\u061b \u0631\u0627\u062c\u0639 \u0627\u0644\u0642\u0631\u0627\u0631 \u0627\u0644\u0645\u0633\u062c\u0644.");
        }
        else if (issue is not null && !(page.Record.Kind == "verification" && issue.StartsWith("Valid verification evidence", StringComparison.Ordinal)))
        {
            verdict = T("Does not meet requirements","\u063a\u064a\u0631 \u0645\u0633\u062a\u0648\u0641\u064a");
            var localized = issue
                .Replace("You cannot review your own application.", "\u0644\u0627 \u064a\u0645\u0643\u0646\u0643 \u0645\u0631\u0627\u062c\u0639\u0629 \u0637\u0644\u0628\u0643 \u0627\u0644\u062e\u0627\u0635.")
                .Replace("The applicant account is not active.", "\u062d\u0633\u0627\u0628 \u0645\u0642\u062f\u0645 \u0627\u0644\u0637\u0644\u0628 \u063a\u064a\u0631 \u0646\u0634\u0637.")
                .Replace("A newer application exists. Review the latest request instead.", "\u064a\u0648\u062c\u062f \u0637\u0644\u0628 \u0623\u062d\u062f\u062b\u061b \u0631\u0627\u062c\u0639 \u0627\u0644\u0637\u0644\u0628 \u0627\u0644\u0623\u062d\u062f\u062b.")
                .Replace("The target is missing, no longer pending or does not belong to this applicant. You may decline this request without changing unrelated records.", "\u0627\u0644\u0637\u0644\u0628 \u0644\u0627 \u064a\u0637\u0627\u0628\u0642 \u0639\u0646\u0635\u0631\u064b\u0627 \u0645\u0639\u0644\u0642\u064b\u0627 \u064a\u0645\u0644\u0643\u0647 \u0645\u0642\u062f\u0645\u0647\u060c \u0623\u0648 \u0644\u0645 \u064a\u0639\u062f \u0627\u0644\u0639\u0646\u0635\u0631 \u0645\u0648\u062c\u0648\u062f\u064b\u0627.")
                .Replace("A removal request is pending or this workspace is archived. Review the removal request separately.", "\u064a\u0648\u062c\u062f \u0637\u0644\u0628 \u0625\u0632\u0627\u0644\u0629 \u0645\u0639\u0644\u0642 \u0623\u0648 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0645\u0624\u0631\u0634\u0641\u0629\u061b \u0631\u0627\u062c\u0639 \u0637\u0644\u0628 \u0627\u0644\u0625\u0632\u0627\u0644\u0629 \u0645\u0646\u0641\u0635\u0644\u064b\u0627.")
                .Replace("The owner must finish the workspace setup before approval.", "\u064a\u062c\u0628 \u0625\u0643\u0645\u0627\u0644 \u0625\u0639\u062f\u0627\u062f \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0642\u0628\u0644 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629.")
                .Replace(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.AddressIssue, "\u0639\u0646\u0648\u0627\u0646 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0646\u0627\u0642\u0635.")
                .Replace(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.DescriptionIssue, "\u0648\u0635\u0641 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0646\u0627\u0642\u0635.")
                .Replace(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.PinIssue, "\u064a\u062c\u0628 \u062a\u062d\u062f\u064a\u062f \u0645\u0648\u0642\u0639 \u0635\u0627\u0644\u062d \u0639\u0644\u0649 \u0627\u0644\u062e\u0631\u064a\u0637\u0629.")
                .Replace(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.UnitsIssue, "\u064a\u062c\u0628 \u0625\u0636\u0627\u0641\u0629 \u0645\u0643\u062a\u0628 \u0623\u0648 \u063a\u0631\u0641\u0629 \u0642\u0627\u0628\u0644\u0629 \u0644\u0644\u062d\u062c\u0632.")
                .Replace(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.CoverIssue, "\u0627\u0644\u0635\u0648\u0631\u0629 \u0627\u0644\u0631\u0626\u064a\u0633\u064a\u0629 \u0644\u0644\u0645\u0633\u0627\u062d\u0629 \u0646\u0627\u0642\u0635\u0629.")
                .Replace(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.FloorIssue, "\u0623\u0643\u0645\u0644 \u062a\u0648\u0632\u064a\u0639 \u0627\u0644\u0648\u062d\u062f\u0627\u062a \u0639\u0644\u0649 \u0627\u0644\u0645\u062e\u0637\u0637 \u0627\u0644\u0645\u0631\u0641\u0642 \u0623\u0648 \u0627\u062d\u0630\u0641 \u0627\u0644\u0645\u062e\u0637\u0637 \u0627\u0644\u0627\u062e\u062a\u064a\u0627\u0631\u064a.");
            reasons = T(issue, localized);
        }
        else if (page.Record.Kind != "verification" && !structure)
        {
            verdict = T("Needs manual review","\u0628\u062d\u0627\u062c\u0629 \u0645\u0631\u0627\u062c\u0639\u0629");
            reasons = T("The listing/profile request passes the current approval-page checks, but registration evidence is not sufficient to establish document eligibility. Review its related verification separately where applicable.", "\u0627\u0644\u0637\u0644\u0628 \u064a\u062c\u062a\u0627\u0632 \u0634\u0631\u0648\u0637 \u0635\u0641\u062d\u0629 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629 \u0627\u0644\u062d\u0627\u0644\u064a\u0629\u060c \u0644\u0643\u0646 \u0627\u0644\u0623\u062f\u0644\u0629 \u063a\u064a\u0631 \u0643\u0627\u0641\u064a\u0629 \u0644\u0644\u062a\u062d\u0642\u0642 \u0645\u0646 \u0648\u062b\u0627\u0626\u0642 \u0627\u0644\u062a\u0633\u062c\u064a\u0644. \u0631\u0627\u062c\u0639 \u0637\u0644\u0628 \u0627\u0644\u062a\u062d\u0642\u0642 \u0627\u0644\u0645\u0631\u062a\u0628\u0637 \u0625\u0646 \u0648\u062c\u062f.");
        }
        else if (!page.CanApprove && structure)
        {
            verdict = T("Needs manual review","\u0628\u062d\u0627\u062c\u0629 \u0645\u0631\u0627\u062c\u0639\u0629");
            reasons = T("The current approval page cannot approve the request without reviewing the available verification evidence.", "\u0644\u0627 \u064a\u0645\u0643\u0646 \u062d\u0627\u0644\u064a\u064b\u0627 \u0627\u0639\u062a\u0645\u0627\u062f \u0627\u0644\u0637\u0644\u0628 \u0645\u0646 \u0635\u0641\u062d\u0629 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629 \u062f\u0648\u0646 \u0645\u0631\u0627\u062c\u0639\u0629 \u0623\u062f\u0644\u0629 \u0627\u0644\u062a\u062d\u0642\u0642 \u0627\u0644\u0645\u062a\u0627\u062d\u0629.");
        }

        reply.Cards.Insert(0,new AssistantCard(T("Requirements result","\u0646\u062a\u064a\u062c\u0629 \u0627\u0644\u0634\u0631\u0648\u0637"),reasons,verdict,link));
        reply.Message = verdict + ". " + reasons + " " + reply.Message;
        if (access.Count > 0)
        {
            reply.Cards.Add(new AssistantCard(T("Local text comparison", "مقارنة المحتوى محلياً"),
                T($"{consistent} consistent · {possibleMismatch} possible discrepancies · {uncertain} not established. A text signal is not proof of a genuine document.",
                  $"مطابقة مبدئية: {consistent} · تعارض محتمل: {possibleMismatch} · غير محسوم: {uncertain}. مطابقة النص ليست إثباتاً لصحة المستند."),
                T("Preliminary", "نتيجة مبدئية"), link));
        }
        foreach (var file in access)
        {
            var (detail, value) = file.Content switch
            {
                ContentCheck.Match => (T("The locally extracted PDF text contains category-specific heading and contextual signals consistent with the declared type. Identity, issuer and validity are not verified.", "النص المستخرج محلياً من PDF فيه عنوان وإشارات محتوى منسجمة مع نوع الوثيقة المصرّح عنه. هوية صاحبها والجهة المصدرة والصلاحية غير متحقق منها."), T("Consistent signals", "مطابقة مبدئية")),
                ContentCheck.Different => (T("The local PDF text contains signals of a different evidence category. Possible mismatch; verify manually before any decision.", "النص الداخلي في PDF يحتوي دلالات لنوع وثيقة مختلف. تعارض محتمل؛ راجع الملف قبل اتخاذ أي قرار."), T("Possible mismatch", "تعارض محتمل")),
                ContentCheck.Unsupported => (T("Image file opened locally, but there is no local OCR. Contents need manual review.", "تم فتح الصورة محلياً لكن لا يوجد OCR محلي؛ المحتوى يحتاج مراجعة يدوية."), T("Image · check manually", "صورة · مراجعة يدوية")),
                ContentCheck.Limit => (T("The PDF exceeds the local safety/size/page/text limit. Contents need manual review.", "ملف PDF يتجاوز حدود المعالجة المحلية للحجم أو الصفحات أو النص؛ المحتوى يحتاج مراجعة يدوية."), T("Limit · check manually", "حد المعالجة · يدوي")),
                ContentCheck.Unreadable => (T("The PDF could not be parsed locally (for example, invalid or protected format). Contents need manual review.", "تعذر قراءة PDF محلياً (قد يكون الملف تالفاً أو محمياً). المحتوى يحتاج مراجعة يدوية."), T("Unreadable · manual", "تعذر القراءة · يدوي")),
                ContentCheck.Inconclusive => (T("No sufficiently clear category-specific text signals were found; this may be a scanned PDF or a different document layout. Check it manually.", "لم نجد دلالات نصية كافية لنوع الوثيقة؛ قد يكون الملف ممسوحاً ضوئياً أو بتنسيق مختلف. يحتاج مراجعة يدوية."), T("Inconclusive", "غير محسوم")),
                _ => (T("File unavailable or invalid format/size. Cannot verify its content.", "الملف غير متاح أو نوعه/حجمه غير صالح؛ لا يمكن التحقق من محتواه."), T("Unavailable", "غير متاح"))
            };
            reply.Cards.Add(new AssistantCard(Label(file.Type), detail, value, link));
        }
        reply.Cards.Add(new AssistantCard(T("Final content and eligibility check", "التحقق النهائي من المحتوى والأهلية"),
            T("Local PDF text comparison is advisory only. Review the document itself, name/ownership, issuer, expiration and any applicable details in the protected approval page. Scanned PDFs or images cannot be read automatically. No external OCR or AI receives the document.",
              "مقارنة نص PDF محلية ومبدئية فقط. راجع الوثيقة الأصلية والملكية أو الاسم والجهة المصدرة والصلاحية وأي تفاصيل مطلوبة من صفحة الموافقة المحمية. الصور وملفات PDF الممسوحة ضوئياً تحتاج مراجعة يدوية. لا ترسل الوثائق لأي AI خارجي."),
            T("Manual review", "مراجعة يدوية"), link));
        reply.Message += T(" No approval or rejection has been performed.", " ما وافقت أو رفضت أي طلب.");
        return new AssistantActionResult(reply, new AssistantActionDraft(DraftKind, id.ToString(System.Globalization.CultureInfo.InvariantCulture), false));
    }
}



