using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using LazygitLauncher.Core.Models;
using LazygitLauncher.Core.Services;
using Microsoft.Win32;

namespace LazygitLauncher.Services;

public sealed record AppliedThemeState(bool IsDark, AccentPalette Palette);

public static class ThemeAccentService
{
    public static bool IsCurrentDark { get; private set; }

    public static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value == 0;
            }
        }
        catch
        {
            // Default to light if registry unavailable
        }

        return false;
    }

    public static bool ResolveIsDark(AppThemeMode mode) => mode switch
    {
        AppThemeMode.Dark => true,
        AppThemeMode.System => IsSystemDarkMode(),
        _ => false
    };

    public static AppliedThemeState Apply(string? accentHex, AppThemeMode mode)
    {
        var isDark = ResolveIsDark(mode);
        IsCurrentDark = isDark;

        var palette = AccentPaletteGenerator.FromHex(accentHex, isDark);
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return new AppliedThemeState(isDark, palette);
        }

        ApplyBaseSurfaceTokens(resources, isDark);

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

        // 同步更新所有已打开窗口的 Windows 11 DWM 暗色边框属性
        if (Application.Current is not null)
        {
            foreach (Window win in Application.Current.Windows)
            {
                ApplyWindowDarkFrame(win, isDark);
            }
        }

        return new AppliedThemeState(isDark, palette);
    }

    public static void ApplyWindowDarkFrame(Window window, bool isDark)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
            var useDark = isDark ? 1 : 0;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
        }
        catch
        {
            // Silently ignore on unsupported Windows builds
        }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private static void ApplyBaseSurfaceTokens(ResourceDictionary res, bool isDark)
    {
        if (isDark)
        {
            SetBrush(res, "CanvasBgBrush", "#11151C");
            SetBrush(res, "SurfaceBrush", "#1A202B");
            SetBrush(res, "SurfaceMutedBrush", "#1F2735");
            SetBrush(res, "SurfaceHoverBrush", "#273142");
            SetBrush(res, "RowHoverBrush", "#232C3C");
            SetBrush(res, "FolderRowBrush", "#1E2634");
            SetBrush(res, "FolderRowHoverBrush", "#263042");
            SetBrush(res, "SegmentTrackBrush", "#141923");
            SetBrush(res, "BorderBrushSoft", "#293242");
            SetBrush(res, "BorderBrushStrong", "#344054");
            SetBrush(res, "BorderHoverBrush", "#475569");
            SetBrush(res, "CardBottomDepthBrush", "#0D1117");
            SetBrush(res, "ToastBorderBrush", "#3A475D");
            SetBrush(res, "CheckboxBorderBrush", "#4B5A73");
            SetBrush(res, "SwitchTrackOffBrush", "#39465C");
            SetBrush(res, "ScrollThumbBrush", "#3B485E");
            SetBrush(res, "ScrollThumbHoverBrush", "#526480");
            SetBrush(res, "DropOverlayBgBrush", "#EB141923");

            SetBrush(res, "TextPrimaryBrush", "#E8EEF7");
            SetBrush(res, "TextSecondaryBrush", "#94A3B8");
            SetBrush(res, "TextMutedBrush", "#6B7B93");
            SetBrush(res, "NavInactiveBrush", "#9BA9BE");

            SetBrush(res, "DangerBrush", "#F87171");
            SetBrush(res, "DangerSoftBrush", "#341D22");
            SetBrush(res, "DangerBorderBrush", "#6E323B");
            SetBrush(res, "WarnBrush", "#FBBF24");
            SetBrush(res, "WarnSoftBrush", "#332714");
            SetBrush(res, "WarnBorderBrush", "#664D1E");
            SetBrush(res, "SuccessBrush", "#34D399");
            SetBrush(res, "SuccessSoftBrush", "#143229");
        }
        else
        {
            SetBrush(res, "CanvasBgBrush", "#F5F7FA");
            SetBrush(res, "SurfaceBrush", "#FFFFFF");
            SetBrush(res, "SurfaceMutedBrush", "#F8FAFC");
            SetBrush(res, "SurfaceHoverBrush", "#F1F5F9");
            SetBrush(res, "RowHoverBrush", "#F8FAFD");
            SetBrush(res, "FolderRowBrush", "#F8FAFD");
            SetBrush(res, "FolderRowHoverBrush", "#EFF4FA");
            SetBrush(res, "SegmentTrackBrush", "#EFF3F8");
            SetBrush(res, "BorderBrushSoft", "#E8EEF5");
            SetBrush(res, "BorderBrushStrong", "#DCE5F0");
            SetBrush(res, "BorderHoverBrush", "#CBD5E1");
            SetBrush(res, "CardBottomDepthBrush", "#DDE6F0");
            SetBrush(res, "ToastBorderBrush", "#CBD8E8");
            SetBrush(res, "CheckboxBorderBrush", "#CBD5E1");
            SetBrush(res, "SwitchTrackOffBrush", "#D6DFE9");
            SetBrush(res, "ScrollThumbBrush", "#D5DEE8");
            SetBrush(res, "ScrollThumbHoverBrush", "#B4C3D4");
            SetBrush(res, "DropOverlayBgBrush", "#EBFFFFFF");

            SetBrush(res, "TextPrimaryBrush", "#1E293B");
            SetBrush(res, "TextSecondaryBrush", "#64748B");
            SetBrush(res, "TextMutedBrush", "#94A3B8");
            SetBrush(res, "NavInactiveBrush", "#475569");

            SetBrush(res, "DangerBrush", "#E05252");
            SetBrush(res, "DangerSoftBrush", "#FEF2F2");
            SetBrush(res, "DangerBorderBrush", "#F7C5C5");
            SetBrush(res, "WarnBrush", "#D97706");
            SetBrush(res, "WarnSoftBrush", "#FFFBEB");
            SetBrush(res, "WarnBorderBrush", "#FDE68A");
            SetBrush(res, "SuccessBrush", "#059669");
            SetBrush(res, "SuccessSoftBrush", "#ECFDF5");
        }
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }
}
