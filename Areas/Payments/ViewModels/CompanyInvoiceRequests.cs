using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class SubmitInvoiceTransferRequest
{
    [Required, StringLength(100, MinimumLength = 3)]
    public string Reference { get; set; } = string.Empty;
}

public class ReviewInvoiceTransferRequest
{
    [Required, RegularExpression("^(approved|rejected)$")]
    public string Decision { get; set; } = string.Empty;
}

public record CompanyInvoiceResponse(int Id, string Number, DateOnly PeriodStart, DateOnly PeriodEnd,
    decimal Total, string Currency, string Status, DateTime? DueAt);
public record InvoiceTransferResponse(int Id, int InvoiceId, string Reference, decimal Amount, string Status, DateTime CreatedAt);
