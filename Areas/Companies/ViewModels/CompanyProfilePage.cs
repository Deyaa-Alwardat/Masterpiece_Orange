using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyProfilePage
{
    public UserProfileResponse? Profile { get; set; }
    public ChangePasswordRequest Password { get; set; } = new();
    public UpdateProfileRequest Personal { get; set; } = new();
    public CompanyProfileEdit CompanyEdit { get; set; } = new();
    public string CompanyStatus { get; set; } = "missing";
    public string CompanyName { get; set; } = "";
    public bool CanEditCompany => CompanyStatus is "approved" or "pending";
    public string? LoadError { get; set; }
}
public sealed class CompanyProfileEdit : IValidatableObject
{
    [Required, StringLength(120, MinimumLength = 2)] public string Name { get; set; } = "";
    [EmailAddress(ErrorMessage = "Enter a valid business contact email."), StringLength(150)] public string? ContactEmail { get; set; }
    [StringLength(60)] public string? Industry { get; set; }
    [StringLength(20)] public string? SizeRange { get; set; }
    [StringLength(60)] public string? City { get; set; }
    [StringLength(30)] public string? TaxId { get; set; }
    [StringLength(150)] public string? Website { get; set; }
    [Range(typeof(decimal), "0", "99999999.99")] public decimal MonthlyBudget { get; set; }
    [Required, StringLength(8192)] public string Token { get; set; } = "";
    public static readonly string[] Sizes = ["1-10", "11-50", "51-200", "201-500", "501+"];
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Name.Trim().Length < 2 || Name.Any(char.IsControl)) yield return new("Enter a company name of at least 2 characters.", [nameof(Name)]);
        if (!string.IsNullOrWhiteSpace(ContactEmail) && (ContactEmail.Any(c => c > 127 || char.IsControl(c)) || ContactEmail.Contains(' '))) yield return new("Enter a valid business contact email.", [nameof(ContactEmail)]);
        if (!string.IsNullOrWhiteSpace(City) && !UpdateProfileRequest.Governorates.Contains(City.Trim(), StringComparer.OrdinalIgnoreCase)) yield return new("Choose a governorate in Jordan.", [nameof(City)]);
        if (!string.IsNullOrWhiteSpace(SizeRange) && !Sizes.Contains(SizeRange)) yield return new("Choose a company size from the list.", [nameof(SizeRange)]);
        if (!string.IsNullOrWhiteSpace(TaxId) && !System.Text.RegularExpressions.Regex.IsMatch(TaxId.Trim(), "^[A-Za-z0-9-]{1,30}$")) yield return new("Use letters, digits and hyphens for the tax identifier.", [nameof(TaxId)]);
        if (!string.IsNullOrWhiteSpace(Website) && (!Uri.TryCreate(Website.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http") || string.IsNullOrWhiteSpace(uri.Host) || uri.UserInfo.Length > 0 || Website.Any(char.IsControl))) yield return new("Enter an absolute HTTP or HTTPS website address without credentials.", [nameof(Website)]);
        if (!string.IsNullOrEmpty(Industry) && Industry.Any(char.IsControl)) yield return new("Enter an industry without control characters.", [nameof(Industry)]);
        if (decimal.Round(MonthlyBudget, 2) != MonthlyBudget) yield return new("Use at most two decimal places for the budget.", [nameof(MonthlyBudget)]);
    }
}
