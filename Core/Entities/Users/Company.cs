namespace NEXUS_Masterpiece_Orange.Core.Entities.Users;

public class Company
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactEmail { get; set; }
    public string? Industry { get; set; }
    public string? SizeRange { get; set; }
    public string? City { get; set; }
    public string? TaxId { get; set; }
    public string? Website { get; set; }
    public decimal MonthlyBudget { get; set; } = 0m;
    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; }
}
