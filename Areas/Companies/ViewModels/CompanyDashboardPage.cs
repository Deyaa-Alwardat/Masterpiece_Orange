using System.Globalization;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyDashboardPage
{
    public UserProfileResponse? Profile { get; set; }
    public string CompanyName { get; set; } = "";
    public string Status { get; set; } = "missing";
    public string? LoadError { get; set; }
    public bool Approved => Status == "approved";
    public decimal Budget { get; set; }
    public decimal Spend { get; set; }
    public decimal Remaining => Math.Max(0, Budget - Spend);
    public decimal OverBudget => Math.Max(0, Spend - Budget);
    public int BudgetPercent => Budget <= 0 ? 0 : (int)Math.Min(100, decimal.Round(Spend / Budget * 100));
    public int UpcomingCount { get; set; }
    public int AwaitingApproval { get; set; }
    public int AwaitingPayment { get; set; }
    public int TeamCount { get; set; }
    public int ReviewsDue { get; set; }
    public decimal Outstanding { get; set; }
    public int OpenInvoices { get; set; }
    public int OverdueInvoices { get; set; }
    public int OtherCurrencyInvoices { get; set; }
    public List<CompanyScheduleCard> Upcoming { get; set; } = [];
    public List<CompanyTeamCard> Team { get; set; } = [];
    public List<CompanyMonthSpend> Months { get; set; } = [];
    public List<CompanyInvoiceCard> Invoices { get; set; } = [];
    public static string StatusLabel(string value) => value switch
    {
        "confirmed" => "Confirmed", "completed" => "Completed", "cancelled" => "Cancelled", "no_show_grace" => "Awaiting rebooking",
        "pending" or "requested" => "Awaiting approval", "approved" => "Awaiting payment", "declined" => "Declined",
        "paid" => "Paid", "unpaid" => "Unpaid", "invoiced" => "Invoiced", "refunded" => "Refunded",
        "issued" => "Issued", "overdue" => "Overdue", "draft" => "Draft", _ => "Unavailable"
    };
    public static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
}
public sealed record CompanyScheduleCard(int Id, string Kind, string Title, DateOnly Date, TimeOnly? Time, string Status, string PaymentStatus, decimal Amount);
public sealed record CompanyTeamCard(string Name, string? JobTitle);
public sealed record CompanyMonthSpend(DateOnly Date, string Label, decimal Amount);
public sealed record CompanyInvoiceCard(int Id, string Number, decimal Total, string Status, DateTime? DueAt);
public sealed class CompanyDashboardDetails
{
    public CompanyDashboardPage Page { get; set; } = new();
    public CompanyScheduleCard? Reservation { get; set; }
    public CompanyInvoiceCard? Invoice { get; set; }
}
