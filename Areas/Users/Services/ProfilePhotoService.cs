using System.ComponentModel.DataAnnotations;
using SkiaSharp;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public static class ProfilePhotoService
{
    public const int MaximumUploadBytes = 3 * 1024 * 1024;

    public static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > MaximumUploadBytes)
            throw new ValidationException("Choose a photo smaller than 3 MB.");

        // Decode the actual file, not its extension or browser-supplied content type.
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, ct);
        if (buffer.Length > MaximumUploadBytes) throw new ValidationException("Choose a photo smaller than 3 MB.");
        buffer.Position = 0;
        using var codec = SKCodec.Create(buffer);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            throw new ValidationException("Choose a valid JPG, PNG or WebP photo.");
        if (codec.Info.Width <= 0 || codec.Info.Height <= 0 || (long)codec.Info.Width * codec.Info.Height > 16_000_000)
            throw new ValidationException("Choose a photo with fewer than 16 million pixels.");

        using var original = SKBitmap.Decode(codec);
        if (original is null) throw new ValidationException("This photo could not be read. Choose another photo.");
        using var square = new SKBitmap(256, 256);
        using (var canvas = new SKCanvas(square))
        {
            canvas.Clear(SKColors.Transparent);
            // Orient phone photos before saving a clean, metadata-free square image.
            var origin = codec.EncodedOrigin;
            if (origin is SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom) canvas.RotateDegrees(90, 128, 128);
            if (origin is SKEncodedOrigin.BottomRight or SKEncodedOrigin.BottomLeft) canvas.RotateDegrees(180, 128, 128);
            if (origin is SKEncodedOrigin.LeftBottom or SKEncodedOrigin.LeftTop) canvas.RotateDegrees(270, 128, 128);
            if (origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.BottomLeft or SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom)
                canvas.Scale(-1, 1, 128, 128);
            var side = Math.Min(original.Width, original.Height);
            var left = (original.Width - side) / 2f;
            var top = (original.Height - side) / 2f;
            using var paint = new SKPaint { IsAntialias = true };
            canvas.DrawBitmap(original, new SKRect(left, top, left + side, top + side), new SKRect(0, 0, 256, 256), paint);
        }
        using var image = SKImage.FromBitmap(square);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }
}
