using ImageMagick;
using WebPi.Core.Formats;

namespace WebPi.Core.Imaging;

public sealed record ImageDetails(uint Width, uint Height, string FormatName, long FileSize);

/// <summary>Reads image headers and builds small previews for the file grid.</summary>
public static class ImageInspector
{
    /// <summary>Reads dimensions without decoding pixels where the format allows it.</summary>
    public static ImageDetails Inspect(string path)
    {
        MagickSetup.EnsureInitialized();
        var size = new FileInfo(path).Length;
        var format = FormatRegistry.FindByExtension(path);

        var info = new MagickImageInfo();
        info.Read(path, new MagickReadSettings { FrameIndex = 0, FrameCount = 1 });
        return new ImageDetails(info.Width, info.Height, format?.DisplayName ?? info.Format.ToString().ToUpperInvariant(), size);
    }

    /// <summary>Returns a PNG no larger than <paramref name="maxSize"/> on its longest side.</summary>
    public static byte[] CreateThumbnail(string path, uint maxSize)
    {
        MagickSetup.EnsureInitialized();
        var format = FormatRegistry.FindByExtension(path);

        var settings = new MagickReadSettings();
        if (format?.Id is not ("ico" or "cur"))
        {
            settings.FrameIndex = 0;
            settings.FrameCount = 1;
        }

        if (format?.Id == "jpg")
        {
            // Lets libjpeg decode at a reduced scale: much faster for large photos.
            settings.SetDefine(MagickFormat.Jpeg, "size", $"{maxSize * 2}x{maxSize * 2}");
        }

        using var frames = new MagickImageCollection();
        frames.Read(path, settings);

        var image = frames.OrderByDescending(f => (long)f.Width * f.Height).First();
        image.AutoOrient();
        image.Thumbnail(new MagickGeometry(maxSize, maxSize) { Greater = true });
        image.Strip();
        image.Quality = 50;
        return image.ToByteArray(MagickFormat.Png);
    }

    /// <summary>Decodes an encoded preview (e.g. from <c>ImageConverter.Preview</c>) to a PNG the UI can always display.</summary>
    public static byte[] RenderPng(byte[] encoded, ImageFormatInfo format, uint? width = null, uint? height = null)
    {
        MagickSetup.EnsureInitialized();
        using var image = new MagickImage(encoded, new MagickReadSettings { Format = format.Magick, FrameIndex = 0, FrameCount = 1 });
        Fit(image, width, height);
        return image.ToByteArray(MagickFormat.Png);
    }

    /// <summary>The first frame of a source file as a PNG, oriented upright and scaled to exactly the given size.</summary>
    public static byte[] RenderPng(string path, uint? width = null, uint? height = null, bool autoOrient = true)
    {
        MagickSetup.EnsureInitialized();
        using var image = new MagickImage(path, new MagickReadSettings { FrameIndex = 0, FrameCount = 1 });
        if (autoOrient)
        {
            image.AutoOrient();
        }

        Fit(image, width, height);
        return image.ToByteArray(MagickFormat.Png);
    }

    private static void Fit(MagickImage image, uint? width, uint? height)
    {
        if (width is { } w && height is { } h && (image.Width != w || image.Height != h))
        {
            image.Resize(new MagickGeometry(w, h) { IgnoreAspectRatio = true });
        }
    }
}
