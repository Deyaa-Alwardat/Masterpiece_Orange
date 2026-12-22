namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public interface IEmailSender
{
    Task SendRegistrationCodeAsync(string email, string code, CancellationToken cancellationToken);
    Task SendPasswordResetAsync(string email, string resetUrl, CancellationToken cancellationToken);
}
