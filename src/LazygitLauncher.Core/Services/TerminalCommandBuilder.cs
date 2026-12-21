using System.Text;
using LazygitLauncher.Core.Models;

namespace LazygitLauncher.Core.Services;

public sealed record TerminalLaunchPlan(
    string Executable,
    string Arguments,
    IReadOnlyList<RepoEntry> ValidRepos,
    IReadOnlyList<RepoEntry> MissingRepos);

public static class TerminalCommandBuilder
{
    public static TerminalLaunchPlan BuildPlan(
        IReadOnlyList<RepoEntry> checkedRepositories,
        AppConfig config,
        Func<string, bool>? directoryExistsCheck = null)
    {
        var exists = directoryExistsCheck ?? Directory.Exists;
        var valid = new List<RepoEntry>();
        var missing = new List<RepoEntry>();

        foreach (var repo in checkedRepositories)
        {
            var normalized = PathNormalizer.Normalize(repo.Path);
            if (!string.IsNullOrEmpty(normalized) && exists(normalized))
            {
                valid.Add(repo);
            }
            else
            {
                missing.Add(repo);
            }
        }

        if (valid.Count == 0)
        {
            return new TerminalLaunchPlan("wt.exe", string.Empty, valid, missing);
        }

        var windowArg = config.LaunchMode switch
        {
            LaunchWindowMode.NewWindow => "-w new",
            LaunchWindowMode.ActiveWindow => "-w 0",
            _ => $"-w {QuoteForWt(SanitizeWindowName(config.DedicatedWindowName))}"
        };

        var template = string.IsNullOrWhiteSpace(config.TabTitleTemplate)
            ? "{name} - Lazygit"
            : config.TabTitleTemplate;

        var commandToken = FormatCommandToken(config.LazygitCommand);

        var sb = new StringBuilder();
        sb.Append(windowArg);

        for (var i = 0; i < valid.Count; i++)
        {
            var repo = valid[i];
            var normalizedDir = PathNormalizer.Normalize(repo.Path);
            var title = template.Replace("{name}", string.IsNullOrWhiteSpace(repo.Name)
                ? PathNormalizer.GetDefaultDisplayName(normalizedDir)
                : repo.Name.Trim());

            if (i > 0)
            {
                sb.Append(" ;");
            }

            sb.Append(" new-tab --title ");
            sb.Append(QuoteForWt(title));
            sb.Append(" --suppressApplicationTitle -d ");
            sb.Append(QuoteForWt(normalizedDir));
            sb.Append(' ');
            sb.Append(commandToken);
        }

        return new TerminalLaunchPlan("wt.exe", sb.ToString(), valid, missing);
    }

    public static string SanitizeWindowName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "lazygit-launcher";
        }

        var cleaned = new string(name.Trim()
            .Where(c => char.IsLetterOrDigit(c) || c is '-' or '_')
            .ToArray());

        return string.IsNullOrWhiteSpace(cleaned) ? "lazygit-launcher" : cleaned;
    }

    private static string FormatCommandToken(string? rawCommand)
    {
        var cmd = string.IsNullOrWhiteSpace(rawCommand) ? "lazygit" : rawCommand.Trim();
        if (cmd.Any(c => char.IsWhiteSpace(c) || c == ';'))
        {
            return QuoteForWt(cmd.Trim('"'));
        }

        return cmd;
    }

    /// <summary>
    /// Windows Terminal 命令行参数转义：
    /// 1) 内部双引号转义为 \"；
    /// 2) 分号转义为 \; 防止 wt.exe 误判为子命令分隔符；
    /// 3) 末尾反斜杠加倍，防止闭合双引号被 Windows argv 解析器吞掉（如 C:\ -> "C:\\"）。
    /// </summary>
    public static string QuoteForWt(string value)
    {
        var escaped = value
            .Replace("\"", "\\\"")
            .Replace(";", "\\;");

        var trailingBackslashes = 0;
        for (var i = escaped.Length - 1; i >= 0 && escaped[i] == '\\'; i--)
        {
            trailingBackslashes++;
        }

        if (trailingBackslashes > 0)
        {
            escaped += new string('\\', trailingBackslashes);
        }

        return $"\"{escaped}\"";
    }
}
