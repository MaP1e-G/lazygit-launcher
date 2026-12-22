namespace LazygitLauncher.Core.Models;

public sealed class AppConfig
{
    public int SchemaVersion { get; set; } = 4;
    public string Language { get; set; } = "zh-CN";
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.Light;
    public string AccentColorHex { get; set; } = "#2D8CF0";
    public LaunchWindowMode LaunchMode { get; set; } = LaunchWindowMode.AppendDedicated;
    public string DedicatedWindowName { get; set; } = "lazygit-launcher";
    public string LazygitCommand { get; set; } = "lazygit";
    public string TabTitleTemplate { get; set; } = "{name} - Lazygit";
    public CloseButtonBehavior CloseBehavior { get; set; } = CloseButtonBehavior.MinimizeToTray;
    public RepoDoubleClickBehavior DoubleClickBehavior { get; set; } = RepoDoubleClickBehavior.None;
    public RepoViewMode ViewMode { get; set; } = RepoViewMode.List;
    public RepoSortField SortField { get; set; } = RepoSortField.Manual;
    public bool SortDescending { get; set; }
    public bool SidebarCollapsed { get; set; }
    public double WindowWidth { get; set; } = 980;
    public double WindowHeight { get; set; } = 640;
    public int DefaultScanDepth { get; set; } = 2;
    public List<RepoEntry> Repositories { get; set; } = [];
}
