using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class EnableBrowserPushRequest
{
    [Required, StringLength(2048)] public string Endpoint { get; set; } = "";
    [Required, StringLength(100)] public string P256dh { get; set; } = "";
    [Required, StringLength(30)] public string Auth { get; set; } = "";
    [Required, RegularExpression("^(en|ar)$")] public string Locale { get; set; } = "en";
    [Required, RegularExpression("^(new|[A-Za-z0-9+/]{11}=)$")] public string Version { get; set; } = "";
}

public record BrowserPushState(bool Configured, bool Enabled, string? PublicKey);
public record MemberNotice(int Id, string Title, string Body);
