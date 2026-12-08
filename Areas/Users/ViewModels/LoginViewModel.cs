using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public class LoginViewModel
{
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression("^(user|expert|owner|company|admin)$")]
    public string Role { get; set; } = "user";

    [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 1)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }
}
