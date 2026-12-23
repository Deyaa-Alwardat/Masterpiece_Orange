using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class RequestPayoutRequest
{
    public Guid? ClientRequestId { get; set; }
    [Range(typeof(decimal), "1", "1000000")]
    public decimal Amount { get; set; }

    [Required, StringLength(60, MinimumLength = 8)]
    public string Method { get; set; } = string.Empty;
    [EmailAddress, StringLength(254)] public string? PayPalRecipient { get; set; }
    public decimal? PayPalAmountUsd { get; set; }
}

public class DecidePayoutRequest
{
    [Required, RegularExpression("^(paid|rejected)$")]
    public string Decision { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Note { get; set; }
}

public record EarningsItemResponse(string Id, string Kind, string Date, string Label, string Status,
    decimal Gross, decimal Cut, decimal Net);
public record PayoutResponse(int Id, int UserId, string Name, string Role, decimal Amount,
    string Method, string Status, DateTime RequestedAt, DateTime? ResolvedAt, string? Note);
public record EarningsResponse(decimal Available, decimal Upcoming, decimal Requested, decimal Paid,
    decimal Gross, decimal Fees, IReadOnlyList<EarningsItemResponse> Items, IReadOnlyList<PayoutResponse> Payouts);
