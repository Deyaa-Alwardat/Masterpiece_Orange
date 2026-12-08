using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed class AdminReviewsQuery
{
    [RegularExpression("^(all|spaces|sessions)$")] public string Kind { get; set; } = "all";
    [StringLength(100)] public string? Search { get; set; }
    [Range(1, 5)] public int? Rating { get; set; }
    [RegularExpression("^(user|owner|expert|company|admin)$")] public string? AuthorRole { get; set; }
    [RegularExpression("^(all|included|excluded)$")] public string Eligibility { get; set; } = "all";
    [RegularExpression("^(newest|oldest|highest|lowest)$")] public string Sort { get; set; } = "newest";
    [Range(1, 1000000)] public int Page { get; set; } = 1;
    public int FilterCount => (Kind != "all" ? 1 : 0) + (string.IsNullOrWhiteSpace(Search) ? 0 : 1) + (Rating.HasValue ? 1 : 0) + (AuthorRole is null ? 0 : 1) + (Eligibility != "all" ? 1 : 0);
}

// A projection for this page only: no account secrets, avatars or meeting room codes.
public sealed class AdminReviewItem
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public int ReservationId { get; set; }
    public int ProviderId { get; set; }
    public int AuthorId { get; set; }
    public int CustomerId { get; set; }
    public string Author { get; set; } = "";
    public string AuthorRole { get; set; } = "";
    public string Provider { get; set; } = "";
    public string ProviderStatus { get; set; } = "";
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public string? Tags { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }
    public string Duration { get; set; } = "";
    public string Status { get; set; } = "";
    public string Payment { get; set; } = "";
    public int? CompanyId { get; set; }
    public bool Included { get; set; }
    public string ReservationReference => (Kind == "spaces" ? "BK-" : "EX-") + ReservationId;
    public string ReservationKind => Kind == "spaces" ? "bookings" : "sessions";
    public string KindLabel => Kind == "spaces" ? "Workspace review" : "Expert session review";
    public string[] Highlights => (Tags ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().Take(3).ToArray();
    public string RatingText => Rating + " / 5";
}
public sealed record AdminReviewRating(int Rating, int Count);
public sealed class AdminReviewsPage
{
    public string Name { get; set; } = "";
    public AdminReviewsQuery Query { get; set; } = new();
    public List<AdminReviewItem> Items { get; set; } = [];
    public List<AdminReviewRating> Spread { get; set; } = [];
    public int Total { get; set; }
    public int Included { get; set; }
    public int Excluded => Math.Max(0, Total - Included);
    public decimal? Average { get; set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / 12.0));
    public AdminReviewItem? Item { get; set; }
    public string? EligibilityReason { get; set; }
    public int ProviderCount { get; set; }
    public decimal? ProviderAverage { get; set; }
    public string? Error { get; set; }
    public static string Money(decimal? value) => value?.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) ?? "—";
    public static string Reason(AdminReviewItem item)
    {
        if (item.Included) return "This review meets the same reservation and payment rules used for provider ratings.";
        if (item.AuthorId != item.CustomerId) return "The review author does not match the reservation account.";
        if (item.Status != "completed") return "The reservation is not completed.";
        if (item.Payment is not ("paid" or "refunded")) return "The reservation has no eligible payment.";
        return "The reservation has not ended under the current rating rules.";
    }
}
