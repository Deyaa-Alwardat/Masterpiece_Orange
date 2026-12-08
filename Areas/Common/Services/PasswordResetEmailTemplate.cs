using System.Text.Encodings.Web;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

internal static class PasswordResetEmailTemplate
{
    public const string Subject = "Reset your password | NEXUS";

    private static readonly string LogoMarkup = LoadLogo();

    private static string LoadLogo()
    {
        using var stream = typeof(PasswordResetEmailTemplate).Assembly.GetManifestResourceStream("Nexus.EmailLogo")
            ?? throw new InvalidOperationException("The NEXUS email logo resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static string PlainText(string resetUrl) =>
        $"NEXUS\n\nReset your password\n\nWe received a request to reset your NEXUS password.\nOpen this link to choose a new password:\n{resetUrl}\n\nThis link is valid for 2 minutes and can only be used once.\nIf you didn't request this, ignore this email. Your password will stay the same.\nNever share this reset link with anyone.";

    public static string Html(string resetUrl)
    {
        var safeUrl = HtmlEncoder.Default.Encode(resetUrl);

        // Tables and inline styles keep the layout usable in email clients without site CSS or JavaScript.
        return $$"""
            <!doctype html>
            <html lang="en" dir="ltr">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>Reset your password | NEXUS</title>
              <style>@media screen and (max-width:520px){.outer{padding:20px 12px!important}.content{padding:28px 22px!important}.headline{font-size:23px!important}.brand-row{padding:22px!important} }</style>
            </head>
            <body style="margin:0;padding:0;background-color:#f4f5fa;font-family:Tahoma,Arial,sans-serif;-webkit-text-size-adjust:100%;">
              <div style="display:none;max-height:0;overflow:hidden;opacity:0;mso-hide:all;">Reset your NEXUS password. This secure link is valid for 2 minutes.</div>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#f4f5fa" style="background-color:#f4f5fa;">
                <tr><td class="outer" align="center" style="padding:32px 20px;">
                  <table role="presentation" width="480" cellpadding="0" cellspacing="0" border="0" style="width:100%;max-width:480px;table-layout:fixed;">
                    <tr><td bgcolor="#ffffff" style="background-color:#ffffff;border:1px solid #e3e6f0;border-radius:16px;overflow:hidden;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                        <tr><td class="brand-row" bgcolor="#10162c" style="padding:22px 30px;background-color:#10162c;border-radius:15px 15px 0 0;">
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" dir="ltr">
                            <tr><td width="50" valign="middle" style="width:50px;">{{LogoMarkup}}</td>
                            <td align="left" valign="middle" style="color:#f5f6ff;font-family:Arial,sans-serif;font-size:23px;font-weight:800;letter-spacing:1.5px;">NEXUS</td>
                            <td align="right" valign="middle" style="color:#29d6f0;font-family:Arial,sans-serif;font-size:10px;letter-spacing:1px;line-height:16px;">ACCOUNT<br>SECURITY</td></tr>
                          </table>
                        </td></tr>
                        <tr><td class="content" dir="ltr" align="center" style="padding:32px 30px 28px;text-align:center;">
                          <h1 class="headline" style="margin:0 0 14px;color:#171c36;font-size:25px;font-weight:700;line-height:1.5;">Reset your password</h1>
                          <p style="margin:0 0 24px;color:#626981;font-size:14px;line-height:1.8;">We received a request to reset your NEXUS password.<br>Choose a new password using the button below.</p>
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                            <tr><td align="center" bgcolor="#7c5cff" style="background-color:#7c5cff;border-radius:9px;mso-padding-alt:14px 20px;">
                              <a href="{{safeUrl}}" style="display:block;padding:14px 20px;border:1px solid #7c5cff;border-radius:9px;color:#ffffff;font-family:Tahoma,Arial,sans-serif;font-size:15px;font-weight:bold;line-height:22px;text-decoration:none;text-align:center;">Reset password</a>
                            </td></tr>
                          </table>
                          <p style="margin:14px 0 24px;color:#777e94;font-size:12px;line-height:22px;">Valid for <strong style="color:#59506f;">2 minutes</strong> &nbsp;·&nbsp; One-time use</p>
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                            <tr><td bgcolor="#f7f7fc" style="padding:14px 16px;background-color:#f7f7fc;border-radius:9px;text-align:left;">
                              <p style="margin:0 0 4px;color:#383e56;font-size:12px;font-weight:bold;line-height:22px;">Didn't request a password reset?</p>
                              <p style="margin:0;color:#757b90;font-size:12px;line-height:22px;">You can ignore this email. Your password will stay the same.</p>
                            </td></tr>
                          </table>
                          <p style="margin:22px 0 0;color:#858b9e;font-size:12px;line-height:22px;">Button not working? <a href="{{safeUrl}}" style="color:#6c4ee0;text-decoration:underline;">Open the reset link</a></p>
                        </td></tr>
                      </table>
                    </td></tr>
                    <tr><td align="center" style="padding:18px 12px 0;color:#8d93a6;font-size:11px;line-height:21px;">
                      Sent by <span style="font-weight:bold;">NEXUS</span> &nbsp;·&nbsp; Never share your reset link.
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }
}
