using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public class VerificationDocumentService(NexusDbContext db, IWebHostEnvironment environment, ILogger<VerificationDocumentService>? logger = null)
{
    private const long MaximumFileSize = 5 * 1024 * 1024;
    private string PrivateFolder => Path.Combine(environment.ContentRootPath, "App_Data", "VerificationDocuments");

    // Return the latest verification request and its private document metadata.
    public async Task<VerificationResponse?> GetMineAsync(int userId, CancellationToken ct)
    {
        var request = await db.ApprovalRequests.AsNoTracking().Where(item => item.SubmittedBy == userId && item.Kind == "verification")
            .OrderByDescending(item => item.SubmittedAt).FirstOrDefaultAsync(ct);
        return request is null ? null : await MapAsync(request, ct);
    }

    // Save up to three validated documents and submit them for admin review.
    public async Task<VerificationResponse> SubmitAsync(int userId, SubmitVerificationRequest form, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active" &&
            (item.Role == "expert" || item.Role == "owner" || item.Role == "company"), ct)
            ?? throw new InvalidOperationException("Only active experts, workspace owners and companies can submit verification documents.");
        var portfolioUrl = VerificationDocumentRules.ValidatePortfolioUrl(user.Role, form.PortfolioUrl);
        var types = VerificationDocumentRules.Resolve(user.Role, form.DocumentTypes, form.DocumentType, form.Files.Count, portfolioUrl is not null);
        var evidence = (portfolioUrl is null ? types : types.Append("Portfolio link")).Distinct().ToArray();
        var summary = string.Join(", ", evidence);
        if (form.Files.Count > 0) await ValidateFilesAsync(form.Files, ct);
        var existing = await db.ApprovalRequests.AnyAsync(item => item.SubmittedBy == userId && item.Kind == "verification" && item.Status == "pending", ct);
        if (existing) throw new InvalidOperationException("A verification request is already waiting for review.");

        var stored = new List<(string Path, ApprovalDocument Record)>();
        Directory.CreateDirectory(PrivateFolder);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var commitStarted = false;
        try
        {
            var note = portfolioUrl is not null ? VerificationDocumentRules.PortfolioNote(portfolioUrl)
                : string.IsNullOrWhiteSpace(form.Note) ? user.Role : $"{user.Role}: {form.Note.Trim()}";
            if (note.Length > 300) note = note[..300];
            var request = new ApprovalRequest
            {
                SubmittedBy = userId,
                Kind = "verification",
                DocType = evidence.Length == 1 ? evidence[0] : "Multiple document types",
                Status = "pending",
                Note = note,
                SubmittedAt = DateTime.UtcNow
            };
            db.ApprovalRequests.Add(request);
            await db.SaveChangesAsync(ct);

            for (var index = 0; index < form.Files.Count; index++)
            {
                var file = form.Files[index];
                var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
                var expectedType = ExpectedMimeType(extension)!;
                var safeName = Path.GetFileName(file.FileName).Trim();
                if (safeName.Length > 80) safeName = safeName[^80..];
                var storageName = Guid.NewGuid().ToString("N") + extension;
                var path = Path.Combine(PrivateFolder, storageName);
                var document = new ApprovalDocument
                {
                    ApprovalId = request.Id,
                    DocumentType = types[index],
                    FileName = safeName,
                    MimeType = expectedType,
                    SizeBytes = checked((int)file.Length),
                    StorageUrl = storageName
                };
                stored.Add((path, document));
                await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    await file.CopyToAsync(output, ct);
                db.ApprovalDocuments.Add(document);
            }

            db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "verification_submitted", Detail = $"{user.Role} submitted {form.Files.Count} verification file(s)." });
            var admins = await db.Users.Where(item => item.Role == "admin" && item.Status == "active").Select(item => item.Id).ToListAsync(ct);
            foreach (var adminId in admins)
                db.Notifications.Add(new Notification { UserId = adminId, Type = "request", Title = "Verification documents to review", Href = $"/Common/Notifications/Approval/{request.Id}", Body = $"{user.Name} submitted verification evidence: {summary}." });
            await db.SaveChangesAsync(ct);
            var response = await MapAsync(request, ct) ?? throw new InvalidOperationException("The verification request could not be loaded.");
            commitStarted = true;
            await tx.CommitAsync(ct);
            return response;
        }
        catch
        {
            if (!commitStarted)
            {
                foreach (var item in stored)
                {
                    try { if (File.Exists(item.Path)) File.Delete(item.Path); }
                    catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
                    { logger?.LogWarning("Could not delete orphaned verification file {FileName}: {ErrorType}.", Path.GetFileName(item.Path), cleanupError.GetType().Name); }
                }
            }
            throw;
        }
    }

    // Validate documents before a new account is written, so invalid uploads cannot leave a half-created registration.
    public async Task ValidateFilesAsync(IReadOnlyList<Microsoft.AspNetCore.Http.IFormFile> files, CancellationToken ct)
    {
        if (files.Count is < 1 or > 3) throw new InvalidOperationException("Upload between one and three documents.");
        foreach (var file in files)
        {
            var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
            var expectedType = ExpectedMimeType(extension);
            if (expectedType is null || file.Length is <= 0 or > MaximumFileSize ||
                !string.Equals(file.ContentType, expectedType, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Documents must be PDF, PNG or JPEG files up to 5 MB each.");
            if (!await HasValidSignatureAsync(file, extension, ct))
                throw new InvalidOperationException("One of the files does not match its document type.");
        }
    }

    private static string? ExpectedMimeType(string extension) => extension switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        _ => null
    };

    private async Task<VerificationResponse?> MapAsync(ApprovalRequest request, CancellationToken ct)
    {
        var docs = await db.ApprovalDocuments.AsNoTracking().Where(item => item.ApprovalId == request.Id)
            .OrderBy(item => item.Id).Select(item => new VerificationDocumentResponse(item.Id, item.FileName, item.MimeType, item.SizeBytes, item.DocumentType ?? request.DocType))
            .ToListAsync(ct);
        var role = request.Note?.Split(':', 2)[0] ?? "member";
        var note = request.Note?.Contains(": ", StringComparison.Ordinal) == true ? request.Note[(request.Note.IndexOf(": ", StringComparison.Ordinal) + 2)..] : null;
        return new VerificationResponse(request.Id, role, request.DocType ?? "Document", request.Status,
            note, request.SubmittedAt, docs);
    }

    private static async Task<bool> HasValidSignatureAsync(Microsoft.AspNetCore.Http.IFormFile file, string extension, CancellationToken ct)
    {
        var header = new byte[8];
        await using var stream = file.OpenReadStream();
        var length = await stream.ReadAsync(header.AsMemory(0, header.Length), ct);
        return extension switch
        {
            ".pdf" => length >= 5 && header.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            ".png" => length == 8 && header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            _ => false
        };
    }
}
