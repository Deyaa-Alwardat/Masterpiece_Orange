using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Only the standard, guarded owner decision workflow performs writes. The protected review binds
// the owner, stamp, row version, exact booking, decision and amount; the action router separately
// enforces a short-lived, single-use explicit confirmation.
internal static class OwnerReservationAction
{
    private const string Kind = "owner_booking_decision";
    private const string RefPattern = @"(?<![\p{L}\d])bk?\s*[-#–—]\s*(?<id>\d{1,10})(?![\p{L}\d])";
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string ApproveWords = @"(?:approve|accept|وافق(?:لي)?|اوافق|توافق(?:لي)?|اقبل|تقبل(?:لي)?|اعتمد|اعتمده)";
    private const string DeclineWords = @"(?:decline|reject|ارفض(?:لي)?|ترفض(?:لي)?|رفض)";
    private sealed record Selection(string Action);
    private sealed record Review(int Id, string Action, string ReviewToken);

    private static string Clean(string text)
    {
        var q = PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('ة', 'ه').Replace('ى', 'ي');
        q = Regex.Replace(q, @"[\u0660-\u0669\u06f0-\u06f9]",
            m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
        return Regex.Replace(q, @"^(?:(?:please|لو سمحت|من فضلك)\s+)+", "", Options);
    }
    private static bool Has(string q, string pattern) => Regex.IsMatch(q, pattern, Options);
    private static bool IsBooking(string q) =>
        Has(q, @"\b(?:bookings?|reservations?|requests?)\b|حجز|حجوزات|طلب|طلبات|"+RefPattern);
    private static bool IsDecisionCommand(string q) =>
        IsBooking(q) && !Has(q, @"(?:^|\s)(?:not|never|if|unless|how|لا|مش|اذا|لو|كيف|شو|ليش|هل)(?:\s|$)|don't|do not")
        && Has(q, @"^(?:(?:i want to|i need to|can you|could you|would you|بدي|اريد|ممكن|ابي)\s+)?(?:" + ApproveWords + "|" + DeclineWords + @")(?:\s|$)");
    private static string? Decision(string q)
    {
        bool approve = Has(q, @"(?<!\p{L})" + ApproveWords + @"(?!\p{L})");
        bool decline = Has(q, @"(?<!\p{L})" + DeclineWords + @"(?!\p{L})");
        return approve == decline ? null : approve ? "approve" : "decline";
    }
    private static bool PendingList(string q) =>
        IsBooking(q) && !IsDecisionCommand(q)
        && !Has(q, @"^(?:كيف|طريقه|اشرح|how|explain)(?:\s|$)|فاتوره|فواتير|دفع|refund|invoice|payment|desk service|خدمه")
        && Has(q, @"\bpending\b|awaiting approval|need(?:s|ing)? approval|بانتظار|بالانتظار|قيد المراجعه|معلق|بدها موافقه|بحاجه لموافقه|تحتاج موافقه|طلبات الحجز|booking requests");
    internal static bool Matches(string prompt)
    {
        var q = Clean(prompt);
        return IsDecisionCommand(q) || PendingList(q);
    }
    private static int[] References(string q) => Regex.Matches(q, RefPattern, Options)
        .Select(m => int.TryParse(m.Groups["id"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0)
        .Where(id => id > 0).Distinct().ToArray();
    private static bool ReferenceOnly(string q) => Has(q, @"^\s*" + RefPattern + @"\s*[.،!؟?]?\s*$");

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        if (account.Role != "owner") return null;
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var q = Clean(request.Prompt);
        var prior = draft?.Kind == Kind ? draft : null;
        var isDecision = IsDecisionCommand(q);
        var isList = PendingList(q);
        if (!confirmed && !isDecision && !isList && !(prior is { Ready: false } && ReferenceOnly(q))) return null;
        if (confirmed && prior is not { Ready: true }) return null;

        var pages = services.GetRequiredService<OwnerBookingsService>();
        var db = services.GetRequiredService<NexusDbContext>();
        AssistantReply Reply(string message, string type = "clarification") =>
            new() { Intent = Kind, Language = request.Language, Kind = type, Message = message,
                Source = T("NEXUS workspace reservations", "سجلات حجوزات المساحات في NEXUS") };
        AssistantLink Details(int id) => new(T("View reservation", "عرض الحجز"), $"/Owners/Bookings/Details/{id}?kind=booking");
        AssistantLink Queue() => new(T("Pending booking requests", "طلبات الحجز المعلقة"), "/Owners/Bookings?status=pending");
        string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
        string Time(OwnerReservation b) => b.Duration == "daily"
            ? T("Full day", "يوم كامل")
            : $"{b.Start:HH:mm}–{b.End:HH:mm}";

        async Task<AssistantActionResult> ShowQueue(string? action)
        {
            var list = await pages.ListAsync(account.Id, new OwnerBookingsQuery { Tab = "bookings", Status = "pending" }, ct);
            var candidates=list.Bookings.ToList();
            for(int page=2;page<=Math.Min(list.Pages,10);page++)
                candidates.AddRange((await pages.ListAsync(account.Id,new OwnerBookingsQuery{Tab="bookings",Status="pending",Page=page},ct)).Bookings);
            var eligible=action is null?candidates:candidates.Where(b=>b.Allows(action)).ToList();
            if(eligible.Count==0)
            {
                var empty=Reply(action is null?T("You have no pending booking requests.","ما عندك طلبات حجز بانتظار موافقتك حالياً."):
                    T("There are no eligible requests for this decision right now.","ما في طلبات حجز قابلة لهالقرار حالياً."));
                empty.Suggestions.Add(T("Show today's bookings","شو حجوزاتي اليوم؟"));
                empty.Suggestions.Add(T("Show eligible company events","شو فعاليات الشركات اللي بقدر أقدم عليها؟"));
                return new(empty);
            }
            var reply=Reply(action is null?T($"{list.Count} booking requests are recorded as pending. Here are the latest ones.",$"عندك {list.Count} طلب حجز مسجل كمعلق. هاي أحدث الطلبات."):
                T("Choose an eligible reservation from the list below. Nothing will change until you confirm.","اختار طلب الحجز من القائمة. ما رح يتغيّر إشي قبل تأكيدك."));
            foreach(var candidate in eligible.Take(8))
            {
                var eligibility=candidate.Allows("approve")||candidate.Allows("decline")?T("Pending decision","بانتظار القرار"):T("Review unavailable","المراجعة غير متاحة");
                reply.Cards.Add(new(candidate.Reference,$"{candidate.Space} · {candidate.Date:dd/MM/yyyy} · {Time(candidate)} · {eligibility}",Money(candidate.Total),Details(candidate.Id)));
            }
            if(action is not null)
            {
                reply.InputKind="select";
                reply.InputOptions=eligible.Select(b=>new AssistantFact($"{b.Reference} · {b.Space} · {b.Date:dd/MM/yyyy} · {Time(b)}",b.Reference)).ToList();
            }else{
                if(candidates.Any(b=>b.Allows("approve")))reply.Suggestions.Add(T("Approve a booking","بدي أوافق على حجز"));
                if(candidates.Any(b=>b.Allows("decline")))reply.Suggestions.Add(T("Decline a booking","بدي أرفض حجز"));
            }
            reply.Actions.Add(Queue());
            return new(reply,action is null?null:new AssistantActionDraft(Kind,JsonSerializer.Serialize(new Selection(action)),Ready:false));
        }

        if (!confirmed)
        {
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == account.Id && u.Status == "active" &&
                u.SecurityStamp == stamp && u.Role == "owner", ct)) throw new UnauthorizedAccessException();
            if (isList) return await ShowQueue(null);

            var action = isDecision ? Decision(q) : null;
            if (!isDecision && prior is { Ready: false })
            {
                try { action = JsonSerializer.Deserialize<Selection>(prior.Payload)?.Action; }
                catch (JsonException) { action = null; }
            }
            if (action is not ("approve" or "decline"))
            {
                var unclear = Reply(T("Choose one decision and one booking reference, for example Approve booking B-12 or Decline booking B-12.",
                    "حدد قرار واحد ورقم حجز واحد، مثلاً وافق على الحجز B-12 أو ارفض الحجز B-12."));
                unclear.Actions.Add(Queue());
                return new(unclear);
            }
            var refs = References(q);
            if (refs.Length != 1) return await ShowQueue(action);

            var id = refs[0];
            var page = await pages.DetailsAsync(account.Id, stamp, id, "booking", action, ct);
            if (page?.Booking is not { } booking)
            {
                var missing = Reply(T("I cannot find that reservation in your own workspace account. Nothing was changed.",
                    "ما لقيت الحجز هذا في حساب مساحاتك. ما تغير إشي."));
                missing.Actions.Add(Queue());
                return new(missing);
            }
            if (!booking.Allows(action) || string.IsNullOrEmpty(page.ReviewToken) || !string.IsNullOrEmpty(page.ActionError))
            {
                var unavailable = Reply(T($"{booking.Reference} is not currently eligible for this decision. Review the latest reservation details. Nothing was changed.",
                    $"الحجز {booking.Reference} غير قابل لتنفيذ هذا القرار حالياً. راجع أحدث تفاصيله. ما تغير إشي."));
                unavailable.Actions.Add(Details(id));
                return new(unavailable);
            }

            var consequences = action == "approve"
                ? booking.CompanyBooking
                    ? T($"The request will be approved and a company invoice for {Money(booking.Total)} will be issued. No payment is collected now; the customer receives an in-app notification.",
                        $"رح تتم الموافقة على الطلب وإصدار فاتورة للشركة بقيمة {Money(booking.Total)}. ما رح يتم تحصيل المبلغ الآن، والعميل رح يصله إشعار داخل الموقع.")
                    : T($"The request will be approved and the guest can then pay {Money(booking.Total)} before the payment deadline. No payment is collected now; the guest receives an in-app notification.",
                        $"رح تتم الموافقة ويقدر العميل بعدها يدفع {Money(booking.Total)} قبل مهلة الدفع. ما رح يتم تحصيل المبلغ الآن، والعميل رح يصله إشعار داخل الموقع.")
                : T($"The unpaid request for {Money(booking.Total)} will be declined and recorded as cancelled. The customer receives an in-app notification; there is no paid amount to refund.",
                    $"رح ينرفض الطلب غير المدفوع بقيمة {Money(booking.Total)} ويتسجل كملغي. العميل رح يصله إشعار داخل الموقع؛ ما في مبلغ مدفوع للاسترداد.");
            var decisionLabel = action == "approve" ? T("Approve", "الموافقة على") : T("Decline", "رفض");
            var review = Reply(T($"Review: {decisionLabel} {booking.Reference}, {booking.Space}, {booking.Date:dd/MM/yyyy} · {Time(booking)} (Amman). {consequences} Confirm only if you want this decision. The review expires in five minutes. Nothing has changed yet.",
                $"راجع القرار: {decisionLabel} {booking.Reference}، {booking.Space}، {booking.Date:dd/MM/yyyy} · {Time(booking)} (عمّان). {consequences} أكد فقط إذا بدك تنفيذ القرار. المراجعة صالحة لخمس دقائق. ما تغير الحجز بعد."),
                "action-preview");
            review.Actions.Add(Details(id));
            review.Suggestions.Add(T("Confirm", "تأكيد"));
            return new(review, new AssistantActionDraft(Kind, JsonSerializer.Serialize(new Review(id, action, page.ReviewToken))));
        }

        Review? saved;
        try { saved = JsonSerializer.Deserialize<Review>(prior!.Payload); }
        catch (JsonException) { saved = null; }
        if (saved is null || saved.Id < 1 || saved.Action is not ("approve" or "decline") || string.IsNullOrEmpty(saved.ReviewToken))
            return new(Reply(T("The review could not be verified. Start again with the booking reference.",
                "ما قدرت أتحقق من المراجعة. ابدأ من جديد برقم الحجز.")));

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={account.Id}", ct);
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == account.Id && u.Status == "active" &&
                u.SecurityStamp == stamp && u.Role == "owner", ct)) throw new UnauthorizedAccessException();
            // The protected review was issued only for this owner's exact reservation. Take the
            // same target lock inside the transaction before rechecking ownership and status.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT b.id FROM dbo.bookings b WITH (UPDLOCK,HOLDLOCK) INNER JOIN dbo.spaces s ON s.id=b.space_id WHERE b.id={saved.Id} AND s.owner_id={account.Id}", ct);
            var current = await pages.DetailsAsync(account.Id, stamp, saved.Id, "booking", null, ct);
            if (current?.Booking is not { } before || !before.Allows(saved.Action)) throw new DbUpdateConcurrencyException();

            // Existing owner MVC action signs/checks the protected review and passes expected actor stamp/row version
            // into the standard booking workflow, which participates in the outstanding transaction.
            await pages.ConfirmAsync(account.Id, stamp, new ConfirmOwnerBooking
            {
                Kind = "booking", Id = saved.Id, Action = saved.Action, ReviewToken = saved.ReviewToken
            }, ct);
            var recorded = await pages.DetailsAsync(account.Id, stamp, saved.Id, "booking", null, ct);
            var approve = saved.Action == "approve";
            var expectedPayment = approve && before.CompanyBooking ? "invoiced" : "unpaid";
            if (recorded?.Booking is not { } after || after.Status != (approve ? "approved" : "cancelled") ||
                after.Payment != expectedPayment || after.Total != before.Total || after.CompanyBooking != before.CompanyBooking)
                throw new DbUpdateConcurrencyException();

            string? invoiceNumber = null;
            if (approve && after.CompanyBooking)
            {
                // Approval of an unpaid company reservation must have created the invoice and matching
                // line in this same transaction. Verify it rather than inferring success from the message.
                var invoiceNumbers = await (from b in db.Bookings.AsNoTracking()
                    join l in db.CompanyInvoiceLines.AsNoTracking() on (int?)b.Id equals l.BookingId
                    join i in db.CompanyInvoices.AsNoTracking() on l.InvoiceId equals i.Id
                    where b.Id == saved.Id && b.CompanyId == i.CompanyId && i.Status == "issued"
                        && i.Total == after.Total && l.Amount == after.Total && i.Currency == "JOD"
                    select i.InvoiceNumber).ToListAsync(ct);
                if (invoiceNumbers.Count != 1 || string.IsNullOrWhiteSpace(invoiceNumbers[0])) throw new DbUpdateConcurrencyException();
                invoiceNumber = invoiceNumbers[0];
            }
            var notification = approve ? "approved" : "declined";
            if (!await db.Notifications.AsNoTracking().AnyAsync(n => n.BookingId == saved.Id && n.Type == notification, ct))
                throw new DbUpdateConcurrencyException();

            var message = approve
                ? after.CompanyBooking
                    ? T($"Reservation {after.Reference} approved. Invoice {invoiceNumber} for {Money(after.Total)} is recorded as issued; the company has not paid it yet. The in-app customer notification was recorded.",
                        $"تمت الموافقة على الحجز {after.Reference}. الفاتورة {invoiceNumber} بقيمة {Money(after.Total)} مسجلة كمصدرة، ولسه ما دفعتها الشركة. تسجل إشعار للعميل داخل الموقع.")
                    : T($"Reservation {after.Reference} approved. Payment remains unpaid; the guest can pay the recorded {Money(after.Total)}. The in-app customer notification was recorded.",
                        $"تمت الموافقة على الحجز {after.Reference}. الحجز ما زال غير مدفوع، ويقدر العميل يدفع {Money(after.Total)}. تسجل إشعار للعميل داخل الموقع.")
                : T($"Reservation {after.Reference} declined. Its recorded status is cancelled, payment remains unpaid. The in-app customer notification was recorded.",
                    $"تم رفض الحجز {after.Reference}. حالته المسجلة ملغي، والدفع ما زال غير مدفوع. تسجل إشعار للعميل داخل الموقع.");
            var reply = Reply(message, "action-result");
            reply.Actions.Add(Details(saved.Id));
            await transaction.CommitAsync(ct);
            return new(reply);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException or BookingRuleException or KeyNotFoundException)
        {
            var reply = Reply(T("The decision could not be confirmed. The reservation or review may have changed. Check the latest details before trying again.",
                "ما قدرت أؤكد القرار. ممكن يكون الحجز أو المراجعة تغير. راجع أحدث التفاصيل قبل إعادة المحاولة."));
            reply.Actions.Add(Details(saved.Id));
            return new(reply);
        }
    }
}
