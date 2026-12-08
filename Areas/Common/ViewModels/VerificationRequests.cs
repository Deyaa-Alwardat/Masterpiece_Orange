using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

public class SubmitVerificationRequest
{
    [Required, StringLength(60, MinimumLength = 2)]
    public string DocumentType { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Note { get; set; }

    [Required, MinLength(1), MaxLength(3)]
    public List<IFormFile> Files { get; set; } = [];
}

public record VerificationDocumentResponse(int Id, string FileName, string? MimeType, int? SizeBytes);
public record VerificationResponse(int Id, string Role, string DocumentType, string Status, string? Note,
    DateTime SubmittedAt, IReadOnlyList<VerificationDocumentResponse> Documents);
