using System.Xml.Linq;
using ImageMagick;

namespace WebPi.Core.Metadata;

/// <summary>Writes descriptive fields into an image's XMP and EXIF/IPTC-compatible tags.</summary>
internal static class XmpWriter
{
    internal static readonly XNamespace X = "adobe:ns:meta/";
    internal static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    internal static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    internal static readonly XNamespace Iptc = "http://iptc.org/std/Iptc4xmpCore/1.0/xmlns/";
    private static readonly XNamespace XmlNs = XNamespace.Xml;

    public static void Apply(IMagickImage<float> image, MetadataEdits edits, bool canHoldXmp)
    {
        if (!edits.HasAny)
        {
            return;
        }

        if (canHoldXmp)
        {
            var doc = image.GetXmpProfile()?.ToXDocument() ?? NewDocument();
            var description = FindDescription(doc);

            if (Has(edits.AltText))
            {
                SetLangAlt(description, Iptc + "AltTextAccessibility", edits.AltText!);
                SetLangAlt(description, Dc + "description", edits.AltText!);
            }

            if (Has(edits.ExtendedDescription))
            {
                SetLangAlt(description, Iptc + "ExtDescrAccessibility", edits.ExtendedDescription!);
            }

            if (Has(edits.Title))
            {
                SetLangAlt(description, Dc + "title", edits.Title!);
            }

            if (Has(edits.Copyright))
            {
                SetLangAlt(description, Dc + "rights", edits.Copyright!);
            }

            if (Has(edits.Creator))
            {
                SetSeq(description, Dc + "creator", edits.Creator!);
            }

            image.SetProfile(XmpProfile.FromXDocument(doc));
        }

        // Many viewers only read EXIF, so mirror the common fields there too.
        var exif = image.GetExifProfile() ?? new ExifProfile();
        if (Has(edits.AltText))
        {
            exif.SetValue(ExifTag.ImageDescription, edits.AltText!);
        }

        if (Has(edits.Creator))
        {
            exif.SetValue(ExifTag.Artist, edits.Creator!);
        }

        if (Has(edits.Copyright))
        {
            exif.SetValue(ExifTag.Copyright, edits.Copyright!);
        }

        if (exif.Values.Count > 0)
        {
            image.SetProfile(exif);
        }
    }

    private static bool Has(string? s) => !string.IsNullOrWhiteSpace(s);

    private static XDocument NewDocument() => new(
        new XElement(X + "xmpmeta",
            new XAttribute(XNamespace.Xmlns + "x", X),
            new XElement(Rdf + "RDF",
                new XAttribute(XNamespace.Xmlns + "rdf", Rdf),
                new XElement(Rdf + "Description", new XAttribute(Rdf + "about", "")))));

    private static XElement FindDescription(XDocument doc)
    {
        var description = doc.Descendants(Rdf + "Description").FirstOrDefault();
        if (description is not null)
        {
            return description;
        }

        var rdf = doc.Descendants(Rdf + "RDF").FirstOrDefault() ?? doc.Root!;
        description = new XElement(Rdf + "Description", new XAttribute(Rdf + "about", ""));
        rdf.Add(description);
        return description;
    }

    private static void Replace(XElement description, XName name, XElement value)
    {
        // A property can be written as an attribute or as a child element: drop both forms first.
        description.Attribute(name)?.Remove();
        description.Element(name)?.Remove();
        description.Add(value);
    }

    private static void SetLangAlt(XElement description, XName name, string text) =>
        Replace(description, name,
            new XElement(name, new XElement(Rdf + "Alt",
                new XElement(Rdf + "li", new XAttribute(XmlNs + "lang", "x-default"), text))));

    private static void SetSeq(XElement description, XName name, string text) =>
        Replace(description, name, new XElement(name, new XElement(Rdf + "Seq", new XElement(Rdf + "li", text))));
}
