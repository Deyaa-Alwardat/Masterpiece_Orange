using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Read-only financial queues. Never approve, reject or settle a payment through chat.
internal static class AdminFinancialQueueAssistant
{
    private static bool Has(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static string? Match(string prompt)
    {
        var q = PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt)).Replace('\u0629','\u0647').Replace('\u0649','\u064a');
        if (Has(q, @"^(?:\u0643\u064a\u0641|\u0627\u0634\u0631\u062d|\u0634\u0648 \u064a\u0639\u0646\u064a|\u0645\u0627 \u0645\u0639\u0646\u0649|how (?:to|do|does|can)|what is|explain|approve|reject|decline|\u0648\u0627\u0641\u0642|\u0627\u0631\u0641\u0636|\u0627\u0642\u0628\u0644)\b")) return null;
        if (Has(q, @"\b(?:PAY|INVREF)-\d+|NX-\d+-\d+")) return null;
        var payout = Has(q, @"\u0633\u062d\u0628|\u0635\u0631\u0641.{0,12}\u0627\u0631\u0628\u0627\u062d|\u062a\u062d\u0648\u064a\u0644.{0,18}(?:\u0627\u0631\u0628\u0627\u062d|\u0644\u0644\u062e\u0628\u064a\u0631|\u0644\u0635\u0627\u062d\u0628 \u0627\u0644\u0645\u0633\u0627\u062d\u0647|\u0644\u0644\u0645\u0632\u0648\u062f)|\u0645\u0633\u062a\u062d\u0642\u0627\u062a|payout|withdrawal");
        var invoice = Has(q, @"(?:\u062a\u062d\u0648\u064a\u0644|\u062f\u0641\u0639|\u0645\u0631\u062c\u0639).{0,20}(?:\u0634\u0631\u0643\u0647|\u0634\u0631\u0643\u0627\u062a|\u0641\u0627\u062a\u0648\u0631\u0647|\u0641\u0648\u0627\u062a\u064a\u0631)|(?:\u0634\u0631\u0643\u0647|\u0634\u0631\u0643\u0627\u062a|\u0641\u0627\u062a\u0648\u0631\u0647|\u0641\u0648\u0627\u062a\u064a\u0631).{0,20}(?:\u062a\u062d\u0648\u064a\u0644|\u062f\u0641\u0639|\u0645\u0631\u062c\u0639)|company transfer|invoice reference|payment reference");
        var financial = Has(q, @"\u062a\u062d\u0648\u064a\u0644.{0,15}(?:\u062f\u0641\u0639|\u0645\u0627\u0644\u064a|\u0641\u0644\u0648\u0633|\u0645\u0635\u0627\u0631\u064a|\u0645\u0628\u0644\u063a)|(?:\u062f\u0641\u0639|\u062f\u0641\u0639\u0647|\u062f\u0641\u0639\u0627\u062a|\u0645\u062f\u0641\u0648\u0639\u0627\u062a).{0,12}(?:\u062a\u062d\u0648\u064a\u0644|\u0645\u0648\u0627\u0641\u0642\u0647|\u0645\u0631\u0627\u062c\u0639\u0647|\u0645\u0639\u0644\u0642)|financial request|payment approval|payment request|bank transfer|transfer request");
        var list = Has(q, @"\u0637\u0644\u0628\u0627\u062a|\u0637\u0644\u0628|\u062c\u0628\u0644\u064a|\u062c\u064a\u0628|\u0641\u0631\u062c\u064a\u0646\u064a|\u0648\u0631\u062c\u064a\u0646\u064a|\u0627\u0639\u0631\u0636|\u0634\u0648|\u0643\u0645|\u0641\u064a|\u0645\u0639\u0644\u0642|\u0645\u0631\u0627\u062c\u0639\u0647|\u0645\u0648\u0627\u0641\u0642\u0647|pending|show|list|how many|requests?|queue|open|awaiting");
        if (!list || !(payout || invoice || financial)) return null;
        return payout && !invoice ? "payouts" : invoice && !payout ? "invoices" : "all";
    }
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp, AssistantRequest request, CancellationToken ct, string? explicitFocus = null)
    {
        var focus = explicitFocus ?? Match(request.Prompt);
        if (focus is null) return null;
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en,string arabic) => ar ? arabic : en;
        var finance = services.GetRequiredService<AdminFinancialService>();
        var queues = new List<AdminFinancialPage>();
        if (focus is "all" or "payouts")
            queues.Add(await finance.ListAsync(account.Id,stamp,new AdminFinancialQuery { Tab="payouts", State="pending" },ct));
        if (focus is "all" or "invoices")
            queues.Add(await finance.ListAsync(account.Id,stamp,new AdminFinancialQuery { Tab="invoices", State="pending" },ct));
        var reply = new AssistantReply { Intent="admin_financial_queue", Kind="finance-review",
            Title = T("Pending financial requests","\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u062a\u062d\u0648\u064a\u0644 \u0648\u0627\u0644\u062f\u0641\u0639 \u0627\u0644\u0645\u0639\u0644\u0642\u0629"),
            Source=T("NEXUS financial records","\u0627\u0644\u0633\u062c\u0644\u0627\u062a \u0627\u0644\u0645\u0627\u0644\u064a\u0629 \u0641\u064a NEXUS"), Language=request.Language };
        var summary = new List<string>();
        foreach(var page in queues)
        {
            var payout = page.Query.Tab=="payouts";
            summary.Add(payout ? T($"Payout requests: {page.Total}", $"\u0637\u0644\u0628\u0627\u062a \u0633\u062d\u0628 \u0627\u0644\u0623\u0631\u0628\u0627\u062d: {page.Total}") :
                                 T($"Company payment references: {page.Total}", $"\u0637\u0644\u0628\u0627\u062a \u0645\u0631\u0627\u062c\u0639\u0629 \u062f\u0641\u0639 \u0627\u0644\u0634\u0631\u0643\u0627\u062a: {page.Total}"));
            foreach(var item in page.Records)
            {
                var status = item.Status == "approved" ? T("Awaiting settlement","\u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u062a\u0633\u0648\u064a\u0629") : T("Pending review","\u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0627\u0644\u0645\u0631\u0627\u062c\u0639\u0629");
                var type = payout ? T("Payout","\u0633\u062d\u0628 \u0623\u0631\u0628\u0627\u062d") : T("Company payment","\u062f\u0641\u0639 \u0634\u0631\u0643\u0629");
                var method = payout ? ProviderPayoutFlow.DisplayMethod(item.Reference ?? "") : item.ReferenceLabel;
                reply.Cards.Add(new AssistantCard(type+" \u00b7 "+item.DisplayReference, item.Name, item.Amount.ToString("0.00",CultureInfo.InvariantCulture)+" "+item.Currency,
                    new AssistantLink(T("Review record","\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u0637\u0644\u0628"),$"/Admin/Financials/Details/{item.Id}?kind={item.Kind}"))
                    { Facts = [ new(T("Status","\u0627\u0644\u062d\u0627\u0644\u0629"),status), new(T("Method / reference","\u0627\u0644\u0637\u0631\u064a\u0642\u0629 / \u0627\u0644\u0645\u0631\u062c\u0639"),method) ] });
            }
            reply.Actions.Add(new(T(payout?"All payout requests":"All payment references",payout?"\u0643\u0644 \u0637\u0644\u0628\u0627\u062a \u0627\u0644\u0633\u062d\u0628":"\u0643\u0644 \u0637\u0644\u0628\u0627\u062a \u0627\u0644\u062f\u0641\u0639"),$"/Admin/Financials?tab={page.Query.Tab}&state=pending"));
        }
        reply.Message = string.Join(" \u00b7 ",summary) + ". " + (queues.Sum(x=>x.Total)==0
            ? T("There are no pending records.","\u0645\u0627 \u0641\u064a \u0637\u0644\u0628\u0627\u062a \u0645\u0639\u0644\u0642\u0629 \u062d\u0627\u0644\u064a\u0627\u064b.")
            : T("Showing the latest records in each category. Internal records do not confirm an external transfer; decisions stay with the admin.",
                "\u0647\u0627\u064a \u0623\u062d\u062f\u062b \u0627\u0644\u0637\u0644\u0628\u0627\u062a \u0628\u0643\u0644 \u0642\u0633\u0645. \u0627\u0644\u0633\u062c\u0644\u0627\u062a \u0627\u0644\u062f\u0627\u062e\u0644\u064a\u0629 \u0644\u0627 \u062a\u062b\u0628\u062a \u062a\u062d\u0648\u064a\u0644 \u062e\u0627\u0631\u062c\u064a\u060c \u0648\u0642\u0631\u0627\u0631 \u0627\u0644\u0645\u0648\u0627\u0641\u0642\u0629 \u0623\u0648 \u0627\u0644\u0631\u0641\u0636 \u0628\u0636\u0644 \u0644\u0644\u0623\u062f\u0645\u0646."));
        return new AssistantActionResult(reply);
    }
}