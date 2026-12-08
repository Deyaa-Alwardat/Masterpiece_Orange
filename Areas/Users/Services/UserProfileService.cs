using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public class UserProfileService(NexusDbContext dbContext, IPasswordHasher<User> passwordHasher) : IUserProfileService
{
    public Task<UserProfileResponse?> GetProfileAsync(int userId, CancellationToken cancellationToken)
    {
        // Select only the member's profile fields; never return password hashes or security stamps.
        return dbContext.Users.AsNoTracking()
            .Where(user => user.Id == userId && user.Status == "active")
            .Select(user => new UserProfileResponse(
                user.Id, user.Name, user.Email, user.Role, user.Phone, user.City, user.Bio,
                user.CreatedAt, user.AvatarImage != null, user.RowVersion))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> UpdateProfileAsync(int userId, UpdateProfileRequest request, CancellationToken cancellationToken, string? expectedRole = null, string? expectedStamp = null)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        // Match the row to the authenticated user's id before changing personal fields.
        var user = await dbContext.Users.SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active" &&
            (expectedRole == null || item.Role == expectedRole) && (expectedStamp == null || item.SecurityStamp == expectedStamp), cancellationToken);
        if (user is null) return false;
        if (!user.RowVersion.SequenceEqual(Convert.FromBase64String(request.RowVersion)))
            throw new DbUpdateConcurrencyException("The profile changed in another tab.");

        // A bad photo must not partially save the personal details.
        var photo = request.AvatarUpload is null ? null : await ProfilePhotoService.ReadAsync(request.AvatarUpload, cancellationToken);

        user.Name = request.Name.Trim();
        user.Phone = Clean(request.Phone);
        user.City = UpdateProfileRequest.Governorates.FirstOrDefault(city => string.Equals(city, request.City?.Trim(), StringComparison.OrdinalIgnoreCase));
        user.Bio = Clean(request.Bio);
        if (photo is not null) user.AvatarImage = photo;
        else if (request.RemoveAvatar) user.AvatarImage = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<byte[]?> GetAvatarAsync(int userId, CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking().Where(user => user.Id == userId && user.Status == "active")
            .Select(user => user.AvatarImage).SingleOrDefaultAsync(cancellationToken);

    public async Task<PasswordChangeResult> ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct, string? expectedRole = null, string? expectedStamp = null)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        // A caller may supply a transaction to include its audit and privilege checks.
        await using var transaction = dbContext.Database.CurrentTransaction is null ? await dbContext.Database.BeginTransactionAsync(ct) : null;
        var user = await dbContext.Users.SingleOrDefaultAsync(user => user.Id == userId && user.Status == "active" &&
            (expectedRole == null || user.Role == expectedRole) && (expectedStamp == null || user.SecurityStamp == expectedStamp), ct);
        if (user is null) return PasswordChangeResult.AccountUnavailable;
        if (passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            return PasswordChangeResult.IncorrectPassword;
        if (passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.NewPassword) != PasswordVerificationResult.Failed)
            return PasswordChangeResult.SamePassword;

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        await dbContext.PasswordResetTokens.Where(token => token.UserId == userId && token.UsedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(token => token.UsedAt, now), ct);
        // Rotating a password also retires previously authorized browser devices.
        await dbContext.BrowserPushDevices.Where(device => device.UserId == userId && device.Enabled)
            .ExecuteUpdateAsync(update => update.SetProperty(device => device.Enabled, false).SetProperty(device => device.UpdatedAt, now), ct);
        await dbContext.UserPreferences.Where(preference => preference.UserId == userId)
            .ExecuteUpdateAsync(update => update.SetProperty(preference => preference.PushNotifications, false), ct);
        await dbContext.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return PasswordChangeResult.Success;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

}
