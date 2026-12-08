using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public sealed class SmtpEmailSender(IConfiguration configuration, IHostEnvironment environment) : IEmailSender
{
    public static bool IsLocalInbox(IConfiguration configuration) =>
        string.Equals(configuration["Smtp:Mode"], "LocalInbox", StringComparison.OrdinalIgnoreCase);

    private static bool IsLoopback(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host is "127.0.0.1" or "::1";

    public static bool IsConfigured(IConfiguration configuration)
    {
        var section = configuration.GetSection("Smtp");
        var host = section["Host"];
        var username = section["Username"];
        var password = section["Password"];
        var from = section["From"] ?? section["FromAddress"];
        if (string.IsNullOrWhiteSpace(host) || !MailboxAddress.TryParse(from, out _) ||
            !int.TryParse(section["Port"], out var port) || port is < 1 or > 65535 ||
            (string.IsNullOrWhiteSpace(username) != string.IsNullOrWhiteSpace(password)))
            return false;

        if (IsLocalInbox(configuration))
            return IsLoopback(host) && string.IsNullOrWhiteSpace(username) &&
                section.GetValue<bool>("AllowInsecureLoopback");

        return (string.IsNullOrWhiteSpace(section["Mode"]) ||
                string.Equals(section["Mode"], "Smtp", StringComparison.OrdinalIgnoreCase)) &&
            !IsLoopback(host) && !string.IsNullOrWhiteSpace(username);
    }

    public async Task SendPasswordResetAsync(string email, string resetUrl, CancellationToken cancellationToken)
    {
        if (!IsConfigured(configuration) || (IsLocalInbox(configuration) && !environment.IsDevelopment()))
            throw new InvalidOperationException("SMTP email delivery is not configured. Check Smtp:Host, Port, Username, Password and From.");

        var section = configuration.GetSection("Smtp");
        var host = section["Host"]!;
        var userName = section["UserName"];
        var password = section["Password"];
        var fromAddress = section["From"] ?? section["FromAddress"];
        var fromName = section["FromName"] ?? "NEXUS";
        var port = int.Parse(section["Port"]!);
        using var message = new MimeMessage();
        var from = MailboxAddress.Parse(fromAddress!);
        if (string.IsNullOrWhiteSpace(from.Name)) from.Name = fromName;
        message.From.Add(from);
        message.To.Add(MailboxAddress.Parse(email));
        message.Subject = PasswordResetEmailTemplate.Subject;
        var body = new BodyBuilder
        {
            TextBody = PasswordResetEmailTemplate.PlainText(resetUrl),
            HtmlBody = PasswordResetEmailTemplate.Html(resetUrl)
        };
        message.Body = body.ToMessageBody();

        var security = IsLocalInbox(configuration) ? SecureSocketOptions.None
            : port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var client = new SmtpClient { Timeout = 30_000 };
        try
        {
            await client.ConnectAsync(host, port, security, timeout.Token);
            if (!string.IsNullOrWhiteSpace(userName))
                await client.AuthenticateAsync(userName, password!, timeout.Token);
            await client.SendAsync(message, timeout.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("SMTP delivery timed out after 30 seconds.", exception);
        }
        // Dispose closes the connection even if cancellation or delivery fails.
    }
}
