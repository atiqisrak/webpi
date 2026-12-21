using ImageMagick;

namespace WebPi.Core.Formats;

public enum FormatFamily
{
    Web,
    Modern,
    Icon,
    Pro,
    Raw,
    Vector,
    Document,
    Legacy,
}

/// <summary>What kinds of embedded metadata a format can carry.</summary>
[Flags]
public enum MetadataSupport
{
    None = 0,
    Exif = 1,
    Xmp = 2,
    Iptc = 4,
    Icc = 8,
    All = Exif | Xmp | Iptc | Icc,
}

public sealed record ImageFormatInfo
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required FormatFamily Family { get; init; }
    public required IReadOnlyList<string> Extensions { get; init; }
    public required MagickFormat Magick { get; init; }

    public bool CanRead { get; init; } = true;
    public bool CanWrite { get; init; }
    public bool SupportsAlpha { get; init; }
    public bool SupportsLossy { get; init; }
    public bool SupportsLossless { get; init; }
    public bool SupportsAnimation { get; init; }
    public bool SupportsMultiPage { get; init; }
    public MetadataSupport Metadata { get; init; }

    /// <summary>Maximum width/height the format can store, or null when unlimited.</summary>
    public uint? MaxDimension { get; init; }

    public string DefaultExtension => Extensions[0];

    public bool SupportsMultipleFrames => SupportsAnimation || SupportsMultiPage;

    public override string ToString() => DisplayName;
}
