using System.Text.Encodings.Web;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

internal static class RegistrationCodeEmailTemplate
{
    public const string Subject = "NEXUS | Email verification code";

    public static string PlainText(string code) =>
        $"أدخل رمز تأكيد البريد في صفحة التسجيل. صلاحيته دقيقتان.\n\n{code}\n\n" +
        "Enter this verification code on the NEXUS registration page. It expires in 2 minutes.";

    public static string Html(string code)
    {
        var safeCode = HtmlEncoder.Default.Encode(code);
        return $$"""
            <!doctype html>
            <html lang="en" dir="ltr">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>NEXUS | Email verification code</title>
            </head>
            <body style="margin:0;padding:0;background-color:#f4f5fa;font-family:Tahoma,Arial,sans-serif;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" bgcolor="#f4f5fa">
                <tr><td align="center" style="padding:28px 12px;">
                  <table role="presentation" width="480" cellpadding="0" cellspacing="0" style="width:100%;max-width:480px;">
                    <tr><td align="left" bgcolor="#10162c" style="padding:20px 24px;border-radius:14px 14px 0 0;color:#ffffff;font-size:23px;font-weight:bold;letter-spacing:2px;">
                      NEXUS
                    </td></tr>
                    <tr><td align="center" bgcolor="#ffffff" style="padding:28px 20px;border:1px solid #e3e6f0;border-top:0;border-radius:0 0 14px 14px;">
                      <h1 lang="ar" dir="rtl" style="margin:0 0 6px;color:#171c36;font-size:24px;line-height:1.5;">تأكيد البريد الإلكتروني</h1>
                      <p style="margin:0 0 22px;color:#4c536d;font-size:16px;line-height:1.5;">Verify your email address</p>
                      <table role="presentation" align="center" cellpadding="0" cellspacing="0">
                        <tr><td align="center" dir="ltr" bgcolor="#fff2e5" style="padding:16px 18px;border:1px solid #fac698;border-radius:10px;color:#753308;font-family:Consolas,'Courier New',monospace;font-size:32px;font-weight:bold;letter-spacing:5px;">{{safeCode}}</td></tr>
                      </table>
                      <p lang="ar" dir="rtl" style="margin:20px 0 4px;color:#414862;font-size:14px;line-height:1.7;">أدخل الرمز في صفحة التسجيل خلال <strong>دقيقتين</strong>.</p>
                      <p style="margin:0;color:#414862;font-size:14px;line-height:1.7;">Enter this code on the registration page within <strong>2 minutes</strong>.</p>
                    </td></tr>
                    <tr><td align="center" style="padding:16px 8px 0;color:#555e77;font-size:12px;line-height:1.7;">
                      <span lang="ar" dir="rtl">لا تشارك رمز التأكيد مع أحد.</span><br>
                      Never share your verification code.
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }
}
