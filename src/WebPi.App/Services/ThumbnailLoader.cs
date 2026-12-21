using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using WebPi.Core.Imaging;

namespace WebPi.App.Services;

/// <summary>Decodes previews on background threads, a few at a time.</summary>
internal static class ThumbnailLoader
{
    public const uint Size = 240;

    private static readonly SemaphoreSlim s_gate = new(Math.Max(2, Environment.ProcessorCount / 2));

    /// <summary>Must be awaited on the UI thread: the BitmapImage is created there.</summary>
    public static async Task<(BitmapImage Image, ImageDetails Details)> LoadAsync(string path)
    {
        byte[] png;
        ImageDetails details;

        await s_gate.WaitAsync();
        try
        {
            (png, details) = await Task.Run(() => (ImageInspector.CreateThumbnail(path, Size), ImageInspector.Inspect(path)));
        }
        finally
        {
            s_gate.Release();
        }

        var bitmap = new BitmapImage();
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(png.AsBuffer());
        stream.Seek(0);
        await bitmap.SetSourceAsync(stream);
        return (bitmap, details);
    }
}
