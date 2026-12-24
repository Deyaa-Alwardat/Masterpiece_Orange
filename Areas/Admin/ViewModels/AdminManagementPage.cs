using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed class AdminManagementQuery
{
    [RegularExpression("^(accounts|bookings|sessions)$")] public string Tab { get; set; } = "accounts";
    [StringLength(100)] public string? Search { get; set; }
    [RegularExpression("^(user|owner|expert|company|admin)$")] public string? Role { get; set; }
    [RegularExpression("^(active|pending|suspended|requested|approved|confirmed|no_show_grace|completed|cancelled|declined)$")] public string? Status { get; set; }
    [Range(1, 1000000)] public int Page { get; set; } = 1;
}

// Only the fields needed for administration are selected; never password hashes or session secrets.
public sealed class AdminManagementRecord
{
    public int Id { get; set; }
    public string Kind { get; set; } = "accounts";
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string Status { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Payment { get; set; } = "";
    public string? Method { get; set; }
    public int? CompanyId { get; set; }
    public DateOnly? Date { get; set; }
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }
    public string Duration { get; set; } = "";
    public decimal Total { get; set; }
    public string? Topic { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool NoShowRecoveryEligible { get; set; }
    public DateTime? NoShowDeadline { get; set; }
    public DateTime? NoShowRecoveredAt { get; set; }
    public byte[] Version { get; set; } = [];
    public string Reference => Kind == "accounts" ? $"ACC-{Id}" : Kind == "bookings" ? $"BK-{Id}" : $"EX-{Id}";
    public DateTime BookingEnd => Date!.Value.ToDateTime(End.HasValue ? End.Value : TimeOnly.MinValue).AddDays(End.HasValue ? 0 : 1);
    public bool HasEnded => Date is not null && (Kind == "bookings"
        ? Date.Value.ToDateTime(End.HasValue ? End.Value : TimeOnly.MinValue).AddDays(End.HasValue ? 0 : 1)
        : Date.Value.ToDateTime(Start ?? TimeOnly.MinValue).AddHours(1)) <= NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.JordanNow;
}

public sealed class AdminManagementPage
{
    public string Name { get; set; } = "";
    public AdminManagementQuery Query { get; set; } = new();
    public List<AdminManagementRecord> Records { get; set; } = [];
    public int Total { get; set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / 12.0));
    public AdminManagementRecord? Record { get; set; }
    public bool IsSelf { get; set; }
    public string? EditToken { get; set; }
    public string? ConfirmToken { get; set; }
    public string? Action { get; set; }
    public string? NewRole { get; set; }
    public string? NewStatus { get; set; }
    public string? Explanation { get; set; }
    public decimal Refund { get; set; }
    public List<string> Actions { get; set; } = [];
    public string? Error { get; set; }
    public static readonly string[] Roles = ["user", "owner", "expert", "company", "admin"];
    public static readonly string[] AccountStates = ["active", "pending", "suspended"];
    public static string RoleLabel(string role) => role switch
    { "user" => "Member", "owner" => "Space owner", "expert" => "Expert", "company" => "Company", "admin" => "Administrator", _ => role };
    public static string StatusLabel(string status) => status switch
    { "draft" => "Draft", "withdrawn" => "Withdrawn by owner", "active" => "Active", "pending" => "Pending", "suspended" => "Suspended", "requested" => "Requested", "rejected" => "Rejected", "succeeded" => "Successful", "failed" => "Failed", "approved" => "Approved", "confirmed" => "Confirmed", "completed" => "Completed", "no_show_grace" => "Awaiting rebooking", "cancelled" => "Cancelled", "declined" => "Declined", "paid" => "Paid", "unpaid" => "Unpaid", "invoiced" => "Invoiced", "refunded" => "Refunded", _ => status };
    public static string ActionLabel(string action) => action switch
    {
        "approve" => "Approve request", "reject" => "Decline request", "cancel" => "Cancel reservation",
        "complete" => "Mark completed", "noshow" => "Record no-show", "account-change" => "Confirm account change", _ => action
    };
}

public sealed class ReviewAdminAccount
{
    [Required, StringLength(4096)] public string Token { get; set; } = "";
    [Required, RegularExpression("^(user|owner|expert|company|admin)$")] public string Role { get; set; } = "";
    [Required, RegularExpression("^(active|pending|suspended)$")] public string Status { get; set; } = "";
}
public sealed class ConfirmAdminOperation
{
    public bool AttestNoShow { get; set; }
    [Required, StringLength(4096)] public string Token { get; set; } = "";
}
public sealed class AdminOperationException(string message) : Exception(message);
