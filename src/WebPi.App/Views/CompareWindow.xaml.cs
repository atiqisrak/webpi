using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage.Streams;
using WebPi.App.Helpers;
using WebPi.Core.Conversion;
using WebPi.Core.Imaging;

namespace WebPi.App.Views;

/// <summary>Before/after viewer: original on the left, the converted result on the right of a draggable split.</summary>
public sealed partial class CompareWindow : Window
{
    /// <summary>Longest side shown on screen. Larger images are scaled so decoding stays fast.</summary>
    private const uint MaxSide = 4096;

    private readonly string _path;
    private readonly ConversionOptions _options;
    private readonly long _originalBytes;
    private readonly CancellationTokenSource _cts = new();
    private double _fitZoom = 1;
    private double _displayScale = 1; // shown pixels per real pixel (1 unless the image was capped)
    private bool _loaded;

    public CompareWindow(string path, long originalBytes, ConversionOptions options)
    {
        _path = path;
        _originalBytes = originalBytes;
        _options = options;

        InitializeComponent();
        WindowTheme.Apply(this);
        SystemBackdrop = new MicaBackdrop();
        AppWindow.Resize(new SizeInt32(1180, 800));
        Title = $"Before / after – {Path.GetFileName(path)}";
        TitleText.Text = Path.GetFileName(path);
        AfterTitle.Text = options.Target.DisplayName;
        Closed += (_, _) => _cts.Cancel();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            var token = _cts.Token;
            var (before, after, preview, width, height) = await Task.Run(() =>
            {
                var preview = new ImageConverter().Preview(_path, _options, token);

                var scale = Math.Min(1.0, (double)MaxSide / Math.Max(preview.Width, preview.Height));
                var w = (uint)Math.Max(1, Math.Round(preview.Width * scale));
                var h = (uint)Math.Max(1, Math.Round(preview.Height * scale));
                token.ThrowIfCancellationRequested();

                return (ImageInspector.RenderPng(_path, w, h, _options.AutoOrient),
                        ImageInspector.RenderPng(preview.Data, _options.Target, w, h),
                        preview, w, h);
            }, token);

            _displayScale = (double)width / preview.Width;
            BeforeImage.Source = await ToBitmapAsync(before);
            AfterImage.Source = await ToBitmapAsync(after);

            Stage.Width = width;
            Stage.Height = height;
            Stage.MaxWidth = width;
            Stage.MaxHeight = height;

            var change = _originalBytes > 0 ? ((double)preview.Bytes / _originalBytes - 1) * 100 : 0;
            BeforeText.Text = $"{Ui.FormatBytes(_originalBytes)}";
            AfterText.Text = $"~{Ui.FormatBytes(preview.Bytes)} ({(change <= 0 ? "−" : "+")}{Math.Abs(change):0}%) · {preview.Width}×{preview.Height}";
            NoteText.Text = BuildNote(preview);

            Busy.IsActive = false;
            Busy.Visibility = Visibility.Collapsed;
            Split.IsEnabled = true;
            UpdateSplit();
            FitToWindow();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Busy.IsActive = false;
            Busy.Visibility = Visibility.Collapsed;
            ErrorText.Text = $"Can't build a preview: {ImageConverter.FriendlyError(ex)}";
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private string BuildNote(PreviewResult preview)
    {
        var notes = new List<string>(preview.Warnings);
        if (preview.IsApproximate)
        {
            notes.Add("Showing the first frame/page only; the size is approximate.");
        }

        if (_displayScale < 1)
        {
            notes.Add($"Shown at {_displayScale:P0} of full size to keep the viewer fast.");
        }

        return string.Join("  ·  ", notes);
    }

    private static async Task<BitmapImage> ToBitmapAsync(byte[] png)
    {
        var bitmap = new BitmapImage();
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(png.AsBuffer());
        stream.Seek(0);
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    // ---------- Split ----------

    private void OnSplitChanged(object sender, RangeBaseValueChangedEventArgs e) => UpdateSplit();

    private void UpdateSplit()
    {
        if (Stage.Width is not > 0)
        {
            return;
        }

        var x = Split.Value / 100 * Stage.Width;
        AfterImage.Clip = new RectangleGeometry { Rect = new Rect(x, 0, Math.Max(0, Stage.Width - x), Stage.Height) };
        Divider.Margin = new Thickness(Math.Max(0, x - Divider.Width / 2), 0, 0, 0);
    }

    // ---------- Zoom ----------

    private void OnViewerSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Keep "fit" up to date; only re-fit automatically while the user is still at fit.
        var wasFit = Math.Abs(Viewer.ZoomFactor - _fitZoom) < 0.001;
        ComputeFit();
        if (wasFit)
        {
            FitToWindow();
        }
    }

    private void ComputeFit()
    {
        if (Stage.Width is not > 0 || Viewer.ViewportWidth <= 0)
        {
            return;
        }

        _fitZoom = Math.Min(Viewer.ViewportWidth / Stage.Width, Viewer.ViewportHeight / Stage.Height);
        _fitZoom = Math.Clamp(_fitZoom, Viewer.MinZoomFactor, Viewer.MaxZoomFactor);
    }

    private void FitToWindow()
    {
        ComputeFit();
        Viewer.ChangeView(0, 0, (float)_fitZoom, disableAnimation: true);
    }

    private void OnFit(object sender, RoutedEventArgs e) => FitToWindow();

    private void OnActualSize(object sender, RoutedEventArgs e)
    {
        // 100% means one screen pixel per image pixel, whatever the display scaling.
        var rasterization = Content.XamlRoot?.RasterizationScale ?? 1;
        var factor = _displayScale / rasterization;
        Viewer.ChangeView(null, null, (float)Math.Clamp(factor, Viewer.MinZoomFactor, Viewer.MaxZoomFactor));
    }

    private void OnZoomIn(object sender, RoutedEventArgs e) => Zoom(1.5);

    private void OnZoomOut(object sender, RoutedEventArgs e) => Zoom(1 / 1.5);

    private void Zoom(double by) =>
        Viewer.ChangeView(null, null, (float)Math.Clamp(Viewer.ZoomFactor * by, Viewer.MinZoomFactor, Viewer.MaxZoomFactor));

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        var rasterization = Content.XamlRoot?.RasterizationScale ?? 1;
        ZoomText.Text = $"{Viewer.ZoomFactor * rasterization / _displayScale:P0}";

        // Keep the divider a constant on-screen thickness.
        Divider.Width = 2 / Math.Max(Viewer.ZoomFactor, 0.01);
        UpdateSplit();
    }
}
