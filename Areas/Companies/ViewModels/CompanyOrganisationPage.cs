using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyOrganisationPage
{
    public CompanyBookingPage Account { get; set; } = new();
    public bool IsAdmin { get; set; }
    public bool DemoPaymentsEnabled { get; set; }
    public bool PayPalSandboxReady { get; set; }
    public Guid? OpenPayPalCheckoutId { get; set; }
    public bool PayPalInProgress { get; set; }
    public PayPalPayment? PayPalPayment { get; set; }
    public string PayPalClientId { get; set; } = "";
    public List<CompanyMember> Members { get; set; } = [];
    public List<CompanyInvoice> Invoices { get; set; } = [];
    public CompanyInvoice? Invoice { get; set; }
    public List<CompanyInvoiceLine> Lines { get; set; } = [];
    public decimal PromotionDiscount {get;set;}
    public List<InvoiceReferenceRow> Attempts { get; set; } = [];
    public string? Token { get; set; }
    public CompanyContactDraft Contact { get; set; } = new();
    public int Page { get; set; } = 1;
    public int Total { get; set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / 8.0));
    public string? Error { get; set; }
}
public sealed record InvoiceReferenceRow(int Id, string Reference, decimal Amount, string Status);
public sealed class CompanyContactDraft : IValidatableObject
{
    [Required, StringLength(100, MinimumLength=2)] public string Name { get; set; } = "";
    [Required, EmailAddress, StringLength(150)] public string Email { get; set; } = "";
    [StringLength(80)] public string? JobTitle { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length < 2 || Name.Any(char.IsControl) || JobTitle?.Any(char.IsControl)==true)
            yield return new("Enter a valid contact name and job title.");
        if (Email.Any(character => character > 127) || !MailAddress.TryCreate(Email,out var address) || address.Address != Email.Trim())
            yield return new("Enter a valid email address.");
    }
}
public sealed class CompanyTransferDraft
{
    [Range(1,int.MaxValue)] public int Id { get; set; }
    [Required,StringLength(4096)] public string Token { get; set; } = "";
    [RegularExpression("^[A-Za-z0-9][A-Za-z0-9 ._/-]{2,99}$")] public string? Reference { get; set; }
    [RegularExpression("^(cliq|card)$")] public string? DemoMethod { get; set; }
}
