using System.Text.Json;

namespace WebPi.App.Services;

/// <summary>User preferences, stored as JSON in %LOCALAPPDATA%\Contwist.</summary>
public sealed class AppSettings
{
    public static string DataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Contwist");

    private static string FilePath => Path.Combine(DataFolder, "settings.json");

    private static readonly JsonSerializerOptions s_json = new() { WriteIndented = true };

    public string TargetFormat { get; set; } = "webp";
    public int Quality { get; set; } = 82;
    public bool Lossless { get; set; }
    public int PngCompressionLevel { get; set; } = 6;
    public int GifColors { get; set; } = 256;
    public string BackgroundColor { get; set; } = "#FFFFFF";
    public bool AutoOrient { get; set; } = true;
    public bool KeepAnimation { get; set; } = true;

    /// <summary>Index into <see cref="Core.Conversion.MetadataMode"/>.</summary>
    public int MetadataMode { get; set; } = 1;

    public bool UseCustomFolder { get; set; }
    public string? CustomFolder { get; set; }
    public bool FormatSubfolder { get; set; }
    public string NamingTemplate { get; set; } = Core.Conversion.NamingTemplate.Default;

    /// <summary>Index into <see cref="Core.Conversion.ConflictMode"/>.</summary>
    public int ConflictMode { get; set; }

    /// <summary>0 = follow Windows, 1 = light, 2 = dark.</summary>
    public int Theme { get; set; } = 1;

    public static AppSettings Load()
    {
        try
        {
            MigrateLegacyFolder();
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), s_json) ?? new();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A damaged settings file should never stop the app from starting.
        }

        return new();
    }

    /// <summary>One-time copy of settings from the pre-rename %LOCALAPPDATA%\WebPi folder.</summary>
    private static void MigrateLegacyFolder()
    {
        try
        {
            var legacy = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WebPi", Path.GetFileName(FilePath));
            if (!File.Exists(FilePath) && File.Exists(legacy))
            {
                Directory.CreateDirectory(DataFolder);
                File.Copy(legacy, FilePath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Migration is best-effort; defaults are fine.
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, s_json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
