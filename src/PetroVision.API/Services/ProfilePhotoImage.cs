using PetroVision.BLL.Exceptions;
using SkiaSharp;

namespace PetroVision.API.Services;

internal static class ProfilePhotoImage
{
    public const int MaxUploadBytes = 4 * 1024 * 1024;
    private const int MaxSide = 4096;
    private const int AvatarSize = 384;

    public static byte[] Normalize(Stream stream)
    {
        using var codec = SKCodec.Create(stream);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))
            throw new BadRequestException("Choose a valid JPEG or PNG image.");

        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width is <= 0 or > MaxSide || height is <= 0 or > MaxSide)
            throw new BadRequestException("Choose an image with dimensions up to 4096 × 4096 pixels.");

        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new BadRequestException("The image could not be read. Choose another photo.");

        var side = Math.Min(width, height);
        var size = Math.Min(AvatarSize, side);
        var left = (width - side) / 2f;
        var top = (height - side) / 2f;

        using var source = SKImage.FromBitmap(bitmap);
        using var square = new SKBitmap(new SKImageInfo(size, size));
        using (var canvas = new SKCanvas(square))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawImage(source, new SKRect(left, top, left + side, top + side), SKRect.Create(size, size),
                new SKSamplingOptions(SKCubicResampler.Mitchell));
        }

        Orient(square, codec.EncodedOrigin);
        using var image = square.Encode(SKEncodedImageFormat.Jpeg, 86);
        return image.ToArray();
    }

    private static void Orient(SKBitmap square, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
            return;

        var size = square.Width;
        var end = size - 1;
        var source = square.Pixels;
        var result = new SKColor[source.Length];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var (targetX, targetY) = origin switch
            {
                SKEncodedOrigin.TopRight => (end - x, y),
                SKEncodedOrigin.BottomRight => (end - x, end - y),
                SKEncodedOrigin.BottomLeft => (x, end - y),
                SKEncodedOrigin.LeftTop => (y, x),
                SKEncodedOrigin.RightTop => (end - y, x),
                SKEncodedOrigin.RightBottom => (end - y, end - x),
                SKEncodedOrigin.LeftBottom => (y, end - x),
                _ => (x, y),
            };
            result[targetY * size + targetX] = source[y * size + x];
        }

        square.Pixels = result;
    }
}
