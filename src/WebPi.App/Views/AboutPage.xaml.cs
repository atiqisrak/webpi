using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WebPi.App.Services;
using WebPi.App.ViewModels;
using WebPi.Core;
using WebPi.Core.Formats;

namespace WebPi.App.Views;

public sealed partial class AboutPage : Page
{
    private readonly bool _loading = true;

    public AboutPage()
    {
        InitializeComponent();

        ThemeBox.SelectedIndex = App.Current.Settings.Theme;

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Contwist {version?.ToString(3)}";
        EngineText.Text = $"Engine: {MagickSetup.EngineVersion}";

        var read = FormatRegistry.Readable.Select(f => f.DisplayName).ToList();
        var write = FormatRegistry.Writable.Select(f => f.DisplayName).ToList();
        ReadFormats.Text = $"Opens {read.Count} formats: {string.Join(", ", read)}";
        WriteFormats.Text = $"Saves {write.Count} formats: {string.Join(", ", write)}";

        _loading = false;
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        App.Current.Settings.Theme = ThemeBox.SelectedIndex;
        App.Current.Settings.Save();
        App.Current.MainWindow?.ApplyTheme(ThemeBox.SelectedIndex);
    }

    private void OnOpenDataFolder(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppSettings.DataFolder);
        ConvertViewModel.RevealInExplorer(AppSettings.DataFolder);
    }
}
