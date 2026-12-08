using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

public class CreateSupportTicketRequest
{
    [Required, StringLength(30, MinimumLength = 2)]
    public string Category { get; set; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 3)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(2000, MinimumLength = 5)]
    public string Message { get; set; } = string.Empty;
}

public class RespondSupportTicketRequest
{
    [Required, RegularExpression("^(answered|closed)$")]
    public string Status { get; set; } = "answered";

    [StringLength(2000)]
    public string? Reply { get; set; }
}

public record SupportTicketResponse(int Id, string Category, string Subject, string Message,
    string Status, string? Reply, DateTime CreatedAt);
