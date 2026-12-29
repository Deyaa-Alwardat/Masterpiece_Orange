using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Read-only access to the same pending queue and filters used by the Admin approvals page.
internal static class AdminPendingApprovalsAction
{
    private static string Clean(string text) =>
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('\u0629', '\u0647').Replace('\u0649', '\u064a');

    private static bool Has(string text, string pattern) =>
        Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool Matches(string prompt)
    {
        var q = Clean(prompt).Trim();
        // Questions about how approvals work and decision commands must not become list requests.
        if (Has(q, @"^(?:\u0643\u064a\u0641|\u0637\u0631\u064a\u0642\u0647|\u0627\u0634\u0631\u062d|\u0634\u0648 \u064a\u0639\u0646\u064a|what is|how (?:do|to|can)|explain|approve|reject|decline|accept|\u0648\u0627\u0641\u0642|\u0627\u0631\u0641\u0636|\u0627\u0642\u0628\u0644)(?:\s|$)")
            || Has(q, @"(?:\u062d\u062c\u0648\u0632\u0627\u062a|\u0627\u0644\u062d\u062c\u0632|\u0627\u0644\u0641\u0648\u0627\u062a\u064a\u0631|\u0633\u062d\u0628 \u0627\u0644\u0627\u0631\u0628\u0627\u062d|payouts|booking approvals|payment approvals|invoices)"))
            return false;

        bool request = Has(q, @"\u0637\u0644\u0628\u0627\u062a|\u0637\u0644\u0628|\u0645\u0639\u0627\u0645\u0644\u0627\u062a|\u062a\u0637\u0628\u064a\u0642\u0627\u062a|\b(?:requests?|applications?|submissions?)\b");
        bool review = Has(q, @"\u0645\u0648\u0627\u0641\u0642\u0647|\u0645\u0648\u0627\u0641\u0642\u0627\u062a|\u0645\u0631\u0627\u062c\u0639\u0647|(?:\u0642\u064a\u062f|\u0628\u0627\u0646\u062a\u0638\u0627\u0631|\u0628\u0627\u0644\u0627\u0646\u062a\u0638\u0627\u0631|\u0628\u062d\u0627\u062c\u0647|\u0628\u062d\u0627\u062c\u0647 \u0644) |\u0645\u0639\u0644\u0642|\u0627\u0639\u062a\u0645\u0627\u062f|\b(?:pending|approvals?|awaiting review|awaiting approval|need approval)\b");
        bool directList = Has(q, @"^(?:\u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0627\u062a|\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0647|\u0627\u0644\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u0645\u0639\u0644\u0642\u0647|\u0627\u0644\u0645\u0631\u0627\u062c\u0639\u0627\u062a \u0627\u0644\u0645\u0639\u0644\u0642\u0647|(?:show |list |give me |display )?(?:all )?pending approvals|review applications|approval requests)\s*[?.!\u061f]*$");
        return directList || request && (review||Has(q,@"ناطر[هة]?\s*(?:مراجعتي|موافقتي|ردي|قرار)|بدها\s*(?:مراجعتي|ردي|قراري)|مراجعتي|ردي"));
    }

    private static string? Filter(string q)
    {
        var kinds = new List<string>();
        if (Has(q, @"\u062d\u0630\u0641|\u0627\u0632\u0627\u0644\u0647|\u0627\u0631\u0634\u0641\u0629|\u0627\u0631\u0634\u0641\u062a|\u0633\u062d\u0628 \u0627\u0644\u0645\u0633\u0627\u062d\u0647|\b(?:remove|removal|archive|archiving)\b")) kinds.Add("removal");
        else if (Has(q, @"\u0645\u0633\u0627\u062d(?:\u0647|\u0627\u062a)|\u0645\u0643\u0627\u062a\u0628|(?:workspace|space)s?\b")) kinds.Add("space");
        if (Has(q, @"\u062e\u0628\u064a\u0631|\u062e\u0628\u0631\u0627\u0621|\u0627\u0633\u062a\u0634\u0627\u0631\u064a|\bexperts?\b")) kinds.Add("expert");
        if (Has(q, @"\u0634\u0631\u0643\u0647|\u0634\u0631\u0643\u0627\u062a|\bcompan(?:y|ies)\b")) kinds.Add("company");
        if (Has(q, @"\u062a\u0648\u062b\u064a\u0642|\u062a\u062d\u0642\u0642|\u0648\u062b\u0627\u0626\u0642|\u0645\u0633\u062a\u0646\u062f\u0627\u062a|\bverification\b")) kinds.Add("verification");
        return kinds.Count == 1 ? kinds[0] : null;
    }

    private static string Label(string kind, bool ar) =>
        ar ? kind switch
        {
            "space" => "\u0637\u0644\u0628 \u0646\u0634\u0631 \u0645\u0633\u0627\u062d\u0629",
            "expert" => "\u0637\u0644\u0628 \u062e\u0628\u064a\u0631",
            "company" => "\u0637\u0644\u0628 \u0634\u0631\u0643\u0629",
            "verification" => "\u0637\u0644\u0628 \u0627\u0644\u062a\u062d\u0642\u0642 \u0645\u0646 \u0627\u0644\u0648\u062b\u0627\u0626\u0642",
            "removal" => "\u0637\u0644\u0628 \u0625\u0632\u0627\u0644\u0629 \u0645\u0633\u0627\u062d\u0629",
            _ => "\u0637\u0644\u0628 \u0645\u0631\u0627\u062c\u0639\u0629"
        } : kind switch
        {
            "space" => "Workspace application",
            "expert" => "Expert application",
            "company" => "Company application",
            "verification" => "Verification documents",
            "removal" => "Workspace removal request",
            _ => "Approval request"
        };

    internal static async Task<AssistantActionResult?> HandleAsync(
        IServiceProvider services, User account, string stamp, AssistantRequest request,
        AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        if (!Matches(request.Prompt)) return null;
        if (account.Role != "admin") throw new UnauthorizedAccessException();

        bool ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        string? kind = Filter(Clean(request.Prompt));
        var approvals = services.GetRequiredService<AdminApprovalsService>();
        // ListAsync independently checks active administrator identity and security stamp.
        var page = await approvals.ListAsync(account.Id, stamp,
            new AdminApprovalsQuery { Tab = "pending", Kind = kind, Page = 1 }, ct);

        var reply = new AssistantReply
        {
            Intent = "approvals",
            Kind = "account",
            Language = ar ? "ar" : "en",
            Source = T("NEXUS database - Admin Approvals", "\u0642\u0627\u0639\u062f\u0629 \u0628\u064a\u0627\u0646\u0627\u062a NEXUS - \u0637\u0644\u0628\u0627\u062a \u0627\u0644\u0625\u062f\u0627\u0631\u0629"),
            Title = kind == null ? T("All pending approvals", "\u0643\u0644 \u0627\u0644\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u0645\u0639\u0644\u0642\u0629") : Label(kind, ar)
        };

        int count = page.Total;
        if (kind == null)
            reply.Message = count == 0 ? T("There are no pending approval requests.", "\u0645\u0627 \u0641\u064a \u0637\u0644\u0628\u0627\u062a \u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629 \u062d\u0627\u0644\u064a\u0627\u064b.")
                : T($"There are {count} pending approval requests in the admin approval queue.", $"\u0641\u064a {count} \u0637\u0644\u0628 \u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629 \u062d\u0627\u0644\u064a\u0627\u064b \u0641\u064a \u0642\u0627\u0626\u0645\u0629 \u0627\u0644\u0625\u062f\u0627\u0631\u0629.");
        else
            reply.Message = T($"{Label(kind, false)}: {count} pending.", $"{Label(kind, true)}: {count} \u0637\u0644\u0628 \u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629.");

        if (count > page.Records.Count)
            reply.Message += T($" Showing the newest {page.Records.Count}; open the approvals page for the full paginated list.",
                $" \u0628\u0639\u0631\u0636 \u0623\u062d\u062f\u062b {page.Records.Count} \u0637\u0644\u0628\u061b \u0627\u0641\u062a\u062d \u0635\u0641\u062d\u0629 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0627\u062a \u0644\u0639\u0631\u0636 \u0627\u0644\u0642\u0627\u0626\u0645\u0629 \u0643\u0627\u0645\u0644\u0629.");
        else if (count > 0)
            reply.Message += T(" These are the pending requests, newest first.", " \u0647\u0627\u064a \u0627\u0644\u0637\u0644\u0628\u0627\u062a\u060c \u0645\u0631\u062a\u0628\u0629 \u0645\u0646 \u0627\u0644\u0623\u062d\u062f\u062b \u0644\u0644\u0623\u0642\u062f\u0645.");

        // A chat list exposes only request ID, category, status and submission date. Evidence,
        // contact data and decisions stay in the separately authorized admin approval workflow.
        foreach (var item in page.Records)
        {
            string label = Label(item.IsRemoval ? "removal" : item.Kind, ar);
            string submitted = item.Submitted.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            reply.Cards.Add(new AssistantCard(
                $"{label} - APP-{item.Id}",
                T($"Submitted: {submitted}", $"\u062a\u0627\u0631\u064a\u062e \u0627\u0644\u062a\u0642\u062f\u064a\u0645: {submitted}"),
                T("Pending", "\u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u0645\u0631\u0627\u062c\u0639\u0629"),
                new AssistantLink(T("Review request", "\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u0637\u0644\u0628"), $"/Admin/Approvals/Details/{item.Id}")));
        }

        reply.Actions.Add(new AssistantLink(T("Open full pending approvals list", "\u0639\u0631\u0636 \u0643\u0644 \u0627\u0644\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u0645\u0639\u0644\u0642\u0629"),
            "/Admin/Approvals?tab=pending" + (kind == null ? "" : "&kind=" + kind)));
        reply.Message += T(" No approvals or rejections were performed.", " \u0645\u0627 \u062a\u0645\u062a \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629 \u0623\u0648 \u0627\u0644\u0631\u0641\u0636 \u0639\u0644\u0649 \u0623\u064a \u0637\u0644\u0628.");
        // Broad admin requests include both registration approvals and financial review queues.
        // Explicit registration/category requests remain scoped to their original queue.
        if (kind == null && !Has(Clean(request.Prompt), @"\u062a\u0633\u062c\u064a\u0644|\u062a\u0648\u062b\u064a\u0642|\u0648\u062b\u0627\u0626\u0642|registration|applications?|documents?"))
        {
            var financial = await AdminFinancialQueueAssistant.HandleAsync(services, account, stamp, request, ct, "all");
            if (financial is not null)
            {
                reply.Title = T("All pending reviews", "\u0643\u0644 \u0627\u0644\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u062a\u064a \u062a\u062d\u062a\u0627\u062c \u0645\u0631\u0627\u062c\u0639\u0629");
                reply.Message += "\n" + financial.Reply.Message;
                reply.Cards.AddRange(financial.Reply.Cards);
                reply.Actions.AddRange(financial.Reply.Actions);
            }
        }
        return new AssistantActionResult(reply);
    }
}

