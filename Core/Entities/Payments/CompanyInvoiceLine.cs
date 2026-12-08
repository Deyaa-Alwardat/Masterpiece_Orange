namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class CompanyInvoiceLine
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public int? SubscriptionId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}
