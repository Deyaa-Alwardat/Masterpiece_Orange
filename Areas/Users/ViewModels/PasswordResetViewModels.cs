using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class ForgotPasswordViewModel
{
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [RegularExpression("^(user|expert|owner|company|admin)$")]
    public string Role { get; set; } = "user";
}

public sealed class ResetPasswordViewModel
{
    // Presentation only; the token's owner determines the actual account role.
    [Required, RegularExpression("^(user|expert|owner|company|admin)$")]
    public string Role { get; set; } = "user";

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(128, MinimumLength = 40)]
    public string Token { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), MinLength(8), RegularExpression("^(?=.*[A-Za-z])(?=.*\\d).{8,128}$", ErrorMessage = "Use at least 8 characters with a letter and a number.")]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = string.Empty;
}
