using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public class ApplyCompanyRequest
{
    [Required, StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(60)]
    public string? Industry { get; set; }

    [StringLength(20)]
    public string? SizeRange { get; set; }

    [StringLength(60)]
    public string? City { get; set; }

    [StringLength(30)]
    public string? TaxId { get; set; }

    [Url, StringLength(150)]
    public string? Website { get; set; }

    [Range(typeof(decimal), "0", "100000000")]
    public decimal MonthlyBudget { get; set; }
}

public class UpdateCompanyRequest : ApplyCompanyRequest { }

public class AddCompanyMemberRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [StringLength(80)]
    public string? JobTitle { get; set; }
}

public record CompanyApplicationResponse(int Id, string Name, string Status);
public record CompanyMemberResponse(int Id, int? UserId, string Name, string Email, string? JobTitle, bool IsAdmin);
public record CompanyProfileResponse(int Id, string Name, string? ContactEmail, string? Industry, string? SizeRange,
    string? City, string? TaxId, string? Website, decimal MonthlyBudget, string Status,
    IReadOnlyList<CompanyMemberResponse> Team);
