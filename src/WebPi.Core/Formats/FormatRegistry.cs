using ImageMagick;

namespace WebPi.Core.Formats;

/// <summary>
/// The formats Contwist knows about. Read/write flags are intersected with what the
/// bundled ImageMagick build actually supports, so the list never promises more
/// than the engine can do.
/// </summary>
public static class FormatRegistry
{
    private static readonly Lazy<IReadOnlyList<ImageFormatInfo>> s_all = new(Build);
    private static readonly Lazy<Dictionary<string, ImageFormatInfo>> s_byExtension = new(() =>
    {
        var map = new Dictionary<string, ImageFormatInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var format in All)
        {
            foreach (var ext in format.Extensions)
            {
                map.TryAdd(ext, format);
            }
        }
        return map;
    });

    public static IReadOnlyList<ImageFormatInfo> All => s_all.Value;

    public static IEnumerable<ImageFormatInfo> Readable => All.Where(f => f.CanRead);

    public static IEnumerable<ImageFormatInfo> Writable => All.Where(f => f.CanWrite);

    public static ImageFormatInfo? FindById(string id) =>
        All.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));

    public static ImageFormatInfo? FindByExtension(string extensionOrPath)
    {
        var ext = extensionOrPath.Contains('.') ? Path.GetExtension(extensionOrPath) : "." + extensionOrPath;
        return s_byExtension.Value.GetValueOrDefault(ext);
    }

    public static bool IsSupportedInput(string path) => FindByExtension(path)?.CanRead == true;

    private static List<ImageFormatInfo> Build()
    {
        MagickSetup.EnsureInitialized();

        var engine = MagickNET.SupportedFormats.ToDictionary(f => f.Format);
        var result = new List<ImageFormatInfo>();

        foreach (var format in Definitions())
        {
            if (!engine.TryGetValue(format.Magick, out var info))
            {
                continue;
            }

            result.Add(format with
            {
                CanRead = format.CanRead && info.SupportsReading,
                CanWrite = format.CanWrite && info.SupportsWriting,
            });
        }

        return result;
    }

    private static IEnumerable<ImageFormatInfo> Definitions()
    {
        const MetadataSupport ExifXmpIcc = MetadataSupport.Exif | MetadataSupport.Xmp | MetadataSupport.Icc;

        // Web
        yield return new()
        {
            Id = "jpg", DisplayName = "JPG", Description = "Photos, universal support",
            Family = FormatFamily.Web, Extensions = [".jpg", ".jpeg", ".jpe", ".jfif"], Magick = MagickFormat.Jpeg,
            CanWrite = true, SupportsLossy = true, Metadata = MetadataSupport.All, MaxDimension = 65535,
        };
        yield return new()
        {
            Id = "png", DisplayName = "PNG", Description = "Lossless, transparency",
            Family = FormatFamily.Web, Extensions = [".png"], Magick = MagickFormat.Png,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true, Metadata = ExifXmpIcc,
        };
        yield return new()
        {
            Id = "webp", DisplayName = "WebP", Description = "Small web images, animation",
            Family = FormatFamily.Web, Extensions = [".webp"], Magick = MagickFormat.WebP,
            CanWrite = true, SupportsAlpha = true, SupportsLossy = true, SupportsLossless = true,
            SupportsAnimation = true, Metadata = ExifXmpIcc, MaxDimension = 16383,
        };
        yield return new()
        {
            Id = "gif", DisplayName = "GIF", Description = "Animation, 256 colors",
            Family = FormatFamily.Web, Extensions = [".gif"], Magick = MagickFormat.Gif,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true, SupportsAnimation = true,
            Metadata = MetadataSupport.Xmp, MaxDimension = 65535,
        };

        // Modern
        yield return new()
        {
            Id = "avif", DisplayName = "AVIF", Description = "Smallest files, modern browsers",
            Family = FormatFamily.Modern, Extensions = [".avif"], Magick = MagickFormat.Avif,
            CanWrite = true, SupportsAlpha = true, SupportsLossy = true, SupportsLossless = true,
            Metadata = ExifXmpIcc,
        };
        yield return new()
        {
            Id = "jxl", DisplayName = "JPEG XL", Description = "Next-gen photos, lossless JPG recompression",
            Family = FormatFamily.Modern, Extensions = [".jxl"], Magick = MagickFormat.Jxl,
            CanWrite = true, SupportsAlpha = true, SupportsLossy = true, SupportsLossless = true,
            Metadata = ExifXmpIcc,
        };
        yield return new()
        {
            Id = "heic", DisplayName = "HEIC", Description = "iPhone photos (read only)",
            Family = FormatFamily.Modern, Extensions = [".heic", ".heif", ".hif"], Magick = MagickFormat.Heic,
            CanWrite = false, SupportsAlpha = true, SupportsLossy = true, Metadata = ExifXmpIcc,
        };
        yield return new()
        {
            Id = "jp2", DisplayName = "JPEG 2000", Description = "Archival and medical imaging",
            Family = FormatFamily.Modern, Extensions = [".jp2", ".j2k", ".jpf", ".jpx"], Magick = MagickFormat.Jp2,
            CanWrite = true, SupportsAlpha = true, SupportsLossy = true, SupportsLossless = true,
            Metadata = MetadataSupport.Icc,
        };

        // Icons
        yield return new()
        {
            Id = "ico", DisplayName = "ICO", Description = "Windows icons, multiple sizes",
            Family = FormatFamily.Icon, Extensions = [".ico"], Magick = MagickFormat.Ico,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true, MaxDimension = 256,
        };
        yield return new()
        {
            Id = "cur", DisplayName = "CUR", Description = "Windows cursor (read only)",
            Family = FormatFamily.Icon, Extensions = [".cur"], Magick = MagickFormat.Cur,
            SupportsAlpha = true,
        };

        // Pro
        yield return new()
        {
            Id = "tiff", DisplayName = "TIFF", Description = "Print and archive, multi-page",
            Family = FormatFamily.Pro, Extensions = [".tif", ".tiff"], Magick = MagickFormat.Tiff,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true, SupportsLossy = true,
            SupportsMultiPage = true, Metadata = MetadataSupport.All,
        };
        yield return new()
        {
            Id = "psd", DisplayName = "PSD", Description = "Photoshop document (flattened)",
            Family = FormatFamily.Pro, Extensions = [".psd", ".psb"], Magick = MagickFormat.Psd,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true, Metadata = MetadataSupport.All,
            MaxDimension = 30000,
        };
        yield return new()
        {
            Id = "xcf", DisplayName = "XCF", Description = "GIMP image (read only)",
            Family = FormatFamily.Pro, Extensions = [".xcf"], Magick = MagickFormat.Xcf,
            SupportsAlpha = true,
        };
        yield return new()
        {
            Id = "exr", DisplayName = "EXR", Description = "HDR, visual effects",
            Family = FormatFamily.Pro, Extensions = [".exr"], Magick = MagickFormat.Exr,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true,
        };
        yield return new()
        {
            Id = "hdr", DisplayName = "HDR", Description = "Radiance HDR",
            Family = FormatFamily.Pro, Extensions = [".hdr"], Magick = MagickFormat.Hdr,
            CanWrite = true, SupportsLossless = true,
        };
        yield return new()
        {
            Id = "tga", DisplayName = "TGA", Description = "Games and textures",
            Family = FormatFamily.Pro, Extensions = [".tga", ".icb", ".vda", ".vst"], Magick = MagickFormat.Tga,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true, MaxDimension = 65535,
        };
        yield return new()
        {
            Id = "dds", DisplayName = "DDS", Description = "DirectX textures",
            Family = FormatFamily.Pro, Extensions = [".dds"], Magick = MagickFormat.Dds,
            CanWrite = true, SupportsAlpha = true, SupportsLossy = true,
        };

        // Camera RAW (read only)
        foreach (var (id, name, exts, magick) in new (string, string, string[], MagickFormat)[]
        {
            ("dng", "DNG", [".dng"], MagickFormat.Dng),
            ("cr2", "Canon CR2", [".cr2"], MagickFormat.Cr2),
            ("cr3", "Canon CR3", [".cr3"], MagickFormat.Cr3),
            ("crw", "Canon CRW", [".crw"], MagickFormat.Crw),
            ("nef", "Nikon NEF", [".nef", ".nrw"], MagickFormat.Nef),
            ("arw", "Sony ARW", [".arw", ".srf", ".sr2"], MagickFormat.Arw),
            ("orf", "Olympus ORF", [".orf"], MagickFormat.Orf),
            ("raf", "Fujifilm RAF", [".raf"], MagickFormat.Raf),
            ("rw2", "Panasonic RW2", [".rw2"], MagickFormat.Rw2),
            ("pef", "Pentax PEF", [".pef"], MagickFormat.Pef),
            ("srw", "Samsung SRW", [".srw"], MagickFormat.Srw),
            ("3fr", "Hasselblad 3FR", [".3fr"], MagickFormat.ThreeFr),
            ("iiq", "Phase One IIQ", [".iiq"], MagickFormat.Iiq),
        })
        {
            yield return new()
            {
                Id = id, DisplayName = name, Description = "Camera RAW (read only)",
                Family = FormatFamily.Raw, Extensions = exts, Magick = magick, Metadata = MetadataSupport.All,
            };
        }

        // Vector (rasterised on read)
        yield return new()
        {
            Id = "svg", DisplayName = "SVG", Description = "Vector graphics (read only)",
            Family = FormatFamily.Vector, Extensions = [".svg", ".svgz"], Magick = MagickFormat.Svg,
            SupportsAlpha = true,
        };
        yield return new()
        {
            Id = "emf", DisplayName = "EMF", Description = "Windows metafile (read only)",
            Family = FormatFamily.Vector, Extensions = [".emf"], Magick = MagickFormat.Emf,
            SupportsAlpha = true,
        };
        yield return new()
        {
            Id = "wmf", DisplayName = "WMF", Description = "Windows metafile (read only)",
            Family = FormatFamily.Vector, Extensions = [".wmf"], Magick = MagickFormat.Wmf,
        };

        // Document. Reading PDF needs a renderer we don't bundle yet (planned: PDFium).
        yield return new()
        {
            Id = "pdf", DisplayName = "PDF", Description = "Images as PDF pages",
            Family = FormatFamily.Document, Extensions = [".pdf"], Magick = MagickFormat.Pdf,
            CanRead = false, CanWrite = true, SupportsAlpha = true, SupportsLossy = true, SupportsLossless = true,
            SupportsMultiPage = true,
        };

        // Legacy
        yield return new()
        {
            Id = "bmp", DisplayName = "BMP", Description = "Uncompressed Windows bitmap",
            Family = FormatFamily.Legacy, Extensions = [".bmp", ".dib"], Magick = MagickFormat.Bmp,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true,
        };
        yield return new()
        {
            Id = "qoi", DisplayName = "QOI", Description = "Quite OK Image, very fast",
            Family = FormatFamily.Legacy, Extensions = [".qoi"], Magick = MagickFormat.Qoi,
            CanWrite = true, SupportsAlpha = true, SupportsLossless = true,
        };
        yield return new()
        {
            Id = "ppm", DisplayName = "PPM", Description = "Netpbm portable pixmap",
            Family = FormatFamily.Legacy, Extensions = [".ppm", ".pnm", ".pgm", ".pbm"], Magick = MagickFormat.Ppm,
            CanWrite = true, SupportsLossless = true,
        };
        yield return new()
        {
            Id = "pcx", DisplayName = "PCX", Description = "ZSoft Paintbrush",
            Family = FormatFamily.Legacy, Extensions = [".pcx"], Magick = MagickFormat.Pcx,
            CanWrite = true, SupportsLossless = true,
        };
        yield return new()
        {
            Id = "apng", DisplayName = "APNG", Description = "Animated PNG (read only)",
            Family = FormatFamily.Legacy, Extensions = [".apng"], Magick = MagickFormat.APng,
            SupportsAlpha = true, SupportsAnimation = true,
        };
        yield return new()
        {
            Id = "xpm", DisplayName = "XPM", Description = "X11 pixmap (read only)",
            Family = FormatFamily.Legacy, Extensions = [".xpm"], Magick = MagickFormat.Xpm,
        };
        yield return new()
        {
            Id = "sgi", DisplayName = "SGI", Description = "Silicon Graphics image (read only)",
            Family = FormatFamily.Legacy, Extensions = [".sgi", ".rgb", ".rgba", ".bw"], Magick = MagickFormat.Sgi,
        };
    }
}
