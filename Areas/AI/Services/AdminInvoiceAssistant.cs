using System.Globalization;
using System.Text.RegularExpressions;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class AdminInvoiceAssistant
{
    private static readonly Regex Reference = new(@"(?<![A-Za-z0-9])(?:NX-[0-9]{1,10}-[0-9]{1,10}|INVREF-[0-9]{1,10})(?![A-Za-z0-9-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool Matches(string question)
    {
        if (Reference.IsMatch(question)) return true;
        var text = PlatformGuide.Clean(question);
        return Regex.IsMatch(text,
            @"حوال|تحويلات الشرك|مراجع الدفع|مرجع الدفع|مراجع الفواتير|(?:شو|ايش|ماذا).*(?:بده|يحتاج).*متابع|bank transfer|invoice reference|payment reference|company transfer|what needs follow.up",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    internal static async Task<AssistantReply> BuildAsync(AdminFinancialService finance, int actor, string stamp, AssistantRequest request, CancellationToken ct)
    {
        // IDs are parsed only from the latest user question, never from the language model or its output.
        var match = Reference.Match(request.Prompt);
        var target = match.Success ? match.Value.ToUpperInvariant() : null;
        var result = await finance.InvoiceReviewsForAssistantAsync(actor, stamp, target, ct);
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply
        {
            Intent = "admin_invoice_review", Kind = "finance-review",
            Title = T("Company transfer review", "مراجعة حوالات الشركات"),
            Source = T("NEXUS finance records; read only", "سجلات NEXUS المالية؛ قراءة فقط"),
            Actions = [],
        };
        if (target is null)
            reply.Message = result.Count == 0
                ? result.Entries.Count > 0
                    ? T("No company transfers are waiting for review. Here is the latest resolved transfer.",
                        "ما في حوالات شركات بانتظار المراجعة هسا. هاي تفاصيل آخر حوالة انتهت مراجعتها.")
                    : T("No company transfers are waiting for review, and there is no resolved transfer to show yet.",
                        "ما في حوالات شركات بانتظار المراجعة، ولسا ما في حوالة منتهية أعرضها.")
                : T($"{result.Count} company transfers are waiting for review. Here are up to three of the oldest.",
                    $"في {result.Count} حوالة شركات بانتظار المراجعة. هاي أقدم الطلبات، لحد ثلاثة.");
        else
            reply.Message = result.Entries.Count == 0
                ? T("I did not find a manual company transfer for that reference. This does not tell us whether it was paid by another method.",
                    "ما لقيت حوالة شركة يدوية لهذا الرقم. ممكن تكون الفاتورة إلها طريقة دفع ثانية.")
                : T("Here is what the system records show for this transfer.", "هاي نتيجة فحص الحوالة من سجلات النظام.");
        if (result.Entries.Any(r => r.AttemptStatus == "pending"))
            reply.Message += T(" NEXUS cannot independently verify receipt in the bank.", " النظام ما بقدر يتأكد من وصول الحوالة للبنك.");
        foreach (var entry in result.Entries) reply.Cards.Add(Describe(entry, ar) with { Facts = Facts(entry, ar) });
        return reply;
    }

    internal static IReadOnlyList<AssistantFact> Facts(AdminInvoiceReviewEntry entry, bool ar)
    {
        string T(string en, string arabic) => ar ? arabic : en;
        string Money(decimal amount, string currency) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " " + currency;
        return
        [
            new(T("Invoice total", "إجمالي الفاتورة"), Money(entry.Checks.Total,entry.Checks.Currency)),
            new(T("Recorded amount", "المبلغ المسجّل"), Money(entry.Amount,entry.Currency)),
            new(T("Payment reference", "مرجع الحوالة"), !entry.Checks.HasReference ? T("Missing", "مش موجود") :
                entry.Checks.ReferenceReused ? T("Repeated", "مكرّر") : T("Recorded", "مسجّل")),
            new(T("Payment type", "طريقة الدفع"), entry.Checks.IsSimulated ? T("Demo transfer", "حوالة تجريبية") : T("Manual transfer", "حوالة يدوية"))
        ];
    }

    internal static AssistantCard Describe(AdminInvoiceReviewEntry entry, bool ar)
    {
        string T(string en, string arabic) => ar ? arabic : en;
        string Money(decimal amount, string currency) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " " + currency;
        var c = entry.Checks;
        var pending = entry.AttemptStatus == "pending";
        var settled = entry.AttemptStatus == "succeeded" && c.Status == "paid";
        var amountsMatch = entry.Amount == c.Total && entry.Currency == c.Currency;
        var discrepancy = Money(entry.Amount, entry.Currency) + " / " + Money(c.Total, c.Currency);
        var checks = new List<string>();
        if (c.IsSimulated)
            checks.Add(T("Demo transfer. No real bank payment was made by this test.", "حوالة تجريبية. الاختبار ما حوّل مصاري حقيقية."));
        checks.Add(amountsMatch
            ? T("Amount matches the invoice: ", "المبلغ مطابق للفاتورة: ") + Money(c.Total, c.Currency)
            : T("Amount or currency differs (submitted / invoice): ", "في اختلاف بالمبلغ أو العملة (المسجّل / الفاتورة): ") + discrepancy);
        if (!c.LinesMatch) checks.Add(T("Invoice line totals do not reconcile.", "مجموع بنود الفاتورة مش مطابق لإجماليها."));
        if (pending)
        {
            if (c.PriorSuccess) checks.Add(T("A successful payment already exists for this invoice.", "في دفعة ناجحة مسجّلة من قبل لنفس الفاتورة."));
            else if (!c.ReferenceReused && c.HasReference) checks.Add(T("No earlier successful payment for this invoice or matching active manual reference was found.", "ما في دفعة ناجحة سابقة لنفس الفاتورة، ولا مرجع يدوي مطابق ضمن الطلبات المفتوحة أو المدفوعة."));
            if (!c.HasReference) checks.Add(T("No transfer reference is recorded.", "رقم مرجع الحوالة مش مسجّل."));
            if (c.ReferenceReused) checks.Add(T("The same reference appears on another pending or successful transfer. Compare the records before deciding.", "نفس المرجع موجود بطلب ثاني مفتوح أو مدفوع. قارني السجلّين قبل القرار."));
            var passing = entry.CanApprove && amountsMatch && c.LinesMatch && c.HasReference && !c.ReferenceReused && !c.PriorSuccess;
            if (!passing && entry.Issue is not null && !c.PriorSuccess && amountsMatch && c.LinesMatch && c.HasReference)
                checks.Add(LocalIssue(entry.Issue, ar));
            checks.Add(passing
                ? c.IsSimulated ? T("Next: open the review to check the test reference. No money will move.", "الخطوة الجاية: افتحي المراجعة وتأكدي من المرجع التجريبي. ما رح تتحوّل مصاري.")
                    : T("Next: compare the transfer with the bank statement before making a decision.", "الخطوة الجاية: تأكدي من وصول الحوالة بكشف البنك قبل أي موافقة.")
                : T("Next: open the record and reconcile the discrepancy before approving.", "الخطوة الجاية: افتحي السجل وعالجي سبب الاختلاف قبل الموافقة."));
            return new(c.Number, string.Join("\n", checks),
                passing ? T("Matches in NEXUS", "مطابقة داخل النظام") : T("Needs reconciliation", "بدها تدقيق"),
                new(T("Review in Financials", "راجع السجل في المالية"), "/Admin/Financials/Details/" + entry.Id + "?kind=invoices"));
        }
        checks.Add(settled
            ? T("NEXUS has already recorded this payment. No further approval is needed.", "النظام مسجّل الدفعة كمدفوعة. ما بدها موافقة ثانية.")
            : T("This reference is no longer awaiting review. Open the decision record for its status.", "هذا المرجع مش بانتظار المراجعة. افتحي السجل لتشوفي حالة القرار."));
        return new(c.Number, string.Join("\n", checks), settled ? T("Recorded as paid", "مسجّلة كمدفوعة") : T("Not awaiting review", "مش بانتظار مراجعة"),
            new(T("View record (optional)", "عرض السجل (اختياري)"), "/Admin/Financials/Details/" + entry.Id + "?kind=invoices"));
    }

    private static string LocalIssue(string issue, bool ar) => !ar ? issue : issue switch
    {
        "A workspace reservation changed, expired or is no longer eligible for this invoice. Reconcile it before settlement." => "حجز المساحة تغيّر أو انتهت مهلته. راجعي الحجز قبل التسوية.",
        "An expert session changed, expired or is no longer eligible for this invoice. Reconcile it before settlement." => "جلسة الخبير تغيّرت أو انتهت مهلتها. راجعي تفاصيل الجلسة قبل التسوية.",
        "The recipient account is inactive. Review its status before approving a financial change." => "الحساب المرتبط بالعملية مش نشط.",
        "The submitter is not an active representative of this approved company." => "الحساب اللي قدّم الحوالة مش ممثل نشط للشركة المعتمدة.",
        "You cannot approve or decline your own financial request." => "ما بصير تراجعي طلب مالي قدّمتيه من نفس الحساب.",
        "The reference amount, currency or invoice lines do not match the payable invoice." => "الفاتورة مش بوضع يسمح بالدفع الحالي. راجعي حالة الفاتورة.",
        _ => "فحص المالية كشف شرط غير مستوفى. السبب الكامل ظاهر في صفحة مراجعة السجل."
    };
}
