using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyBookingsPage
{
    public CompanyBookingPage Account { get; set; } = new();
    public MemberBookingsQuery Filters { get; set; } = new();
    public List<CompanyReservationItem> Items { get; set; } = [];
    public int SpaceCount { get; set; }
    public int SessionCount { get; set; }
    public int Matches { get; set; }
    public int Pages => Math.Max(1, (Matches + 7) / 8);
    public string? Error { get; set; }
    public CompanyReservationItem? Detail { get; set; }
    public List<string> Units { get; set; } = [];
    public List<string> Services { get; set; } = [];
    public int? InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? InvoiceStatus { get; set; }
    public bool TransferPending { get; set; }
    public string? CancelToken { get; set; }
    public int? RefundTicketId { get; set; }
    public string? RefundTicketStatus { get; set; }
    public string? RefundTicketReply { get; set; }
    public DateTime? RefundTicketCreatedAt { get; set; }
}

public sealed class CompanyReservationItem
{
    public int Id { get; set; }
    public string Kind { get; set; } = "spaces";
    public string Reference => (Kind == "spaces" ? "B-" : "S-") + Id;
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public string BookedBy { get; set; } = "";
    public DateOnly Date { get; set; }
    public DateTime CreatedAt { get; set; }
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }
    public string Duration { get; set; } = "daily";
    public string? Topic { get; set; }
    public string? Mode { get; set; }
    public int? People { get; set; }
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public decimal Base { get; set; }
    public decimal Fee { get; set; }
    public decimal Addons { get; set; }
    public decimal Discount {get;set;}
    public decimal Total { get; set; }
    public decimal Penalty { get; set; }
    public string? CancelReason { get; set; }
    public DateTime? ReviewBy { get; set; }
    public bool NoShowRecoveryEligible { get; set; }
    public DateTime? NoShowDeadline { get; set; }
    public DateTime? NoShowRecoveredAt { get; set; }
    public DateTime? PayBy { get; set; }
    public byte[] Version { get; set; } = [];
    public DateTime StartsAt => BookingTime.StartUtc(Date, Start);
    public bool Expired => Status == "approved" && PayBy.HasValue && PayBy <= DateTime.UtcNow;
    public bool CanRecover => Kind == "spaces" && Status == "no_show_grace" && NoShowRecoveryEligible && NoShowDeadline > DateTime.UtcNow && NoShowRecoveredAt == null;
    public bool CanCancel => !(Status=="pending"&&ReviewBy<=DateTime.UtcNow) && (Status is "pending" or "requested" or "approved" or "confirmed") && (PaymentStatus is "unpaid" or "invoiced") && StartsAt > DateTime.UtcNow;
    public string StatusLabel => CancelReason=="timeout"?"Review expired":Status=="pending"&&ReviewBy<=DateTime.UtcNow?"Review deadline passed":Expired ? "Payment expired" : CancelReason=="noshow"&&Status=="cancelled"?"Closed (no-show)":CompanyDashboardPage.StatusLabel(Status);
    public string PaymentLabel => PaymentStatus switch { "paid" => "Paid", "invoiced" => "Unpaid company invoice", "refunded" => "Refunded", _ => "Not charged" };
}

public sealed class ConfirmCompanyCancellation
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    [Required, RegularExpression("^(spaces|sessions)$")] public string Kind { get; set; } = "spaces";
    [Required, StringLength(4096)] public string Token { get; set; } = "";
}
