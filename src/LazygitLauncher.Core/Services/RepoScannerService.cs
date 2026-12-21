namespace LazygitLauncher.Core.Services;

public sealed record DiscoveredRepo(string Name, string Path, bool AlreadyExists);

public static class RepoScannerService
{
    private static readonly HashSet<string> IgnoredDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        ".vs",
        ".vscode",
        ".idea",
        "node_modules",
        "bin",
        "obj",
        "packages",
        "dist",
        "build",
        "out",
        "target",
        ".venv",
        "venv",
        "__pycache__",
        "$RECYCLE.BIN",
        "System Volume Information"
    };

    public static List<DiscoveredRepo> Scan(
        string rootDirectory,
        int maxDepth,
        IEnumerable<string> existingPaths,
        CancellationToken cancellationToken = default)
    {
        var normalizedRoot = PathNormalizer.Normalize(rootDirectory);
        if (string.IsNullOrEmpty(normalizedRoot) || !Directory.Exists(normalizedRoot))
        {
            return [];
        }

        var clampedDepth = Math.Clamp(maxDepth, 1, 5);
        var existingSet = new HashSet<string>(
            existingPaths.Select(PathNormalizer.Normalize).Where(p => !string.IsNullOrEmpty(p)),
            StringComparer.OrdinalIgnoreCase);

        var discovered = new List<DiscoveredRepo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Walk(string currentDir, int depth)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (PathNormalizer.IsGitRepositoryDirectory(currentDir))
            {
                var norm = PathNormalizer.Normalize(currentDir);
                if (seen.Add(norm))
                {
                    discovered.Add(new DiscoveredRepo(
                        PathNormalizer.GetDefaultDisplayName(norm),
                        norm,
                        existingSet.Contains(norm)));
                }

                // 找到 Git 仓库根后停止继续下钻该仓库内部，显著加速大目录扫描
                return;
            }

            if (depth >= clampedDepth)
            {
                return;
            }

            IEnumerable<string> subDirs;
            try
            {
                subDirs = Directory.EnumerateDirectories(currentDir);
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
            catch (IOException)
            {
                return;
            }

            foreach (var subDir in subDirs)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var folderName = Path.GetFileName(subDir);
                if (string.IsNullOrEmpty(folderName) || IgnoredDirectoryNames.Contains(folderName))
                {
                    continue;
                }

                // 跳过符号链接/重解析点避免循环遍历
                try
                {
                    var attrs = File.GetAttributes(subDir);
                    if ((attrs & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                }
                catch
                {
                    continue;
                }

                Walk(subDir, depth + 1);
            }
        }

        Walk(normalizedRoot, 0);

        return discovered
            .OrderBy(d => d.AlreadyExists)
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
