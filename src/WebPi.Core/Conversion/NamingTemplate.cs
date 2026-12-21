using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WebPi.Core.Conversion;

/// <summary>Values a naming template can refer to.</summary>
public sealed record NamingContext(
    string SourcePath,
    string FormatId,
    uint Width,
    uint Height,
    int Index,
    DateTime Now);

/// <summary>
/// Expands file-name templates such as <c>{name}_{width}x{height}</c>.
/// Tokens: {name} {ext} {format} {width} {height} {index} {index:3} {date} {date:yyyyMMdd}.
/// </summary>
public static partial class NamingTemplate
{
    public const string Default = "{name}";

    public static readonly IReadOnlyList<(string Token, string Description)> Tokens =
    [
        ("{name}", "Original file name"),
        ("{ext}", "Original extension"),
        ("{format}", "Target format"),
        ("{width}", "Output width"),
        ("{height}", "Output height"),
        ("{index}", "Position in batch (1, 2, 3…)"),
        ("{index:3}", "Padded position (001, 002…)"),
        ("{date}", "Today, yyyy-MM-dd"),
    ];

    [GeneratedRegex(@"\{(?<token>[a-z]+)(?::(?<arg>[^}]*))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex TokenPattern();

    /// <summary>Expands the template into a safe file name without extension.</summary>
    public static string Expand(string template, NamingContext context)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            template = Default;
        }

        var expanded = TokenPattern().Replace(template, m => Resolve(m, context));
        var safe = Sanitize(expanded);
        return safe.Length > 0 ? safe : Sanitize(Path.GetFileNameWithoutExtension(context.SourcePath));
    }

    /// <summary>Returns the first problem with a template, or null when it is valid.</summary>
    public static string? Validate(string template)
    {
        foreach (Match m in TokenPattern().Matches(template))
        {
            var token = m.Groups["token"].Value.ToLowerInvariant();
            if (token is not ("name" or "ext" or "format" or "width" or "height" or "index" or "date"))
            {
                return $"Unknown token {m.Value}";
            }
        }

        return template.Contains('/') || template.Contains('\\') ? "File names can't contain folders" : null;
    }

    private static string Resolve(Match m, NamingContext c)
    {
        var arg = m.Groups["arg"].Success ? m.Groups["arg"].Value : null;
        return m.Groups["token"].Value.ToLowerInvariant() switch
        {
            "name" => Path.GetFileNameWithoutExtension(c.SourcePath),
            "ext" => Path.GetExtension(c.SourcePath).TrimStart('.').ToLowerInvariant(),
            "format" => c.FormatId,
            "width" => c.Width.ToString(CultureInfo.InvariantCulture),
            "height" => c.Height.ToString(CultureInfo.InvariantCulture),
            "index" => int.TryParse(arg, out var pad)
                ? c.Index.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Clamp(pad, 1, 9), '0')
                : c.Index.ToString(CultureInfo.InvariantCulture),
            "date" => FormatDate(c.Now, arg),
            _ => m.Value,
        };
    }

    private static string FormatDate(DateTime date, string? format)
    {
        try
        {
            return date.ToString(string.IsNullOrEmpty(format) ? "yyyy-MM-dd" : format, CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }

    internal static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
        {
            sb.Append(Array.IndexOf(invalid, ch) >= 0 ? '_' : ch);
        }

        // Windows rejects names ending in a dot or space.
        return sb.ToString().Trim().TrimEnd('.');
    }
}
