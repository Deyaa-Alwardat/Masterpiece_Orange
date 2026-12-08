using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public class SaveSettingRequest
{
    [Required, StringLength(200)]
    public string Value { get; set; } = string.Empty;
}

public record SettingResponse(string Name, string Value, DateTime UpdatedAt);
