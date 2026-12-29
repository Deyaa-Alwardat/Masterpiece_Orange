using System.ComponentModel.DataAnnotations;
using System.Globalization;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed class OwnerBookingsQuery
{
    public string Tab { get; set; } = "bookings";
    public string Q { get; set; } = "";
    public string Status { get; set; } = "";
    public string When { get; set; } = "";
    public int? SpaceId { get; set; }
    public int Page { get; set; } = 1;

    public void Normalize()
    {
        Tab = Tab == "services" ? "services" : "bookings";
        Q = (Q ?? "").Trim();
        if (Q.Length > 80)
            Q = Q[..80];
        Status = (Tab == "services" ? new[]
        {
            "open",
            "progress",
            "done"
        }

        : new[]
        {
            "pending",
            "approved",
            "confirmed",
            "no_show_grace",
            "completed",
            "cancelled"
        }

        ).Contains(Status) ? Status : "";
        When = When is "upcoming" or "past" or "today" ? When : "";
        Page = Math.Max(1, Page);
    }
}

public abstract class OwnerBookingsShell
{
    public UserProfileResponse? Profile { get; set; }
    public string? LoadError { get; set; }
}

public sealed class OwnerBookingsPage : OwnerBookingsShell
{
    public OwnerBookingsQuery Query { get; set; } = new();
    public int Requests { get; set; }
    public int AwaitingPayment { get; set; }
    public int Today { get; set; }
    public int OpenServices { get; set; }
    public int Count { get; set; }
    public int Pages => Math.Max(1, (Count + 5) / 6);
    public List<OwnerSpaceChoice> Spaces { get; set; } = [];
    public List<OwnerReservation> Bookings { get; set; } = [];
    public List<OwnerDeskRequest> Services { get; set; } = [];
}

public sealed record OwnerSpaceChoice(int Id, string Name);
public sealed class OwnerReservation
{
    public int Id { get; set; }
    public string Guest { get; set; } = "";
    public string Space { get; set; } = "";
    public int SpaceId { get; set; }
    public string SpaceStatus { get; set; } = "";
    public DateOnly Date { get; set; }
    public DateTime CreatedAt { get; set; }
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }
    public string Duration { get; set; } = "daily";
    public string Status { get; set; } = "";
    public string Payment { get; set; } = "";
    public string? PaymentMethod { get; set; }
    public bool CompanyBooking { get; set; }
    public bool HasReview { get; set; }
    public int? People { get; set; }
    public decimal Base { get; set; }
    public decimal Addons { get; set; }
    public decimal PlatformFee { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal Retained { get; set; }
    public string? CancelReason { get; set; }
    public DateTime? ReviewBy { get; set; }
    public bool NoShowRecoveryEligible { get; set; }
    public DateTime? NoShowDeadline { get; set; }
    public DateTime? NoShowRecoveredAt { get; set; }
    public DateTime? PayBy { get; set; }
    public byte[] Version { get; set; } = [];
    public string Reference => "B-" + Id;
    public DateTime EndsAt => Date.ToDateTime(End.HasValue ? End.Value : TimeOnly.MinValue).AddDays(End.HasValue ? 0 : 1);
    public bool Ended => EndsAt <= BookingTime.JordanNow;

    public bool Allows(string action) => action switch
    {
        "approve" => Status == "pending" && !(ReviewBy<=DateTime.UtcNow) && Payment == "unpaid" && SpaceStatus == "active" && BookingTime.StartUtc(Date, Start) > DateTime.UtcNow,
        "decline" => Status == "pending" && !(ReviewBy<=DateTime.UtcNow) && Payment == "unpaid",
        "cancel" => Status is "approved" or "confirmed" && !(CompanyBooking && Payment == "paid") && !(Payment == "paid" && Ended),
        "noshow" => Status == "confirmed" && NoShowRecoveryEligible && NoShowDeadline == null && NoShowRecoveredAt == null &&
            Payment == "paid" && (CompanyBooking || PaymentMethod == "wallet") && Total > 0 && Ended && !HasReview && BookingTime.JordanNow < EndsAt.AddHours(24),
        _ => false
    };
    public string StatusLabel => CancelReason=="timeout"?"Review expired":Status=="pending"&&ReviewBy<=DateTime.UtcNow?"Review deadline passed":Status switch
    {
        "pending" => "Awaiting approval",
        "approved" => PayBy <= DateTime.UtcNow ? "Payment deadline passed" : "Awaiting payment",
        "confirmed" => Payment == "paid" ? "Paid & confirmed" : "Confirmed",
        "completed" => "Completed",
        "no_show_grace" => "Awaiting rebooking",
        _ => "Cancelled"
    };
    public string PaymentLabel => Payment switch
    {
        "paid" => "Paid",
        "invoiced" => "Company invoice",
        "refunded" => "Refunded",
        _ => "Unpaid"
    };

    public static string Money(decimal n) => n.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
}

public sealed class OwnerDeskRequest
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public int SpaceId { get; set; }
    public string Space { get; set; } = "";
    public string Guest { get; set; } = "";
    public string Unit { get; set; } = "";
    public string Service { get; set; } = "";
    public string? Note { get; set; }
    public string Status { get; set; } = "";
    public string BookingStatus { get; set; } = "";
    public string Payment { get; set; } = "";
    public byte[] BookingVersion { get; set; } = [];
    public DateOnly BookingDate { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool Allows(string action) => (BookingStatus is "confirmed" or "completed") && Payment == "paid" && (action == "progress" && Status == "open" || action == "done" && Status == "progress");
    public string StatusLabel => Status == "open" ? "Open" : Status == "progress" ? "In progress" : "Completed";
}

public sealed class OwnerBookingDetails : OwnerBookingsShell
{
    public OwnerReservation? Booking { get; set; }
    public OwnerDeskRequest? Service { get; set; }
    public List<string> Units { get; set; } = [];
    public List<OwnerBookingExtra> Extras { get; set; } = [];
    public string? Intent { get; set; }
    public string? ActionError { get; set; }
    public string? ReviewToken { get; set; }
    public bool ReturnToList { get; set; }
    public string Kind => Service is null ? "booking" : "service";
    public decimal Refund => Booking is null ? 0 : Intent == "noshow" ? Booking.Total - Math.Round(Booking.Total * .5m, 2) : Intent == "cancel" && Booking.Payment == "paid" ? Booking.Total : 0;
}

public sealed record OwnerBookingExtra(string Name, decimal Price);
public sealed class ConfirmOwnerBooking
{
    [Range(1, int.MaxValue)]
    public int Id { get; set; }

    [Required, RegularExpression("^(booking|service)$")]
    public string Kind { get; set; } = "booking";

    [Required, RegularExpression("^(approve|decline|cancel|noshow|progress|done)$")]
    public string Action { get; set; } = "";

    [Required, StringLength(8192)]
    public string ReviewToken { get; set; } = "";
    public bool AttestNoShow { get; set; }
    public bool ReturnToList { get; set; }
}
