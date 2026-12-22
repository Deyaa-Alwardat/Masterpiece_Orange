namespace NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

public sealed record ExpertReportRow(string Label, int Count, decimal CustomerPaid, decimal Completed, decimal Upcoming)
{
    public decimal Net => Completed + Upcoming;
}
public sealed record ExpertReportPayment(int Id, bool Online, DateTime PaidInAmman, DateOnly Visit, decimal CustomerPaid, decimal Net, bool Earned);
public sealed record ExpertReport(int Days, DateTime From, DateTime Through, string? Mode,
    IReadOnlyList<ExpertReportRow> Rows, IReadOnlyList<ExpertReportPayment> Recent, int NeedsReview, int WaitingForPayment)
{
    public int Count => Rows.Sum(r => r.Count);
    public decimal CustomerPaid => Rows.Sum(r => r.CustomerPaid);
    public decimal Completed => Rows.Sum(r => r.Completed);
    public decimal Upcoming => Rows.Sum(r => r.Upcoming);
    public decimal Net => Completed + Upcoming;
    public int FollowUp => NeedsReview + WaitingForPayment;
    public string SessionMode => Mode == "online" ? "Online" : Mode == "inperson" ? "In person" : "All sessions";
}

