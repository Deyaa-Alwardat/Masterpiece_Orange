using System.Globalization;
using System.Text.Json;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

public sealed class ExpertFeedbackPage
{
    public UserProfileResponse? Profile { get; set; }
    public string ExpertStatus { get; set; } = "missing";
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
    public List<ExpertRatingCount> Distribution { get; set; } = [];
    public List<ExpertReviewItem> Items { get; set; } = [];
    public ExpertReviewItem? Selected { get; set; }
    public bool Filtered => Q.Length > 0 || Rating.HasValue;
    public static string NormalSort(string? sort) => sort is "oldest" or "highest" or "lowest" ? sort : "newest";
}
public sealed record ExpertRatingCount(int Rating, int Count);
public sealed class ExpertReviewItem
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public string Name { get; set; } = "";
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public string? Tags { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateOnly SessionDate { get; set; }
    public TimeOnly SessionTime { get; set; }
    public string Mode { get; set; } = "";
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
