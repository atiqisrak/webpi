namespace WebPi.Core.Metadata;

/// <summary>Descriptive fields written into converted files. Null or blank means "leave as is".</summary>
public sealed record MetadataEdits
{
    /// <summary>Short description for screen readers (XMP Iptc4xmpCore:AltTextAccessibility, also dc:description).</summary>
    public string? AltText { get; init; }

    /// <summary>Longer description for complex images (XMP Iptc4xmpCore:ExtDescrAccessibility).</summary>
    public string? ExtendedDescription { get; init; }

    public string? Title { get; init; }

    public string? Creator { get; init; }

    public string? Copyright { get; init; }

    public bool HasAny =>
        !string.IsNullOrWhiteSpace(AltText) || !string.IsNullOrWhiteSpace(ExtendedDescription) ||
        !string.IsNullOrWhiteSpace(Title) || !string.IsNullOrWhiteSpace(Creator) || !string.IsNullOrWhiteSpace(Copyright);
}
