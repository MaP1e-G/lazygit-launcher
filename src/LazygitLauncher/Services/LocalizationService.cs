using System.Windows;

namespace LazygitLauncher.Services;

public static class LocalizationService
{
    public const string ZhCn = "zh-CN";
    public const string EnUs = "en-US";

    private static ResourceDictionary? _activeDict;

    public static string CurrentLanguage { get; private set; } = ZhCn;

    public static event Action<string>? LanguageChanged;

    public static string Apply(string? language)
    {
        var normalized = string.Equals(language, EnUs, StringComparison.OrdinalIgnoreCase)
            ? EnUs
            : ZhCn;

        var app = Application.Current;
        if (app is not null)
        {
            var sourceUri = new Uri($"pack://application:,,,/LazygitLauncher;component/Resources/Strings.{normalized}.xaml", UriKind.Absolute);
            var newDict = new ResourceDictionary { Source = sourceUri };

            var merged = app.Resources.MergedDictionaries;
            if (_activeDict is not null)
            {
                merged.Remove(_activeDict);
            }
            else
            {
                // 移除 App.xaml 中预置的默认语言字典
                var existing = merged.FirstOrDefault(d =>
                    d.Source is not null &&
                    d.Source.OriginalString.Contains("Resources/Strings.", StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    merged.Remove(existing);
                }
            }

            merged.Add(newDict);
            _activeDict = newDict;
        }

        CurrentLanguage = normalized;
        LanguageChanged?.Invoke(normalized);
        return normalized;
    }

    public static string Get(string key, string fallback = "")
    {
        var app = Application.Current;
        if (app is not null && app.TryFindResource(key) is string value)
        {
            return value;
        }

        return fallback;
    }

    public static string Format(string key, params object[] args)
    {
        var template = Get(key, key);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }

    public static string GetPresetColorLabel(string hex)
    {
        var isEn = CurrentLanguage == EnUs;
        return hex.ToUpperInvariant() switch
        {
            "#2D8CF0" => isEn ? "AstrBot Sky Blue" : "AstrBot 晴空蓝",
            "#10B981" => isEn ? "Mint Emerald" : "薄荷青翠",
            "#7C6CF6" => isEn ? "Iris Lavender" : "鸢尾浅紫",
            "#0EA5A4" => isEn ? "Sea Salt Teal" : "海盐青蓝",
            "#F97316" => isEn ? "Coral Orange" : "珊瑚暖橘",
            "#EC4899" => isEn ? "Sakura Pink" : "樱花粉红",
            "#D98A00" => isEn ? "Warm Amber" : "琥珀暖金",
            "#3B526B" => isEn ? "Slate Blue" : "石墨冷蓝",
            _ => hex
        };
    }
}
