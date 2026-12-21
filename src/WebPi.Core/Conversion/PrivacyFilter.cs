using System.Xml.Linq;
using ImageMagick;

namespace WebPi.Core.Conversion;

/// <summary>Removes location and device-identifying metadata while keeping descriptive fields.</summary>
internal static class PrivacyFilter
{
    private static readonly ExifTag[] s_privateExifTags =
    [
        ExifTag.GPSVersionID, ExifTag.GPSLatitudeRef, ExifTag.GPSLatitude, ExifTag.GPSLongitudeRef,
        ExifTag.GPSLongitude, ExifTag.GPSAltitudeRef, ExifTag.GPSAltitude, ExifTag.GPSTimestamp,
        ExifTag.GPSSatellites, ExifTag.GPSStatus, ExifTag.GPSMeasureMode,
        ExifTag.GPSSpeedRef, ExifTag.GPSSpeed, ExifTag.GPSTrackRef, ExifTag.GPSTrack,
        ExifTag.GPSImgDirectionRef, ExifTag.GPSImgDirection, ExifTag.GPSMapDatum,
        ExifTag.GPSDestLatitudeRef, ExifTag.GPSDestLatitude, ExifTag.GPSDestLongitudeRef,
        ExifTag.GPSDestLongitude, ExifTag.GPSDestBearingRef, ExifTag.GPSDestBearing,
        ExifTag.GPSDestDistanceRef, ExifTag.GPSDestDistance, ExifTag.GPSProcessingMethod,
        ExifTag.GPSAreaInformation, ExifTag.GPSDateStamp, ExifTag.GPSDifferential,
        ExifTag.SerialNumber, ExifTag.LensSerialNumber, ExifTag.OwnerName,
    ];

    // XMP properties (by local name) that identify a place, a device or its owner.
    private static readonly HashSet<string> s_privateXmpNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "SerialNumber", "LensSerialNumber", "BodySerialNumber", "CameraSerialNumber", "OwnerName",
        "CameraOwnerName", "ImageUniqueID", "Location", "City", "State", "Country", "CountryCode",
        "Sublocation", "LocationCreated", "LocationShown",
    };

    public static void Apply(IMagickImage<float> image)
    {
        var exif = image.GetExifProfile();
        if (exif is not null)
        {
            var changed = false;
            foreach (var tag in s_privateExifTags)
            {
                changed |= exif.RemoveValue(tag);
            }

            if (changed)
            {
                image.SetProfile(exif);
            }
        }

        var xmp = image.GetXmpProfile();
        if (xmp?.ToXDocument() is { } doc && Scrub(doc))
        {
            image.SetProfile(XmpProfile.FromXDocument(doc));
        }
    }

    /// <summary>Removes private XMP properties in place. Returns true when anything was removed.</summary>
    internal static bool Scrub(XDocument doc)
    {
        var elements = doc.Descendants().Where(e => IsPrivate(e.Name.LocalName)).ToList();
        foreach (var element in elements)
        {
            element.Remove();
        }

        // XMP allows simple properties to be written as attributes on rdf:Description.
        var attributes = doc.Descendants().Attributes()
            .Where(a => !a.IsNamespaceDeclaration && IsPrivate(a.Name.LocalName))
            .ToList();
        foreach (var attribute in attributes)
        {
            attribute.Remove();
        }

        return elements.Count > 0 || attributes.Count > 0;
    }

    private static bool IsPrivate(string localName) =>
        localName.StartsWith("GPS", StringComparison.OrdinalIgnoreCase) || s_privateXmpNames.Contains(localName);
}
