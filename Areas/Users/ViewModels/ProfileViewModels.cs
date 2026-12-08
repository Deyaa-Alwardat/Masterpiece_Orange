using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public class UpdateProfileRequest : IValidatableObject
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(60)]
    public string? City { get; set; }

    [StringLength(500)]
    public string? Bio { get; set; }

    [Required, RegularExpression("^[A-Za-z0-9+/]{11}=$", ErrorMessage = "Reload your profile and try again.")]
    public string RowVersion { get; set; } = string.Empty;

    public IFormFile? AvatarUpload { get; set; }
    public bool RemoveAvatar { get; set; }

    public static readonly string[] Governorates = ["Amman", "Ajloun", "Aqaba", "Balqa", "Irbid", "Jerash", "Karak", "Ma'an", "Madaba", "Mafraq", "Tafilah", "Zarqa"];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Name.Trim().Length < 2 || Name.Any(char.IsControl))
            yield return new ValidationResult("Enter a full name of at least 2 characters.", [nameof(Name)]);
        if (!string.IsNullOrWhiteSpace(Phone) &&
            (!System.Text.RegularExpressions.Regex.IsMatch(Phone.Trim(), @"^\+?[0-9 ()-]+$") || Phone.Count(char.IsAsciiDigit) is < 7 or > 15))
            yield return new ValidationResult("Enter a valid phone number with 7–15 digits.", [nameof(Phone)]);
        if (!string.IsNullOrWhiteSpace(City) && !Governorates.Contains(City.Trim(), StringComparer.OrdinalIgnoreCase))
            yield return new ValidationResult("Choose a governorate in Jordan.", [nameof(City)]);
        if (AvatarUpload is not null && RemoveAvatar)
            yield return new ValidationResult("Choose a new photo or remove the current photo, not both.", [nameof(AvatarUpload)]);
    }
}

public sealed class ChangePasswordRequest
{
    [Required, StringLength(128), DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, StringLength(128, MinimumLength = 8), DataType(DataType.Password)]
    [RegularExpression("^(?=.*[A-Za-z])(?=.*\\d).{8,128}$", ErrorMessage = "Use 8–128 characters with a letter and a number.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, StringLength(128), Compare(nameof(NewPassword)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public enum PasswordChangeResult { Success, IncorrectPassword, SamePassword, AccountUnavailable }

public record UserProfileResponse(int Id, string Name, string Email, string Role, string? Phone, string? City, string? Bio,
    DateTime CreatedAt, bool HasAvatar, byte[] RowVersion);

