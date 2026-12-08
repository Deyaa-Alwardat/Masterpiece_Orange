using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class CreateWalletTopUpRequest
{
    [Range(typeof(decimal), "1", "1000000")]
    public decimal Amount { get; set; }

    [Required, StringLength(100, MinimumLength = 3)]
    public string Reference { get; set; } = string.Empty;
}

public record WalletTopUpResponse(int Id, decimal Amount, string Reference, string Status, DateTime RequestedAt, DateTime? ResolvedAt);
public record WalletTopUpDecisionRequest([Required] string Decision);
