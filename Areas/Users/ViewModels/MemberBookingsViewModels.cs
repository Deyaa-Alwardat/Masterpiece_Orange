using System.ComponentModel.DataAnnotations;
using System.Globalization;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class MemberBookingsQuery
{
    public string Tab { get; set; } = "spaces";
    public string Group { get; set; } = "upcoming";
    public string Status { get; set; } = "";
    public string Q { get; set; } = "";
    public int Page { get; set; } = 1;
    public void Normalize()
    {
        Tab = Tab == "sessions" ? "sessions" : "spaces";
        Group = new[] { "upcoming", "past", "cancelled", "all" }.Contains(Group) ? Group : "upcoming";
        Status = new[] { "pending", "requested", "approved", "confirmed", "no_show_grace", "completed", "cancelled", "declined", "expired", "summary" }.Contains(Status) ? Status : "";
        if(Status=="summary"){Tab="sessions";Group="all";}
        Q = (Q ?? "").Trim();
        if (Q.Length > 80) Q = Q[..80];
        Page = Math.Max(1, Page);
    }
}

public class MemberBookingsPage
{
    public UserProfileResponse? Profile { get; set; }
    public string? LoadError { get; set; }
    public string Title { get; set; } = "My bookings";
    public string Subtitle { get; set; } = "Your spaces and expert sessions, organised in one place.";
}

public sealed class MemberBookingsIndex : MemberBookingsPage
{
    public MemberBookingsQuery Filters { get; set; } = new();
    public IReadOnlyList<MemberBookingItem> Items { get; set; } = [];
    public int SpaceCount { get; set; }
    public int SessionCount { get; set; }
    public int SessionSummaryCount {get;set;}
    public int UpcomingCount { get; set; }
    public int PaymentCount { get; set; }
    public int RecoveryCount { get; set; }
    public int MatchCount { get; set; }
    public int Pages => Math.Max(1, (MatchCount + 7) / 8);
}

public sealed class MemberBookingItem
{
    public int Id { get; set; }
    public string Kind { get; set; } = "spaces";
    public string Reference => (Kind == "spaces" ? "B-" : "S-") + Id;
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public string City { get; set; } = "";
    public string? Address { get; set; }
    public int? SpaceId { get; set; }
    public int? ExpertId { get; set; }
    public bool CompanyBooking { get; set; }
    public bool HasSessionSummary {get;set;}
    // Hydrated from the existing active-member desk-service eligibility query for this page.
    public bool CanRequestDeskAssistance { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string Duration { get; set; } = "daily";
    public string Mode { get; set; } = "space";
    public string? Topic { get; set; }
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public string? PaymentMethod { get; set; }
    public decimal BaseFee { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal AddonsFee { get; set; }
    public decimal Commission { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal Penalty { get; set; }
    public decimal RecordedWalletRefund { get; set; }
    public string? CancelReason { get; set; }
    public DateTime? ReviewBy { get; set; }
    public DateTime? NoShowDeadline { get; set; }
    public DateTime? NoShowRecoveredAt { get; set; }
    public DateTime? PayBy { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public DateTime StartsAt => BookingTime.StartUtc(Date, StartTime);
    public bool Started => StartsAt <= DateTime.UtcNow;
    public bool Expired => Status == "approved" && PayBy.HasValue && PayBy <= DateTime.UtcNow;
    public bool Active => Status is "pending" or "requested" or "approved" or "confirmed";
    public bool CanRecover => Kind == "spaces" && Status == "no_show_grace" && !CompanyBooking && NoShowDeadline > DateTime.UtcNow && NoShowRecoveredAt == null;
    public bool CanCancel => Active && NoShowRecoveredAt == null && !(Status=="pending"&&ReviewBy<=DateTime.UtcNow) && !Started && !CompanyBooking;
    public bool CanPay => Status == "approved" && PaymentStatus == "unpaid" && !Expired && !Started && !CompanyBooking;
    public bool CanJoin => Kind == "sessions" && Mode == "online" && Status == "confirmed" && PaymentStatus == "paid" &&
        DateTime.UtcNow >= StartsAt.AddMinutes(-15) && DateTime.UtcNow < StartsAt.AddHours(1);
    public string StatusLabel => CancelReason=="timeout"?"Review expired":Status=="pending"&&ReviewBy<=DateTime.UtcNow?"Review deadline passed":Expired ? "Payment expired" : Status switch
    {
        "pending" or "requested" => "Awaiting approval", "approved" => "Awaiting payment", "confirmed" => "Confirmed",
        "completed" => "Completed", "no_show_grace" => "Awaiting rebooking", "cancelled" => "Cancelled", "declined" => "Declined", _ => "Unavailable"
    };
    public bool HasRefundOutcome => !CompanyBooking && Status == "cancelled" && PaymentStatus is "paid" or "refunded";
    public bool RefundMatchesRecord => HasRefundOutcome && Penalty >= 0 && Penalty <= Total && RecordedWalletRefund == Total - Penalty;
    public decimal NetRecordedPayment => Total - RecordedWalletRefund;
    public string PaymentLabel => CompanyBooking ? "Company invoice" :
        HasRefundOutcome && !RefundMatchesRecord ? "Refund needs review" :
        HasRefundOutcome && RecordedWalletRefund > 0 && Penalty > 0 ? "Partially refunded to wallet" :
        HasRefundOutcome && (PaymentStatus == "refunded" || Total > 0 && RecordedWalletRefund == Total) ? "Refunded to wallet" :
        Status == "cancelled" && PaymentStatus == "unpaid" ? "Not charged" : PaymentStatus switch
    { "paid" => "Paid", "refunded" => "Refunded to wallet", "invoiced" => "Company invoice", _ => "Not paid yet" };
    public string Tone => Expired ? "muted" : Status is "confirmed" or "completed" ? "mint" : Status is "cancelled" or "declined" ? "muted" : Status == "approved" ? "violet" : "amber";
    public static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}

public sealed class MemberBookingDetails : MemberBookingsPage
{
    public MemberBookingItem? Item { get; set; }
    public IReadOnlyList<string> Units { get; set; } = [];
    public IReadOnlyList<string> Services { get; set; } = [];
    public NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels.MemberDeskServicesPage? DeskAssistance { get; set; }
    public string Intent { get; set; } = "";
    public string? ReviewToken { get; set; }
    public decimal Refund { get; set; }
    public decimal CancellationPenalty { get; set; }
    public decimal WalletBalance { get; set; }
    public NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.OfferValidationResponse? CouponPreview { get; set; }
    public string? CouponError { get; set; }
    public decimal WalletPayable => CouponPreview?.PayableAmount ?? Item?.Total ?? 0m;
    public int CancellationHours { get; set; } = 24;
    public string? ActionError { get; set; }
}

public sealed class ConfirmMemberBookingAction
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    [Required, RegularExpression("^(spaces|sessions)$")] public string Kind { get; set; } = "";
    [Required, StringLength(4096)] public string ReviewToken { get; set; } = "";
}

public sealed record MemberCouponBookingChoice(MemberBookingItem Item, NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.OfferValidationResponse Discount);

public sealed class MemberCouponUsePage : MemberBookingsPage
{
    public int CouponId { get; set; }
    public string CouponTitle { get; set; } = "";
    public string BookingType { get; set; } = "Workspaces and expert sessions";
    public decimal MinSpend { get; set; }
    public string? CouponNotice { get; set; }
    public IReadOnlyList<MemberCouponBookingChoice> Choices { get; set; } = [];
    public int Page { get; set; } = 1;
    public bool CanGoBack => Page > 1;
    public bool CanGoNext { get; set; }
}
