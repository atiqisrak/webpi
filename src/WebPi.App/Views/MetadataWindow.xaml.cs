using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WebPi.App.Helpers;
using WebPi.App.ViewModels;
using WebPi.Core.Metadata;

namespace WebPi.App.Views;

/// <summary>Shows what an image carries (EXIF, IPTC, XMP, ICC) and edits the alt text written on conversion.</summary>
public sealed partial class MetadataWindow : Window
{
    private readonly ImageItemViewModel _item;
    private readonly ConvertViewModel _vm;
    private List<string> _allLines = [];
    private string _group = "";

    public MetadataWindow(ImageItemViewModel item, ConvertViewModel vm)
    {
        _item = item;
        _vm = vm;
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();
        AppWindow.Resize(new SizeInt32(1000, 720));
        Title = $"Metadata & alt text – {item.FileName}";
        TitleText.Text = item.FileName;
        ThumbImage.Source = item.Thumbnail;
        WindowTheme.Apply(this);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        MetadataSnapshot? snapshot = null;
        string? error = null;
        try
        {
            snapshot = await Task.Run(() => MetadataReader.Read(_item.Path));
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        Busy.IsActive = false;
        Busy.Visibility = Visibility.Collapsed;
        TagList.Visibility = Visibility.Visible;

        // Edits typed earlier win; otherwise show what the file already says.
        var own = _vm.PerFileMetadata.GetValueOrDefault(_item.Path);
        var current = snapshot?.Descriptive ?? new MetadataEdits();
        AltBox.Text = own?.AltText ?? current.AltText ?? "";
        LongBox.Text = own?.ExtendedDescription ?? current.ExtendedDescription ?? "";
        TitleBox.Text = own?.Title ?? current.Title ?? "";
        CreatorBox.Text = own?.Creator ?? current.Creator ?? "";
        CopyrightBox.Text = own?.Copyright ?? current.Copyright ?? "";

        if (snapshot is null)
        {
            _allLines = [$"Couldn't read metadata: {error}"];
        }
        else if (snapshot.Entries.Count == 0)
        {
            _allLines = ["No metadata found."];
        }
        else
        {
            _allLines = snapshot.Entries.Select(x => $"{x.Group,-5} {x.Name}: {x.Value}").ToList();
            var flags = new List<string>();
            if (snapshot.HasLocation) flags.Add("contains GPS location");
            if (snapshot.HasCameraInfo) flags.Add("contains camera details");
            if (flags.Count > 0)
            {
                StatusText.Text = "This file " + string.Join(" and ", flags) + ". The default \"Remove private\" setting strips these.";
            }
        }

        ApplyFilter();
        UpdateHints();
    }

    private void OnAltChanged(object sender, Microsoft.UI.Xaml.Controls.TextChangedEventArgs e) => UpdateHints();

    private void UpdateHints() => HintText.Text = string.Join(Environment.NewLine, AltTextHints.Check(AltBox.Text));

    private void OnFilterChanged(object sender, Microsoft.UI.Xaml.Controls.TextChangedEventArgs e) => ApplyFilter();

    private void OnGroupChanged(Microsoft.UI.Xaml.Controls.SelectorBar sender, Microsoft.UI.Xaml.Controls.SelectorBarSelectionChangedEventArgs args)
    {
        // Fires during InitializeComponent, before the list exists.
        if (TagList is null || FilterBox is null)
        {
            return;
        }

        var text = (sender.SelectedItem as Microsoft.UI.Xaml.Controls.SelectorBarItem)?.Text;
        _group = text is null or "All" ? "" : text;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var filter = FilterBox.Text.Trim();
        IEnumerable<string> lines = _allLines;
        if (_group.Length > 0)
        {
            lines = lines.Where(l => l.StartsWith(_group, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.Length > 0)
        {
            lines = lines.Where(l => l.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        var shown = lines.ToList();
        TagList.ItemsSource = shown;
        CountText.Text = shown.Count == 1 ? "1 tag" : $"{shown.Count} tags";
    }

    private void OnUseFileName(object sender, RoutedEventArgs e) => AltBox.Text = AltTextHints.FromFileName(_item.Path);

    private void OnFillAll(object sender, RoutedEventArgs e)
    {
        var count = _vm.FillAltTextFromFileNames();
        StatusText.Text = count == 0
            ? "Every image already has alt text."
            : $"Filled {count} image(s) from their file names. Open each one to refine it.";
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        _vm.SetMetadata(_item.Path, new MetadataEdits
        {
            AltText = AltBox.Text,
            ExtendedDescription = LongBox.Text,
            Title = TitleBox.Text,
            Creator = CreatorBox.Text,
            Copyright = CopyrightBox.Text,
        });
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Close();
}
