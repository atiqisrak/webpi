using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;
using WebPi.App.Helpers;
using WebPi.App.Services;
using WebPi.Core.Conversion;
using WebPi.Core.Formats;
using WebPi.Core.Metadata;

namespace WebPi.App.ViewModels;

public sealed partial class ConvertViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private readonly HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _cts;

    public ConvertViewModel(AppSettings settings)
    {
        _settings = settings;

        Formats = FormatRegistry.Writable
            .OrderBy(f => f.Family)
            .Select(f => new FormatTileViewModel(f))
            .ToList();

        SelectedFormat = Formats.FirstOrDefault(f => f.Format.Id == settings.TargetFormat) ?? Formats[0];
        Quality = settings.Quality;
        Lossless = settings.Lossless;
        PngCompressionLevel = settings.PngCompressionLevel;
        GifColors = settings.GifColors;
        BackgroundColor = ParseColor(settings.BackgroundColor);
        AutoOrient = settings.AutoOrient;
        KeepAnimation = settings.KeepAnimation;
        MetadataModeIndex = settings.MetadataMode;
        UseCustomFolder = settings.UseCustomFolder && !string.IsNullOrEmpty(settings.CustomFolder);
        CustomFolder = settings.CustomFolder;
        FormatSubfolder = settings.FormatSubfolder;
        NamingTemplateText = settings.NamingTemplate;
        ConflictModeIndex = settings.ConflictMode;

        Items.CollectionChanged += OnItemsChanged;
    }

    public ObservableCollection<ImageItemViewModel> Items { get; } = [];

    /// <summary>Alt text and other descriptions typed per image, keyed by source path.</summary>
    public Dictionary<string, MetadataEdits> PerFileMetadata { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void SetMetadata(string path, MetadataEdits edits)
    {
        if (edits.HasAny)
        {
            PerFileMetadata[path] = edits;
        }
        else
        {
            PerFileMetadata.Remove(path);
        }

        foreach (var item in Items)
        {
            if (string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                item.HasAltText = !string.IsNullOrWhiteSpace(edits.AltText);
            }
        }

        RequestEstimate();
    }

    /// <summary>Gives every image without alt text a starting description made from its file name.</summary>
    public int FillAltTextFromFileNames()
    {
        var filled = 0;
        foreach (var item in Items)
        {
            PerFileMetadata.TryGetValue(item.Path, out var existing);
            if (!string.IsNullOrWhiteSpace(existing?.AltText))
            {
                continue;
            }

            PerFileMetadata[item.Path] = (existing ?? new MetadataEdits()) with { AltText = AltTextHints.FromFileName(item.Path) };
            item.HasAltText = true;
            filled++;
        }

        return filled;
    }

    public IReadOnlyList<FormatTileViewModel> Formats { get; }

    // ---------- Output format & encoder options ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowQuality), nameof(ShowLossless), nameof(ShowPngLevel), nameof(ShowGifColors),
        nameof(ShowBackground), nameof(ShowAnimation), nameof(NamePreview), nameof(FormatHeadline))]
    public partial FormatTileViewModel SelectedFormat { get; set; }

    [ObservableProperty]
    public partial double Quality { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowQuality))]
    public partial bool Lossless { get; set; }

    [ObservableProperty]
    public partial double PngCompressionLevel { get; set; }

    [ObservableProperty]
    public partial double GifColors { get; set; }

    [ObservableProperty]
    public partial Color BackgroundColor { get; set; }

    [ObservableProperty]
    public partial bool AutoOrient { get; set; }

    [ObservableProperty]
    public partial bool KeepAnimation { get; set; }

    [ObservableProperty]
    public partial int MetadataModeIndex { get; set; }

    public string FormatHeadline => $"{SelectedFormat.Format.DisplayName}: {SelectedFormat.Format.Description}";

    public bool ShowQuality => SelectedFormat.Format.SupportsLossy && !(Lossless && SelectedFormat.Format.SupportsLossless);
    public bool ShowLossless => SelectedFormat.Format.SupportsLossy && SelectedFormat.Format.SupportsLossless;
    public bool ShowPngLevel => SelectedFormat.Format.Id == "png";
    public bool ShowGifColors => SelectedFormat.Format.Id == "gif";
    public bool ShowBackground => !SelectedFormat.Format.SupportsAlpha;
    public bool ShowAnimation => SelectedFormat.Format.SupportsAnimation;

    // ---------- Size estimate ----------

    private CancellationTokenSource? _estimateCts;
    private static readonly ImageConverter EstimateConverter = new();

    [ObservableProperty]
    public partial string EstimateText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEstimating { get; set; }

    partial void OnSelectedFormatChanged(FormatTileViewModel value) => RequestEstimate();
    partial void OnQualityChanged(double value) => RequestEstimate();
    partial void OnLosslessChanged(bool value) => RequestEstimate();
    partial void OnPngCompressionLevelChanged(double value) => RequestEstimate();
    partial void OnGifColorsChanged(double value) => RequestEstimate();
    partial void OnBackgroundColorChanged(Color value) => RequestEstimate();
    partial void OnAutoOrientChanged(bool value) => RequestEstimate();
    partial void OnKeepAnimationChanged(bool value) => RequestEstimate();
    partial void OnMetadataModeIndexChanged(int value) => RequestEstimate();

    /// <summary>The image used to estimate the whole queue: the selected one, else the first.</summary>
    public ImageItemViewModel? EstimateSample { get; set; }

    /// <summary>Re-estimates after a short pause, so dragging the quality slider doesn't encode on every tick.</summary>
    public void RequestEstimate()
    {
        _estimateCts?.Cancel();
        _estimateCts?.Dispose();
        _estimateCts = null;

        var sample = EstimateSample is { } s && Items.Contains(s) ? s : Items.FirstOrDefault();
        if (sample is null)
        {
            IsEstimating = false;
            EstimateText = "";
            return;
        }

        var cts = _estimateCts = new CancellationTokenSource();
        var options = BuildOptions();
        var total = Items.Sum(i => i.SizeBytes);
        var count = Items.Count;
        IsEstimating = true;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(350, cts.Token);
                var preview = EstimateConverter.Preview(sample.Path, options, cts.Token);
                var ratio = sample.SizeBytes > 0 ? (double)preview.Bytes / sample.SizeBytes : 1;
                var text = FormatEstimate(preview, sample, ratio, total, count);
                App.Current.MainWindow?.DispatcherQueue.TryEnqueue(() =>
                {
                    if (!cts.IsCancellationRequested)
                    {
                        EstimateText = text;
                        IsEstimating = false;
                    }
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                var message = ImageConverter.FriendlyError(ex);
                App.Current.MainWindow?.DispatcherQueue.TryEnqueue(() =>
                {
                    if (!cts.IsCancellationRequested)
                    {
                        EstimateText = $"Can't estimate: {message}";
                        IsEstimating = false;
                    }
                });
            }
        });
    }

    private static string FormatEstimate(PreviewResult preview, ImageItemViewModel sample, double ratio, long totalBytes, int count)
    {
        var change = (ratio - 1) * 100;
        var sign = change <= 0 ? "−" : "+";
        var one = $"{Ui.FormatBytes(sample.SizeBytes)} → ~{Ui.FormatBytes(preview.Bytes)} ({sign}{Math.Abs(change):0}%)";
        var text = count > 1
            ? $"{count} images: {Ui.FormatBytes(totalBytes)} → ~{Ui.FormatBytes((long)(totalBytes * ratio))}  ·  based on {sample.FileName}"
            : one;
        return preview.IsApproximate ? text + "  ·  rough (animated/multi-page)" : text;
    }

    // ---------- Edits (resize, crop, rotate, color, watermark) ----------

    private static readonly HashSet<string> s_editProperties =
    [
        nameof(RotateIndex), nameof(FlipHorizontal), nameof(FlipVertical), nameof(CropIndex),
        nameof(ResizeModeIndex), nameof(ResizeWidth), nameof(ResizeHeight), nameof(ResizePercent), nameof(OnlyShrink),
        nameof(Grayscale), nameof(ConvertToSrgb),
        nameof(WatermarkText), nameof(WatermarkImagePath), nameof(WatermarkPositionIndex),
        nameof(WatermarkOpacity), nameof(WatermarkSize), nameof(WatermarkColor),
    ];

    private static readonly int[] s_rotations = [0, 90, 180, 270];

    // Index 0 = no crop. Width:Height.
    private static readonly (double W, double H)[] s_crops = [(0, 0), (1, 1), (4, 3), (3, 2), (16, 9), (3, 4), (2, 3), (9, 16)];

    private static readonly ResizeMode[] s_resizeModes =
        [ResizeMode.None, ResizeMode.Percent, ResizeMode.Fit, ResizeMode.Width, ResizeMode.Height, ResizeMode.Exact];

    /// <summary>Any edit setting changing re-runs the size estimate.</summary>
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not null && s_editProperties.Contains(e.PropertyName))
        {
            OnPropertyChanged(nameof(EditSummary));
            OnPropertyChanged(nameof(HasEdits));
            RequestEstimate();
        }
    }

    [ObservableProperty] public partial int RotateIndex { get; set; }
    [ObservableProperty] public partial bool FlipHorizontal { get; set; }
    [ObservableProperty] public partial bool FlipVertical { get; set; }
    [ObservableProperty] public partial int CropIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowResizeWidth), nameof(ShowResizeHeight), nameof(ShowResizePercent), nameof(ShowOnlyShrink))]
    public partial int ResizeModeIndex { get; set; }

    [ObservableProperty] public partial double ResizeWidth { get; set; } = 1920;
    [ObservableProperty] public partial double ResizeHeight { get; set; } = 1080;
    [ObservableProperty] public partial double ResizePercent { get; set; } = 50;
    [ObservableProperty] public partial bool OnlyShrink { get; set; } = true;

    [ObservableProperty] public partial bool Grayscale { get; set; }
    [ObservableProperty] public partial bool ConvertToSrgb { get; set; }

    [ObservableProperty] public partial string WatermarkText { get; set; } = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WatermarkImageName), nameof(HasWatermarkImage))]
    public partial string WatermarkImagePath { get; set; } = "";
    [ObservableProperty] public partial int WatermarkPositionIndex { get; set; } = (int)WatermarkPosition.BottomRight;
    [ObservableProperty] public partial double WatermarkOpacity { get; set; } = 60;
    [ObservableProperty] public partial double WatermarkSize { get; set; } = 20;
    [ObservableProperty] public partial Color WatermarkColor { get; set; } = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);

    public bool ShowResizeWidth => ResizeModeIndex is 2 or 3 or 5;
    public bool ShowResizeHeight => ResizeModeIndex is 2 or 4 or 5;
    public bool ShowResizePercent => ResizeModeIndex == 1;
    public bool ShowOnlyShrink => ResizeModeIndex is >= 1 and <= 4;

    public bool HasWatermarkImage => !string.IsNullOrEmpty(WatermarkImagePath);
    public string WatermarkImageName => HasWatermarkImage ? Path.GetFileName(WatermarkImagePath) : "No image chosen";

    /// <summary>One-line recap shown in the Edits card header, e.g. "Resize, Crop, Watermark".</summary>
    public bool HasEdits => EditSummary != "None";

    public string EditSummary
    {
        get
        {
            var edits = BuildEdits();
            var parts = new List<string>();
            if (edits.Resize != ResizeMode.None) parts.Add("Resize");
            if (edits.HasCrop) parts.Add("Crop");
            if (edits.RotateDegrees != 0 || edits.FlipHorizontal || edits.FlipVertical) parts.Add("Rotate/flip");
            if (edits.Grayscale || edits.ConvertToSrgb) parts.Add("Color");
            if (edits.HasWatermark) parts.Add("Watermark");
            return parts.Count == 0 ? "None" : string.Join(", ", parts);
        }
    }

    public EditOptions BuildEdits()
    {
        var (cw, ch) = s_crops[Math.Clamp(CropIndex, 0, s_crops.Length - 1)];
        return new EditOptions
        {
            RotateDegrees = s_rotations[Math.Clamp(RotateIndex, 0, 3)],
            FlipHorizontal = FlipHorizontal,
            FlipVertical = FlipVertical,
            CropAspectWidth = cw,
            CropAspectHeight = ch,
            Resize = s_resizeModes[Math.Clamp(ResizeModeIndex, 0, s_resizeModes.Length - 1)],
            ResizeWidth = double.IsNaN(ResizeWidth) ? 0 : (int)Math.Round(ResizeWidth),
            ResizeHeight = double.IsNaN(ResizeHeight) ? 0 : (int)Math.Round(ResizeHeight),
            ResizePercent = double.IsNaN(ResizePercent) ? 100 : ResizePercent,
            OnlyShrink = OnlyShrink,
            Grayscale = Grayscale,
            ConvertToSrgb = ConvertToSrgb,
            WatermarkText = WatermarkText ?? "",
            WatermarkImagePath = WatermarkImagePath ?? "",
            WatermarkPosition = (WatermarkPosition)Math.Clamp(WatermarkPositionIndex, 0, 8),
            WatermarkOpacity = (int)Math.Round(WatermarkOpacity),
            WatermarkSizePercent = (int)Math.Round(WatermarkSize),
            WatermarkColor = ToHex(WatermarkColor),
        };
    }

    [RelayCommand]
    private void ResetEdits()
    {
        RotateIndex = 0;
        FlipHorizontal = FlipVertical = false;
        CropIndex = 0;
        ResizeModeIndex = 0;
        Grayscale = ConvertToSrgb = false;
        WatermarkText = "";
        WatermarkImagePath = "";
    }

    public void ClearWatermarkImage() => WatermarkImagePath = "";

    // ---------- Output location & naming ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputSummary))]
    public partial bool UseCustomFolder { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputSummary))]
    public partial string? CustomFolder { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NamePreview))]
    public partial bool FormatSubfolder { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NamePreview), nameof(TemplateError), nameof(HasTemplateError))]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand))]
    public partial string NamingTemplateText { get; set; }

    [ObservableProperty]
    public partial int ConflictModeIndex { get; set; }

    public string OutputSummary => UseCustomFolder && !string.IsNullOrEmpty(CustomFolder)
        ? CustomFolder
        : "Same folder as each original";

    public string? TemplateError => NamingTemplate.Validate(NamingTemplateText ?? "");

    public bool HasTemplateError => TemplateError is not null;

    public string NamePreview
    {
        get
        {
            var sample = Items.FirstOrDefault();
            var name = NamingTemplate.Expand(NamingTemplateText ?? "", new NamingContext(
                sample?.Path ?? @"C:\Photos\IMG_2041.heic",
                SelectedFormat.Format.Id,
                sample?.Details?.Width ?? 4032,
                sample?.Details?.Height ?? 3024,
                1,
                DateTime.Now));
            var folder = FormatSubfolder ? SelectedFormat.Format.Id + "\\" : "";
            return $"{folder}{name}{SelectedFormat.Format.DefaultExtension}";
        }
    }

    // ---------- Queue state ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand), nameof(ClearCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsAdding { get; set; }

    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; } = "";

    [ObservableProperty]
    public partial bool SummaryOpen { get; set; }

    [ObservableProperty]
    public partial string SummaryTitle { get; set; } = "";

    [ObservableProperty]
    public partial string SummaryMessage { get; set; } = "";

    [ObservableProperty]
    public partial InfoBarSeverity SummarySeverity { get; set; }

    [ObservableProperty]
    public partial string? LastOutputFile { get; set; }

    // Results strip (shown above the queue after a run)
    [ObservableProperty]
    public partial bool HasResults { get; set; }

    [ObservableProperty]
    public partial string ResultsSizeText { get; set; } = "";

    [ObservableProperty]
    public partial string ResultsSavedText { get; set; } = "";

    public bool HasNoResults => !HasResults;

    partial void OnHasResultsChanged(bool value) => OnPropertyChanged(nameof(HasNoResults));

    public bool IsIdle => !IsBusy;

    public bool HasItems => Items.Count > 0;

    public string ConvertButtonText => Items.Count switch
    {
        0 => "Convert",
        1 => "Convert 1 image",
        var n => $"Convert {n} images",
    };

    public string QueueSummary => Items.Count == 0
        ? "No images yet"
        : $"{Items.Count} {(Items.Count == 1 ? "image" : "images")} · {Ui.FormatBytes(Items.Sum(i => i.SizeBytes))}";

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(ConvertButtonText));
        OnPropertyChanged(nameof(QueueSummary));
        OnPropertyChanged(nameof(NamePreview));
        ConvertCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
        RequestEstimate();
    }

    // ---------- Adding & removing ----------

    /// <summary>Adds files and (recursively) the supported images inside folders.</summary>
    public async Task<int> AddPathsAsync(IEnumerable<string> paths)
    {
        var input = paths.ToList();
        IsAdding = true;
        try
        {
            var found = await Task.Run(() => Expand(input));
            var added = 0;
            foreach (var (path, size) in found)
            {
                if (_paths.Add(path))
                {
                    Items.Add(new ImageItemViewModel(path, size));
                    added++;
                }
            }

            if (added > 0)
            {
                SummaryOpen = false;
            }
            else if (input.Count > 0)
            {
                ShowSummary(InfoBarSeverity.Informational, "Nothing new to add",
                    "Those files are already in the list or aren't a supported image type.");
            }

            return added;
        }
        finally
        {
            IsAdding = false;
        }
    }

    private static List<(string Path, long Size)> Expand(List<string> paths)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };

        var result = new List<(string, long)>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", options))
                {
                    if (FormatRegistry.IsSupportedInput(file.FullName))
                    {
                        result.Add((file.FullName, file.Length));
                    }
                }
            }
            else if (File.Exists(path) && FormatRegistry.IsSupportedInput(path))
            {
                result.Add((Path.GetFullPath(path), new FileInfo(path).Length));
            }
        }

        return result;
    }

    public void Remove(IEnumerable<ImageItemViewModel> items)
    {
        if (IsBusy)
        {
            return;
        }

        foreach (var item in items.ToList())
        {
            Items.Remove(item);
            _paths.Remove(item.Path);
        }
    }

    [RelayCommand(CanExecute = nameof(CanClear))]
    private void Clear()
    {
        Items.Clear();
        _paths.Clear();
        SummaryOpen = false;
        HasResults = false;
        StatusText = "";
        ProgressValue = 0;
    }

    private bool CanClear() => !IsBusy && Items.Count > 0;

    // ---------- Converting ----------

    private bool CanConvert() => !IsBusy && Items.Count > 0 && !HasTemplateError;

    [RelayCommand(CanExecute = nameof(CanConvert))]
    private async Task ConvertAsync()
    {
        SaveSettings();

        var items = Items.ToList();
        var options = BuildOptions();
        var output = BuildOutput();

        foreach (var item in items)
        {
            item.Reset();
        }

        IsBusy = true;
        SummaryOpen = false;
        HasResults = false;
        ProgressValue = 0;
        var completed = 0;
        StatusText = $"Converting 0 of {items.Count}…";
        _cts = new CancellationTokenSource();

        var stopwatch = Stopwatch.StartNew();
        var progress = new Progress<BatchItemUpdate>(update =>
        {
            var item = items[update.Index];
            if (update.Started)
            {
                item.Status = ItemStatus.Converting;
                return;
            }

            item.ApplyResult(update.Result!);
            completed++;
            ProgressValue = completed * 100.0 / items.Count;
            StatusText = $"Converting {completed} of {items.Count}…";
        });

        try
        {
            var results = await new BatchConverter().RunAsync(
                items.Select(i => i.Path).ToList(), options, output, progress, cancellationToken: _cts.Token);
            Summarize(results, stopwatch.Elapsed);
        }
        finally
        {
            IsBusy = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _cts?.Cancel();
        StatusText = "Cancelling…";
    }

    private void Summarize(IReadOnlyList<ConversionResult> results, TimeSpan elapsed)
    {
        var ok = results.Where(r => r.Status == ConversionStatus.Succeeded).ToList();
        var failed = results.Count(r => r.Status == ConversionStatus.Failed);
        var skipped = results.Count(r => r.Status == ConversionStatus.Skipped);
        var cancelled = results.Count(r => r.Status == ConversionStatus.Cancelled);
        var input = ok.Sum(r => r.InputBytes);
        var outputBytes = ok.Sum(r => r.OutputBytes);

        LastOutputFile = ok.SelectMany(r => r.OutputPaths).FirstOrDefault();
        ProgressValue = 100;
        StatusText = $"Finished in {elapsed.TotalSeconds:0.0} s";

        var parts = new List<string>();
        HasResults = ok.Count > 0;
        if (ok.Count > 0)
        {
            var delta = input - outputBytes;
            var pct = input > 0 ? Math.Abs(delta) * 100.0 / input : 0;
            ResultsSizeText = $"{Ui.FormatBytes(input)} → {Ui.FormatBytes(outputBytes)}";
            ResultsSavedText = delta >= 0
                ? $"Saved {Ui.FormatBytes(delta)} (−{pct:0}%)"
                : $"Larger by {Ui.FormatBytes(-delta)} (+{pct:0}%)";
            var saved = input - outputBytes;
            parts.Add(saved >= 0
                ? $"{Ui.FormatBytes(input)} → {Ui.FormatBytes(outputBytes)}, saved {Ui.FormatBytes(saved)} ({(input > 0 ? saved * 100.0 / input : 0):0}%)"
                : $"{Ui.FormatBytes(input)} → {Ui.FormatBytes(outputBytes)}");
        }
        if (failed > 0) parts.Add($"{failed} failed (hover a card to see why)");
        if (skipped > 0) parts.Add($"{skipped} skipped");
        if (cancelled > 0) parts.Add($"{cancelled} cancelled");

        var severity = failed > 0 ? InfoBarSeverity.Warning
            : cancelled > 0 ? InfoBarSeverity.Informational
            : InfoBarSeverity.Success;
        var title = ok.Count == results.Count
            ? $"Converted {ok.Count} {(ok.Count == 1 ? "image" : "images")}"
            : $"Converted {ok.Count} of {results.Count}";

        ShowSummary(severity, title, string.Join(" · ", parts));
    }

    private void ShowSummary(InfoBarSeverity severity, string title, string message)
    {
        SummarySeverity = severity;
        SummaryTitle = title;
        SummaryMessage = message;
        SummaryOpen = true;
    }

    [RelayCommand]
    private void OpenOutputFolder()
    {
        if (LastOutputFile is not null)
        {
            RevealInExplorer(LastOutputFile);
        }
    }

    public static void RevealInExplorer(string path)
    {
        if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        else if (Directory.Exists(path))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
    }

    public ConversionOptions BuildOptions() => new()
    {
        Target = SelectedFormat.Format,
        Quality = (int)Math.Round(Quality),
        Lossless = Lossless,
        PngCompressionLevel = (int)Math.Round(PngCompressionLevel),
        GifColors = (int)Math.Round(GifColors),
        BackgroundColor = ToHex(BackgroundColor),
        AutoOrient = AutoOrient,
        KeepAnimation = KeepAnimation,
        Metadata = (MetadataMode)Math.Clamp(MetadataModeIndex, 0, 2),
        Edits = BuildEdits(),
        PerFile = new Dictionary<string, MetadataEdits>(PerFileMetadata, StringComparer.OrdinalIgnoreCase),
    };

    public OutputOptions BuildOutput() => new()
    {
        Directory = UseCustomFolder && !string.IsNullOrEmpty(CustomFolder) ? CustomFolder : null,
        FormatSubfolder = FormatSubfolder,
        NamingTemplate = NamingTemplateText ?? NamingTemplate.Default,
        Conflict = (ConflictMode)Math.Clamp(ConflictModeIndex, 0, 2),
    };

    public void SaveSettings()
    {
        _settings.TargetFormat = SelectedFormat.Format.Id;
        _settings.Quality = (int)Math.Round(Quality);
        _settings.Lossless = Lossless;
        _settings.PngCompressionLevel = (int)Math.Round(PngCompressionLevel);
        _settings.GifColors = (int)Math.Round(GifColors);
        _settings.BackgroundColor = ToHex(BackgroundColor);
        _settings.AutoOrient = AutoOrient;
        _settings.KeepAnimation = KeepAnimation;
        _settings.MetadataMode = MetadataModeIndex;
        _settings.UseCustomFolder = UseCustomFolder;
        _settings.CustomFolder = CustomFolder;
        _settings.FormatSubfolder = FormatSubfolder;
        _settings.NamingTemplate = NamingTemplateText ?? NamingTemplate.Default;
        _settings.ConflictMode = ConflictModeIndex;
        _settings.Save();
    }

    private static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Color ParseColor(string hex)
    {
        try
        {
            var value = hex.TrimStart('#');
            return Color.FromArgb(0xFF,
                Convert.ToByte(value[..2], 16), Convert.ToByte(value[2..4], 16), Convert.ToByte(value[4..6], 16));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        }
    }
}
