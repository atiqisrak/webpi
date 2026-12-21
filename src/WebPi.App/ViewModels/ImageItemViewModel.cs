using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using WebPi.App.Helpers;
using WebPi.App.Services;
using WebPi.Core.Conversion;
using WebPi.Core.Formats;
using WebPi.Core.Imaging;

namespace WebPi.App.ViewModels;

public enum ItemStatus
{
    Ready,
    Queued,
    Converting,
    Done,
    Failed,
    Skipped,
    Cancelled,
}

public sealed partial class ImageItemViewModel : ObservableObject
{
    private bool _thumbnailRequested;

    public ImageItemViewModel(string path, long sizeBytes)
    {
        Path = path;
        SizeBytes = sizeBytes;
        FileName = System.IO.Path.GetFileName(path);
        FormatLabel = FormatRegistry.FindByExtension(path)?.Id.ToUpperInvariant()
            ?? System.IO.Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        Tooltip = path;
    }

    public string Path { get; }

    public string FileName { get; }

    public string FormatLabel { get; }

    public long SizeBytes { get; }

    public IReadOnlyList<string> OutputPaths { get; private set; } = [];

    [ObservableProperty]
    public partial ImageSource? Thumbnail { get; set; }

    [ObservableProperty]
    public partial bool IsLoadingThumbnail { get; set; }

    [ObservableProperty]
    public partial bool PreviewFailed { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    public partial ImageDetails? Details { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConverting), nameof(IsDone), nameof(IsFailed), nameof(IsSkipped), nameof(IsQueued))]
    public partial ItemStatus Status { get; set; }

    [ObservableProperty]
    public partial string? ResultText { get; set; }

    [ObservableProperty]
    public partial bool HasWarning { get; set; }

    /// <summary>True once alt text has been added for this image (Metadata &amp; alt text window or "fill all").</summary>
    [ObservableProperty]
    public partial bool HasAltText { get; set; }

    [ObservableProperty]
    public partial string Tooltip { get; set; }

    public string Subtitle => Details is { } d
        ? $"{Ui.FormatBytes(SizeBytes)} · {d.Width}×{d.Height}"
        : Ui.FormatBytes(SizeBytes);

    public bool IsQueued => Status == ItemStatus.Queued;
    public bool IsConverting => Status == ItemStatus.Converting;
    public bool IsDone => Status == ItemStatus.Done;
    public bool IsFailed => Status == ItemStatus.Failed;
    public bool IsSkipped => Status is ItemStatus.Skipped or ItemStatus.Cancelled;

    public async Task EnsureThumbnailAsync()
    {
        if (_thumbnailRequested)
        {
            return;
        }

        _thumbnailRequested = true;
        IsLoadingThumbnail = true;
        try
        {
            var (image, details) = await ThumbnailLoader.LoadAsync(Path);
            Thumbnail = image;
            Details = details;
        }
        catch (Exception)
        {
            // Unreadable files still stay in the list; conversion reports the real error.
            PreviewFailed = true;
        }
        finally
        {
            IsLoadingThumbnail = false;
        }
    }

    public void Reset()
    {
        Status = ItemStatus.Queued;
        ResultText = null;
        HasWarning = false;
        OutputPaths = [];
        Tooltip = Path;
    }

    public void ApplyResult(ConversionResult result)
    {
        OutputPaths = result.OutputPaths;
        HasWarning = result.Warnings.Count > 0;

        switch (result.Status)
        {
            case ConversionStatus.Succeeded:
                Status = ItemStatus.Done;
                var change = result.InputBytes > 0 ? (result.OutputBytes - result.InputBytes) * 100.0 / result.InputBytes : 0;
                // Truncate rather than round so a 99.9% saving never reads as a suspicious "−100%".
                ResultText = $"→ {Ui.FormatBytes(result.OutputBytes)} ({(change <= 0 ? "−" : "+")}{Math.Floor(Math.Abs(change)):0}%)";
                Tooltip = string.Join(Environment.NewLine, [string.Join(Environment.NewLine, result.OutputPaths), .. result.Warnings]);
                break;

            case ConversionStatus.Failed:
                Status = ItemStatus.Failed;
                ResultText = "Failed";
                Tooltip = result.Error ?? "Conversion failed";
                break;

            case ConversionStatus.Skipped:
                Status = ItemStatus.Skipped;
                ResultText = "Skipped";
                Tooltip = result.Error ?? "Skipped";
                break;

            default:
                Status = ItemStatus.Cancelled;
                ResultText = "Cancelled";
                Tooltip = Path;
                break;
        }
    }
}
