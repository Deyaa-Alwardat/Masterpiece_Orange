using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed record PlatformSettingRule(string Key, string Group, string Label, string Hint, string Default, decimal Min = 0, decimal Max = 100, bool Integer = false, bool Toggle = false)
{
    public string Normalize(string? raw)
    {
        if (Toggle) return raw is "true" or "false" ? raw : throw new ValidationException("Choose On or Off for access controls.");
        if (raw is null || !decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) || number < Min || number > Max ||
            Integer && number != decimal.Truncate(number) || decimal.Round(number, 2) != number)
            throw new ValidationException("Enter a value within the displayed limits, with at most two decimal places.");
        return number.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
public static class PlatformSettingCatalog
{
    public static readonly PlatformSettingRule[] Rules = [
        new("workspace_user_fee","fees","Workspace service fee (%)","Added to the customer's workspace base price.","6"),
        new("workspace_commission","fees","Workspace commission (%)","Deducted from the workspace provider's base price.","8"),
        new("consultation_user_fee","fees","Expert session service fee (%)","Added to the customer's expert session price.","6"),
        new("consultation_commission","fees","Expert commission (%)","Deducted from the expert's base price.","10"),
        new("booking_review_hours","bookings","Owner review window (hours)","Deadline for new unpaid manual workspace requests, capped by their start. Existing deadlines remain unchanged.","24",1,168,true),
        new("pay_hours","bookings","Payment window (hours)","Used when a new approval creates a payment deadline.","24",1,720,true),
        new("cancel_hours","bookings","Free cancellation window (hours)","Used when reviewing cancellation; previously saved refunds stay unchanged.","24",0,720,true),
        new("booking_window_days","bookings","Advance booking window (days)","Maximum days ahead for new workspace and expert session requests.","30",1,365,true),
        new("min_payout","bookings","Minimum payout (JOD)","Applies to new provider payout requests.","1",1,1000000),
        new("allow_signups","access","Allow new registrations","Turning this off blocks new account creation. Existing sign-in and password recovery remain available.","true",Toggle:true),
        new("maintenance","access","Pause new reservations","Pauses new workspace and expert session requests. Existing reservations, payments and account access remain available.","false",Toggle:true),
        new("points_per_jod","loyalty","Points per JOD","Used when completed activity first earns points. Existing awarded points are preserved.","10",0,10000,true),
        new("coupon_valid_days","loyalty","Coupon validity (days)","Applies when a new coupon is issued. Existing coupon expiry dates are preserved.","30",1,3650,true)
    ];
    public static PlatformSettingRule[] Group(string group) => Rules.Where(r => r.Group == group).ToArray();
    public static string Label(string group) => group switch { "fees" => "Fees & commissions", "bookings" => "Booking rules", "access" => "Platform access", _ => "Loyalty rules" };
}
public sealed class PlatformSettingInput
{
    [Required, StringLength(50)] public string Key { get; set; } = "";
    [Required, StringLength(200)] public string Value { get; set; } = "";
}
public sealed class PlatformSettingsEdit
{
    [Required, RegularExpression("^(fees|bookings|access|loyalty)$")] public string Group { get; set; } = "fees";
    [Required, StringLength(8192)] public string Token { get; set; } = "";
    [Required, MinLength(1), MaxLength(4)] public List<PlatformSettingInput> Entries { get; set; } = [];
}
public sealed record PlatformSettingDisplay(PlatformSettingRule Rule, string Value, bool IsDefault, DateTime? UpdatedAt, bool Invalid);
public sealed record PlatformSettingChange(string Key, string Label, string Before, string After, bool Toggle);
public sealed class PlatformSettingsPage
{
    public string Name { get; set; } = "";
    public string Group { get; set; } = "fees";
    public string? EditToken { get; set; }
    public string? ConfirmToken { get; set; }
    public List<PlatformSettingDisplay> Entries { get; set; } = [];
    public List<PlatformSettingChange> Changes { get; set; } = [];
    public List<AdminAuditResponse> History { get; set; } = [];
    public string? Error { get; set; }
}
