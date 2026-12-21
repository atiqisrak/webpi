using WebPi.Core.Formats;
using WebPi.Core.Metadata;

namespace WebPi.Core.Conversion;

public enum MetadataMode
{
    /// <summary>Copy every metadata block the target format can hold.</summary>
    KeepAll,

    /// <summary>Keep descriptions, alt text, copyright and color profile; drop GPS, serial numbers and owner names.</summary>
    RemovePrivate,

    /// <summary>Drop all metadata except the color profile (removing it would shift colors).</summary>
    RemoveAll,
}

public enum ConflictMode
{
    Rename,
    Overwrite,
    Skip,
}

/// <summary>How each image is encoded.</summary>
public sealed record ConversionOptions
{
    public required ImageFormatInfo Target { get; init; }

    /// <summary>1–100. Used by lossy encoders.</summary>
    public int Quality { get; init; } = 85;

    /// <summary>Use lossless encoding when the target supports both modes.</summary>
    public bool Lossless { get; init; }

    /// <summary>0–9 zlib level for PNG.</summary>
    public int PngCompressionLevel { get; init; } = 6;

    /// <summary>2–256 palette size for GIF.</summary>
    public int GifColors { get; init; } = 256;

    /// <summary>Fill for transparent pixels when the target has no alpha channel.</summary>
    public string BackgroundColor { get; init; } = "#FFFFFF";

    /// <summary>Rotate pixels to match the EXIF orientation tag.</summary>
    public bool AutoOrient { get; init; } = true;

    /// <summary>Keep animations when both source and target support them; otherwise the first frame is used.</summary>
    public bool KeepAnimation { get; init; } = true;

    public MetadataMode Metadata { get; init; } = MetadataMode.RemovePrivate;

    /// <summary>Alt text, title, author and copyright applied to every file (per-file values win).</summary>
    public MetadataEdits Descriptive { get; init; } = new();

    /// <summary>Per-source-file overrides, keyed by full source path.</summary>
    public IReadOnlyDictionary<string, MetadataEdits> PerFile { get; init; } = new Dictionary<string, MetadataEdits>();

    /// <summary>The descriptive fields for one file: per-file values replace the shared ones field by field.</summary>
    public MetadataEdits DescriptiveFor(string sourcePath)
    {
        if (!PerFile.TryGetValue(sourcePath, out var own))
        {
            return Descriptive;
        }

        static string? Pick(string? own, string? shared) => string.IsNullOrWhiteSpace(own) ? shared : own;
        return new MetadataEdits
        {
            AltText = Pick(own.AltText, Descriptive.AltText),
            ExtendedDescription = Pick(own.ExtendedDescription, Descriptive.ExtendedDescription),
            Title = Pick(own.Title, Descriptive.Title),
            Creator = Pick(own.Creator, Descriptive.Creator),
            Copyright = Pick(own.Copyright, Descriptive.Copyright),
        };
    }

    /// <summary>Resize, crop, rotate, color and watermark changes.</summary>
    public EditOptions Edits { get; init; } = new();

    /// <summary>Sizes embedded in an ICO file.</summary>
    public IReadOnlyList<uint> IconSizes { get; init; } = [256, 128, 64, 48, 32, 16];

    /// <summary>True when the encoder should run in lossless mode for this target.</summary>
    public bool UseLossless => Target.SupportsLossless && (Lossless || !Target.SupportsLossy);
}

/// <summary>Where converted files go and what they are called.</summary>
public sealed record OutputOptions
{
    /// <summary>Destination folder, or null to write next to each source file.</summary>
    public string? Directory { get; init; }

    /// <summary>Put files in a subfolder named after the target format, e.g. <c>webp\</c>.</summary>
    public bool FormatSubfolder { get; init; }

    public string NamingTemplate { get; init; } = Conversion.NamingTemplate.Default;

    public ConflictMode Conflict { get; init; } = ConflictMode.Rename;
}
