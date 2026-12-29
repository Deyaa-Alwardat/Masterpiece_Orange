using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// No model-generated action or price enters this workflow. The signed booking review binds the
// selected personal reservation, actor, row version, amount, penalty, and a five-minute expiry.
internal static class MemberCancellationAction
{
    private const string Kind = "member_cancel";
    private const string ReferencePattern = @"(?<![\p{L}\d])(?<kind>bk?|s)\s*[-#–—]\s*(?<id>\d{1,10})(?![\p{L}\d])";
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private sealed record Reference(int Id, string Kind)
    {
        public string Label => (Kind == "spaces" ? "B-" : "S-") + Id;
    }

    private sealed record CancellationReview(int Id, string Kind, string ReviewToken);

    private static string Clean(string text)
    {
        var q = PlatformGuide.Clean(text).Replace('ة', 'ه').Replace('ى', 'ي');
        return Regex.Replace(q, @"[\u0660-\u0669\u06f0-\u06f9]",
            m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
    }

    private static bool Has(string q, string pattern) => Regex.IsMatch(q, pattern, Options);

    internal static bool Matches(string prompt)
    {
        var q = Clean(prompt);
        q = Regex.Replace(q, @"^(?:(?:please|لو سمحت|من فضلك)\s+)+", "", Options);
        // A command, not a question about the cancellation policy or a hypothetical/negative instruction.
        if (Has(q, @"(?:^|\s)(?:not|never|if|unless|how|لا|مش|اذا|لو|كيف|شو|ليش|هل)(?:\s|$)|don't|do not|الغاء\??$"))
            return false;
        var command = Has(q, @"^(?:(?:i want to|i need to|can you|could you|would you)\s+)?cancel\b|^(?:(?:بدي|اريد|ممكن|ابي)\s+)?(?:الغ|الغي(?:لي)?|تلغي(?:لي)?|الغاء|كنسل(?:لي)?|تكنسل(?:لي)?|اعمل(?:لي)?\s+الغاء)(?:\s|$)");
        return command && (Has(q, @"^(?:الغي(?:لي)?|الغ|كنسل(?:لي)?|cancel)\s*[.؟!?]*$") || Has(q, ReferencePattern) ||
            Has(q, @"\b(?:booking|reservation|session|consultation)\b|حجز|جلسه|استشاره|موعد"));
    }

    private static Reference[] References(string prompt) => Regex.Matches(Clean(prompt), ReferencePattern, Options)
        .Select(m => int.TryParse(m.Groups["id"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? new Reference(id, m.Groups["kind"].Value.StartsWith("s", StringComparison.OrdinalIgnoreCase) ? "sessions" : "spaces")
            : null)
        .OfType<Reference>().Distinct().ToArray();

    private static bool ReferenceOnly(string prompt) =>
        Has(Clean(prompt), @"^\s*" + ReferencePattern + @"\s*[.،!؟?]?\s*$");

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        if (account.Role != "user") return null;
        var prior = draft?.Kind == Kind ? draft : null;
        if (!confirmed && !Matches(request.Prompt) && !(prior is not null && ReferenceOnly(request.Prompt))) return null;
        if (confirmed && (prior is null || !prior.Ready)) return null;

        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
        AssistantReply Reply(string message, string kind = "clarification") =>
            new() { Intent = Kind, Language = request.Language, Kind = kind, Message = message,
                Source = T("NEXUS reservation records", "سجلات حجوزات NEXUS") };
        AssistantLink Details(int id, string kind) => new(T("View reservation", "عرض الحجز"), $"/Users/Bookings/Details/{id}?kind={kind}");
        AssistantLink Bookings() => new(T("My bookings", "حجوزاتي"), "/Users/Bookings");
        var pages = services.GetRequiredService<MemberBookingsService>();
        var db = services.GetRequiredService<NexusDbContext>();

        if (!confirmed)
        {
            // The assistant service already authenticated the request. Check again before reading personal records.
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == account.Id && u.Status == "active" &&
                u.SecurityStamp == stamp && u.Role == "user", ct)) throw new UnauthorizedAccessException();

            var refs = References(request.Prompt);
            if (refs.Length != 1)
            {
                var reply = Reply(T("Which single reservation do you want to cancel? Send its reference (B- for a workspace or S- for an expert session). Nothing has been cancelled.",
                    "أي حجز واحد بدك تلغي؟ ابعت رقمه، B- للمساحة أو S- لجلسة الخبير. ما انلغى أي حجز."));
                // Show only currently eligible personal records; never select a reservation by guessing.
                foreach (var tab in new[] { "spaces", "sessions" })
                {
                    var list = await pages.ListAsync(account.Id, new MemberBookingsQuery { Tab = tab, Group = "upcoming" }, ct);
                    foreach (var candidate in list.Items.Where(x => x.CanCancel && !x.Expired).Take(3))
                    {
                        reply.Cards.Add(new(candidate.Reference, $"{candidate.Name} · {candidate.Date:dd/MM/yyyy} {candidate.StartTime:HH:mm}",
                            Money(candidate.Total), Details(candidate.Id, candidate.Kind)));
                        reply.Suggestions.Add(candidate.Reference);
                    }
                }
                if(reply.Cards.Count==0)
                    reply.Message=T("There are no upcoming personal reservations eligible for cancellation. I will not offer an expired or already completed reservation as a cancellable choice.","ما عندك حجوزات شخصية قادمة قابلة للإلغاء حالياً. الحجوزات المنتهية أو المكتملة ما بنقدر نلغيها.");
                else reply.Message=T("Choose one of your cancellable reservations below. Nothing has been cancelled yet.","اختاري الحجز اللي بدك تلغيه من حجوزاتك القابلة للإلغاء هون. لسه ما انلغى إشي.");
                reply.Actions.Add(Bookings());
                return new(reply, new AssistantActionDraft(Kind, "", Ready: false));
            }

            var key = refs[0];
            var page = await pages.DetailsAsync(account.Id, stamp, key.Id, key.Kind, "cancel", ct);
            if (page?.Item is not { } item || item.CompanyBooking)
            {
                var denied = Reply(T("I cannot find a personal reservation for that reference in your account. Nothing was changed.",
                    "ما لقيت حجز شخصي بهذا الرقم في حسابك. ما تغير إشي."));
                denied.Actions.Add(Bookings());
                return new(denied);
            }
            if (!item.CanCancel || item.Expired || page.Intent != "cancel" || string.IsNullOrEmpty(page.ReviewToken))
            {
                var unavailable = Reply(T($"{key.Label} is not currently eligible for cancellation. Check its reservation details. Nothing was changed.",
                    $"الحجز {key.Label} غير قابل للإلغاء حالياً. راجع تفاصيله. ما تغير إشي."));
                unavailable.Actions.Add(Details(item.Id, item.Kind));
                return new(unavailable);
            }

            if (item.PaymentStatus is not ("paid" or "unpaid"))
            {
                var unavailable = Reply(T("This payment state needs manual review. I cannot confirm a cancellation in chat; nothing was changed.",
                    "حالة الدفع هاي بحاجة لمراجعة يدوية. ما بقدر أؤكد الإلغاء بالشات، وما تغير إشي."));
                unavailable.Actions.Add(Details(item.Id, item.Kind));
                return new(unavailable);
            }

            var consequences = item.PaymentStatus == "paid"
                ? T($"Paid {Money(item.Total)}. Cancellation fee {Money(page.CancellationPenalty)}; refund {Money(page.Refund)} to your internal NEXUS wallet, not your bank or card.",
                    $"المبلغ المدفوع {Money(item.Total)}. رسوم الإلغاء {Money(page.CancellationPenalty)}، والمبلغ المسترد {Money(page.Refund)} إلى محفظتك داخل NEXUS وليس إلى البنك أو البطاقة.")
                : T("The reservation is unpaid. No wallet refund or additional charge will be issued.",
                    "الحجز غير مدفوع. ما في مبلغ مسترد للمحفظة ولا رسوم إضافية.");
            var status = item.Status switch
            {
                "pending" or "requested" => T("Awaiting approval", "بانتظار الموافقة"),
                "approved" => T("Awaiting payment", "بانتظار الدفع"),
                "confirmed" => T("Confirmed", "مؤكد"),
                _ => item.StatusLabel
            };
            var reviewReply = Reply(T($"Review cancellation of {key.Label}: {item.Name}, {item.Date:dd/MM/yyyy} {item.StartTime:HH:mm} (Amman). Current status: {status}. {consequences} Confirm only if you want to cancel this reservation. This review expires in five minutes. Nothing has been cancelled.",
                $"راجع إلغاء الحجز {key.Label}: {item.Name}، {item.Date:dd/MM/yyyy} {item.StartTime:HH:mm} (عمّان). الحالة: {status}. {consequences} اضغط تأكيد فقط إذا بدك تلغي هذا الحجز. تنتهي المراجعة خلال خمس دقائق. ما انلغى الحجز بعد."),
                "action-preview");
            reviewReply.Actions.Add(Details(item.Id, item.Kind));
            reviewReply.Suggestions.Add(T("Confirm", "تأكيد"));
            var payload = JsonSerializer.Serialize(new CancellationReview(item.Id, item.Kind, page.ReviewToken));
            return new(reviewReply, new AssistantActionDraft(Kind, payload));
        }

        // The caller has accepted one exact explicit confirmation for the protected draft. Neither
        // the original text nor a new ref can be used to change the reservation at this point.
        CancellationReview? saved;
        try { saved = JsonSerializer.Deserialize<CancellationReview>(prior!.Payload); }
        catch (JsonException) { saved = null; }
        if (saved is null || saved.Id < 1 || saved.Kind is not ("spaces" or "sessions") ||
            string.IsNullOrEmpty(saved.ReviewToken))
            return new(Reply(T("That cancellation review could not be verified. Start again with the reservation reference.",
                "ما قدرت أتحقق من مراجعة الإلغاء. ابدأ من جديد برقم الحجز.")));

        var form = new ConfirmMemberBookingAction { Id = saved.Id, Kind = saved.Kind, ReviewToken = saved.ReviewToken };
        try
        {
            var review = pages.ReadReview(form, account.Id, stamp, "cancel");
            // Same scoped SQL context as the existing workflow. Hold the active actor row while
            // rechecking the saved role and personal booking; both write services participate in this transaction.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={account.Id}", ct);
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == account.Id && u.Status == "active" &&
                u.SecurityStamp == stamp && u.Role == "user", ct)) throw new UnauthorizedAccessException();

            // Acquire the target row before the ownership/eligibility query, preventing an update
            // between that check and the existing workflow's version check.
            if (saved.Kind == "spaces")
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK,HOLDLOCK) WHERE id={saved.Id} AND user_id={account.Id}", ct);
            else
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.consultations WITH (UPDLOCK,HOLDLOCK) WHERE id={saved.Id} AND user_id={account.Id}", ct);

            var current = await pages.DetailsAsync(account.Id, stamp, saved.Id, saved.Kind, null, ct);
            if (current?.Item is not { } before || before.CompanyBooking || !before.CanCancel || before.Expired ||
                before.PaymentStatus is not ("paid" or "unpaid"))
                throw new DbUpdateConcurrencyException();
            review.Check(before.RowVersion, before.Total, current.CancellationPenalty);

            var changed = saved.Kind == "spaces"
                ? await services.GetRequiredService<IBookingWorkflowService>().CancelAsync(saved.Id, account.Id, false, false, ct, review)
                : await services.GetRequiredService<ConsultationWorkflowService>().CancelAsync(saved.Id, account.Id, "user", ct, review);
            if (!changed) throw new DbUpdateConcurrencyException();

            // Verify what was actually persisted in the authoritative booking and wallet ledger before committing.
            var recorded = await pages.DetailsAsync(account.Id, stamp, saved.Id, saved.Kind, null, ct);
            if (recorded?.Item is not { Status: "cancelled", CompanyBooking: false } after)
                throw new DbUpdateConcurrencyException();
            if (before.PaymentStatus == "paid")
            {
                if (!after.RefundMatchesRecord || after.Penalty != review.Penalty ||
                    after.RecordedWalletRefund != before.Total - review.Penalty)
                    throw new DbUpdateConcurrencyException();
            }
            else if (after.PaymentStatus != "unpaid" || after.RecordedWalletRefund != 0m)
                throw new DbUpdateConcurrencyException();

            var actual = before.PaymentStatus == "paid"
                ? T($"Recorded wallet refund {Money(after.RecordedWalletRefund)}, retained cancellation fee {Money(after.Penalty)}. No bank or card transfer was made.",
                    $"المبلغ المسترد المسجل في المحفظة {Money(after.RecordedWalletRefund)}، ورسوم الإلغاء المحتجزة {Money(after.Penalty)}. لم يتم تحويل أي مبلغ إلى بنك أو بطاقة.")
                : T("It was unpaid. No refund or charge was recorded.", "كان غير مدفوع. ما تسجل أي مبلغ مسترد أو رسوم.");
            var completed = Reply(T($"Reservation {after.Reference} was cancelled. {actual}",
                $"تم إلغاء الحجز {after.Reference}. {actual}"), "action-result");
            completed.Actions.Add(Details(after.Id, after.Kind));
            await transaction.CommitAsync(ct);
            return new(completed);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException or BookingRuleException or ConsultationRuleException)
        {
            // The owning transaction has been disposed and rolls back any uncommitted change.
            var reply = Reply(T("The cancellation could not be confirmed. The review may have expired or the reservation changed. Check the current details before trying again.",
                "ما قدرت أؤكد الإلغاء. ممكن تكون المراجعة انتهت أو الحجز تغير. راجع التفاصيل الحالية قبل ما تحاول مرة ثانية."));
            reply.Actions.Add(Details(saved.Id, saved.Kind));
            return new(reply);
        }
    }
}
