using LazygitLauncher.Core.Models;

namespace LazygitLauncher.Core.Services;

public sealed record InvertSelectionResult(int AffectedCount, bool UsedHighlightedSubset);

public static class SelectionService
{
    public static List<RepoEntry> Filter(IReadOnlyList<RepoEntry> repositories, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [.. repositories];
        }

        var needle = query.Trim();
        return repositories
            .Where(r =>
                r.Name.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                r.Path.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public static int SelectAll(IEnumerable<RepoEntry> visibleRepositories)
    {
        var changed = 0;
        foreach (var repo in visibleRepositories)
        {
            if (!repo.IsChecked)
            {
                repo.IsChecked = true;
                changed++;
            }
        }

        return changed;
    }

    public static int DeselectAll(IEnumerable<RepoEntry> visibleRepositories)
    {
        var changed = 0;
        foreach (var repo in visibleRepositories)
        {
            if (repo.IsChecked)
            {
                repo.IsChecked = false;
                changed++;
            }
        }

        return changed;
    }

    /// <summary>
    /// 选取反白核心规则：
    /// 若在当前可见项中存在拖拉/多选高亮项，则仅翻转高亮项的勾选态；
    /// 若无高亮项，则翻转当前可见全部项目的勾选态。
    /// </summary>
    public static InvertSelectionResult Invert(
        IReadOnlyList<RepoEntry> visibleRepositories,
        IReadOnlySet<string>? highlightedIds)
    {
        if (visibleRepositories.Count == 0)
        {
            return new InvertSelectionResult(0, false);
        }

        List<RepoEntry> targets;
        bool usedSubset;

        if (highlightedIds is { Count: > 0 })
        {
            targets = visibleRepositories.Where(r => highlightedIds.Contains(r.Id)).ToList();
            if (targets.Count > 0)
            {
                usedSubset = true;
            }
            else
            {
                targets = [.. visibleRepositories];
                usedSubset = false;
            }
        }
        else
        {
            targets = [.. visibleRepositories];
            usedSubset = false;
        }

        foreach (var repo in targets)
        {
            repo.IsChecked = !repo.IsChecked;
        }

        return new InvertSelectionResult(targets.Count, usedSubset);
    }
}
