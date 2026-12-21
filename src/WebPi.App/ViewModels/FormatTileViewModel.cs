using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WebPi.Core.Formats;

namespace WebPi.App.ViewModels;

public sealed class FormatTileViewModel
{
    public FormatTileViewModel(ImageFormatInfo format)
    {
        Format = format;
        var color = FamilyColor(format.Family);
        AccentBrush = new SolidColorBrush(color);
        TintBrush = new SolidColorBrush(Color.FromArgb(0x26, color.R, color.G, color.B));
    }

    public ImageFormatInfo Format { get; }

    public string Label => Format.Id.ToUpperInvariant();

    public string FamilyName => Format.Family switch
    {
        FormatFamily.Pro => "Pro",
        FormatFamily.Document => "Doc",
        _ => Format.Family.ToString(),
    };

    public SolidColorBrush AccentBrush { get; }

    public SolidColorBrush TintBrush { get; }

    public string Tooltip => $"{Format.DisplayName}: {Format.Description}";

    public string Capabilities
    {
        get
        {
            var parts = new List<string>();
            if (Format.SupportsLossy) parts.Add("Lossy");
            if (Format.SupportsLossless) parts.Add("Lossless");
            if (Format.SupportsAlpha) parts.Add("Transparency");
            if (Format.SupportsAnimation) parts.Add("Animation");
            if (Format.SupportsMultiPage) parts.Add("Multi-page");
            if (Format.Metadata.HasFlag(MetadataSupport.Xmp)) parts.Add("Alt text & metadata");
            return string.Join(" · ", parts);
        }
    }

    internal static Color FamilyColor(FormatFamily family) => family switch
    {
        FormatFamily.Web => Color.FromArgb(0xFF, 0x3B, 0x82, 0xF6),
        FormatFamily.Modern => Color.FromArgb(0xFF, 0x8B, 0x5C, 0xF6),
        FormatFamily.Icon => Color.FromArgb(0xFF, 0xF5, 0x9E, 0x0B),
        FormatFamily.Pro => Color.FromArgb(0xFF, 0x10, 0xB9, 0x81),
        FormatFamily.Document => Color.FromArgb(0xFF, 0xEF, 0x44, 0x44),
        FormatFamily.Raw => Color.FromArgb(0xFF, 0xEC, 0x48, 0x99),
        FormatFamily.Vector => Color.FromArgb(0xFF, 0x06, 0xB6, 0xD4),
        _ => Colors.SlateGray,
    };
}
