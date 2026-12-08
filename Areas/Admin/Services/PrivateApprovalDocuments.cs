using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

// Verification uploads stay outside wwwroot and are always returned as authenticated attachments.
public sealed class PrivateApprovalDocuments(NexusDbContext db, IWebHostEnvironment environment)
{
    public async Task<(Stream Content, string MimeType, string FileName)?> OpenAsync(int actor, string stamp, int id, CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == actor && u.Role == "admin" && u.Status == "active" && u.SecurityStamp == stamp, ct))
            throw new UnauthorizedAccessException();
        var file = await db.ApprovalDocuments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
        if (file?.StorageUrl is null || !System.Text.RegularExpressions.Regex.IsMatch(file.StorageUrl, @"\A[0-9a-f]{32}\.(pdf|png|jpg|jpeg)\z")) return null;
        var folder = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "VerificationDocuments"));
        var path = Path.GetFullPath(Path.Combine(folder, file.StorageUrl));
        if (!path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
        FileStream? stream = null;
        try
        {
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0 || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return null;
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            if (stream.Length <= 0 || stream.Length > 10 * 1024 * 1024 || file.SizeBytes.HasValue && file.SizeBytes != stream.Length) { await stream.DisposeAsync(); return null; }
            var header = new byte[8]; var count = await stream.ReadAsync(header, ct); stream.Position = 0;
            var extension = Path.GetExtension(path);
            var mime = extension switch { ".pdf" => "application/pdf", ".png" => "image/png", _ => "image/jpeg" };
            var valid = extension == ".pdf" ? count >= 5 && System.Text.Encoding.ASCII.GetString(header, 0, 5) == "%PDF-"
                : extension == ".png" ? count >= 8 && header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
                : count >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255;
            if (!valid || file.MimeType != mime) { await stream.DisposeAsync(); return null; }
            var name = new string(Path.GetFileName(file.FileName).Where(c => !char.IsControl(c)).Take(100).ToArray());
            if (string.IsNullOrWhiteSpace(name)) name = $"document-{id}{extension}";
            return (stream, mime, name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { if (stream is not null) await stream.DisposeAsync(); return null; }
        catch { if (stream is not null) await stream.DisposeAsync(); throw; }
    }
}
