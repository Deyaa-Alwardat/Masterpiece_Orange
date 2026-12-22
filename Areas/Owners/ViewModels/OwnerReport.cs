namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed record OwnerReportSpace(int Id, string Name);
public sealed record OwnerReportRow(string Label, int Count, decimal CustomerPaid, decimal Completed, decimal Upcoming)
{
    public decimal Net => Completed + Upcoming;
}
public sealed record OwnerReportPayment(int Id, string Space, DateTime PaidInAmman, DateOnly Visit, bool Company,
    decimal CustomerPaid, decimal Net, bool Earned);
public sealed record OwnerReport(
    int Days, DateTime From, DateTime Through, int? SpaceId, IReadOnlyList<OwnerReportSpace> Spaces,
    IReadOnlyList<OwnerReportRow> Rows, IReadOnlyList<OwnerReportPayment> Recent,
    int NeedsApproval, int WaitingForPayment, int OpenServices)
{
    public int Count => Rows.Sum(r => r.Count);
    public decimal CustomerPaid => Rows.Sum(r => r.CustomerPaid);
    public decimal Completed => Rows.Sum(r => r.Completed);
    public decimal Upcoming => Rows.Sum(r => r.Upcoming);
    public decimal Net => Completed + Upcoming;
    public int FollowUp => NeedsApproval + WaitingForPayment + OpenServices;
    public string Workspace => Spaces.FirstOrDefault(s => s.Id == SpaceId)?.Name ?? "All my workspaces";
}

