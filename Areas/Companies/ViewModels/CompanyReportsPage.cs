using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyReportsQuery
{
    public int Days { get; set; } = 90;
    public string Kind { get; set; } = "all";
    public string Payment { get; set; } = "all";
    public int Page { get; set; } = 1;

    public void Normalize()
    {
        Days = Days is 7 or 30 or 365 ? Days : 90;
        Kind = Kind is "spaces" or "sessions" ? Kind : "all";
        Payment = Payment is "paid" or "unpaid" ? Payment : "all";
        Page = Math.Max(1, Page);
    }
}

public sealed class CompanyReportsPage
{
    public CompanyBookingPage Account { get; set; } = new();
    public CompanyReportsQuery Filters { get; set; } = new();
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public DateTime GeneratedAt { get; set; } = BookingTime.JordanNow;
    public CompanyReportTotals Totals { get; set; } = new();
    public IReadOnlyList<NEXUS_Masterpiece_Orange.Areas.Common.Services.BuyerReportKind> Breakdown { get; set; } = [];
    public List<CompanyReportMonth> Months { get; set; } = [];
    public List<CompanyReportGroup> Spaces { get; set; } = [];
    public List<CompanyReportGroup> People { get; set; } = [];
    public List<CompanyReportRow> Rows { get; set; } = [];
    public string? Error { get; set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Totals.Count / 8.0));
    public decimal ChartMaximum => Math.Max(1m, Months.Select(m => m.Paid).DefaultIfEmpty().Max());
}

public sealed class CompanyReportTotals
{
    public int Count { get; set; }
    public int WorkspaceCount { get; set; }
    public int SessionCount { get; set; }
    public int UnitCount { get; set; }
    public decimal Paid { get; set; }
    public decimal Unpaid { get; set; }
}

public sealed class CompanyReportRow
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string Reference => (Kind == "spaces" ? "B-" : "S-") + Id;
    public int ProviderId { get; set; }
    public string Name { get; set; } = "";
    public int RepresentativeId { get; set; }
    public string Representative { get; set; } = "";
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "";
    public string Payment { get; set; } = "";
    public DateTime? PayBy { get; set; }
    public decimal Total { get; set; }
    public int Units { get; set; }
    public string StatusLabel => CompanyDashboardPage.StatusLabel(Status);
    public string PaymentLabel => Payment == "paid" ? "Paid" : Payment == "invoiced" ? "Invoiced" : "Unpaid";
}

public sealed class CompanyReportMonth
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }
    public decimal Paid { get; set; }
    public decimal Unpaid { get; set; }
    public string Label => $"{Year:D4}-{Month:D2}";
}

public sealed class CompanyReportGroup
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public decimal Paid { get; set; }
    public decimal Unpaid { get; set; }
}

public sealed class CompanyReportExport
{
    public List<CompanyReportRow> Rows { get; set; } = [];
    public bool Truncated { get; set; }
}
