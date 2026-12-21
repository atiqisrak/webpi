using ImageMagick;

namespace WebPi.Core;

/// <summary>One-time ImageMagick configuration shared by every engine entry point.</summary>
public static class MagickSetup
{
    private static readonly Lazy<bool> s_initialized = new(() =>
    {
        MagickNET.Initialize();

        // Keep ImageMagick's scratch files in our own folder so a crash never litters %TEMP%.
        var temp = Path.Combine(Path.GetTempPath(), "Contwist");
        Directory.CreateDirectory(temp);
        MagickNET.SetTempDirectory(temp);

        // We parallelise across files ourselves; letting each image also spin up
        // a full set of OpenMP threads oversubscribes the CPU badly.
        ResourceLimits.Thread = 1;
        return true;
    });

    public static void EnsureInitialized() => _ = s_initialized.Value;

    public static string EngineVersion
    {
        get
        {
            EnsureInitialized();
            return MagickNET.ImageMagickVersion;
        }
    }
}
