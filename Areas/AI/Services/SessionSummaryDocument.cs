using System.Globalization;
using System.Net;
using System.Text;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using System.Text.RegularExpressions;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

/// <summary>A portable, printable bilingual report built only from authorised, shared session material.</summary>
public static class SessionSummaryDocument
{
    private static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
    public static byte[] Render(SessionAssistantPanel panel, string expert, string date, string topic)
    {
        var title = panel.Published is null ? "Session preparation" : "Expert-reviewed session report";
        var b = new StringBuilder("""
<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>NEXUS | Session report</title>
<style>
:root{color-scheme:light;--ink:#2b223a;--muted:#625b70;--purple:#6948a8;--soft:#f4effa;--border:#e3dced}
*{box-sizing:border-box}body{margin:0;background:#f3f0f7;color:var(--ink);font:17px/1.8 "Segoe UI",Tahoma,Arial,sans-serif}
.report{position:relative;max-width:850px;margin:32px auto;padding:42px;background:white;border:1px solid var(--border);border-radius:20px}.rights-mark{position:absolute;inset:38% 5% auto;text-align:center;transform:rotate(-23deg);font-size:clamp(18px,4vw,36px);font-weight:800;letter-spacing:1px;color:#6948a8;opacity:.16;pointer-events:none;overflow-wrap:anywhere;z-index:1}.ownership-strip{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:9px 13px;margin-top:12px;border:1px solid var(--border);border-radius:7px;color:var(--purple);font-size:12px;font-weight:bold;overflow-wrap:anywhere}.print-provenance{display:none}
header{border-bottom:2px solid var(--purple);padding-bottom:22px;margin-bottom:24px}.brand{display:flex;align-items:center;gap:9px;font-size:15px;font-weight:700;color:var(--muted)}.brand img{width:32px;height:32px}.summary-text{font-size:19px;line-height:1.9;text-align:start;unicode-bidi:plaintext;background:#fbf9fe;border-radius:8px;padding:13px 16px}.summary-text p{margin:0 0 14px;line-height:1.95;text-align:start;unicode-bidi:plaintext}.summary-text p:last-child{margin:0}.section-ar{font-size:14px;color:var(--muted);font-weight:normal}.kicker{font-size:12px;color:var(--muted);letter-spacing:.8px;font-weight:bold;text-transform:uppercase}
h1{font-size:31px;line-height:1.2;margin:9px 0;color:var(--ink)}h2{font-size:20px;margin:0 0 12px}.meta{display:grid;grid-template-columns:1fr 1fr;gap:10px;background:var(--soft);border:1px solid var(--border);border-radius:12px;padding:16px;margin:22px 0}.fact{min-width:0;overflow-wrap:anywhere}.fact small{display:block;color:var(--muted);font-size:12px;font-weight:bold}.fact b{font-size:17px}
section{margin:22px 0;border:1px solid var(--border);border-left:4px solid var(--purple);padding:18px 20px;border-radius:12px}p{margin:0 0 12px;white-space:pre-wrap;overflow-wrap:anywhere}p:last-child{margin-bottom:0}
ol,ul{margin:0;padding-inline-start:1.4em}li{padding:5px 0;break-inside:avoid;overflow-wrap:anywhere}.task{list-style:none;padding:10px 0;border-bottom:1px solid var(--border)}.task:last-child{border:0}.status{display:inline-block;margin-inline-end:8px;font-size:12px;color:var(--purple);font-weight:bold}.done{color:#287256}.rights{background:var(--soft);padding:18px;border-radius:12px;border:1px solid var(--border);margin-top:24px}.rights p{font-size:13px;color:var(--muted)}.print-tip{text-align:center;color:var(--muted);font-size:12px;margin:18px}
@media(max-width:600px){.report{margin:0;padding:18px;border:0;border-radius:0}.meta{grid-template-columns:1fr}h1{font-size:25px}}@page{size:A4;margin:16mm 16mm 23mm}@media print{body{background:white;font-size:11pt;line-height:1.5} .report{max-width:none;margin:0;padding:0;border:0;border-radius:0}.print-tip,.print-provenance{display:none}.rights-mark{position:fixed;top:41%;left:5%;right:5%;font-size:23pt;opacity:.10;print-color-adjust:exact;-webkit-print-color-adjust:exact}header{padding-bottom:11px;margin-bottom:15px}h1{font-size:25px;margin:5px 0}h2{font-size:17px;margin:0 0 7px}section{margin:12px 0;padding:11px 13px;break-inside:auto;box-shadow:none}.meta{margin:13px 0;padding:11px;gap:6px}.fact b{font-size:14px}.summary-text{font-size:15px;line-height:1.7;padding:9px 11px}.summary-text p{line-height:1.7;margin:0 0 8px}.summary-text p:last-child{margin:0}.rights{margin-top:13px;padding:11px}.rights p{font-size:11px;line-height:1.6}.task{padding:7px 0}.ownership-strip,header,.meta,.rights,h2{break-inside:avoid}h2{break-after:avoid}li{break-inside:avoid}.meta,.rights{print-color-adjust:exact;-webkit-print-color-adjust:exact}}
</style></head><body><p class="print-tip">Print or save as PDF with Ctrl+P / Cmd+P.</p><main class="report"><header><div class="brand"><img src="__NEXUS_MARK__" alt="">Issued via NEXUS</div><div class="kicker">Expert session report</div><h1>
""").Append(E(title)).Append("</h1><div class=\"kicker\">Session S-").Append(panel.Id).Append("</div>");
        if(panel.Published is not null)
        {
            b.Append("<div class=\"ownership-strip\"><span dir=\"auto\">© Expert-reviewed material · ").Append(E(expert)).Append("</span><span>Confidential · S-").Append(panel.Id).Append("</span></div>");
        }
        b.Append("</header>");
        if(panel.Published is not null)
        {
            b.Append("<div class=\"rights-mark\" aria-hidden=\"true\" dir=\"auto\">").Append(E(expert)).Append(" · ").Append(E(panel.ViewerName)).Append(" · S-").Append(panel.Id).Append(" · CONFIDENTIAL</div><div class=\"print-provenance\" dir=\"auto\">© ").Append(E(expert)).Append(" · S-").Append(panel.Id).Append(" · Confidential · Do not redistribute</div>");
        }
        b.Append("<div class=\"meta\">");
        void Fact(string label, string value) => b.Append("<div class=\"fact\"><small>").Append(E(label)).Append("</small><b dir=\"auto\">").Append(E(value)).Append("</b></div>");
        Fact("Expert / الخبير",expert);
        if(!string.IsNullOrWhiteSpace(panel.ViewerName))Fact("Issued to / المستلم",panel.ViewerName);
        Fact("Session date & time / الموعد",date);
        Fact("Topic / الموضوع",topic);
        if(panel.Published is not null)
        {
            Fact("Reviewed version / النسخة","Revision "+panel.Revision.ToString(CultureInfo.InvariantCulture));
            if(panel.PublishedAt.HasValue)Fact("Published / تاريخ النشر",panel.PublishedAt.Value.ToString("yyyy-MM-dd HH:mm 'UTC'",CultureInfo.InvariantCulture));
        }
        b.Append("</div>");
        if(panel.Published is {} notes)
        {
            b.Append("<section><h2>01 · Session summary <span class=\"section-ar\">ملخص الجلسة</span></h2><div class=\"summary-text\">");
            foreach(var point in Regex.Split(notes.Summary,@"(?<=[.!?؟])\s+|\r?\n").Where(x=>!string.IsNullOrWhiteSpace(x)))
                b.Append("<p dir=\"auto\">").Append(E(point.Trim())).Append("</p>");
            b.Append("</div></section>");
            if(notes.Tasks.Count>0)
            {
                b.Append("<section><h2>02 · Action items / المهام</h2><ul>");
                foreach(var task in notes.Tasks)
                    b.Append("<li class=\"task\" dir=\"auto\"><span class=\"status").Append(task.Done?" done":"").Append("\">").Append(task.Done?"✓ Completed / مكتملة":"○ Open / قيد التنفيذ").Append("</span>").Append(E(task.Text)).Append("</li>");
                b.Append("</ul></section>");
            }
            if(notes.FollowUps.Length>0)
            {
                b.Append("<section><h2>03 · Follow-up points / نقاط المتابعة</h2><ol>");
                foreach(var point in notes.FollowUps)b.Append("<li dir=\"auto\">").Append(E(point)).Append("</li>");
                b.Append("</ol></section>");
            }
        }
        else if(panel.Preparation is {} prep)
        {
            b.Append("<section><h2>Preparation questions / أسئلة التحضير</h2><ol>");
            foreach(var question in prep.Questions)b.Append("<li dir=\"auto\">").Append(E(question)).Append("</li>");
            b.Append("</ol></section>");
        }
        b.Append("<footer class=\"rights\"><strong>Copyright &amp; confidentiality / حقوق المحتوى والخصوصية</strong><p dir=\"auto\">");
        if(panel.Published is not null)
            b.Append("© ").Append(panel.PublishedAt?.Year.ToString(CultureInfo.InvariantCulture)??"").Append(" ").Append(E(expert)).Append(". All rights reserved for the expert’s original material. Redistribution requires the expert’s permission.");
        else b.Append("Preparation questions generated for the booked session. This is not an expert-reviewed consultation record.");
        b.Append("</p><p dir=\"rtl\">");
        if(panel.Published is not null)b.Append("جميع حقوق المحتوى الأصلي محفوظة للخبير: ").Append(E(expert)).Append(". يُمنع إعادة نشره أو توزيعه دون إذن الخبير.");
        else b.Append("أسئلة تحضيرية مرتبطة بالحجز، وليست ملخصاً راجعه الخبير.");
        b.Append("</p><p>NEXUS · S-").Append(panel.Id).Append(" · Private session record</p></footer></main></body></html>");
        return new UTF8Encoding(false).GetBytes(b.ToString().Replace("__NEXUS_MARK__",NexusDocumentBrand.LogoDataUri(),StringComparison.Ordinal));
    }
}
