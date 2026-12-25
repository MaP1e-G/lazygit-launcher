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
        var cmd = SanitizeControlChars(rawCommand).Trim();
        if (string.IsNullOrWhiteSpace(cmd))
        {
            return "lazygit";
        }

        if (cmd.Any(c => char.IsWhiteSpace(c) || c is ';' or '"'))
        {
            return QuoteForWt(cmd.Trim('"'));
        }

        return cmd;
    }

    public static string SanitizeExplorerPath(string? rawPath)
    {
        if (string.IsNullOrEmpty(rawPath))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(rawPath.Length);
        foreach (var ch in rawPath)
        {
            if (char.IsControl(ch) || ch == '"')
            {
                continue;
            }

            sb.Append(ch);
        }

        return sb.ToString();
    }

    private static string SanitizeControlChars(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(value.Length);
        var prevWasSpace = false;
        foreach (var ch in value)
        {
            if (ch is '\r' or '\n')
            {
                if (!prevWasSpace)
                {
                    sb.Append(' ');
                    prevWasSpace = true;
                }
            }
            else if (!char.IsControl(ch))
            {
                sb.Append(ch);
                prevWasSpace = ch == ' ';
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Windows Terminal 命令行参数转义（遵循 CommandLineToArgvW 规则并转义 wt 子命令分隔符）：
    /// 1) 过滤控制字符（\r/\n 转空格，其余控制字符移除）；
    /// 2) 引号前的连续反斜杠按 2n+1 转义，内部双引号转义为 \"，避免 \" 破坏引号配对；
    /// 3) 分号转义为 \; 防止 wt.exe 误判为子命令分隔符；
    /// 4) 末尾反斜杠加倍，防止闭合双引号被 Windows argv 解析器吞掉（如 C:\ -> "C:\\"）。
    /// </summary>
    public static string QuoteForWt(string value)
    {
        var sanitized = SanitizeControlChars(value);
        var sb = new StringBuilder(sanitized.Length + 8);
        sb.Append('"');

        var backslashes = 0;
        foreach (var ch in sanitized)
        {
            if (ch == '\\')
            {
                backslashes++;
                continue;
            }

            if (ch == '"')
            {
                sb.Append('\\', backslashes * 2 + 1);
                sb.Append('"');
                backslashes = 0;
                continue;
            }

            if (backslashes > 0)
            {
                sb.Append('\\', backslashes);
                backslashes = 0;
            }

            if (ch == ';')
            {
                sb.Append("\\;");
            }
            else
            {
                sb.Append(ch);
            }
        }

        if (backslashes > 0)
        {
            sb.Append('\\', backslashes * 2);
        }

        sb.Append('"');
        return sb.ToString();
    }
}
