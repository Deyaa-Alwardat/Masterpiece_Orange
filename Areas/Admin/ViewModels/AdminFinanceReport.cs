namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed record AdminFinanceCycle(string Key, string Label, int Count, decimal Gross, decimal Provider, decimal Platform);
public sealed record AdminFinanceDeadline(int Id, string Kind, string Payer, DateTime PayBy, decimal Amount)
{
    public string Reference => (Kind == "bookings" ? "BK-" : "EX-") + Id;
}
public sealed class AdminFinanceReport
{
    public int Days { get; init; }
    public DateTime From { get; init; }
    public DateTime Through { get; init; }
    public IReadOnlyList<AdminFinanceCycle> Cycles { get; init; } = [];
    public int ExpiringCount { get; init; }
    public int InvoiceReviews { get; init; }
    public int PayoutReviews { get; init; }
    public IReadOnlyList<AdminFinanceDeadline> Expiring { get; init; } = [];
}
