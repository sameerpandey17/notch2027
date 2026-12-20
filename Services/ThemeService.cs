using System.Windows;
using Notch2027.Models;

namespace Notch2027.Services;

public static class ThemeService
{
    public static void ApplyTheme(AppTheme theme)
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;

        var themeUri = theme switch
        {
            AppTheme.LiquidGlass => new Uri("Themes/LiquidGlass.xaml", UriKind.Relative),
            _ => new Uri("Themes/ReelDark.xaml", UriKind.Relative)
        };

        var merged = app.Resources.MergedDictionaries;
        // Replace index 0 (the active theme dictionary) while preserving SharedStyles
        var newDict = new ResourceDictionary { Source = themeUri };
        if (merged.Count > 0)
        {
            merged[0] = newDict;
        }
        else
        {
            merged.Add(newDict);
        }
    }
}
