using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.System;
using WebPi.App.Services;
using WebPi.App.ViewModels;
using WebPi.Core.Conversion;

namespace WebPi.App.Views;

public sealed partial class ConvertPage : Page
{
    public ConvertPage()
    {
        InitializeComponent();
        OutputChoice.SelectedIndex = ViewModel.UseCustomFolder ? 1 : 0;
        BuildTokenList();
    }

    public ConvertViewModel ViewModel => App.Current.Convert;

    private Window Window => App.Current.MainWindow!;

    // ---------- Right panel tabs ----------

    private void OnPanelTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        // Fires during InitializeComponent, before the panels exist.
        if (PanelFormat is null || PanelEdits is null || PanelSave is null)
        {
            return;
        }

        var index = sender.Items.IndexOf(sender.SelectedItem);
        PanelFormat.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelEdits.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelSave.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The "..." button on a row opens the same menu as right-clicking that image.</summary>
    private void OnRowMoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ImageItemViewModel item } button
            && ImageGrid.ContextFlyout is MenuFlyout flyout)
        {
            if (!ImageGrid.SelectedItems.Contains(item))
            {
                ImageGrid.SelectedItems.Clear();
                ImageGrid.SelectedItems.Add(item);
            }

            flyout.ShowAt(button);
        }
    }

    // ---------- Adding images ----------

    private async void OnAddFiles(object sender, RoutedEventArgs e) => await PickFilesAsync();

    private async void OnAddFilesAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await PickFilesAsync();
    }

    private async Task PickFilesAsync()
    {
        if (ViewModel.IsBusy)
        {
            return;
        }

        var picker = new FileOpenPicker(Window.AppWindow.Id)
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            ViewMode = PickerViewMode.Thumbnail,
        };
        picker.FileTypeFilter.Add("*");

        var files = await picker.PickMultipleFilesAsync();
        if (files is { Count: > 0 })
        {
            await ViewModel.AddPathsAsync(files.Select(f => f.Path));
        }
    }

    private async void OnAddFolder(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker(Window.AppWindow.Id) { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null)
        {
            await ViewModel.AddPathsAsync([folder.Path]);
        }
    }

    private async void OnPasteAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // Let text boxes handle their own paste.
        if (FocusManager.GetFocusedElement(XamlRoot) is TextBox || ViewModel.IsBusy)
        {
            return;
        }

        args.Handled = true;
        var content = Clipboard.GetContent();

        if (content.Contains(StandardDataFormats.StorageItems))
        {
            var items = await content.GetStorageItemsAsync();
            await ViewModel.AddPathsAsync(items.Select(i => i.Path));
        }
        else if (content.Contains(StandardDataFormats.Bitmap))
        {
            var path = await SavePastedBitmapAsync(content);
            await ViewModel.AddPathsAsync([path]);
        }
    }

    /// <summary>Clipboard images (e.g. screenshots) have no file, so save them to a temp PNG first.</summary>
    private static async Task<string> SavePastedBitmapAsync(DataPackageView content)
    {
        var folder = Path.Combine(Path.GetTempPath(), "Contwist", "Pasted");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"Pasted {DateTime.Now:yyyy-MM-dd HHmmss}.png");

        var reference = await content.GetBitmapAsync();
        using var source = await reference.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(source);
        var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

        await using (File.Create(path))
        {
        }

        var file = await StorageFile.GetFileFromPathAsync(path);
        using var output = await file.OpenAsync(FileAccessMode.ReadWrite);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        return path;
    }

    // ---------- Drag & drop ----------

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (ViewModel.IsBusy || !e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "Add to Contwist";
        e.DragUIOverride.IsGlyphVisible = false;
        DragOverlay.Visibility = Visibility.Visible;
    }

    private void OnDragLeave(object sender, DragEventArgs e) => DragOverlay.Visibility = Visibility.Collapsed;

    private async void OnDrop(object sender, DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;
        if (ViewModel.IsBusy || !e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        var deferral = e.GetDeferral();
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            await ViewModel.AddPathsAsync(items.Select(i => i.Path).Where(p => !string.IsNullOrEmpty(p)));
        }
        finally
        {
            deferral.Complete();
        }
    }

    // ---------- Grid ----------

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        // Thumbnails load only when a card scrolls into view, so huge folders stay fast.
        if (!args.InRecycleQueue && args.Item is ImageItemViewModel item)
        {
            _ = item.EnsureThumbnailAsync();
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // The size estimate follows the selected card.
        ViewModel.EstimateSample = ImageGrid.SelectedItems.OfType<ImageItemViewModel>().FirstOrDefault();
        ViewModel.RequestEstimate();
    }

    private void OnCompare(object sender, RoutedEventArgs e) =>
        OpenCompare(ImageGrid.SelectedItems.OfType<ImageItemViewModel>().FirstOrDefault() ?? ViewModel.Items.FirstOrDefault());

    private void OnCompareMenu(object sender, RoutedEventArgs e) => OpenCompare(_menuTarget);

    private void OpenCompare(ImageItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        new CompareWindow(item.Path, item.SizeBytes, ViewModel.BuildOptions()).Activate();
    }

    private void OnMetadataMenu(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is { } item)
        {
            new MetadataWindow(item, ViewModel).Activate();
        }
    }

    private void OnGridKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Delete)
        {
            RemoveSelected();
            e.Handled = true;
        }
    }

    private ImageItemViewModel? _menuTarget;

    private void OnItemMenuOpening(object sender, object e)
    {
        // Right-clicking an unselected card acts on that card only.
        _menuTarget = (ImageGrid.ContextFlyout as MenuFlyout)?.Target is FrameworkElement { DataContext: ImageItemViewModel vm }
            ? vm
            : ImageGrid.SelectedItem as ImageItemViewModel;

        if (_menuTarget is not null && !ImageGrid.SelectedItems.Contains(_menuTarget))
        {
            ImageGrid.SelectedItems.Clear();
            ImageGrid.SelectedItems.Add(_menuTarget);
        }

        OpenOutputItem.IsEnabled = _menuTarget?.OutputPaths.Count > 0;
    }

    private void OnShowOutput(object sender, RoutedEventArgs e)
    {
        if (_menuTarget?.OutputPaths.FirstOrDefault() is { } path)
        {
            ConvertViewModel.RevealInExplorer(path);
        }
    }

    private void OnShowOriginal(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not null)
        {
            ConvertViewModel.RevealInExplorer(_menuTarget.Path);
        }
    }

    private void OnRemoveSelected(object sender, RoutedEventArgs e) => RemoveSelected();

    private void RemoveSelected() => ViewModel.Remove(ImageGrid.SelectedItems.OfType<ImageItemViewModel>());

    // ---------- Watermark image ----------

    private async void OnPickWatermarkImage(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker(Window.AppWindow.Id) { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
        foreach (var ext in new[] { ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".tif", ".tiff" })
        {
            picker.FileTypeFilter.Add(ext);
        }

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            ViewModel.WatermarkImagePath = file.Path;
        }
    }

    private void OnClearWatermarkImage(object sender, RoutedEventArgs e) => ViewModel.ClearWatermarkImage();

    // ---------- Output options ----------

    private void OnOutputChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        var custom = OutputChoice.SelectedIndex == 1;
        ViewModel.UseCustomFolder = custom;
        if (custom && string.IsNullOrEmpty(ViewModel.CustomFolder))
        {
            OnPickOutputFolder(sender, new RoutedEventArgs());
        }
    }

    private async void OnPickOutputFolder(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker(Window.AppWindow.Id) { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null)
        {
            ViewModel.CustomFolder = folder.Path;
        }
        else if (string.IsNullOrEmpty(ViewModel.CustomFolder))
        {
            OutputChoice.SelectedIndex = 0;
        }
    }

    private void BuildTokenList()
    {
        foreach (var (token, description) in NamingTemplate.Tokens)
        {
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = new Grid
                {
                    ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(90) }, new ColumnDefinition() },
                    Children =
                    {
                        new TextBlock { Text = token, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas") },
                        WithColumn(new TextBlock { Text = description, Opacity = 0.75 }, 1),
                    },
                },
            };
            button.Click += (_, _) => InsertToken(token);
            TokenList.Children.Add(button);
        }

        static FrameworkElement WithColumn(FrameworkElement element, int column)
        {
            Grid.SetColumn(element, column);
            return element;
        }
    }

    private void OnShowTokens(object sender, RoutedEventArgs e) => FlyoutBase.ShowAttachedFlyout((FrameworkElement)sender);

    private void InsertToken(string token)
    {
        TokenFlyout.Hide();
        var start = TemplateBox.SelectionStart;
        var text = TemplateBox.Text ?? "";
        TemplateBox.Text = text[..start] + token + text[(start + TemplateBox.SelectionLength)..];
        TemplateBox.SelectionStart = start + token.Length;
        TemplateBox.Focus(FocusState.Programmatic);
    }

    // ---------- Convert ----------

    private void OnConvertAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (ViewModel.ConvertCommand.CanExecute(null))
        {
            ViewModel.ConvertCommand.Execute(null);
        }
    }
}
