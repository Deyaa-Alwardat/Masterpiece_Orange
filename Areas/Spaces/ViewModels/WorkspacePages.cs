using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

public sealed record JordanGovernorate(string Key, string Name, string Shape, double X, double Y, string[] Cities);
public static class JordanGovernorates
{
    public static readonly JordanGovernorate[] All = [
        new("amman","Amman","JOAM",39,45,["Amman","عمان"]), new("irbid","Irbid","JOIR",20,25,["Irbid","إربد","اربد"]),
        new("zarqa","Zarqa","JOAZ",48,37,["Zarqa","الزرقاء"]), new("balqa","Balqa","JOBA",14,40,["Balqa","Salt","البلقاء","السلط"]),
        new("madaba","Madaba","JOMD",22,52,["Madaba","مادبا"]), new("karak","Karak","JOKA",21,66,["Karak","الكرك"]),
        new("tafilah","Tafilah","JOAT",20,76,["Tafilah","Tafila","الطفيلة"]), new("maan","Ma'an","JOMN",40,82,["Ma'an","Maan","Ma`an","معان"]),
        new("aqaba","Aqaba","JOAQ",10,92,["Aqaba","العقبة"]), new("mafraq","Mafraq","JOMA",63,20,["Mafraq","المفرق"]),
        new("jerash","Jerash","JOJA",30,24,["Jerash","Jarash","جرش"]), new("ajloun","Ajloun","JOAJ",9,31,["Ajloun","عجلون"])
    ];
    public static JordanGovernorate? Find(string? key) => All.FirstOrDefault(x => x.Key == key || x.Name.Equals(key, StringComparison.OrdinalIgnoreCase) || x.Cities.Contains(key, StringComparer.OrdinalIgnoreCase) || key == "ma-an" && x.Key == "maan");
}

public sealed class WorkspaceFilters
{
    public string Q { get; set; } = "";
    public string City { get; set; } = "";
    public string Type { get; set; } = "";
    public string Zone { get; set; } = "";
    public string Sort { get; set; } = "rating";
    public DateOnly? Date { get; set; }
    public bool AvailableOnly { get; set; }
    public bool InstantOnly { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinRating { get; set; }
    public int[] ServiceIds { get; set; } = [];
    public int Page { get; set; } = 1;
    public void Normalize(int window)
    {
        Q = (Q ?? "").Trim(); if (Q.Length > 80) Q = Q[..80];
        City = JordanGovernorates.Find(City)?.Key ?? "";
        Type = Type is "desk" or "private" or "team" ? Type : "";
        Zone = Zone is "quiet" or "social" ? Zone : "";
        Sort = Sort is "rating" or "price" or "price_desc" or "free" or "name" ? Sort : "rating";
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        if (!Date.HasValue || Date < today || Date > today.AddDays(window)) Date = DefaultDate;
        if (MaxPrice.HasValue) MaxPrice = Math.Clamp(decimal.Round(MaxPrice.Value, 2), 0, 100000);
        if (MinRating.HasValue) MinRating = MinRating.Value > 0 ? Math.Clamp(decimal.Round(MinRating.Value, 1), 0, 5) : null;
        ServiceIds = (ServiceIds ?? []).Where(id => id > 0).Distinct().Order().Take(20).ToArray();
        Page = Math.Max(1, Page);
    }
    public static DateOnly DefaultDate => DateOnly.FromDateTime(BookingTime.JordanNow).AddDays(BookingTime.JordanNow.TimeOfDay >= TimeSpan.FromHours(9) ? 1 : 0);
}

public class WorkspacePage
{
    public UserProfileResponse? Profile { get; set; }
    public string Title { get; set; } = "Workspaces";
    public string? Error { get; set; }
}
public sealed class WorkspaceCard
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Area { get; set; } = "";
    public string City { get; set; } = "";
    public string? Description { get; set; }
    public bool Instant { get; set; }
    public int? CoverImageId { get; set; }
    public decimal? Rating { get; set; }
    public decimal Price { get; set; }
    public int Units { get; set; }
    public int Free { get; set; }
    public List<bool> DeskAvailability { get; set; } = [];
    public List<string> Amenities { get; set; } = [];
}
public sealed class WorkspaceDirectoryPage : WorkspacePage
{
    public WorkspaceFilters Filters { get; set; } = new();
    public IReadOnlyList<WorkspaceCard> Items { get; set; } = [];
    public IReadOnlyList<WorkspaceCard> MapItems { get; set; } = [];
    public IReadOnlyList<WorkspaceServiceOption> Services { get; set; } = [];
    public IReadOnlyDictionary<string,int> GovernorateCounts { get; set; } = new Dictionary<string,int>();
    public int Count { get; set; }
    public decimal PriceCeiling { get; set; } = 100;
    public const int PageSize = 4;
    public int Pages => Math.Max(1, (Count + PageSize - 1) / PageSize);
    public int Window { get; set; } = 30;
}
public sealed record WorkspaceServiceOption(int Id, string Name);

public sealed class WorkspaceSchedule
{
    public DateOnly? Date { get; set; }
    public string DurationType { get; set; } = "daily";
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string Type { get; set; } = "";
    public string Zone { get; set; } = "";
    public void Defaults()
    {
        Date ??= WorkspaceFilters.DefaultDate;
        DurationType = DurationType == "hourly" ? "hourly" : "daily";
        if (DurationType == "daily") { StartTime = null; EndTime = null; }
        Type = Type is "desk" or "private" or "team" ? Type : "";
        Zone = Zone is "quiet" or "social" ? Zone : "";
    }
    public CreateBookingRequest Request(int spaceId) => new() { SpaceId = spaceId, BookingDate = Date!.Value, DurationType = DurationType, StartTime = StartTime, EndTime = EndTime, PersonalBooking = true };
}

public sealed class WorkspaceSelection : IValidatableObject
{
    [Range(1,int.MaxValue)] public int SpaceId { get; set; }
    public DateOnly BookingDate { get; set; }
    [Required, RegularExpression("^(daily|hourly)$")] public string DurationType { get; set; } = "daily";
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    [Required, MinLength(1), MaxLength(20)] public List<int> UnitIds { get; set; } = [];
    [Required, MaxLength(20)] public List<int> ServiceIds { get; set; } = [];
    [Range(1,100)] public int People { get; set; } = 1;
    [StringLength(30)] public string? OfferCode {get;set;}
    public CreateBookingRequest Request() => new() { SpaceId = SpaceId, BookingDate = BookingDate, DurationType = DurationType, StartTime = StartTime, EndTime = EndTime, UnitIds = UnitIds, ServiceIds = ServiceIds, People = People, PersonalBooking = true };
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (UnitIds is null || UnitIds.Any(x => x < 1) || UnitIds.Distinct().Count() != UnitIds.Count) yield return new("Choose each valid desk or room only once.", [nameof(UnitIds)]);
        if (ServiceIds is null || ServiceIds.Any(x => x < 1) || ServiceIds.Distinct().Count() != ServiceIds.Count) yield return new("Choose each valid add-on only once.", [nameof(ServiceIds)]);
    }
}
public sealed record WorkspaceUnit(int Id, string Code, string? Name, string Type, string? Zone, int Capacity, decimal Price, bool Available);
public static class WorkspaceUnitLabels
{
    // Display labels stay T01/P1/M1 even when SQL identities are not consecutive.
    public static Dictionary<int,string> Create(IEnumerable<WorkspaceUnit> units)
    {
        var labels = new Dictionary<int,string>();
        foreach (var group in units.GroupBy(u => u.Type))
        {
            var index = 0;
            foreach (var unit in group.OrderBy(u => u.Code))
            {
                index++;
                labels[unit.Id] = group.Key == "desk" ? $"T{index:00}" : (group.Key == "private" ? "P" : "M") + index;
            }
        }
        return labels;
    }
}
public sealed record WorkspaceAddon(int Id, string Name, decimal Price);
public sealed record WorkspaceFeedback(byte Rating, string? Comment, DateTime Date);
public sealed class WorkspaceDetailsPage : WorkspacePage
{
    public Space Space { get; set; } = new();
    public List<WorkspaceImage> Images { get; set; } = [];
    public WorkspaceSchedule Schedule { get; set; } = new();
    public WorkspaceSelection Selection { get; set; } = new();
    public IReadOnlyList<WorkspaceUnit> Units { get; set; } = [];
    public IReadOnlyList<WorkspaceAddon> Addons { get; set; } = [];
    public IReadOnlyList<string> Amenities { get; set; } = [];
    public IReadOnlyList<WorkspaceFeedback> Reviews { get; set; } = [];
    public decimal FeeRate { get; set; }
    public int Window { get; set; } = 30;
    public bool ScheduleValid { get; set; }
}
public sealed class WorkspaceReviewPage : WorkspacePage
{
    public int SpaceId { get; set; }
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public CreateBookingRequest Request { get; set; } = new();
    public WorkspacePrice Price { get; set; } = new(0,0,0,0,0);
    public IReadOnlyList<string> Units { get; set; } = [];
    public IReadOnlyList<string> Addons { get; set; } = [];
    public bool Instant { get; set; }
    public string? OfferCode {get;set;}
    public string Token { get; set; } = "";
}
public sealed class ReserveWorkspaceRequest
{
    [Required, StringLength(8192)] public string QuoteToken { get; set; } = "";
}

public sealed record WorkspaceImage(int Id,string Kind,bool IsCover = false);
