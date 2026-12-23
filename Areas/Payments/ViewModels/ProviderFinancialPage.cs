using System.ComponentModel.DataAnnotations;
using System.Globalization;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public sealed class ProviderFinancialPage
{
    public UserProfileResponse? Profile { get; set; }
    public string ProviderRole { get; set; } = "expert";
    public bool IsOwner => ProviderRole == "owner";
    public string BookingsUrl => IsOwner ? "/Owners/Bookings" : "/Experts/Meetings";
    public string SupportUrl => IsOwner ? "/Owners/Settings#contact-support" : "/Experts/Settings#contact-support";
    public string ProviderStatus { get; set; } = "missing";
    public string? LoadError { get; set; }
    public string Tab { get; set; } = "earnings";
    public string Status { get; set; } = "all";
    public string Q { get; set; } = "";
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public int Total { get; set; }
    public decimal Available { get; set; }
    public decimal Upcoming { get; set; }
    public decimal Reserved { get; set; }
    public decimal Paid { get; set; }
    public decimal Gross { get; set; }
    public decimal Deductions { get; set; }
    public decimal Net { get; set; }
    public decimal Adjustment => Math.Max(0, Reserved + Paid - Net);
    public List<EarningsItemResponse> Earnings { get; set; } = [];
    public List<ProviderPayoutItem> Payouts { get; set; } = [];
    public ProviderPayoutItem? Selected { get; set; }
    public ProviderPayoutFlow Flow { get; set; } = new();
    public static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
public sealed class ProviderPayoutDraft
{
    [Range(typeof(decimal), "1", "1000000")] public decimal Amount { get; set; }
    [Required, RegularExpression("^(bank|cliq|paypal)$")] public string Method { get; set; } = "bank";
    [EmailAddress, StringLength(254)] public string? PayPalRecipient { get; set; }
    public Guid RequestId { get; set; } = Guid.NewGuid();
}
public sealed class ProviderPayoutConfirmation
{
    [Required, StringLength(8192)] public string Token { get; set; } = "";
}
public sealed class ProviderPayoutFlow
{
    public ProviderPayoutDraft Draft { get; set; } = new();
    public bool PayPalAvailable { get; set; }
    public decimal PayPalRate { get; set; }
    public decimal? PayPalAmountUsd { get; set; }
    public bool Confirm { get; set; }
    public string Token { get; set; } = "";
    public string? Error { get; set; }
    public decimal Minimum { get; set; } = 1;
    public decimal Available { get; set; }
    public bool Approved { get; set; }
    public bool CanRequest => Approved && Available >= Minimum;
    public static string MethodName(string? key) => key switch { "bank" => "Bank transfer", "cliq" => "CliQ", "orange" => "Orange Money", "paypal" => "PayPal", _ => "Recorded payout method" };
    public static string StoredMethod(string key) => key == "paypal" ? "PayPal payout" : MethodName(key) + " (simulation)";
    public static string DisplayMethod(string value) => value == "PayPal payout" ? "PayPal" : value.StartsWith("Bank transfer", StringComparison.OrdinalIgnoreCase) ? "Bank transfer" : value.StartsWith("CliQ", StringComparison.OrdinalIgnoreCase) ? "CliQ" : value.StartsWith("Orange Money", StringComparison.OrdinalIgnoreCase) ? "Orange Money" : "Recorded payout method";
}
public sealed record ProviderPayoutItem(int Id, decimal Amount, string Method, string Status, DateTime RequestedAt, DateTime? ResolvedAt, string? Note, string? PayPalState = null, string? PayPalBatchId = null, decimal? PayPalAmountUsd = null)
{
    public bool IsPayPal => Method == "PayPal";
    public string StatusLabel => IsPayPal ? Status switch { "approved" => "Awaiting PayPal", "paid" => "PayPal confirmed", "rejected" => "Declined or unsuccessful", _ => "Requested" } :
        Status switch { "paid" => "Recorded as paid", "approved" => "Approved", "rejected" => "Rejected", _ => "Requested" };
    public string StatusColor => IsPayPal && Status == "approved" ? "requested" : Status;
}
