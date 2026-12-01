using System.Security.Cryptography;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Exceptions;
using SkiaSharp;

namespace PersephonesSentinel.Infrastructure.Media;

/// <summary>
/// Local persistent file storage for plant photos (ADR 0004, PS-IM-001..008).
/// Validates magic bytes, enforces configured upload size & pixel limits,
/// stores originals unmodified, and generates WebP thumbnails.
/// </summary>
public sealed class LocalPhotoStorage : IPhotoStorage
{
    private const int ThumbnailMaxSidePx = 480;
    private const int ThumbnailWebpQuality = 82;
    private const int MaxImageDimensionPx = 16000;
    private const long MaxImagePixels = 100_000_000L; // 100 MP decompression-bomb guard

    private readonly string _rootFullPath;
    private readonly string _rootWithSep;

    public LocalPhotoStorage(PhotoMediaOptions options)
    {
        var configuredRoot = string.IsNullOrWhiteSpace(options.StorageRoot)
            ? "data/photos"
            : options.StorageRoot.Trim();

        _rootFullPath = Path.GetFullPath(configuredRoot);
        _rootWithSep = _rootFullPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootFullPath
            : _rootFullPath + Path.DirectorySeparatorChar;
    }

    public async Task<StoredPhotoResult> SaveAsync(
        Guid plantId,
        Guid photoId,
        Stream content,
        long maxAllowedBytes,
        CancellationToken cancellationToken)
    {
        var bytes = await ReadBoundedAsync(content, maxAllowedBytes, cancellationToken);
        if (bytes.Length == 0)
        {
            throw new DomainValidationException("Die hochgeladene Fotodatei ist leer.");
        }

        var (contentType, extension) = DetectFormatByMagicBytes(bytes);

        // Decode with SkiaSharp to ensure the payload is a genuinely valid image and generate thumbnail.
        int widthPx;
        int heightPx;
        byte[] thumbnailBytes;
        try
        {
            using var skData = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(skData);
            if (codec is null)
            {
                throw new DomainValidationException(
                    "Die hochgeladene Datei konnte nicht als gültiges JPEG-, PNG- oder WebP-Bild gelesen werden.");
            }

            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0
                || info.Width > MaxImageDimensionPx || info.Height > MaxImageDimensionPx
                || (long)info.Width * info.Height > MaxImagePixels)
            {
                throw new DomainValidationException(
                    "Die Bildabmessungen überschreiten die zulässigen Sicherheitsgrenzen.");
            }

            using var decoded = SKBitmap.Decode(codec);
            if (decoded is null)
            {
                throw new DomainValidationException(
                    "Die hochgeladene Datei konnte nicht als gültiges Bild dekodiert werden.");
            }

            using var oriented = ApplyExifOrientation(decoded, codec.EncodedOrigin);
            widthPx = oriented.Width;
            heightPx = oriented.Height;
            thumbnailBytes = EncodeWebpThumbnail(oriented);
        }
        catch (DomainValidationException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new DomainValidationException(
                "Die hochgeladene Bilddatei ist beschädigt oder hat ein nicht unterstütztes Format.");
        }

        var sha256Hex = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        var storageKey = $"originals/{plantId:D}/{photoId:D}.{extension}";
        var thumbnailKey = $"thumbnails/{plantId:D}/{photoId:D}.webp";

        var originalPath = ResolveSafePath(storageKey);
        var thumbnailPath = ResolveSafePath(thumbnailKey);

        Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(thumbnailPath)!);

        try
        {
            await File.WriteAllBytesAsync(originalPath, bytes, cancellationToken);
            await File.WriteAllBytesAsync(thumbnailPath, thumbnailBytes, cancellationToken);
        }
        catch
        {
            TryDeleteFile(originalPath);
            TryDeleteFile(thumbnailPath);
            throw;
        }

        return new StoredPhotoResult(
            storageKey,
            thumbnailKey,
            contentType,
            bytes.LongLength,
            thumbnailBytes.LongLength,
            widthPx,
            heightPx,
            sha256Hex);
    }

    public Task<PhotoFileStreamResult?> OpenOriginalAsync(
        string storageKey,
        string contentType,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<PhotoFileStreamResult?>(null);
        }

        var fileInfo = new FileInfo(fullPath);
        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true);
        return Task.FromResult<PhotoFileStreamResult?>(new PhotoFileStreamResult(
            stream,
            contentType,
            originalFileName,
            fileInfo.Length));
    }

    public Task<PhotoFileStreamResult?> OpenThumbnailAsync(
        string thumbnailKey,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafePath(thumbnailKey);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<PhotoFileStreamResult?>(null);
        }

        var fileInfo = new FileInfo(fullPath);
        var thumbName = Path.ChangeExtension(Path.GetFileName(originalFileName), ".webp");
        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true);
        return Task.FromResult<PhotoFileStreamResult?>(new PhotoFileStreamResult(
            stream,
            "image/webp",
            thumbName,
            fileInfo.Length));
    }

    public Task DeleteFilesAsync(
        string storageKey,
        string thumbnailKey,
        CancellationToken cancellationToken)
    {
        TryDeleteFile(ResolveSafePath(storageKey));
        TryDeleteFile(ResolveSafePath(thumbnailKey));
        return Task.CompletedTask;
    }

    private string ResolveSafePath(string relativeKey)
    {
        var normalized = (relativeKey ?? string.Empty).Trim().Replace('/', Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(normalized)
            || normalized.Contains("..", StringComparison.Ordinal)
            || Path.IsPathRooted(normalized))
        {
            throw new DomainValidationException("Ungültiger Speicherpfad.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootFullPath, normalized));
        if (!fullPath.StartsWith(_rootWithSep, StringComparison.Ordinal))
        {
            throw new DomainValidationException("Ungültiger Speicherpfad außerhalb des Medienverzeichnisses.");
        }

        return fullPath;
    }

    private static async Task<byte[]> ReadBoundedAsync(
        Stream content,
        long maxAllowedBytes,
        CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;

        while (true)
        {
            var read = await content.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxAllowedBytes)
            {
                var maxMb = Math.Max(1, maxAllowedBytes / (1024L * 1024L));
                throw new DomainValidationException(
                    $"Die Fotodatei überschreitet das konfigurierte Größenlimit von {maxMb} MB.");
            }

            ms.Write(buffer, 0, read);
        }

        return ms.ToArray();
    }

    private static (string ContentType, string Extension) DetectFormatByMagicBytes(byte[] bytes)
    {
        // JPEG: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return ("image/jpeg", "jpg");
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
        {
            return ("image/png", "png");
        }

        // WebP: RIFF....WEBP
        if (bytes.Length >= 12
            && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
            && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
        {
            return ("image/webp", "webp");
        }

        throw new DomainValidationException(
            "Dateiformat nicht unterstützt. Erlaubt sind ausschließlich gültige JPEG-, PNG- oder WebP-Bilder.");
    }

    private static SKBitmap ApplyExifOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return source.Copy();
        }

        var swapDimensions = origin is
            SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

        var targetWidth = swapDimensions ? source.Height : source.Width;
        var targetHeight = swapDimensions ? source.Width : source.Height;

        var rotated = new SKBitmap(targetWidth, targetHeight);
        using var canvas = new SKCanvas(rotated);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Scale(-1, 1, targetWidth / 2f, 0);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.RotateDegrees(180, targetWidth / 2f, targetHeight / 2f);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Scale(1, -1, 0, targetHeight / 2f);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(targetWidth, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, targetHeight);
                canvas.RotateDegrees(270);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(targetWidth, 0);
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1, 0, source.Height / 2f);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(0, targetHeight);
                canvas.RotateDegrees(270);
                canvas.Scale(1, -1, 0, source.Height / 2f);
                break;
        }

        using var sourceImage = SKImage.FromBitmap(source);
        canvas.DrawImage(sourceImage, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        canvas.Flush();
        return rotated;
    }

    private static byte[] EncodeWebpThumbnail(SKBitmap source)
    {
        var maxSide = Math.Max(source.Width, source.Height);
        if (maxSide <= ThumbnailMaxSidePx)
        {
            using var directImage = SKImage.FromBitmap(source);
            using var directData = directImage.Encode(SKEncodedImageFormat.Webp, ThumbnailWebpQuality);
            return directData.ToArray();
        }

        var scale = (double)ThumbnailMaxSidePx / maxSide;
        var targetW = Math.Max(1, (int)Math.Round(source.Width * scale));
        var targetH = Math.Max(1, (int)Math.Round(source.Height * scale));

        using var resized = source.Resize(new SKImageInfo(targetW, targetH), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var image = SKImage.FromBitmap(resized ?? source);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, ThumbnailWebpQuality);
        return encoded.ToArray();
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort file cleanup.
        }
    }
}
