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
            AppTheme.FrostedGrain => new Uri("Themes/FrostedGrain.xaml", UriKind.Relative),
            AppTheme.LiquidGlass => new Uri("Themes/LiquidGlass.xaml", UriKind.Relative),
            _ => new Uri("Themes/ReelDark.xaml", UriKind.Relative)
        };

        var merged = app.Resources.MergedDictionaries;
        var newDict = new ResourceDictionary { Source = themeUri };
        if (merged.Count > 0) merged[0] = newDict;
        else merged.Add(newDict);

        // Update procedural grain opacity per style preset
        double grainOpacity = theme switch
        {
            AppTheme.FrostedGrain => 0.085,
            AppTheme.LiquidGlass => 0.035,
            _ => 0.02
        };
        app.Resources["GrainOverlayBrush"] = GrainBrushFactory.CreateGrainBrush(grainOpacity);
    }
}
