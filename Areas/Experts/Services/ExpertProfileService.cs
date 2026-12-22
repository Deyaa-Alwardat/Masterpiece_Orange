using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Services;

public sealed class ExpertProfileService(NexusDbContext db, IUserProfileService profiles, IDataProtectionProvider protection)
{
    private readonly IDataProtector edits = protection.CreateProtector("Nexus.ExpertProfileEdit.v1");
    private sealed record EditReview(int UserId, string Stamp, string Snapshot, DateTime ExpiresAt);

    public async Task<ExpertProfilePage> LoadAsync(int userId, string stamp, CancellationToken ct)
    {
        var page = new ExpertProfilePage { Profile = await profiles.GetProfileAsync(userId, ct) };
        var expert = await db.Experts.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId, ct);
        if (expert is null || page.Profile is null) return page;
        var skills = await SkillNamesAsync(expert.Id, ct);
        page.Status = expert.Status; page.ExpertId = expert.Id;
        page.CanResubmit = expert.Status == "suspended" && await LatestReviewAsync(expert.Id, ct) == "rejected";
        page.Modes = await db.ExpertAvailability.AsNoTracking().Where(a => a.ExpertId == expert.Id).Select(a => a.Mode).Distinct().ToListAsync(ct);
        page.SuggestedSkills = await db.Skills.AsNoTracking().OrderBy(s => s.Name).Take(40).Select(s => s.Name).ToListAsync(ct);
        page.Edit = new() { Name = page.Profile.Name, Phone = page.Profile.Phone, City = page.Profile.City, Bio = page.Profile.Bio,
            RowVersion = Convert.ToBase64String(page.Profile.RowVersion), Title = expert.Title, HourlyRate = expert.HourlyRate,
            Experience = expert.Bio, SkillsText = string.Join(", ", skills),
            EditToken = edits.Protect(JsonSerializer.Serialize(new EditReview(userId, stamp,
                Snapshot(page.Profile.RowVersion, expert, skills), DateTime.UtcNow.AddHours(1)))) };
        return page;
    }

    public async Task SaveAsync(int userId, string stamp, ExpertProfileEdit form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), validateAllProperties: true);
        EditReview review;
        try { review = JsonSerializer.Deserialize<EditReview>(edits.Unprotect(form.EditToken))!; }
        catch (Exception ex) when (ex is CryptographicException or JsonException) { throw new DbUpdateConcurrencyException("Reload your profile and review the latest details."); }
        if (review is null || review.UserId != userId || review.Stamp != stamp || review.ExpiresAt <= DateTime.UtcNow)
            throw new DbUpdateConcurrencyException("Reload your profile and review the latest details.");
        // Validate and re-encode the image before opening a database transaction.
        var photo = form.AvatarUpload is null ? null : await ProfilePhotoService.ReadAsync(form.AvatarUpload, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.Status == "active" && u.Role == "expert", ct)
            ?? throw new ValidationException("Your expert account is unavailable.");
        var expert = await db.Experts.SingleOrDefaultAsync(e => e.UserId == userId, ct)
            ?? throw new ValidationException("Your expert profile is unavailable. Please contact support.");
        var originalSkills = await SkillNamesAsync(expert.Id, ct);
        if (user.SecurityStamp != stamp || !user.RowVersion.SequenceEqual(Convert.FromBase64String(form.RowVersion)) ||
            Snapshot(user.RowVersion, expert, originalSkills) != review.Snapshot)
            throw new DbUpdateConcurrencyException("This profile changed in another tab. Reload before saving.");

        // Explicit allowlist: email, role, approval, ratings and balances are never posted or assigned.
        user.Name = form.Name.Trim(); user.Phone = Clean(form.Phone); user.Bio = Clean(form.Bio);
        user.City = UpdateProfileRequest.Governorates.FirstOrDefault(g => string.Equals(g, form.City?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (photo is not null) user.AvatarImage = photo;
        else if (form.RemoveAvatar) user.AvatarImage = null;
        expert.Title = form.Title.Trim(); expert.Bio = Clean(form.Experience); expert.HourlyRate = form.HourlyRate;
        // SQL distinguishes a rejected approval request from the expert's suspended status.
        // Editing alone cannot remove a suspension. Resubmission is explicit and still needs admin approval.
        if (form.ResubmitForReview)
        {
            if (expert.Status != "suspended" || await LatestReviewAsync(expert.Id, ct) != "rejected")
                throw new ValidationException("This profile cannot be resubmitted. Please contact support.");
            expert.Status = "pending";
        }
        var names = form.ParseSkills();
        var links = await db.ExpertSkills.Where(s => s.ExpertId == expert.Id).ToListAsync(ct);
        var catalog = (await db.Skills.Where(s => names.Contains(s.Name)).ToListAsync(ct)).ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var name in names) if (!catalog.ContainsKey(name)) { var skill = new Skill { Name = name }; db.Skills.Add(skill); catalog.Add(name, skill); }
        await db.SaveChangesAsync(ct);
        db.ExpertSkills.RemoveRange(links);
        await db.SaveChangesAsync(ct);
        db.ExpertSkills.AddRange(names.Select(n => new ExpertSkill { ExpertId = expert.Id, SkillId = catalog[n].Id }));
        if (expert.Status == "pending" && !await db.ApprovalRequests.AnyAsync(a => a.ExpertId == expert.Id && a.Kind == "expert" && a.Status == "pending", ct))
        {
            var approval = new ApprovalRequest { SubmittedBy = userId, ExpertId = expert.Id, Kind = "expert", Status = "pending", Note = "Expert profile submitted for review", SubmittedAt = DateTime.UtcNow };
            db.ApprovalRequests.Add(approval);
            await db.SaveChangesAsync(ct);
            var admins = await db.Users.Where(u => u.Role == "admin" && u.Status == "active").Select(u => u.Id).ToListAsync(ct);
            foreach (var adminId in admins) db.Notifications.Add(new Notification { UserId = adminId, Type = "request", Title = "Expert application to review", Href = $"/Common/Notifications/Approval/{approval.Id}", Body = "An expert profile is ready for review." });
        }
        db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "expert_profile_updated", Detail = $"Expert profile {expert.Id} updated." });
        // Advance the account version even when only the public expert fields changed.
        db.Entry(user).Property(u => u.Name).IsModified = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private Task<List<string>> SkillNamesAsync(int expertId, CancellationToken ct) =>
        (from link in db.ExpertSkills.AsNoTracking() join skill in db.Skills.AsNoTracking() on link.SkillId equals skill.Id
         where link.ExpertId == expertId orderby skill.Name select skill.Name).ToListAsync(ct);
    private Task<string?> LatestReviewAsync(int expertId, CancellationToken ct) => db.ApprovalRequests.AsNoTracking()
        .Where(a => a.ExpertId == expertId && a.Kind == "expert").OrderByDescending(a => a.SubmittedAt).ThenByDescending(a => a.Id)
        .Select(a => a.Status).FirstOrDefaultAsync(ct);
    private static string Snapshot(byte[] userVersion, Expert expert, IEnumerable<string> skills) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(new { Version = Convert.ToBase64String(userVersion), expert.Id, expert.Title, expert.Bio,
            Rate = expert.HourlyRate.ToString("G29", CultureInfo.InvariantCulture), expert.Status, expert.HomeSpaceId,
            Skills = skills.OrderBy(s => s, StringComparer.Ordinal).ToArray() }))));
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
