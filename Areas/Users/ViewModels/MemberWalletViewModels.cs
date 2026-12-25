using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class StartTestPayment
{
    public Guid RequestId { get; set; } = Guid.NewGuid();
    [Required, RegularExpression("^(cliq|card|paypal)$")]
    public string Provider { get; set; } = "cliq";
    [StringLength(60)]
    public string? DebtorAlias { get; set; }
    [Range(typeof(decimal), "1", "2000")]
    public decimal Amount { get; set; } = 25m;
    [Range(1, int.MaxValue)] public int? ReservationId { get; set; }
    [RegularExpression("^(spaces|sessions)$")] public string Kind { get; set; } = "spaces";
}

public sealed class DemoPaymentDetails
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    public Guid RequestId { get; set; } = Guid.NewGuid();
    // The browser posts only a fixed educational scenario, never payment card details.
    [StringLength(12), RegularExpression("^(visa|mastercard|declined)$")]
    public string? DemoCardScenario { get; set; }
    [StringLength(40)] public string? WalletNumber { get; set; }
    [StringLength(8)] public string? DemoPin { get; set; }
}
public sealed class DemoPaymentCommand
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    public Guid Nonce { get; set; }
}
public sealed class DemoPaymentCode
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    public Guid Nonce { get; set; }
    [Required, RegularExpression("^[0-9]{6}$")] public string Code { get; set; } = "";
}
public sealed record DemoVerificationView(Guid Nonce, string MaskedAccount, DateTime ExpiresAt, DateTime NextSendAt, int AttemptsRemaining, int ResendsRemaining, string Status, string? DemoCode);

public sealed class MemberWalletPage : MemberBookingsPage
{
    public MemberWalletPage() { Title = "Wallet & payments"; Subtitle = "Your balance and payment history."; }
    public decimal Balance { get; set; }
    public bool SimulationEnabled { get; set; }
    public bool JoPaccEnabled { get; set; }
    public bool PayPalEnabled { get; set; }
    public bool PayPalReady { get; set; }
    public bool PayPalSandbox { get; set; }
    public string PayPalClientId { get; set; } = "";
    public PayPalPayment? PayPal { get; set; }
    public List<PayPalPayment> PayPalHistory { get; set; } = [];
    public List<JoPaccTransaction> JoPaccHistory { get; set; } = [];
    public int Page { get; set; } = 1;
    public bool HasNext { get; set; }
    public List<WalletTransaction> Transactions { get; set; } = [];
    public List<SimulatedPayment> Payments { get; set; } = [];
    public StartTestPayment Form { get; set; } = new();
    public SimulatedPayment? Payment { get; set; }
    public DemoVerificationView? Verification { get; set; }
    public string Purpose { get; set; } = "Add funds to your wallet";
    public static string TransactionLabel(string type) => type switch { "topup" => "Wallet top-up", "booking" => "Workspace booking", "consultation" => "Expert session", "refund" => "Refund", "payout" => "Payout", "adjustment" => "Adjustment", _ => "Transaction" };
    public static string ProviderName(string provider) => provider switch
    { "card" => "Test Card (Sandbox Demo)", "orange_money" => "Orange Money", "cliq" => "CliQ · JoPACC", _ => "Unavailable" };
}
