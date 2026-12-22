namespace LazygitLauncher.Core.Models;

public enum LaunchWindowMode
{
    AppendDedicated = 0,
    NewWindow = 1,
    ActiveWindow = 2
}

public enum CloseButtonBehavior
{
    MinimizeToTray = 0,
    Exit = 1
}

public enum RepoViewMode
{
    List = 0,
    Cards = 1,
    Tree = 2
}

public enum RepoSortField
{
    Manual = 0,
    Name = 1,
    Path = 2
}

public enum AppThemeMode
{
    Light = 0,
    Dark = 1,
    System = 2
}

public enum RepoDoubleClickBehavior
{
    None = 0,
    LaunchRepo = 1
}
