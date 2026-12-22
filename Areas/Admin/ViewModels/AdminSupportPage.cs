namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed record AdminSupportRow(int Id, string Subject, string Category, string Status, string Name, string Role,
    DateTime CreatedAt, string Message, string? Reply);

public sealed class AdminSupportPage
{
    public string Status { get; set; } = "open";
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public IReadOnlyDictionary<string, int> Counts { get; set; } = new Dictionary<string, int>();
    public IReadOnlyList<AdminSupportRow> Rows { get; set; } = [];
    public AdminSupportRow? Selected { get; set; }
    public string? Error { get; set; }
    public string? Draft { get; set; }
}