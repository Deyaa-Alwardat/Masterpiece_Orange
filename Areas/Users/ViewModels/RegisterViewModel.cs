using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public class RegisterViewModel
{
    [StringLength(64)]
    public string? EmailVerificationTicket { get; set; }

    [Required, StringLength(100, MinimumLength = 2)]
    [Display(Name = "Full name")]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression("^(user|expert|owner|company)$")]
    public string Role { get; set; } = "user";

    [StringLength(60)]
    public string? City { get; set; }

    [StringLength(100, MinimumLength = 3)]
    public string? Title { get; set; }

    [StringLength(120, MinimumLength = 2)]
    public string? CompanyName { get; set; }

    [StringLength(60)]
    public string? Industry { get; set; }

    [StringLength(60)]
    public string? VerificationDocumentType { get; set; }

    [StringLength(270)]
    public string? PortfolioUrl { get; set; }

    [MaxLength(3)]
    public List<string> VerificationDocumentTypes { get; set; } = [];

    public List<Microsoft.AspNetCore.Http.IFormFile> VerificationFiles { get; set; } = [];

    [Required, DataType(DataType.Password), MinLength(8), RegularExpression("^(?=.*[A-Za-z])(?=.*\\d).{8,128}$", ErrorMessage = "Use at least 8 characters with a letter and a number.")]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password))]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
