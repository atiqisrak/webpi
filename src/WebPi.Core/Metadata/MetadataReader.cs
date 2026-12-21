using System.Xml.Linq;
using ImageMagick;

namespace WebPi.Core.Metadata;

public sealed record MetadataEntry(string Group, string Name, string Value);

public sealed record MetadataSnapshot
{
    public IReadOnlyList<MetadataEntry> Entries { get; init; } = [];

    public MetadataEdits Descriptive { get; init; } = new();

    public bool HasLocation { get; init; }

    public bool HasCameraInfo { get; init; }

    public bool HasColorProfile { get; init; }
}

/// <summary>Reads EXIF, IPTC, XMP and ICC data from a file.</summary>
public static class MetadataReader
{
    public static MetadataSnapshot Read(string path)
    {
        MagickSetup.EnsureInitialized();
        using var image = new MagickImage(path, new MagickReadSettings { FrameIndex = 0, FrameCount = 1 });

        var entries = new List<MetadataEntry>();
        var hasLocation = false;
        var hasCamera = false;

        if (image.GetExifProfile() is { } exif)
        {
            foreach (var value in exif.Values)
            {
                var name = value.Tag.ToString();
                var text = FormatValue(value.GetValue());
                if (text.Length == 0)
                {
                    continue;
                }

                entries.Add(new MetadataEntry("EXIF", name, text));
                hasLocation |= name.StartsWith("GPS", StringComparison.Ordinal);
                hasCamera |= name is "Make" or "Model" or "SerialNumber" or "LensModel";
            }
        }

        if (image.GetIptcProfile() is { } iptc)
        {
            foreach (var value in iptc.Values)
            {
                entries.Add(new MetadataEntry("IPTC", value.Tag.ToString(), value.Value));
            }
        }

        MetadataEdits descriptive = new();
        if (image.GetXmpProfile()?.ToXDocument() is { } xmp)
        {
            var (xmpEntries, found) = ReadXmp(xmp);
            entries.AddRange(xmpEntries);
            descriptive = found;
            hasLocation |= xmpEntries.Any(e => e.Name.StartsWith("GPS", StringComparison.OrdinalIgnoreCase));
        }

        var icc = image.GetColorProfile();
        if (icc is not null)
        {
            entries.Add(new MetadataEntry("ICC", "Profile", string.IsNullOrWhiteSpace(icc.Description) ? "(unnamed)" : icc.Description));
        }

        // Fall back to EXIF for files that were described without XMP.
        if (string.IsNullOrWhiteSpace(descriptive.AltText) &&
            entries.FirstOrDefault(e => e.Group == "EXIF" && e.Name == "ImageDescription") is { } desc)
        {
            descriptive = descriptive with { AltText = desc.Value };
        }

        return new MetadataSnapshot
        {
            Entries = entries,
            Descriptive = descriptive,
            HasLocation = hasLocation,
            HasCameraInfo = hasCamera,
            HasColorProfile = icc is not null,
        };
    }

    private static (List<MetadataEntry>, MetadataEdits) ReadXmp(XDocument doc)
    {
        var entries = new List<MetadataEntry>();
        var found = new MetadataEdits();

        foreach (var description in doc.Descendants(XmpWriter.Rdf + "Description"))
        {
            foreach (var attribute in description.Attributes().Where(a => !a.IsNamespaceDeclaration && a.Name.Namespace != XmpWriter.Rdf))
            {
                Add(attribute.Name, attribute.Value);
            }

            foreach (var element in description.Elements())
            {
                var items = element.Descendants(XmpWriter.Rdf + "li").Select(li => li.Value.Trim()).Where(v => v.Length > 0).ToList();
                var value = items.Count > 0 ? string.Join("; ", items) : element.Value.Trim();
                Add(element.Name, value);
            }
        }

        return (entries, found);

        void Add(XName name, string value)
        {
            if (value.Length == 0)
            {
                return;
            }

            var prefix = doc.Root?.GetPrefixOfNamespace(name.Namespace) ?? LastSegment(name);
            entries.Add(new MetadataEntry("XMP", $"{prefix}:{name.LocalName}", value));

            found = name.LocalName switch
            {
                "AltTextAccessibility" => found with { AltText = value },
                "description" when name.Namespace == XmpWriter.Dc && string.IsNullOrWhiteSpace(found.AltText) => found with { AltText = value },
                "ExtDescrAccessibility" => found with { ExtendedDescription = value },
                "title" when name.Namespace == XmpWriter.Dc => found with { Title = value },
                "rights" when name.Namespace == XmpWriter.Dc => found with { Copyright = value },
                "creator" when name.Namespace == XmpWriter.Dc => found with { Creator = value },
                _ => found,
            };
        }

        static string LastSegment(XName name) => name.Namespace.NamespaceName.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "xmp";
    }

    private static string FormatValue(object? value) => value switch
    {
        null => "",
        byte[] bytes => bytes.Length > 32 ? $"({bytes.Length} bytes)" : BitConverter.ToString(bytes),
        Array array => string.Join(", ", array.Cast<object?>().Select(FormatValue)),
        Rational r => r.ToDouble().ToString("0.####", System.Globalization.CultureInfo.InvariantCulture),
        SignedRational r => r.ToDouble().ToString("0.####", System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString()?.Trim() ?? "",
    };
}
