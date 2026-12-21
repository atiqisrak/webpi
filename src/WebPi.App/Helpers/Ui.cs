using System.Globalization;
using Microsoft.UI.Xaml;

namespace WebPi.App.Helpers;

/// <summary>Small pure functions used from x:Bind expressions.</summary>
public static class Ui
{
    public static Visibility Visible(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility Collapsed(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    public static bool Not(bool value) => !value;

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = Math.Abs(bytes);
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        var sign = bytes < 0 ? "-" : "";
        var format = unit == 0 || size >= 100 ? "0" : "0.#";
        return sign + size.ToString(format, CultureInfo.CurrentCulture) + " " + units[unit];
    }

    public static string Percent(double value) => value.ToString("0", CultureInfo.CurrentCulture);
}
