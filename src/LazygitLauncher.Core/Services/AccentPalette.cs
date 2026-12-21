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

    public static AccentPalette FromHex(string? inputHex)
    {
        var primary = TryNormalizeHex(inputHex, out var norm) ? norm : DefaultAccentHex;
        var (r, g, b) = ParseRgb(primary);

        var perceivedLuminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
        var deepFactor = perceivedLuminance > 0.62 ? 0.36 : 0.18;

        var deep = FormatRgb(Scale(r, 1 - deepFactor), Scale(g, 1 - deepFactor), Scale(b, 1 - deepFactor));
        var hover = FormatRgb(Scale(r, 0.90), Scale(g, 0.90), Scale(b, 0.90));
        var pressed = FormatRgb(Scale(r, 0.80), Scale(g, 0.80), Scale(b, 0.80));

        var soft = BlendWithWhite(r, g, b, 0.11);
        var softHover = BlendWithWhite(r, g, b, 0.18);
        var border = BlendWithWhite(r, g, b, 0.44);
        var highlightBg = BlendWithWhite(r, g, b, 0.08);

        var marqueeArgb = $"#24{r:X2}{g:X2}{b:X2}";
        var watermarkArgb = $"#17{r:X2}{g:X2}{b:X2}";
        var onPrimary = perceivedLuminance > 0.72 ? "#0F172A" : "#FFFFFF";

        return new AccentPalette(
            PrimaryHex: primary,
            DeepHex: deep,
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

    private static (byte R, byte G, byte B) ParseRgb(string hex)
    {
        var r = byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var g = byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var b = byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (r, g, b);
    }

    private static byte Scale(byte channel, double factor) =>
        (byte)Math.Clamp(Math.Round(channel * factor), 0, 255);

    private static string BlendWithWhite(byte r, byte g, byte b, double alpha)
    {
        var nr = (byte)Math.Clamp(Math.Round(r * alpha + 255 * (1 - alpha)), 0, 255);
        var ng = (byte)Math.Clamp(Math.Round(g * alpha + 255 * (1 - alpha)), 0, 255);
        var nb = (byte)Math.Clamp(Math.Round(b * alpha + 255 * (1 - alpha)), 0, 255);
        return FormatRgb(nr, ng, nb);
    }

    private static string FormatRgb(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";
}
