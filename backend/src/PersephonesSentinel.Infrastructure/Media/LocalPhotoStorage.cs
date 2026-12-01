using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Exceptions;
using SkiaSharp;

namespace PersephonesSentinel.Infrastructure.Media;

/// <summary>
/// Local persistent file storage for plant photos (ADR 0004, PS-IM-001..008).
/// Validates magic bytes &amp; codec format, enforces configured upload size &amp; pixel limits,
/// stores originals unmodified, and generates EXIF-oriented WebP thumbnails using scaled decoding.
/// </summary>
public sealed class LocalPhotoStorage : IPhotoStorage
{
    private const int ThumbnailMaxSidePx = 480;
    private const int ThumbnailWebpQuality = 82;
    private const int MaxImageDimensionPx = 12000;
    private const long MaxImagePixels = 36_000_000L; // 36 MP decompression-bomb guard
    private static readonly SemaphoreSlim DecodeConcurrencyGate = new(2, 2);

    private readonly string _rootFullPath;
    private readonly string _rootWithSep;
    private readonly ILogger<LocalPhotoStorage> _logger;

    public LocalPhotoStorage(PhotoMediaOptions options, ILogger<LocalPhotoStorage> logger)
    {
        _logger = logger;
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

        var (contentType, extension, expectedCodecFormat) = DetectFormatByMagicBytes(bytes);

        int widthPx;
        int heightPx;
        byte[] thumbnailBytes;

        await DecodeConcurrencyGate.WaitAsync(cancellationToken);
        try
        {
            using var skData = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(skData);
            if (codec is null || codec.EncodedFormat != expectedCodecFormat)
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

            var origin = codec.EncodedOrigin;
            var swapDimensions = origin is
                SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

            widthPx = swapDimensions ? info.Height : info.Width;
            heightPx = swapDimensions ? info.Width : info.Height;

            // Decode directly at scaled thumbnail dimensions when possible to avoid allocating full-res bitmaps.
            var maxSide = Math.Max(info.Width, info.Height);
            var decodeInfo = info;
            if (maxSide > ThumbnailMaxSidePx)
            {
                var desiredScale = (float)ThumbnailMaxSidePx / maxSide;
                var scaledSize = codec.GetScaledDimensions(desiredScale);
                if (scaledSize.Width > 0 && scaledSize.Height > 0)
                {
                    decodeInfo = new SKImageInfo(scaledSize.Width, scaledSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
                }
            }

            using var decoded = SKBitmap.Decode(codec, decodeInfo);
            if (decoded is null)
            {
                throw new DomainValidationException(
                    "Die hochgeladene Datei konnte nicht als gültiges Bild dekodiert werden.");
            }

            if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
            {
                thumbnailBytes = EncodeWebpThumbnail(decoded);
            }
            else
            {
                using var oriented = ApplyExifOrientation(decoded, origin);
                thumbnailBytes = EncodeWebpThumbnail(oriented);
            }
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
        finally
        {
            DecodeConcurrencyGate.Release();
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
        return Task.FromResult(TryOpenReadStream(fullPath, contentType, originalFileName));
    }

    public Task<PhotoFileStreamResult?> OpenThumbnailAsync(
        string thumbnailKey,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafePath(thumbnailKey);
        var safeBase = Path.GetFileName((originalFileName ?? string.Empty).Replace('\\', '/'));
        var thumbName = Path.ChangeExtension(string.IsNullOrWhiteSpace(safeBase) ? "photo" : safeBase, ".webp");
        return Task.FromResult(TryOpenReadStream(fullPath, "image/webp", thumbName));
    }

    public async Task<bool> RegenerateThumbnailAsync(
        string storageKey,
        string thumbnailKey,
        CancellationToken cancellationToken)
    {
        var originalPath = ResolveSafePath(storageKey);
        if (!File.Exists(originalPath))
        {
            return false;
        }

        var thumbnailPath = ResolveSafePath(thumbnailKey);
        var bytes = await File.ReadAllBytesAsync(originalPath, cancellationToken);
        if (bytes.Length == 0)
        {
            return false;
        }

        await DecodeConcurrencyGate.WaitAsync(cancellationToken);
        try
        {
            using var skData = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(skData);
            if (codec is null)
            {
                return false;
            }

            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0
                || info.Width > MaxImageDimensionPx || info.Height > MaxImageDimensionPx
                || (long)info.Width * info.Height > MaxImagePixels)
            {
                return false;
            }

            var maxSide = Math.Max(info.Width, info.Height);
            var decodeInfo = info;
            if (maxSide > ThumbnailMaxSidePx)
            {
                var desiredScale = (float)ThumbnailMaxSidePx / maxSide;
                var scaledSize = codec.GetScaledDimensions(desiredScale);
                if (scaledSize.Width > 0 && scaledSize.Height > 0)
                {
                    decodeInfo = new SKImageInfo(scaledSize.Width, scaledSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
                }
            }

            using var decoded = SKBitmap.Decode(codec, decodeInfo);
            if (decoded is null)
            {
                return false;
            }

            byte[] thumbBytes;
            if (codec.EncodedOrigin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
            {
                thumbBytes = EncodeWebpThumbnail(decoded);
            }
            else
            {
                using var oriented = ApplyExifOrientation(decoded, codec.EncodedOrigin);
                thumbBytes = EncodeWebpThumbnail(oriented);
            }

            var thumbDir = Path.GetDirectoryName(thumbnailPath)!;
            Directory.CreateDirectory(thumbDir);
            var tempThumbPath = Path.Combine(thumbDir, $".tmp-{Guid.NewGuid():N}.webp");
            try
            {
                await File.WriteAllBytesAsync(tempThumbPath, thumbBytes, cancellationToken);
                File.Move(tempThumbPath, thumbnailPath, overwrite: true);
            }
            finally
            {
                TryDeleteFile(tempThumbPath);
            }
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not regenerate thumbnail {ThumbName}", Path.GetFileName(thumbnailPath));
            return false;
        }
        finally
        {
            DecodeConcurrencyGate.Release();
        }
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

    private static PhotoFileStreamResult? TryOpenReadStream(string fullPath, string contentType, string downloadFileName)
    {
        try
        {
            var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read | FileShare.Delete,
                64 * 1024,
                useAsync: true);
            return new PhotoFileStreamResult(stream, contentType, downloadFileName, stream.Length);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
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

    private static (string ContentType, string Extension, SKEncodedImageFormat Format) DetectFormatByMagicBytes(byte[] bytes)
    {
        // JPEG: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return ("image/jpeg", "jpg", SKEncodedImageFormat.Jpeg);
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
        {
            return ("image/png", "png", SKEncodedImageFormat.Png);
        }

        // WebP: RIFF....WEBP
        if (bytes.Length >= 12
            && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
            && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
        {
            return ("image/webp", "webp", SKEncodedImageFormat.Webp);
        }

        throw new DomainValidationException(
            "Dateiformat nicht unterstützt. Erlaubt sind ausschließlich gültige JPEG-, PNG- oder WebP-Bilder.");
    }

    private static SKBitmap ApplyExifOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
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
            using var directImage = SKImage.FromBitmap(source)
                ?? throw new DomainValidationException("Vorschaubild konnte nicht erstellt werden.");
            using var directData = directImage.Encode(SKEncodedImageFormat.Webp, ThumbnailWebpQuality)
                ?? throw new DomainValidationException("Vorschaubild konnte nicht als WebP kodiert werden.");
            return directData.ToArray();
        }

        var scale = (double)ThumbnailMaxSidePx / maxSide;
        var targetW = Math.Max(1, (int)Math.Round(source.Width * scale));
        var targetH = Math.Max(1, (int)Math.Round(source.Height * scale));

        using var resized = source.Resize(new SKImageInfo(targetW, targetH), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var image = SKImage.FromBitmap(resized ?? source)
            ?? throw new DomainValidationException("Vorschaubild konnte nicht erstellt werden.");
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, ThumbnailWebpQuality)
            ?? throw new DomainValidationException("Vorschaubild konnte nicht als WebP kodiert werden.");
        return encoded.ToArray();
    }

    private void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete media file at {MediaFileName}", Path.GetFileName(path));
        }
    }
}
