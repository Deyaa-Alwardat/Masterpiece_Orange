using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class AdminCompanyBookingAssistant
{
    private static readonly Regex Reference = new(@"(?<![A-Za-z0-9])B(?:K)?\s*-\s*([0-9]{1,10})(?![A-Za-z0-9-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool Matches(string question)
    {
        if (Reference.IsMatch(question)) return true;
        var text = PlatformGuide.Clean(question);
        return Regex.IsMatch(text, @"(?:حجز|حجوزات|حجوز).{0,24}(?:الشرك|شركة|شركه)|(?:الشرك|شركة|شركه).{0,24}(?:حجز|حجوز)|company (?:workspace )?(?:booking|reservation)|(?:booking|reservation).{0,20}company",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    internal sealed record BookingTrace(int Id, string Space, string Company, DateOnly Date, decimal Total,
        string Status, string Payment, DateTime? ReviewBy, DateTime? PayBy, string? Invoice,
        string? InvoiceStatus, bool PendingReference, bool PendingProvider, bool SuccessfulPayment)
    {
        internal bool IsCompany { get; init; } = true;
        internal bool IsSession { get; init; }
    }

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db, User account, AssistantRequest request, CancellationToken ct)
    {
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply
        {
            Intent = "admin_company_booking", Kind = "finance-review",
            Title = T("Company booking status", "وين وصل حجز الشركة؟"),
            Source = T("NEXUS booking and invoice records", "سجلات الحجوزات والفواتير في NEXUS")
        };
        var bookings = from b in db.Bookings.AsNoTracking()
                       join space in db.Spaces.AsNoTracking() on b.SpaceId equals space.Id
                       join company in db.Companies.AsNoTracking() on b.CompanyId equals company.Id
                       where b.Payer == "company"
                       select new { Booking = b, Space = space.Name, Company = company.Name };
        var match = Reference.Match(request.Prompt);
        int? id = null;
        if (match.Success)
        {
            if (!int.TryParse(match.Groups[1].Value, out var parsed) || parsed <= 0)
            {
                reply.Message = T("Use a company booking number like B-2.", "اكتبي رقم حجز شركة مثل B-2.");
                return reply;
            }
            id = parsed;
            bookings = bookings.Where(row => row.Booking.Id == parsed);
        }

        var now = DateTime.UtcNow;
        var baseRows = id.HasValue
            ? await bookings.Take(1).ToListAsync(ct)
            : await bookings.Where(row => row.Booking.Status == "pending" || row.Booking.Status == "approved")
                .OrderBy(row => row.Booking.PayBy ?? row.Booking.ReviewBy ?? DateTime.MaxValue)
                .ThenBy(row => row.Booking.Id).Take(3).ToListAsync(ct);
        var latest = !id.HasValue && baseRows.Count == 0;
        if (latest)
            baseRows = await bookings.OrderByDescending(row => row.Booking.CreatedAt).ThenByDescending(row => row.Booking.Id).Take(1).ToListAsync(ct);
        if (baseRows.Count == 0)
        {
            reply.Message = id.HasValue
                ? T("I did not find a company booking with that number. This check covers company workspace bookings only.",
                    "ما لقيت حجز شركة بهالرقم. هالفحص خاص بحجوزات مساحات الشركات.")
                : T("There are no company workspace bookings to review yet.", "لسا ما في حجوزات مساحات للشركات أراجعها.");
            return reply;
        }

        reply.Message = latest
            ? T("No company workspace bookings are waiting for approval or payment. Here is the latest one.",
                "ما في حجز شركة حالته انتظار الموافقة أو الدفع. هاي حالة آخر حجز.")
            : id.HasValue ? T("Here is the current stage and next step for this booking.", "هاي المرحلة الحالية للحجز وشو الخطوة اللي بعدها.")
            : T("Here is where the first company bookings awaiting approval or payment stand.", "هاي حالة أول حجوزات الشركات اللي لسا بمرحلة الموافقة أو الدفع.");

        foreach (var row in baseRows)
        {
            var b = row.Booking;
            var invoice = await (from line in db.CompanyInvoiceLines.AsNoTracking()
                                 join i in db.CompanyInvoices.AsNoTracking() on line.InvoiceId equals i.Id
                                 where line.BookingId == b.Id && i.CompanyId == b.CompanyId && i.Status != "cancelled"
                                 orderby i.Status == "paid" descending, i.Id descending
                                 select new { i.Id, i.InvoiceNumber, i.Status }).FirstOrDefaultAsync(ct);
            var attempts = invoice is null ? [] : await db.PaymentAttempts.AsNoTracking()
                .Where(p => p.InvoiceId == invoice.Id)
                .Select(p => new { p.Provider, p.Status }).Distinct().ToListAsync(ct);
            var trace = new BookingTrace(b.Id, row.Space, row.Company, b.BookingDate, b.TotalFee, b.Status, b.PaymentStatus, b.ReviewBy, b.PayBy,
                invoice?.InvoiceNumber, invoice?.Status,
                attempts.Any(a => a.Provider == "bank_transfer" && a.Status == "pending"),
                attempts.Any(a => a.Provider != "bank_transfer" && a.Status == "pending"),
                attempts.Any(a => a.Status == "succeeded"));
            reply.Cards.Add(Describe(trace, ar, now));
        }
        return reply;
    }

    internal static AssistantCard Describe(BookingTrace b, bool ar, DateTime now)
    {
        string T(string en, string arabic) => ar ? arabic : en;
        var confirmed = b.Status is "confirmed" or "completed";
        var paid = b.Payment == "paid";
        string status, detail;
        DateTime? visibleDeadline = null;
        if (b.Status is "cancelled" or "declined" or "expired" || b.Payment == "refunded")
        {
            status = b.Status == "expired" ? T("Expired", "انتهت المهلة") : b.Payment == "refunded" ? T("Refunded", "المبلغ مسترد") : T("Closed", "الحجز مغلق");
            detail = T("This booking is no longer awaiting confirmation. Review the original record if you need to explain or reconcile it.",
                "هالحجز مش بانتظار التأكيد. راجعي سجله إذا بدك تعرفي سبب الإغلاق أو تتابعي الاسترداد.");
        }
        else if (confirmed && paid)
        {
            status = b.Status == "completed" ? T("Paid and completed", "مدفوع ومكتمل") : T("Paid and confirmed", "مدفوع ومؤكّد");
            detail = b.Invoice is not null && b.InvoiceStatus != "paid"
                ? T("The booking is recorded as paid and confirmed, but its linked invoice is not marked paid. Reconcile the records before making another payment.",
                    "الحجز مسجّل مدفوع ومؤكّد، بس الفاتورة المرتبطة مش مسجّلة مدفوعة. طابقي السجلّين قبل أي دفعة ثانية.")
                : T("The system has already recorded payment and confirmation. No further approval or payment is needed.",
                    "الحجز مدفوع ومؤكّد بالنظام. ما ضل عليه موافقة ولا دفعة ثانية.");
        }
        else if (paid || b.InvoiceStatus == "paid" || b.SuccessfulPayment || confirmed)
        {
            status = T("Records need reconciliation", "السجلات بدها مطابقة");
            detail = T("The booking, invoice or payment status do not agree. Check the saved records before asking the company to pay again.",
                "حالة الحجز والفاتورة أو الدفع مش متطابقة. راجعي السجلّات قبل ما تطلبي من الشركة تدفع مرة ثانية.");
        }
        else if (b.Status is "pending" or "requested")
        {
            visibleDeadline = b.ReviewBy;
            var expired = b.ReviewBy.HasValue && b.ReviewBy.Value <= now;
            status = expired ? T("Approval window ended", "مهلة الموافقة انتهت") : T("Waiting for booking approval", "بانتظار موافقة الحجز");
            detail = expired ? T("The review deadline has passed. Check the booking before asking the company to request a new slot.",
                "مهلة المراجعة مرقت. تأكدي من حالة الحجز قبل ما تطلبي من الشركة تحجز موعد جديد.")
                : T("The booking request still needs approval. Payment comes after approval; do not ask for payment yet.",
                    "طلب الحجز لسا بده موافقة. الدفع بييجي بعدها، فهسا ما تطلبي من الشركة تدفع.");
        }
        else if (b.Status == "approved")
        {
            visibleDeadline = b.PayBy;
            if (b.PayBy.HasValue && b.PayBy.Value <= now)
            {
                status = T("Payment deadline passed", "مهلة الدفع انتهت");
                detail = T("The payment deadline has passed. Reopen the record and check eligibility before requesting payment.",
                    "مهلة الدفع مرقت. تأكدي من حالة الحجز قبل ما تطلبي أي دفعة.");
            }
            else if (b.IsCompany && (b.Invoice is null || b.InvoiceStatus is not ("issued" or "overdue")))
            {
                status = T("Invoice not ready", "الفاتورة مش جاهزة");
                detail = T("The booking was approved, but there is no payable linked invoice. Check invoicing before asking the company to pay.",
                    "الحجز أخذ الموافقة، بس ما في فاتورة مرتبطة قابلة للدفع. راجعي الفاتورة قبل ما تطلبي الدفع.");
            }
            else if (b.PendingReference)
            {
                status = T("Transfer reference awaiting review", "الحوالة بانتظار مراجعة الأدمن");
                detail = T("The company submitted a transfer reference. Check it against the invoice and confirm bank receipt separately. Do not ask for another payment.",
                    "الشركة قدّمت مرجع حوالة. طابقيه مع الفاتورة وتأكدي من وصول الحوالة بشكل منفصل. ما في داعي تطلبي دفعة ثانية.");
            }
            else if (b.PendingProvider)
            {
                status = T("Checkout started, payment not confirmed", "بدأ الدفع ولسا مش مؤكّد");
                detail = T("A payment attempt is open, but no successful result is recorded. Check that attempt before asking the company to retry.",
                    "في محاولة دفع مفتوحة، بس ما تسجّل نجاحها. راجعيها قبل ما تطلبي من الشركة تعيد الدفع.");
            }
            else
            {
                status = b.IsCompany ? T("Waiting for company payment", "بانتظار دفع الشركة") : T("Waiting for customer payment", "بانتظار دفع اليوزر");
                detail = !b.IsCompany ? T("Approved, but the member payment is not recorded yet.", "أخذ الموافقة، بس اليوزر لسا ما دفع حسب النظام.")
                    : T("The booking was approved and the invoice is available. NEXUS has not recorded a successful payment or a transfer reference waiting for review.",
                    "الحجز أخذ الموافقة والفاتورة جاهزة. الشركة لسا ما إلها دفعة ناجحة أو حوالة بانتظار المراجعة بالنظام.");
            }
        }
        else
        {
            status = T("Status needs review", "الحالة بدها مراجعة");
            detail = T("The current records do not identify a clear next step. Check the booking before requesting any payment.",
                "السجلات الحالية ما بتبيّن خطوة واضحة. افتحي الحجز قبل ما تطلبي أي دفعة.");
        }
        var facts = new List<AssistantFact>
        {
            new(T("Booking type", "نوع الحجز"), b.IsSession ? T("Expert session", "جلسة خبير") : b.IsCompany ? T("Company booking", "حجز شركة") : T("Member booking", "حجز يوزر")),
            new(b.IsSession ? T("Expert", "الخبير") : T("Workspace", "المساحة"), b.Space),
            new(T("Visit / session date", "الموعد"), b.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new(T("Booking total", "إجمالي الحجز"), b.Total.ToString("0.00", CultureInfo.InvariantCulture) + " JOD")
        };
        if (b.IsCompany && !string.IsNullOrWhiteSpace(b.Company)) facts.Add(new(T("Company", "الشركة"), b.Company));
        if (b.Invoice is not null) facts.Add(new(T("Invoice", "الفاتورة"), b.Invoice));
        if (visibleDeadline is { } when)
            facts.Add(new(T("Deadline · Amman", "المهلة · توقيت عمّان"), TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(when, DateTimeKind.Utc), BookingTime.Jordan).ToString("dd MMM HH:mm", CultureInfo.InvariantCulture)));
        return new((b.IsSession ? "EX-" : "B-") + b.Id, detail, status,
            new(T("View booking (optional)", "عرض الحجز (اختياري)"), "/Admin/Management/Details/" + b.Id + (b.IsSession ? "?kind=sessions" : "?kind=bookings")))
        { Facts = facts };
    }
}
