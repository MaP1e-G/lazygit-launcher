namespace LazygitLauncher.Core.Models;

public sealed class RepoEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool IsChecked { get; set; }
}
