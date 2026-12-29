using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed class AdminFinancialQuery
{
    [Required, RegularExpression("^(payouts|revenue|topups|invoices|jopacc)$")] public string Tab { get; set; } = "payouts";
    [StringLength(100)] public string? Search { get; set; }
    [Required, RegularExpression("^(all|pending|resolved)$")] public string State { get; set; } = "all";
    [Range(1, 1000000)] public int Page { get; set; } = 1;
    [Range(1, 1000000)] public int InvoicePage { get; set; } = 1;
}
public sealed class AdminRevenueItem
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "";
    public decimal Gross { get; set; }
    public decimal Net { get; set; }
    public decimal Cut { get; set; }
    public string Payer { get; set; } = "";
    public decimal BaseFee { get; set; }
    public decimal AddonsFee { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal? ServiceFeeRate { get; set; }
    public decimal Commission { get; set; }
    public decimal CustomerDiscount { get; set; }
    public decimal ProviderDiscount { get; set; }
    public DateTime? PaidAt { get; set; }
    public string Reference => (Kind == "spaces" ? "BK-" : "EX-") + Id;
}
public sealed class AdminFinancialRecord
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? InvoiceId { get; set; }
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string Status { get; set; } = "";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "JOD";
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string ReferenceLabel => Kind == "payouts" ? NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.ProviderPayoutFlow.DisplayMethod(Reference ?? "") : Kind == "invoices" && System.Text.RegularExpressions.Regex.Match(Reference ?? "", @"^DEMO-(CLIQ|CARD)-[0-9]+-([0-9A-F]{8})$") is { Success: true } match ? (match.Groups[1].Value == "CLIQ" ? "CliQ" : "Card") + " · Internal ref. " + match.Groups[2].Value : Reference ?? "";
    public bool Pending => Kind switch { "invoices" => Status == "pending", "topups" => Status == "requested", _ => Status is "requested" or "approved" };
    public string DisplayReference => (Kind == "payouts" ? "PAY-" : Kind == "topups" ? "TOP-" : "INVREF-") + Id;
}
public sealed record FinanceFact(string Label, string? Value);
public sealed record AdminInvoiceDocumentItem(int Id,string Number,string Company,string Status,decimal Total,string Currency,DateTime? IssuedAt);
public sealed record AdminJoPaccItem(int Id, string TransactionReference, string UserName, string DebtorAlias, decimal Amount, string Currency, string Status, string Mode, string? MessageId, string? ConfirmationId, string? ErrorCode, string? ErrorMessage, DateTime CreatedAt, DateTime? ConfirmedAt);
public sealed class AdminFinancialPage
{
    public string Name { get; set; } = "";
    public AdminFinancialQuery Query { get; set; } = new();
    public AdminFinanceReport? Report { get; set; }
    internal AdminInvoiceReviewChecks? InvoiceChecks { get; set; }
    public decimal Gross { get; set; }
    public decimal Revenue { get; set; }
    public decimal AwaitingPayout { get; set; }
    public decimal PaidOut { get; set; }
    public int PendingPayouts { get; set; }
    public int PendingTopUps { get; set; }
    public int PendingInvoices { get; set; }
    public int Total { get; set; }
    public const int PageSize = 4;
    public int RecordPageSize => Query.Tab == "revenue" ? 3 : PageSize;
    public int Pages => Math.Max(1, (Total + RecordPageSize - 1) / RecordPageSize);
    public List<AdminFinancialRecord> Records { get; set; } = [];
    public List<AdminInvoiceDocumentItem> InvoiceDocuments { get; set; } = [];
    public int InvoiceDocumentCount { get; set; }
    public int InvoiceDocumentPages => Math.Max(1,(InvoiceDocumentCount+PageSize-1)/PageSize);
    public List<AdminRevenueItem> Ledger { get; set; } = [];
    public List<AdminJoPaccItem> JoPaccTransactions { get; set; } = [];
    public decimal JoPaccSucceededVolume { get; set; }
    public int JoPaccSucceededCount { get; set; }
    public int JoPaccPendingCount { get; set; }
    public int JoPaccFailedCount { get; set; }
    public AdminFinancialRecord? Record { get; set; }
    public List<FinanceFact> Facts { get; set; } = [];
    public List<FinanceFact> Lines { get; set; } = [];
    public bool IsPayPalPayout { get; set; }
    public bool CanReview { get; set; }
    public bool CanApprove { get; set; }
    public string? Issue { get; set; }
    public string? EditToken { get; set; }
    public string? ConfirmToken { get; set; }
    public string? Decision { get; set; }
    public string? Note { get; set; }
    public string? Error { get; set; }
    public static string Money(decimal amount) => amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    public static string AcceptLabel(string kind) => kind switch { "payouts" => "Record payout as paid", "topups" => "Approve wallet credit", _ => "Approve invoice reference" };
}
public sealed class ReviewAdminFinance : IValidatableObject
{
    [Required, StringLength(4096)] public string Token { get; set; } = "";
    [Required, RegularExpression("^(approved|rejected)$")] public string Decision { get; set; } = "";
    [StringLength(200)] public string? Note { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Decision == "rejected" && (Note?.Trim().Length ?? 0) < 5) yield return new("Enter a reason of at least five characters when declining.");
        if (Note?.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) == true) yield return new("The decision note contains invalid characters.");
    }
}
