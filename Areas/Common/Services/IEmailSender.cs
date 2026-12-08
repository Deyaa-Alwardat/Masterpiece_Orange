namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public interface IEmailSender
{
    Task SendPasswordResetAsync(string email, string resetUrl, CancellationToken cancellationToken);
}
