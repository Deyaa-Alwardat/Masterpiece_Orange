using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class UpdatePreferencesRequest : IValidatableObject
{
    [BindRequired] public bool EmailNotifications { get; set; } = true;
    [BindRequired] public bool BookingAlerts { get; set; } = true;
    [BindRequired] public bool MarketingEmails { get; set; }

    [BindRequired, Required, StringLength(40)]
    public string TimeZone { get; set; } = "Asia/Amman";

    [BindRequired, Required, RegularExpression("^(new|[A-Za-z0-9+/]{11}=)$", ErrorMessage = "Reload your settings and try again.")]
    public string Version { get; set; } = string.Empty;

    public static readonly IReadOnlyDictionary<string, string> TimeZones = new Dictionary<string, string>
    {
        ["Asia/Amman"] = "Amman · Jordan", ["Asia/Riyadh"] = "Riyadh · Saudi Arabia",
        ["Asia/Dubai"] = "Dubai · United Arab Emirates", ["Asia/Beirut"] = "Beirut · Lebanon",
        ["Africa/Cairo"] = "Cairo · Egypt", ["Europe/London"] = "London · United Kingdom",
        ["Europe/Paris"] = "Paris · France", ["America/New_York"] = "New York · United States",
        ["America/Los_Angeles"] = "Los Angeles · United States", ["Asia/Tokyo"] = "Tokyo · Japan",
        ["UTC"] = "Coordinated Universal Time · UTC"
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!TimeZones.ContainsKey(TimeZone))
            yield return new ValidationResult("Choose a time zone from the list.", [nameof(TimeZone)]);
    }
}

public sealed class CreateMemberSupportRequest : IValidatableObject
{
    public static readonly string[] Categories = ["General", "Billing", "Bookings", "Rewards & discounts", "Account", "Bug report"];

    [Required, StringLength(30)]
    public string Category { get; set; } = "General";

    [Required, StringLength(150, MinimumLength = 4)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(2000, MinimumLength = 10)]
    public string Message { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!Categories.Contains(Category, StringComparer.Ordinal))
            yield return new ValidationResult("Choose a support topic from the list.", [nameof(Category)]);
        if (string.IsNullOrWhiteSpace(Subject) || Subject.Trim().Length < 4 || Subject.Any(char.IsControl))
            yield return new ValidationResult("Add a subject of at least 4 characters.", [nameof(Subject)]);
        if (string.IsNullOrWhiteSpace(Message) || Message.Trim().Length < 10 || Message.Any(character => char.IsControl(character) && character is not ('\r' or '\n' or '\t')))
            yield return new ValidationResult("Describe your request in at least 10 characters.", [nameof(Message)]);
    }
}

public record UserPreferencesResponse(bool EmailNotifications, bool BookingAlerts, bool MarketingEmails, string TimeZone, string Version);

public sealed class SettingsPageViewModel
{
    public string PortalRole { get; set; } = "user";
    public ChangePasswordRequest Password { get; set; } = new();
    public IReadOnlyList<SettingsNotice> Notices { get; set; } = [];
    public BrowserPushState BrowserPush { get; set; } = new(false, false, null);
    public MemberNotice? Notice { get; set; }
    public UserProfileResponse? Profile { get; set; }
    public UpdatePreferencesRequest Edit { get; set; } = new();
    public CreateMemberSupportRequest Support { get; set; } = new();
    public IReadOnlyList<SupportTicketResponse> Tickets { get; set; } = [];
    public MemberSupportHistory? SupportHistory { get; set; }
    public string SavedTimeZone { get; set; } = "Asia/Amman";
    public string? LoadError { get; set; }

    public DateTime DisplayTime(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById(SavedTimeZone));
}

public sealed record SettingsNotice(int Id, string Title, string Body, DateTime CreatedAt, bool IsRead);

public sealed record MemberSupportHistory(string Status, int Page, int PageSize, int Open, int Answered, int Closed,
    IReadOnlyList<SupportTicketResponse> Tickets, int? SelectedId)
{
    public int Total => Open + Answered + Closed;
    public int Matching => Status switch { "open" => Open, "answered" => Answered, "closed" => Closed, _ => Total };
    public int Pages => Math.Max(1, (Matching - 1) / PageSize + 1);
    public int From => Tickets.Count == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int To => Tickets.Count == 0 ? 0 : From + Tickets.Count - 1;
}