using System.ComponentModel.DataAnnotations;
using SkiaSharp;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

public static class WorkspaceImageService
{
    public static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > 3 * 1024 * 1024)
            throw new ValidationException("Choose a valid JPG, PNG or WebP photo smaller than 3 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        if (stream.Length > 3 * 1024 * 1024)
            throw new ValidationException("Choose a photo smaller than 3 MB.");
        stream.Position = 0;
        using var codec = SKCodec.Create(stream);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp) || codec.Info.Width < 1 || codec.Info.Height < 1 || (long)codec.Info.Width * codec.Info.Height > 16_000_000)
            throw new ValidationException("Choose a valid JPG, PNG or WebP image with fewer than 16 million pixels.");
        using var original = SKBitmap.Decode(codec);
        if (original is null)
            throw new ValidationException("This photo could not be read. Choose another photo.");
        // Re-encode pixels only: filenames, metadata and uploaded MIME types are never served.
        var rotated = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom;
        var width = rotated ? original.Height : original.Width;
        var height = rotated ? original.Width : original.Height;
        var ratio = Math.Min(1d, 1600d / Math.Max(width, height));
        using var clean = new SKBitmap(Math.Max(1, (int)(width * ratio)), Math.Max(1, (int)(height * ratio)));
        using (var canvas = new SKCanvas(clean))
        {
            canvas.Clear(SKColors.White);
            canvas.Scale((float)ratio);
            canvas.Translate(width / 2f, height / 2f);
            var origin = codec.EncodedOrigin;
            if (origin is SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom)
                canvas.RotateDegrees(90);
            if (origin is SKEncodedOrigin.BottomRight or SKEncodedOrigin.BottomLeft)
                canvas.RotateDegrees(180);
            if (origin is SKEncodedOrigin.LeftBottom or SKEncodedOrigin.LeftTop)
                canvas.RotateDegrees(270);
            if (origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.BottomLeft or SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom)
                canvas.Scale(-1, 1);
            using var paint = new SKPaint
            {
                IsAntialias = true
            };
            canvas.DrawBitmap(original, -original.Width / 2f, -original.Height / 2f, paint);
        }

        using var image = SKImage.FromBitmap(clean);
        using var bytes = image.Encode(SKEncodedImageFormat.Jpeg, 88);
        return bytes.ToArray();
    }
}
