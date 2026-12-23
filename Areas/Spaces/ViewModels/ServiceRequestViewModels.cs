using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

public class CreateServiceRequest
{
    [Range(1, int.MaxValue)]
    public int BookingId { get; set; }

    [Range(1, int.MaxValue)]
    public int UnitId { get; set; }

    [Range(1, int.MaxValue)]
    public int ServiceId { get; set; }

    [StringLength(300)]
    public string? Note { get; set; }
}

public class UpdateServiceRequestStatus
{
    [Required, RegularExpression("^(progress|done)$")]
    public string Status { get; set; } = string.Empty;
}

public record ServiceRequestResponse(int Id, int BookingId, int UnitId, string UnitLabel,
    int ServiceId, string ServiceName, string? Note, string Status, DateTime CreatedAt);

public record MemberDeskChoice(int BookingId, int UnitId, string SpaceName, string UnitName, DateOnly Date, TimeOnly? Start, TimeOnly? End);
public record DeskCatalogItem(int Id, string Code, string Name);
public record MemberDeskServicesPage(IReadOnlyList<MemberDeskChoice> Choices, IReadOnlyList<DeskCatalogItem> Catalog, IReadOnlyList<ServiceRequestResponse> History, string? Error = null);
