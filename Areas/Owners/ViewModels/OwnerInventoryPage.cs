using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed class OwnerInventoryPage
{
    public UserProfileResponse? Profile { get; set; }
    public string? LoadError { get; set; }
    public string Q { get; set; } = "";
    public string Status { get; set; } = "";
    public int Page { get; set; } = 1;
    public int Count { get; set; }
    public const int PageSize = 3;
    public int Pages => Math.Max(1, (Count + PageSize - 1) / PageSize);
    public List<OwnerInventoryCard> Items { get; set; } = [];
    public Space? Selected { get; set; }
    public bool RemovalPending { get; set; }
    public bool Archived { get; set; }
    public bool RemovalLocked => RemovalPending || Archived;
    public List<OwnerUnitCard> Units { get; set; } = [];
    public List<OwnerImageCard> Images { get; set; } = [];
    public List<OwnerAmenityOption> Amenities { get; set; } = [];
    public List<OwnerAddonEdit> Addons { get; set; } = [];
    public OwnerSpaceEdit Edit { get; set; } = new();
    public OwnerUnitEdit UnitEdit { get; set; } = new();
    public string? Dialog { get; set; }
    public int Step { get; set; } = 1;
    public List<string> SetupIssues { get; set; } = [];
    public bool IsSetupDraft => Selected?.Status is "draft" or "rejected";
    public int MaxSetupStep => IsSetupDraft && SetupIssues.Count > 0
        ? SetupIssues.Min(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.StepForIssue) : 4;
    public List<string> IssuesForStep(int step) => SetupIssues
        .Where(issue => NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.StepForIssue(issue) == step).ToList();
    public bool HasCover => Images.Any(i => i.Kind == "photo" && i.IsCover);
    public object? Visual { get; set; }
    public OwnerUnitBatch Batch { get; set; } = new();
}

public sealed record OwnerInventoryCard(int Id, string Name, string City, string Area, string Status, decimal Daily, decimal Hourly, int Units, int Blocked, int? Cover)
{
    public byte[] RowVersion { get; init; } = [];
    public bool CanDeleteDraft { get; set; }
    public bool RemovalPending { get; set; }
    public bool Archived { get; set; }
    public int Desks { get; init; }
    public int PrivateRooms { get; init; }
    public int MeetingRooms { get; init; }
    public decimal? Rating { get; init; }
    public List<string> Amenities { get; set; } = [];
}
public sealed record OwnerUnitCard(Unit Unit, bool HasReservations);
public sealed record OwnerImageCard(int Id, string Kind, bool IsCover = false);
public sealed record OwnerAmenityOption(int Id, string Label, bool Selected);
public sealed class OwnerSpaceEdit : IValidatableObject
{
    [Range(0, int.MaxValue)]
    public int Id { get; set; }

    [StringLength(16)]
    public string? Version { get; set; }

    [StringLength(4096)]
    public string? CreateToken { get; set; }

    [Required, StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = "";

    [Required, StringLength(80, MinimumLength = 2)]
    public string Area { get; set; } = "";

    [BindRequired, Required, StringLength(60)]
    public string City { get; set; } = "Amman";

    [BindRequired, Range(1, 100000, ErrorMessage = "Enter a daily price between 1 and 100,000 JOD.")]
    public decimal DailyPrice { get; set; } = 8;

    [BindRequired, Range(typeof(decimal), "0.5", "100000", ErrorMessage = "Enter an hourly price between 0.50 and 100,000 JOD.")]
    public decimal HourlyPrice { get; set; } = 1.5m;

    [Required(ErrorMessage = "Enter the workspace address."), StringLength(200)]
    public string? Address { get; set; }

    [Required(ErrorMessage = "Add a map pin for this workspace."), StringLength(1000)]
    public string? MapLocation { get; set; }

    [Required(ErrorMessage = "Enter a short workspace description."), StringLength(500)]
    public string? Description { get; set; }
    [BindRequired] public TimeOnly Opens { get; set; } = new(9, 0);
    [BindRequired] public TimeOnly Closes { get; set; } = new(18, 0);
    public bool InstantApproval { get; set; }
    public List<int> AmenityIds { get; set; } = [];
    public List<OwnerAddonEdit> Addons { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceLocation.TryParse(MapLocation, out var pin) || pin is null)
            yield return new(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceLocation.ValidationMessage, [nameof(MapLocation)]);
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length < 2 || Name.Any(char.IsControl))
            yield return new("Enter a clear workspace name.", [nameof(Name)]);
        if (string.IsNullOrWhiteSpace(Area) || Area.Trim().Length < 2 || Area.Any(char.IsControl))
            yield return new("Enter a clear neighbourhood.", [nameof(Area)]);
        if (string.IsNullOrWhiteSpace(City) || !UpdateProfileRequest.Governorates.Contains(City.Trim(), StringComparer.OrdinalIgnoreCase))
            yield return new("Choose a governorate in Jordan.", [nameof(City)]);
        if (Closes <= Opens || Opens.Ticks % TimeSpan.TicksPerMinute != 0 || Closes.Ticks % TimeSpan.TicksPerMinute != 0)
            yield return new("Closing time must be later than opening time on the same day.", [nameof(Closes)]);
        if (decimal.Round(DailyPrice, 2) != DailyPrice || decimal.Round(HourlyPrice, 2) != HourlyPrice)
            yield return new("Prices must use at most two decimal places.", [nameof(DailyPrice), nameof(HourlyPrice)]);
        if (AmenityIds.Count > 60 || AmenityIds.Distinct().Count() != AmenityIds.Count || Addons.Count > 40 || Addons.Select(a => a.Id).Distinct().Count() != Addons.Count)
            yield return new("Choose each valid amenity and add-on once.");
    }
}

public sealed class OwnerAddonEdit
{
    [Range(1, int.MaxValue)]
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool Enabled { get; set; }

    [Range(0, 100000)]
    public decimal Price { get; set; }
}

public sealed class OwnerUnitEdit : IValidatableObject
{
    public const int MeetingRoomCapacity = 30;
    public const int MaximumHallCapacity = 100;
    public bool CreateEventHall { get; set; }

    [Range(1, int.MaxValue)]
    public int SpaceId { get; set; }

    [Range(0, int.MaxValue)]
    public int Id { get; set; }

    [Required, StringLength(16)]
    public string Version { get; set; } = "";

    [Required, RegularExpression("^[A-Za-z0-9-]{1,10}$")]
    public string Code { get; set; } = "";

    [StringLength(60)]
    public string? Name { get; set; }

    [Required, RegularExpression("^(desk|private|team)$")]
    public string Type { get; set; } = "desk";

    [RegularExpression("^(quiet|social)$")]
    public string? Zone { get; set; } = "quiet";

    [Range(1, MaximumHallCapacity)]
    public int Capacity { get; set; } = 1;

    [Range(typeof(decimal), "0.5", "100000")]
    public decimal? DailyPrice { get; set; }

    [Range(typeof(decimal), "0.5", "100000")]
    public decimal? HourlyPrice { get; set; }
    public bool Blocked { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Type == "desk" && Capacity != 1 || Type == "private" && Capacity > 8)
            yield return new("Desks seat one person and private rooms seat up to eight.", [nameof(Capacity)]);
        if (CreateEventHall && (Id != 0 || Type != "team" || Capacity <= MeetingRoomCapacity))
            yield return new($"Event halls seat {MeetingRoomCapacity + 1} to {MaximumHallCapacity} people.", [nameof(Capacity)]);
        if (DailyPrice.HasValue && decimal.Round(DailyPrice.Value, 2) != DailyPrice || HourlyPrice.HasValue && decimal.Round(HourlyPrice.Value, 2) != HourlyPrice)
            yield return new("Prices must use at most two decimal places.", [nameof(DailyPrice), nameof(HourlyPrice)]);
    }
}

public sealed class OwnerDraftDelete
{
    [Range(1, int.MaxValue)] public int SpaceId { get; set; }
    [Required, StringLength(16)] public string Version { get; set; } = "";
    [BindRequired] public bool Confirmed { get; set; }
}

public sealed class OwnerInventoryAction
{
    [Range(1, int.MaxValue)]
    public int SpaceId { get; set; }

    [Required, StringLength(16)]
    public string Version { get; set; } = "";

    [Required, RegularExpression("^(pause|resume|remove-image|submit|return-draft|make-cover)$")]
    public string Action { get; set; } = "";

    [Range(0, int.MaxValue)]
    public int ImageId { get; set; }
}

public sealed class OwnerImageUpload
{
    [Range(1, int.MaxValue)]
    public int SpaceId { get; set; }

    [Required, StringLength(16)]
    public string Version { get; set; } = "";

    [Required, RegularExpression("^(photo|floor)$")]
    public string Kind { get; set; } = "photo";

    [Required]
    public IFormFile File { get; set; } = null!;
}

public sealed class OwnerPhotoUpload
{
    [Range(1, int.MaxValue)] public int SpaceId { get; set; }
    [Required, StringLength(16)] public string Version { get; set; } = "";
    [Required, MinLength(1), MaxLength(5)] public List<IFormFile> Files { get; set; } = [];
}
