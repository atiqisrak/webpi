using System.Text.RegularExpressions;

namespace WebPi.Core.Metadata;

/// <summary>Alt text suggestions and quality checks.</summary>
public static partial class AltTextHints
{
    public const int RecommendedMaxLength = 125;

    /// <summary>"IMG_2041-red_bike.jpg" → "IMG 2041 red bike". A starting point for the person to edit.</summary>
    public static string FromFileName(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        name = Separators().Replace(name, " ").Trim();
        return name;
    }

    /// <summary>Plain-language problems with a piece of alt text. Empty when it looks fine.</summary>
    public static IReadOnlyList<string> Check(string? alt)
    {
        var hints = new List<string>();
        var text = alt?.Trim() ?? "";

        if (text.Length == 0)
        {
            hints.Add("No alt text yet.");
            return hints;
        }

        if (text.Length > RecommendedMaxLength)
        {
            hints.Add($"Long ({text.Length} characters). Keep alt text under {RecommendedMaxLength} and put the rest in the long description.");
        }

        if (RedundantStart().IsMatch(text))
        {
            hints.Add("Screen readers already say it's an image. Start with what it shows instead.");
        }

        if (LooksLikeFileName().IsMatch(text))
        {
            hints.Add("This looks like a file name. Describe what the image shows.");
        }
        else if (!text.Contains(' '))
        {
            hints.Add("A single word rarely describes an image. Add detail.");
        }

        return hints;
    }

    [GeneratedRegex(@"[_\-.]+|\s{2,}")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^\s*(an?\s+)?(image|picture|photo|photograph|graphic|screenshot)\s+(of|showing)\b", RegexOptions.IgnoreCase)]
    private static partial Regex RedundantStart();

    [GeneratedRegex(@"\.(jpe?g|png|gif|webp|avif|heic|tiff?|bmp|svg)$|^(img|dsc|dscn|image|photo|screenshot)[ _\-]?\d+", RegexOptions.IgnoreCase)]
    private static partial Regex LooksLikeFileName();
}
