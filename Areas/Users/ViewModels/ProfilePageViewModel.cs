namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public class ProfilePageViewModel
{
    // Set by the controller, never bound from form fields.
    public string PortalRole { get; set; } = "user";
    public UserProfileResponse Profile { get; set; } = null!;
    public UpdateProfileRequest Edit { get; set; } = new();
    public ChangePasswordRequest Password { get; set; } = new();
    public string? LoadError { get; set; }
}
