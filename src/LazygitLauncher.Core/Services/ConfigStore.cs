using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LazygitLauncher.Core.Models;

namespace LazygitLauncher.Core.Services;

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _writeLock = new();

    public string ConfigFilePath { get; }

    public ConfigStore(string configFilePath)
    {
        ConfigFilePath = configFilePath;
    }

    public static ConfigStore CreatePortableDefault() =>
        new(Path.Combine(AppContext.BaseDirectory, "config.json"));

    public AppConfig Load()
    {
        if (!File.Exists(ConfigFilePath))
        {
            return new AppConfig();
        }

        try
        {
            var json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            Sanitize(loaded);
            return loaded;
        }
        catch
        {
            TryBackupCorruptedFile();
            return new AppConfig();
        }
    }

    public string SerializeSnapshot(AppConfig config)
    {
        Sanitize(config);
        return JsonSerializer.Serialize(config, JsonOptions);
    }

    public void SaveSerialized(string json)
    {
        lock (_writeLock)
        {
            var dir = Path.GetDirectoryName(ConfigFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tempPath = ConfigFilePath + ".tmp";
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, ConfigFilePath, overwrite: true);
        }
    }

    public void Save(AppConfig config)
    {
        var json = SerializeSnapshot(config);
        SaveSerialized(json);
    }

    private static void Sanitize(AppConfig config)
    {
        config.Repositories ??= [];
        config.Language = string.Equals(config.Language, "en-US", StringComparison.OrdinalIgnoreCase)
            ? "en-US"
            : "zh-CN";
        config.AccentColorHex = AccentPaletteGenerator.TryNormalizeHex(config.AccentColorHex, out var normHex)
            ? normHex
            : AccentPaletteGenerator.DefaultAccentHex;
        config.DedicatedWindowName = TerminalCommandBuilder.SanitizeWindowName(config.DedicatedWindowName);
        if (string.IsNullOrWhiteSpace(config.LazygitCommand))
        {
            config.LazygitCommand = "lazygit";
        }

        if (string.IsNullOrWhiteSpace(config.TabTitleTemplate))
        {
            config.TabTitleTemplate = "{name} - Lazygit";
        }

        config.DefaultScanDepth = Math.Clamp(config.DefaultScanDepth, 1, 5);
        config.WindowWidth = Math.Clamp(config.WindowWidth, 720, 3840);
        config.WindowHeight = Math.Clamp(config.WindowHeight, 480, 2160);

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cleaned = new List<RepoEntry>(config.Repositories.Count);
        foreach (var repo in config.Repositories)
        {
            if (repo is null || string.IsNullOrWhiteSpace(repo.Path))
            {
                continue;
            }

            var normPath = PathNormalizer.Normalize(repo.Path);
            if (!seenPaths.Add(normPath))
            {
                continue;
            }

            repo.Path = normPath;
            if (string.IsNullOrWhiteSpace(repo.Id))
            {
                repo.Id = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrWhiteSpace(repo.Name))
            {
                repo.Name = PathNormalizer.GetDefaultDisplayName(normPath);
            }

            cleaned.Add(repo);
        }

        config.Repositories = cleaned;
    }

    private void TryBackupCorruptedFile()
    {
        try
        {
            var backup = ConfigFilePath + ".bak";
            File.Copy(ConfigFilePath, backup, overwrite: true);
        }
        catch
        {
            // Ignore backup failure
        }
    }
}
