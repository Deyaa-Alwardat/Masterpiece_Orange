using System.Globalization;
using System.Text.Json;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed class OwnerFeedbackPage
{
    public UserProfileResponse? Profile { get; set; }
    public int? SpaceId { get; set; }
    public List<OwnerReviewSpace> Spaces { get; set; } = [];
    public string? LoadError { get; set; }
    public string Q { get; set; } = "";
    public string Sort { get; set; } = "newest";
    public int? Rating { get; set; }
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public int Total { get; set; }
    public int AllCount { get; set; }
    public decimal? Average { get; set; }
    public int FiveStarCount { get; set; }
    public int FiveStarShare => AllCount == 0 ? 0 : (int)Math.Round(100m * FiveStarCount / AllCount);
    public List<OwnerRatingCount> Distribution { get; set; } = [];
    public List<OwnerReviewItem> Items { get; set; } = [];
    public OwnerReviewItem? Selected { get; set; }
    public bool Filtered => Q.Length > 0 || Rating.HasValue || SpaceId.HasValue;
    public static string NormalSort(string? sort) => sort is "oldest" or "highest" or "lowest" ? sort : "newest";
}
public sealed record OwnerRatingCount(int Rating, int Count);
public sealed class OwnerReviewItem
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public int SpaceId { get; set; }
    public string Name { get; set; } = "";
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public string? Tags { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateOnly BookingDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    public string SpaceName { get; set; } = "";
    public bool CanContact { get; set; }
    public string DurationType { get; set; } = "";
    public string Initial => string.IsNullOrWhiteSpace(Name) ? "?" : StringInfo.GetNextTextElement(Name.Trim());
    public IReadOnlyList<string> Highlights
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Tags)) return [];
            IEnumerable<string> values;
            try { values = JsonSerializer.Deserialize<string[]>(Tags) ?? []; }
            catch (JsonException) { values = Tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); }
            return values.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct().Take(8).ToList();
        }
    }
}

public sealed record OwnerReviewSpace(int Id, string Name);
