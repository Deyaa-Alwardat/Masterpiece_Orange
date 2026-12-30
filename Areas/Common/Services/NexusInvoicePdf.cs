using System.Globalization;
using System.Text;
using SkiaSharp;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

/// <summary>Read-only printable account documents. Monetary values are obtained from the authorised reservation or invoice.</summary>
public static class NexusInvoicePdf
{
    private static readonly SKColor Ink = SKColor.Parse("#231B35"), Muted = SKColor.Parse("#51485F"),
        Purple = SKColor.Parse("#6540AC"), Tint = SKColor.Parse("#F0EAF7"), Line = SKColor.Parse("#E3DCEA");
    private static string Clean(string? text) => string.Concat((text ?? "").Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format)).Trim();
    public static string Money(decimal amount, string currency = "JOD") => amount.ToString("0.00", CultureInfo.InvariantCulture) + " " + Clean(currency);
    public static string JordanDate(DateTime? date) => date.HasValue
        ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(date.Value, DateTimeKind.Utc),
            NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.Jordan).ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture) + " (Amman)"
        : "Not recorded";

    public static byte[] Create(string heading, string reference, string billedTo, string status,
        IReadOnlyList<(string Label, string Value)> facts,
        IReadOnlyList<(string Label, decimal Amount)> charges, decimal total, string currency, string? note = null, string totalLabel = "TOTAL")
    {
        using var stream = new MemoryStream();
        using var doc = SKDocument.CreatePdf(stream) ?? throw new InvalidOperationException("PDF document could not be created.");
        using var regular = SKTypeface.FromFamilyName("Arial", SKFontStyle.Normal) ?? SKTypeface.Default;
        using var bold = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) ?? SKTypeface.Default;
        using var font = new SKFont(regular, 12);
        using var strong = new SKFont(bold, 12);
        using var paint = new SKPaint { IsAntialias = true };
        using var logoStream=NexusDocumentBrand.OpenLogo();
        using var logo=SKBitmap.Decode(logoStream) ?? throw new InvalidOperationException("The NEXUS document logo is invalid.");
        const float W = 595, H = 842, left = 42, right = 553, bottom = 770;
        SKCanvas canvas = null!;
        float y = 0;
        int page = 0;
        void Text(string? value, float x, float baseline, SKColor color, float size = 12, bool weight = false, SKTextAlign align = SKTextAlign.Left)
        {
            var f = weight ? strong : font;
            f.Size = size; paint.Color = color;
            canvas.DrawText(Clean(value), x, baseline, align, f, paint);
        }
        void Fill(float x, float top, float width, float height, SKColor color)
        {
            paint.Color = color;
            canvas.DrawRect(x, top, width, height, paint);
        }
        IEnumerable<string> Wrap(string? value, float width, float size = 12, bool weight = false)
        {
            var measureFont=weight?strong:font; measureFont.Size = size;
            var current = "";
            foreach (var word in Clean(value).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = current.Length == 0 ? word : current + " " + word;
                if (measureFont.MeasureText(candidate, paint) <= width) { current = candidate; continue; }
                if (current.Length > 0) { yield return current; current = ""; }
                foreach (var rune in word.EnumerateRunes())
                {
                    var next = current + rune.ToString();
                    if (current.Length > 0 && measureFont.MeasureText(next, paint) > width) { yield return current; current = rune.ToString(); }
                    else current = next;
                }
            }
            if (current.Length > 0) yield return current;
        }
        void ClosePage()
        {
            Fill(left, 793, right-left, 1, Line);
            Text("NEXUS / Confidential account record", left, 810, Muted, 9);
            Text(Clean(reference), (left+right)/2, 810, Muted, 9, false, SKTextAlign.Center);
            Text("Page " + page.ToString(CultureInfo.InvariantCulture), right, 810, Muted, 9, false, SKTextAlign.Right);
            doc.EndPage();
        }
        void NewPage()
        {
            if (page > 0) ClosePage();
            canvas = doc.BeginPage(W,H); page++;
            canvas.Clear(SKColors.White);
            canvas.Save(); canvas.Translate(W/2,H/2); canvas.RotateDegrees(-24);
            Text("NEXUS / "+Clean(reference),0,0,new SKColor(105,72,168,27),33,true,SKTextAlign.Center);
            canvas.Restore();
            Fill(0,0,W,7,Purple);
            canvas.DrawBitmap(logo,new SKRect(left,19,left+36,55));
            Text("NEXUS",left+46,46,Purple,24,true);
            Text("WORKSPACES & EXPERT SESSIONS",right,43,Muted,9,false,SKTextAlign.Right);
            Fill(left,63,right-left,1,Line);
            Text(heading,left,92,Ink,23,true);
            Text(reference,right,91,Purple,12,true,SKTextAlign.Right);
            y=111;
        }
        void Ensure(float height) { if (y+height > bottom) NewPage(); }
        void Block(string label, string value)
        {
            var lines=Wrap(value, right-left-144, 12, true).ToList(); if(lines.Count==0) lines.Add("Not recorded");
            foreach(var ln in lines) { Ensure(20); if(ln==lines[0]) Text(label,left,y,Muted,11); Text(ln,left+144,y,Ink,12,true); y+=17; }
            y+=4;
        }
        NewPage();
        Fill(left,y,right-left,42,Tint);
        Text("PAYMENT STATUS",left+14,y+15,Muted,9,true);
        Text(status,left+14,y+32,Ink,13,true);
        y+=63;
        Block("Billed to",billedTo);
        foreach(var (label,value) in facts) Block(label,value);
        y+=11; Ensure(42);
        void TableHeading() { Fill(left,y,right-left,28,Purple); Text("DESCRIPTION",left+12,y+18,SKColors.White,10,true); Text("AMOUNT ("+Clean(currency)+")",right-12,y+18,SKColors.White,10,true,SKTextAlign.Right); y+=35; }
        TableHeading();
        foreach(var charge in charges)
        {
            var lines=Wrap(charge.Label, right-left-142).ToList();
            if(lines.Count==0) lines.Add("Charge");
            if(y+Math.Min(lines.Count,3)*16+12>bottom){NewPage();TableHeading();}
            bool first=true;
            foreach(var ln in lines)
            {
                if(y+18>bottom){NewPage();TableHeading();}
                Text(ln,left+10,y+12,Ink);
                if(first){Text(charge.Amount.ToString("0.00",CultureInfo.InvariantCulture),right-12,y+12,Ink,11,true,SKTextAlign.Right);first=false;}
                y+=17;
            }
            Fill(left,y+3,right-left,1,Line);y+=12;
        }
        Ensure(68);y+=8;Fill(left,y,right-left,54,Tint);
        Text(Clean(totalLabel),left+14,y+22,Purple,12,true);
        Text(Money(total,currency),right-15,y+36,Ink,22,true,SKTextAlign.Right);
        y+=72;
        foreach(var ln in Wrap(note ?? "Generated from the reservation records in NEXUS.",right-left,10)){Ensure(16);Text(ln,left,y,Muted,10);y+=15;}
        ClosePage();doc.Close();return stream.ToArray();
    }
}
