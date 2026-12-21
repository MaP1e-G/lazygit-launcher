namespace LazygitLauncher.Core.Services;

public static class PathNormalizer
{
    public static string Normalize(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return string.Empty;
        }

        var trimmed = rawPath.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return string.Empty;
        }

        try
        {
            var full = Path.GetFullPath(trimmed);
            var root = Path.GetPathRoot(full);
            if (!string.IsNullOrEmpty(root) &&
                string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            {
                return full;
            }

            return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return trimmed.TrimEnd('\\', '/');
        }
    }

    public static bool AreSamePath(string? a, string? b)
    {
        var na = Normalize(a);
        var nb = Normalize(b);
        return !string.IsNullOrEmpty(na) &&
               string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
    }

    public static string GetDefaultDisplayName(string directoryPath)
    {
        var normalized = Normalize(directoryPath);
        if (string.IsNullOrEmpty(normalized))
        {
            return "Repository";
        }

        var name = Path.GetFileName(normalized);
        return string.IsNullOrWhiteSpace(name) ? normalized : name;
    }

    public static bool IsGitRepositoryDirectory(string directoryPath)
    {
        var normalized = Normalize(directoryPath);
        if (string.IsNullOrEmpty(normalized) || !Directory.Exists(normalized))
        {
            return false;
        }

        var gitMarker = Path.Combine(normalized, ".git");
        return Directory.Exists(gitMarker) || File.Exists(gitMarker);
    }
}
