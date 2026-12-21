using System.Diagnostics;
using LazygitLauncher.Core.Models;
using LazygitLauncher.Core.Services;

namespace LazygitLauncher.Services;

public sealed record LaunchExecutionResult(
    bool Succeeded,
    int LaunchedCount,
    IReadOnlyList<RepoEntry> MissingRepos,
    string? ErrorMessage,
    string Arguments);

public static class TerminalLauncherService
{
    public static LaunchExecutionResult Launch(IReadOnlyList<RepoEntry> checkedRepositories, AppConfig config)
    {
        var plan = TerminalCommandBuilder.BuildPlan(checkedRepositories, config);
        if (plan.ValidRepos.Count == 0)
        {
            var msg = plan.MissingRepos.Count > 0
                ? $"已勾选的 {plan.MissingRepos.Count} 个仓库路径均不存在，请检查路径。"
                : "请至少勾选 1 个仓库后再启动。";
            return new LaunchExecutionResult(false, 0, plan.MissingRepos, msg, string.Empty);
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = plan.Executable,
                Arguments = plan.Arguments,
                UseShellExecute = true
            };
            Process.Start(psi);
            return new LaunchExecutionResult(true, plan.ValidRepos.Count, plan.MissingRepos, null, plan.Arguments);
        }
        catch (Exception ex)
        {
            return new LaunchExecutionResult(
                false,
                0,
                plan.MissingRepos,
                $"无法拉起 Windows Terminal (wt.exe)：{ex.Message}",
                plan.Arguments);
        }
    }
}
