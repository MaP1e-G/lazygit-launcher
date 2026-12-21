using LazygitLauncher.Core.Models;

namespace LazygitLauncher.Core.Services;

public sealed class RepoTreeNode
{
    public required string Key { get; set; }
    public required string Label { get; set; }
    public required string FullPath { get; set; }
    public bool IsFolder { get; init; }
    public RepoEntry? Repo { get; init; }
    public List<RepoTreeNode> Children { get; } = [];
}

/// <summary>
/// 按文件夹层次将仓库集合构建为紧凑树（自动合并仅含单一子文件夹的空中间目录，避免冗余展开层级）。
/// </summary>
public static class RepoTreeBuilder
{
    public static List<RepoTreeNode> Build(
        IReadOnlyList<RepoEntry> repositories,
        RepoSortField sortField = RepoSortField.Manual,
        bool sortDescending = false)
    {
        if (repositories.Count == 0)
        {
            return [];
        }

        var roots = new List<RepoTreeNode>();
        var folderMap = new Dictionary<string, RepoTreeNode>(StringComparer.OrdinalIgnoreCase);

        foreach (var repo in repositories)
        {
            var normPath = PathNormalizer.Normalize(repo.Path);
            var parentPath = Path.GetDirectoryName(normPath);

            var leaf = new RepoTreeNode
            {
                Key = "repo:" + repo.Id,
                Label = string.IsNullOrWhiteSpace(repo.Name)
                    ? PathNormalizer.GetDefaultDisplayName(normPath)
                    : repo.Name,
                FullPath = normPath,
                IsFolder = false,
                Repo = repo
            };

            if (string.IsNullOrEmpty(parentPath))
            {
                roots.Add(leaf);
                continue;
            }

            var parentNode = EnsureFolderChain(parentPath, roots, folderMap);
            parentNode.Children.Add(leaf);
        }

        // 压缩仅包含单一子文件夹的中间目录（VS Code 风格紧凑目录展示）
        for (var i = 0; i < roots.Count; i++)
        {
            roots[i] = CompactNode(roots[i]);
        }

        SortTreeRecursive(roots, sortField, sortDescending);
        return roots;
    }

    private static RepoTreeNode EnsureFolderChain(
        string folderPath,
        List<RepoTreeNode> roots,
        Dictionary<string, RepoTreeNode> folderMap)
    {
        var norm = PathNormalizer.Normalize(folderPath);
        if (folderMap.TryGetValue(norm, out var existing))
        {
            return existing;
        }

        var segments = SplitPathSegments(norm);
        RepoTreeNode? current = null;
        var builtPath = string.Empty;

        for (var i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];
            builtPath = i == 0
                ? seg
                : Path.Combine(builtPath, seg);
            var keyPath = PathNormalizer.Normalize(builtPath);

            if (!folderMap.TryGetValue(keyPath, out var node))
            {
                node = new RepoTreeNode
                {
                    Key = "dir:" + keyPath.ToUpperInvariant(),
                    Label = i == 0 ? seg.TrimEnd('\\') : seg,
                    FullPath = keyPath,
                    IsFolder = true
                };
                folderMap[keyPath] = node;

                if (current is null)
                {
                    roots.Add(node);
                }
                else
                {
                    current.Children.Add(node);
                }
            }

            current = node;
        }

        return current!;
    }

    private static List<string> SplitPathSegments(string fullPath)
    {
        var segments = new List<string>();
        var root = Path.GetPathRoot(fullPath);

        if (!string.IsNullOrEmpty(root))
        {
            segments.Add(root);
            var remainder = fullPath[root.Length..];
            if (!string.IsNullOrEmpty(remainder))
            {
                segments.AddRange(remainder.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries));
            }
        }
        else
        {
            segments.AddRange(fullPath.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries));
        }

        return segments;
    }

    private static RepoTreeNode CompactNode(RepoTreeNode node)
    {
        if (!node.IsFolder)
        {
            return node;
        }

        for (var i = 0; i < node.Children.Count; i++)
        {
            node.Children[i] = CompactNode(node.Children[i]);
        }

        // 若该文件夹下仅有一个子项，且该子项也是文件夹，则合并路径标签
        while (node.Children.Count == 1 && node.Children[0].IsFolder)
        {
            var onlyChild = node.Children[0];
            node.Key = onlyChild.Key;
            node.Label = $"{node.Label}\\{onlyChild.Label}";
            node.FullPath = onlyChild.FullPath;
            node.Children.Clear();
            node.Children.AddRange(onlyChild.Children);
        }

        return node;
    }

    private static void SortTreeRecursive(
        List<RepoTreeNode> nodes,
        RepoSortField sortField,
        bool sortDescending)
    {
        foreach (var node in nodes)
        {
            if (node.IsFolder && node.Children.Count > 0)
            {
                SortTreeRecursive(node.Children, sortField, sortDescending);
            }
        }

        // 文件夹排在仓库之前；文件夹按自然名称排序，仓库按当前排序设置排序
        var folders = nodes.Where(n => n.IsFolder).ToList();
        var repos = nodes.Where(n => !n.IsFolder).ToList();

        folders.Sort((a, b) => NaturalStringComparer.Instance.Compare(a.Label, b.Label));

        if (sortField != RepoSortField.Manual)
        {
            repos = RepoSortService.ApplySort(
                repos,
                sortField,
                sortDescending,
                r => r.Label,
                r => r.FullPath);
        }

        nodes.Clear();
        nodes.AddRange(folders);
        nodes.AddRange(repos);
    }
}
