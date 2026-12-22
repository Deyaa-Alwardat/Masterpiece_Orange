using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed class OwnerUnitBatch : IValidatableObject
{
    [Range(1, int.MaxValue)] public int SpaceId { get; set; }
    [Required, StringLength(16)] public string Version { get; set; } = "";
    [Range(0, 200)] public int Desks { get; set; }
    [Range(0, 200)] public int PrivateRooms { get; set; }
    [Range(0, 200)] public int TeamRooms { get; set; }
    [Range(1, 8)] public int PrivateCapacity { get; set; } = 2;
    [Range(2, OwnerUnitEdit.MeetingRoomCapacity)] public int TeamCapacity { get; set; } = 6;
    [RegularExpression("^(quiet|social)$")] public string Zone { get; set; } = "quiet";
    public bool UseTotals { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Desks + PrivateRooms + TeamRooms > 200 || (!UseTotals && Desks + PrivateRooms + TeamRooms < 1))
            yield return new("Add between 1 and 200 desks and rooms in total.");
    }
}
