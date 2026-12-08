using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Core.Interfaces;

public interface IUserProfileService
{
    Task<UserProfileResponse?> GetProfileAsync(int userId, CancellationToken cancellationToken);
    Task<bool> UpdateProfileAsync(int userId, UpdateProfileRequest request, CancellationToken cancellationToken, string? expectedRole = null, string? expectedStamp = null);
    Task<byte[]?> GetAvatarAsync(int userId, CancellationToken cancellationToken);
    Task<PasswordChangeResult> ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken cancellationToken, string? expectedRole = null, string? expectedStamp = null);
}
