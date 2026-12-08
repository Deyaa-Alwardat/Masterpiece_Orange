using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyFeedbackQuery
{
    public string Tab { get; set; } = "pending";
    public string Kind { get; set; } = "all";
    public string Q { get; set; } = "";
    public int Page { get; set; } = 1;
    public void Normalize()
    {
        Tab = Tab == "given" ? "given" : "pending";
        Kind = Kind is "spaces" or "sessions" ? Kind : "all";
        Q = (Q ?? "").Trim(); if (Q.Length > 80) Q = Q[..80];
        Page = Math.Max(1, Page);
    }
}

public sealed class CompanyFeedbackPage
{
    public CompanyBookingPage Account { get; set; } = new();
    public CompanyFeedbackQuery Filters { get; set; } = new();
    public int PendingCount { get; set; }
    public int SubmittedCount { get; set; }
    public double? Average { get; set; }
    public int Matches { get; set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Matches / 8.0));
    public List<CompanyFeedbackEntry> Items { get; set; } = [];
    public CompanyFeedbackTarget? Target { get; set; }
    public CompanyReviewDraft Form { get; set; } = new();
    public bool CanSubmit { get; set; } = true;
    public string? Error { get; set; }
}

public sealed class CompanyFeedbackTarget
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public DateOnly Date { get; set; }
    public TimeOnly? Time { get; set; }
    public string Duration { get; set; } = "";
    public string Status { get; set; } = "";
    public string Payment { get; set; } = "";
    public byte[] Version { get; set; } = [];
}

public sealed class CompanyFeedbackEntry
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string Reference => (Kind == "spaces" ? "B-" : "S-") + Id;
    public string Title { get; set; } = "";
    public DateOnly Date { get; set; }
    public int? ReviewId { get; set; }
    public byte? Rating { get; set; }
    public string? Comment { get; set; }
    public string? Tags { get; set; }
    public DateTime? SubmittedAt { get; set; }
}

public sealed class CompanyReviewDraft : IValidatableObject
{
    public static readonly string[] AllowedTags = ["Professional", "Helpful", "Clear communication", "Good value", "Comfortable space"];
    public static IEnumerable<string> TagsFor(string kind) => AllowedTags.Where(tag => kind == "spaces" || tag != "Comfortable space");
    [Range(1, int.MaxValue)] public int Id { get; set; }
    [Required] public string Kind { get; set; } = "spaces";
    [Required, StringLength(4096)] public string Token { get; set; } = "";
    [Range(1, 5)] public byte Rating { get; set; }
    [StringLength(1000)] public string? Comment { get; set; }
    public List<string> Tags { get; set; } = [];
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Kind is not ("spaces" or "sessions")) yield return new("Choose a valid reservation type.", [nameof(Kind)]);
        if (Comment?.Any(character => char.IsControl(character) && character is not ('\r' or '\n' or '\t')) == true)
            yield return new("Remove control characters from your review.", [nameof(Comment)]);
        if (Tags is null || Tags.Count > 3 || Tags.Any(tag => !TagsFor(Kind).Contains(tag)))
            yield return new("Choose up to 3 available highlights.", [nameof(Tags)]);
    }
}
