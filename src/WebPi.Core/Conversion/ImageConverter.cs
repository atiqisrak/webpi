using System.Diagnostics;
using ImageMagick;
using WebPi.Core.Formats;
using WebPi.Core.Metadata;

namespace WebPi.Core.Conversion;

/// <summary>Converts a single source file. Stateless and safe to call from many threads.</summary>
public sealed class ImageConverter
{
    private enum FrameLayout
    {
        Single,
        Animation,
        Pages,
    }

    public ImageConverter()
    {
        MagickSetup.EnsureInitialized();
    }

    public ConversionResult Convert(
        string sourcePath,
        int index,
        ConversionOptions options,
        OutputOptions output,
        OutputPathPlanner planner,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var warnings = new List<string>();
        var written = new List<string>();
        long inputBytes = 0;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            inputBytes = new FileInfo(sourcePath).Length;

            var source = FormatRegistry.FindByExtension(sourcePath);
            using var frames = Read(sourcePath, source);
            var layout = Arrange(frames, source, options, warnings);
            var descriptive = options.DescriptiveFor(sourcePath);
            WarnIfUnstorable(descriptive, options, warnings);

            foreach (var frame in frames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Prepare(frame, options, descriptive, warnings);
            }

            cancellationToken.ThrowIfCancellationRequested();

            var directory = ResolveDirectory(sourcePath, options, output);
            var first = frames[0];
            var baseName = NamingTemplate.Expand(output.NamingTemplate, new NamingContext(
                sourcePath, options.Target.Id, first.Width, first.Height, index, DateTime.Now));
            var ext = options.Target.DefaultExtension;

            if (layout == FrameLayout.Pages && !options.Target.SupportsMultiPage)
            {
                // e.g. multi-page TIFF → PNG: one file per page.
                for (var page = 0; page < frames.Count; page++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var path = Path.Combine(directory, $"{baseName}-{page + 1}{ext}");
                    Write(path, sourcePath, planner, written, temp => frames[page].Write(temp, options.Target.Magick));
                }
            }
            else if (frames.Count > 1)
            {
                if (options.Target.Id == "gif")
                {
                    frames.Optimize();
                }

                Write(Path.Combine(directory, baseName + ext), sourcePath, planner, written,
                    temp => frames.Write(temp, options.Target.Magick));
            }
            else
            {
                Write(Path.Combine(directory, baseName + ext), sourcePath, planner, written,
                    temp => first.Write(temp, options.Target.Magick));
            }

            return Finish(written.Count > 0 ? ConversionStatus.Succeeded : ConversionStatus.Skipped,
                written.Count > 0 ? null : "Skipped: a file with that name already exists.");
        }
        catch (OperationCanceledException)
        {
            return Finish(ConversionStatus.Cancelled, null);
        }
        catch (Exception ex) when (ex is MagickException or IOException or UnauthorizedAccessException)
        {
            return Finish(ConversionStatus.Failed, FriendlyError(ex));
        }

        ConversionResult Finish(ConversionStatus status, string? error) => new()
        {
            SourcePath = sourcePath,
            Status = status,
            OutputPaths = written,
            InputBytes = inputBytes,
            OutputBytes = written.Sum(p => File.Exists(p) ? new FileInfo(p).Length : 0),
            Warnings = warnings,
            Error = error,
            Elapsed = stopwatch.Elapsed,
        };
    }

    /// <summary>
    /// Encodes the first image (or first frame/page) in memory with the same pipeline as
    /// <see cref="Convert"/>, without touching disk. Used for size estimates and before/after previews.
    /// </summary>
    public PreviewResult Preview(string sourcePath, ConversionOptions options, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var warnings = new List<string>();
        var source = FormatRegistry.FindByExtension(sourcePath);
        using var frames = Read(sourcePath, source);
        var layout = Arrange(frames, source, options, warnings);
        var frameCount = frames.Count;

        var first = frames[0];
        Prepare(first, options, options.DescriptiveFor(sourcePath), warnings);
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = new MemoryStream();
        first.Write(stream, options.Target.Magick);

        return new PreviewResult
        {
            Data = stream.ToArray(),
            Width = first.Width,
            Height = first.Height,
            Warnings = warnings,
            // Multi-frame output is estimated from one frame, so the size is only a guide.
            IsApproximate = layout != FrameLayout.Single && frameCount > 1,
            FrameCount = frameCount,
        };
    }

    private static MagickImageCollection Read(string path, ImageFormatInfo? source)
    {
        var settings = new MagickReadSettings();

        // These containers hold a primary image plus extras (PSD layers, RAW previews,
        // HEIC thumbnails). Only the primary/composite image is wanted.
        if (source is not null && (source.Family == FormatFamily.Raw || source.Id is "psd" or "heic" or "avif"))
        {
            settings.FrameIndex = 0;
            settings.FrameCount = 1;
        }

        var frames = new MagickImageCollection();
        frames.Read(path, settings);
        return frames;
    }

    /// <summary>Reduces the frame list to what the target can hold and reports how it is laid out.</summary>
    private static FrameLayout Arrange(MagickImageCollection frames, ImageFormatInfo? source, ConversionOptions options, List<string> warnings)
    {
        var target = options.Target;

        if (frames.Count <= 1)
        {
            return FrameLayout.Single;
        }

        switch (source?.Id)
        {
            case "ico" or "cur":
                // Keep only the largest icon size.
                KeepOnly(frames, frames.OrderByDescending(f => (long)f.Width * f.Height).First());
                return FrameLayout.Single;

            case "xcf":
                // GIMP layers → one flattened image.
                var flattened = frames.Merge();
                frames.Clear();
                frames.Add(flattened);
                return FrameLayout.Single;
        }

        if (source?.SupportsAnimation == true)
        {
            frames.Coalesce();
            if (target.SupportsAnimation && options.KeepAnimation)
            {
                return FrameLayout.Animation;
            }

            KeepOnly(frames, frames[0]);
            warnings.Add(target.SupportsAnimation
                ? "Animation is turned off, so only the first frame was saved."
                : $"{target.DisplayName} can't store animation, so only the first frame was saved.");
            return FrameLayout.Single;
        }

        if (!target.SupportsMultiPage)
        {
            warnings.Add($"{frames.Count} pages were saved as separate {target.DisplayName} files.");
        }

        return FrameLayout.Pages;
    }

    private static void KeepOnly(MagickImageCollection frames, IMagickImage<float> keep)
    {
        var copy = keep.Clone();
        frames.Clear();
        frames.Add(copy);
    }

    /// <summary>Formats whose files can carry an XMP block (and so alt text).</summary>
    private static readonly HashSet<string> s_xmpFormats = ["jpg", "png", "webp", "tiff", "avif", "jxl", "jp2", "gif", "psd"];

    private static void WarnIfUnstorable(MetadataEdits descriptive, ConversionOptions options, List<string> warnings)
    {
        if (descriptive.HasAny && !s_xmpFormats.Contains(options.Target.Id))
        {
            warnings.Add($"{options.Target.DisplayName} can't store alt text or other descriptions, so they were not saved.");
        }
    }

    private static void Prepare(IMagickImage<float> image, ConversionOptions options, MetadataEdits descriptive, List<string> warnings)
    {
        var target = options.Target;

        if (options.AutoOrient)
        {
            image.AutoOrient();
        }

        if (image.ColorSpace == ColorSpace.CMYK && target.Id is not ("jpg" or "tiff" or "psd" or "pdf"))
        {
            if (image.GetColorProfile() is not null)
            {
                image.TransformColorSpace(ColorProfiles.SRGB);
            }
            else
            {
                image.ColorSpace = ColorSpace.sRGB;
            }
        }

        ImageEdits.Apply(image, options.Edits, warnings);

        if (image.HasAlpha && !target.SupportsAlpha)
        {
            image.BackgroundColor = new MagickColor(options.BackgroundColor);
            image.Alpha(AlphaOption.Remove);
            image.Alpha(AlphaOption.Off);
        }

        if (target.Id == "ico" && image.Width != image.Height)
        {
            // Icons are square; pad instead of stretching.
            var side = Math.Max(image.Width, image.Height);
            image.BackgroundColor = MagickColors.Transparent;
            image.Extent(side, side, Gravity.Center);
        }

        if (target.MaxDimension is { } max && (image.Width > max || image.Height > max))
        {
            if (target.Id != "ico")
            {
                warnings.Add($"Scaled down to fit the {target.DisplayName} limit of {max}×{max} pixels.");
            }

            image.Resize(new MagickGeometry(max, max));
        }

        switch (options.Metadata)
        {
            case MetadataMode.RemovePrivate:
                PrivacyFilter.Apply(image);
                break;

            case MetadataMode.RemoveAll:
                // Not Strip(): on PNG it also stops the encoder writing profiles added afterwards (alt text).
                foreach (var name in image.ProfileNames.ToList())
                {
                    if (!name.Equals("icc", StringComparison.OrdinalIgnoreCase) && !name.Equals("icm", StringComparison.OrdinalIgnoreCase))
                    {
                        image.RemoveProfile(name);
                    }
                }

                image.SetAttribute("comment", "");
                break;
        }

        // After privacy filtering, so alt text and copyright always survive "remove private".
        XmpWriter.Apply(image, descriptive, s_xmpFormats.Contains(target.Id));

        ApplyEncoder(image, options);
    }

    private static void ApplyEncoder(IMagickImage<float> image, ConversionOptions options)
    {
        var quality = (uint)Math.Clamp(options.Quality, 1, 100);
        var lossless = options.UseLossless;

        switch (options.Target.Id)
        {
            case "jpg":
                image.Quality = quality;
                break;

            case "webp":
                image.Quality = lossless ? 100 : quality;
                image.Settings.SetDefine(MagickFormat.WebP, "lossless", lossless);
                break;

            case "avif":
                image.Quality = lossless ? 100 : quality;
                image.Settings.SetDefine(MagickFormat.Heic, "speed", 6);
                if (lossless)
                {
                    image.Settings.SetDefine(MagickFormat.Heic, "lossless", true);
                }
                break;

            case "jxl" or "jp2":
                image.Quality = lossless ? 100 : quality;
                break;

            case "png":
                image.Settings.SetDefine(MagickFormat.Png, "compression-level", Math.Clamp(options.PngCompressionLevel, 0, 9));
                break;

            case "tiff" or "pdf":
                image.Settings.Compression = lossless ? CompressionMethod.Zip : CompressionMethod.JPEG;
                image.Quality = quality;
                break;

            case "gif" when options.GifColors < 256:
                image.Quantize(new QuantizeSettings { Colors = (uint)Math.Clamp(options.GifColors, 2, 256) });
                break;

            case "ico":
                var sizes = options.IconSizes.Where(s => s <= image.Width).DefaultIfEmpty(image.Width).OrderDescending();
                image.Settings.SetDefine("icon:auto-resize", string.Join(',', sizes));
                break;
        }
    }

    private static string ResolveDirectory(string sourcePath, ConversionOptions options, OutputOptions output)
    {
        var directory = string.IsNullOrWhiteSpace(output.Directory)
            ? Path.GetDirectoryName(Path.GetFullPath(sourcePath))!
            : output.Directory;

        if (output.FormatSubfolder)
        {
            directory = Path.Combine(directory, options.Target.Id);
        }

        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>
    /// Reserves a name, then writes to a temporary file and renames it, so a failed
    /// conversion never leaves a half-written output behind.
    /// </summary>
    private static void Write(string desiredPath, string sourcePath, OutputPathPlanner planner, List<string> written, Action<string> write)
    {
        var path = planner.Reserve(desiredPath, sourcePath);
        if (path is null)
        {
            return;
        }

        var temp = Path.Combine(Path.GetDirectoryName(path)!, $".webpi-{Guid.NewGuid():N}.tmp");
        try
        {
            write(temp);
            File.Move(temp, path, overwrite: true);
            written.Add(path);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public static string FriendlyError(Exception ex)
    {
        switch (ex)
        {
            case UnauthorizedAccessException:
                return "Access denied. The folder may be read-only or the file is open in another program.";
            case MagickMissingDelegateErrorException:
                return "This file type can't be decoded by the bundled engine.";
            case MagickCorruptImageErrorException:
                return "The file appears to be damaged or incomplete.";
        }

        // ImageMagick messages end with "@ error/coder.c/Function/123": useful for us, noise for users.
        var message = ex.Message;
        var at = message.IndexOf(" @ ", StringComparison.Ordinal);
        return (at > 0 ? message[..at] : message).Trim();
    }
}
