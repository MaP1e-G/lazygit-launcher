using System.Globalization;

namespace LazygitLauncher.Core.Services;

public sealed record AccentPreset(string Name, string Hex);

public sealed record AccentPalette(
    string PrimaryHex,
    string DeepHex,
    string HoverHex,
    string PressedHex,
    string SoftHex,
    string SoftHoverHex,
    string BorderHex,
    string HighlightBgHex,
    string MarqueeFillArgb,
    string WatermarkArgb,
    string OnPrimaryHex);

public static class AccentPaletteGenerator
{
    public const string DefaultAccentHex = "#2D8CF0";

    // 深色主卡片基准底色 (#1A202B)
    private const byte DarkSurfaceR = 0x1A;
    private const byte DarkSurfaceG = 0x20;
    private const byte DarkSurfaceB = 0x2B;

    public static IReadOnlyList<AccentPreset> Presets { get; } =
    [
        new("AstrBot 晴空蓝", "#2D8CF0"),
        new("薄荷青翠", "#10B981"),
        new("鸢尾浅紫", "#7C6CF6"),
        new("海盐青蓝", "#0EA5A4"),
        new("珊瑚暖橘", "#F97316"),
        new("樱花粉红", "#EC4899"),
        new("琥珀暖金", "#D98A00"),
        new("石墨冷蓝", "#3B526B")
    ];

    public static bool TryNormalizeHex(string? input, out string normalized)
    {
        normalized = DefaultAccentHex;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var raw = input.Trim().TrimStart('#');
        if (raw.Length == 3 && raw.All(Uri.IsHexDigit))
        {
            raw = string.Concat(raw[0], raw[0], raw[1], raw[1], raw[2], raw[2]);
        }

        if (raw.Length != 6 || !raw.All(Uri.IsHexDigit))
        {
            return false;
        }

        normalized = "#" + raw.ToUpperInvariant();
        return true;
    }

    public static AccentPalette FromHex(string? inputHex, bool isDark = false)
    {
        var primary = TryNormalizeHex(inputHex, out var norm) ? norm : DefaultAccentHex;
        var (r, g, b) = ParseRgb(primary);

        var perceivedLuminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
        var onPrimary = perceivedLuminance > 0.72 ? "#0F172A" : "#FFFFFF";

        if (isDark)
        {
            // 深色模式：柔底混合深卡片基准色，文字强调色自动提亮确保暗底清晰可读（包括石墨冷蓝等暗色）
            var liftRatio = perceivedLuminance < 0.42 ? 0.52 : perceivedLuminance < 0.62 ? 0.34 : 0.16;
            var textAccent = BlendColors(r, g, b, 255, 255, 255, 1 - liftRatio);
            var hover = BlendColors(r, g, b, 255, 255, 255, 0.88);
            var pressed = FormatRgb(Scale(r, 0.86), Scale(g, 0.86), Scale(b, 0.86));

            var soft = BlendColors(r, g, b, DarkSurfaceR, DarkSurfaceG, DarkSurfaceB, 0.19);
            var softHover = BlendColors(r, g, b, DarkSurfaceR, DarkSurfaceG, DarkSurfaceB, 0.28);
            var border = BlendColors(r, g, b, DarkSurfaceR, DarkSurfaceG, DarkSurfaceB, 0.56);
            var highlightBg = BlendColors(r, g, b, DarkSurfaceR, DarkSurfaceG, DarkSurfaceB, 0.16);

            var marqueeArgb = $"#33{r:X2}{g:X2}{b:X2}";
            var watermarkArgb = $"#24{r:X2}{g:X2}{b:X2}";

            return new AccentPalette(
                PrimaryHex: primary,
                DeepHex: textAccent,
                HoverHex: hover,
                PressedHex: pressed,
                SoftHex: soft,
                SoftHoverHex: softHover,
                BorderHex: border,
                HighlightBgHex: highlightBg,
                MarqueeFillArgb: marqueeArgb,
                WatermarkArgb: watermarkArgb,
                OnPrimaryHex: onPrimary);
        }

        // 浅色模式：柔底混合纯白，文字强调色适度加深保证浅底高对比度
        var deepFactor = perceivedLuminance > 0.62 ? 0.36 : 0.18;
        var deep = FormatRgb(Scale(r, 1 - deepFactor), Scale(g, 1 - deepFactor), Scale(b, 1 - deepFactor));
        var lightHover = FormatRgb(Scale(r, 0.90), Scale(g, 0.90), Scale(b, 0.90));
        var lightPressed = FormatRgb(Scale(r, 0.80), Scale(g, 0.80), Scale(b, 0.80));

        var lightSoft = BlendColors(r, g, b, 255, 255, 255, 0.11);
        var lightSoftHover = BlendColors(r, g, b, 255, 255, 255, 0.18);
        var lightBorder = BlendColors(r, g, b, 255, 255, 255, 0.44);
        var lightHighlightBg = BlendColors(r, g, b, 255, 255, 255, 0.08);

        return new AccentPalette(
            PrimaryHex: primary,
            DeepHex: deep,
            HoverHex: lightHover,
            PressedHex: lightPressed,
            SoftHex: lightSoft,
            SoftHoverHex: lightSoftHover,
            BorderHex: lightBorder,
            HighlightBgHex: lightHighlightBg,
            MarqueeFillArgb: $"#24{r:X2}{g:X2}{b:X2}",
            WatermarkArgb: $"#17{r:X2}{g:X2}{b:X2}",
            OnPrimaryHex: onPrimary);
    }

    private static (byte R, byte G, byte B) ParseRgb(string hex)
    {
        var r = byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var g = byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var b = byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (r, g, b);
    }

    private static byte Scale(byte channel, double factor) =>
        (byte)Math.Clamp(Math.Round(channel * factor), 0, 255);

    private static string BlendColors(byte r1, byte g1, byte b1, byte r2, byte g2, byte b2, double weight1)
    {
        var w2 = 1.0 - weight1;
        var nr = (byte)Math.Clamp(Math.Round(r1 * weight1 + r2 * w2), 0, 255);
        var ng = (byte)Math.Clamp(Math.Round(g1 * weight1 + g2 * w2), 0, 255);
        var nb = (byte)Math.Clamp(Math.Round(b1 * weight1 + b2 * w2), 0, 255);
        return FormatRgb(nr, ng, nb);
    }

    private static string FormatRgb(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";
}
