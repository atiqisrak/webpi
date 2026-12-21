using Microsoft.UI.Xaml;

namespace WebPi.App.Helpers;

/// <summary>Secondary windows (Compare, Metadata) don't inherit the in-app theme choice, so apply it by hand.</summary>
public static class WindowTheme
{
    public static void Apply(Window window)
    {
        if (window.Content is FrameworkElement root)
        {
            root.RequestedTheme = App.Current.Settings.Theme switch
            {
                1 => ElementTheme.Light,
                2 => ElementTheme.Dark,
                _ => ElementTheme.Default,
            };
        }
    }
}
