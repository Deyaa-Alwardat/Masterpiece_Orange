namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class CompanyInvoice
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string Currency { get; set; } = "JOD";
    public decimal Total { get; set; }
    public string Status { get; set; } = "draft";
    public DateTime? IssuedAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
