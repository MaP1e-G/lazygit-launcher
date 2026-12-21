using System.Windows;
using System.Windows.Media;
using LazygitLauncher.Core.Services;

namespace LazygitLauncher.Services;

public static class ThemeAccentService
{
    public static AccentPalette Apply(string? accentHex)
    {
        var palette = AccentPaletteGenerator.FromHex(accentHex);
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return palette;
        }

        SetBrush(resources, "AccentBrush", palette.PrimaryHex);
        SetBrush(resources, "AccentDeepBrush", palette.DeepHex);
        SetBrush(resources, "AccentHoverBrush", palette.HoverHex);
        SetBrush(resources, "AccentPressedBrush", palette.PressedHex);
        SetBrush(resources, "AccentSoftBrush", palette.SoftHex);
        SetBrush(resources, "AccentSoftHoverBrush", palette.SoftHoverHex);
        SetBrush(resources, "AccentBorderBrush", palette.BorderHex);
        SetBrush(resources, "AccentHighlightBgBrush", palette.HighlightBgHex);
        SetBrush(resources, "AccentMarqueeBrush", palette.MarqueeFillArgb);
        SetBrush(resources, "AccentWatermarkBrush", palette.WatermarkArgb);
        SetBrush(resources, "AccentOnPrimaryBrush", palette.OnPrimaryHex);

        return palette;
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }
}
