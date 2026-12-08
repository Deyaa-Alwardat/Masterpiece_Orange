using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

// Personal changes never grant access or change an administrator's email/role.
public sealed class AdminProfileService(NexusDbContext db, IUserProfileService profiles)
{
    public sealed record Session(string Name, string Stamp);
    public sealed record PasswordResult(PasswordChangeResult Result, Session? CurrentSession = null);

    private async Task RequireAdminAsync(int actor, string stamp, CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == actor && u.Role == "admin" &&
                u.Status == "active" && u.SecurityStamp == stamp, ct))
            throw new UnauthorizedAccessException();
    }

    public async Task<ProfilePageViewModel> LoadAsync(int actor, string stamp, CancellationToken ct)
    {
        await RequireAdminAsync(actor, stamp, ct);
        var profile = await profiles.GetProfileAsync(actor, ct) ?? throw new UnauthorizedAccessException();
        if (profile.Role != "admin") throw new UnauthorizedAccessException();
        return new ProfilePageViewModel
        {
            PortalRole = "admin",
            Profile = profile,
            Edit = new UpdateProfileRequest
            {
                Name = profile.Name,
                Phone = profile.Phone,
                City = profile.City,
                Bio = profile.Bio,
                RowVersion = Convert.ToBase64String(profile.RowVersion)
            }
        };
    }

    public async Task<byte[]?> AvatarAsync(int actor, string stamp, CancellationToken ct)
    {
        await RequireAdminAsync(actor, stamp, ct);
        return await profiles.GetAvatarAsync(actor, ct);
    }

    public async Task<Session> UpdateAsync(int actor, string stamp, UpdateProfileRequest form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAdminAsync(actor, stamp, ct);
        if (!await profiles.UpdateProfileAsync(actor, form, ct, "admin", stamp))
            throw new UnauthorizedAccessException();
        db.AuditLog.Add(new AuditLog { ActorId = actor, Action = "admin_profile_updated", Detail = "Administrator updated their personal profile." });
        await db.SaveChangesAsync(ct);
        var session = await ReadSessionAsync(actor, ct);
        await transaction.CommitAsync(ct);
        return session;
    }

    public async Task<PasswordResult> ChangePasswordAsync(int actor, string stamp, ChangePasswordRequest form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAdminAsync(actor, stamp, ct);
        var result = await profiles.ChangePasswordAsync(actor, form, ct, "admin", stamp);
        if (result != PasswordChangeResult.Success) return new PasswordResult(result);
        db.AuditLog.Add(new AuditLog { ActorId = actor, Action = "admin_password_changed", Detail = "Administrator changed their password; previous sessions and reset links were retired." });
        await db.SaveChangesAsync(ct);
        // Capture this operation's stamp inside the transaction. Never refresh from a later password change.
        var session = await ReadSessionAsync(actor, ct);
        await transaction.CommitAsync(ct);
        return new PasswordResult(result, session);
    }

    private Task<Session> ReadSessionAsync(int actor, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Id == actor && u.Role == "admin" && u.Status == "active")
            .Select(u => new Session(u.Name, u.SecurityStamp)).SingleAsync(ct);

    private async Task LockAdminAsync(int actor, string stamp, CancellationToken ct)
    {
        // Use the same lock order as account management and financial administration.
        await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'Nexus.Admin.AccountChanges', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 50001, 'Account administration is busy.', 1;", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}", ct);
        await RequireAdminAsync(actor, stamp, ct);
    }
}
