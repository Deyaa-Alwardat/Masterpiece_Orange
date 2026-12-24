using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

public sealed class ExpertMeetingsQuery
{
    public string? Tab { get; set; }
    [StringLength(80)] public string? Q { get; set; }
    public int Page { get; set; } = 1;
}
public sealed class ExpertMeetingsPage
{
    public UserProfileResponse? Profile { get; set; }
    public string? LoadError { get; set; }
    public string ExpertStatus { get; set; } = "missing";
    public string Tab { get; set; } = "requests";
    public string Q { get; set; } = "";
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public int Total { get; set; }
    public int Requests { get; set; }
    public int Upcoming { get; set; }
    public int AwaitingPayment { get; set; }
    public int Completed { get; set; } public int Closed { get; set; }
    public int All { get; set; }
    public decimal EarnedNet { get; set; }
    public List<ExpertMeetingItem> Items { get; set; } = [];
    public ExpertMeetingItem? Selected { get; set; }
    public string Intent { get; set; } = "";
    public string? ActionError { get; set; }
    public string ReviewToken { get; set; } = "";
    public static string NormalTab(string? tab) => tab is "requests" or "upcoming" or "payment" or "completed" or "closed" or "all" ? tab : "requests";
}
public sealed class ExpertMeetingItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Topic { get; set; } = "";
    public DateOnly Date { get; set; }
    public DateTime CreatedAt { get; set; }
    public TimeOnly Time { get; set; }
    public string Mode { get; set; } = "";
    public string? Location { get; set; }
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public string? PaymentMethod { get; set; }
    public string ExpertStatus { get; set; } = "";
    public bool CompanyBooking { get; set; }
    public DateTime? PayBy { get; set; }
    public decimal Total { get; set; }
    public decimal BaseFee { get; set; }
    public decimal Commission { get; set; }
    public decimal RetainedFee { get; set; }
    public string? CancellationReason { get; set; }
    public decimal? Net { get; set; }
    public byte[] Version { get; set; } = [];
    public DateTime StartUtc => BookingTime.StartUtc(Date, Time);
    public DateTime EndUtc => StartUtc.AddHours(1);
    public bool CanApprove => ExpertStatus == "approved" && Status == "requested" && PaymentStatus == "unpaid" && StartUtc > DateTime.UtcNow;
    public bool CanDecline => ExpertStatus == "approved" && Status == "requested" && PaymentStatus == "unpaid";
    public bool CanCancel => (Status is "requested" or "approved" or "confirmed") && StartUtc > DateTime.UtcNow &&
        !(CompanyBooking && PaymentStatus == "paid") && (PaymentStatus != "paid" || PaymentMethod == "wallet");
    public bool CanJoin => ExpertStatus == "approved" && Mode == "online" && Status == "confirmed" && PaymentStatus == "paid" &&
        DateTime.UtcNow >= StartUtc.AddMinutes(-15) && DateTime.UtcNow < EndUtc;
    public string StatusLabel => Status == "approved" && PayBy <= DateTime.UtcNow ? "Payment expired" : Status switch
    {
        "requested" => "Awaiting approval", "approved" => "Awaiting payment", "confirmed" => "Confirmed",
        "completed" => "Completed", "declined" => "Declined", "cancelled" => "Cancelled", _ => "Unavailable"
    };
    public string PaymentLabel => PaymentStatus switch { "paid"=>"Paid", "unpaid"=>"Unpaid", "invoiced"=>"Invoiced", "refunded"=>"Refunded", _=>"Unavailable" };
    public bool Allows(string action) => action switch { "approve"=>CanApprove, "decline"=>CanDecline, "cancel"=>CanCancel, _=>false };
}
public sealed class ConfirmExpertMeeting
{
    [Range(1,int.MaxValue)] public int Id { get; set; }
    [Required,RegularExpression("^(approve|decline|cancel)$")] public string Action { get; set; } = "";
    [Required,StringLength(4096)] public string ReviewToken { get; set; } = "";
    [RegularExpression("^(requests|upcoming|payment|completed|closed|all)$")] public string ReturnTab { get; set; } = "all";
}
