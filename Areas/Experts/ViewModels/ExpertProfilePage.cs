using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

public sealed class ExpertProfilePage
{
    public UserProfileResponse? Profile { get; set; }
    public string? LoadError { get; set; }
    public string Status { get; set; } = "missing";
    public int ExpertId { get; set; }
    public bool CanResubmit { get; set; }
    public ExpertProfileEdit Edit { get; set; } = new();
    public List<string> SuggestedSkills { get; set; } = [];
    public List<string> Modes { get; set; } = [];
}

// Reuse the account's name/phone/governorate/photo validation and safe image decoder.
public sealed class ExpertProfileEdit : UpdateProfileRequest, IValidatableObject
{
    [Required, StringLength(100, MinimumLength = 3)] public string Title { get; set; } = "";
    [Range(typeof(decimal), "1", "10000")] public decimal HourlyRate { get; set; }
    [Required, StringLength(1200)] public string SkillsText { get; set; } = "";
    [StringLength(1000)] public string? Experience { get; set; }
    [Required, StringLength(4096)] public string EditToken { get; set; } = "";
    public bool ResubmitForReview { get; set; }

    public new IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var result in base.Validate(context)) yield return result;
        if (Title.Trim().Length < 3 || Title.Any(char.IsControl))
            yield return new("Add a professional headline of at least 3 characters.", [nameof(Title)]);
        if (HourlyRate != decimal.Round(HourlyRate, 2))
            yield return new("Use no more than two decimal places for the session rate.", [nameof(HourlyRate)]);
        var skills = ParseSkills();
        if (skills.Length is < 1 or > 20 || skills.Any(s => s.Length > 60 || s.Any(char.IsControl)))
            yield return new("Enter 1–20 specialties, each 60 characters or fewer, separated by commas.", [nameof(SkillsText)]);
    }

    public string[] ParseSkills() => SkillsText.Split([',', '،'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
}
