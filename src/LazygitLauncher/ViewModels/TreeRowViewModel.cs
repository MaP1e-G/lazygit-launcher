using System.Windows;

namespace LazygitLauncher.ViewModels;

/// <summary>
/// 树状视图的扁平化展示行（既可表示文件夹分组节点，也可表示具体的仓库叶子节点）。
/// 扁平化结构让跨文件夹的鼠标拖选高亮与「选取反白」如同列表一样丝滑稳定。
/// </summary>
public sealed class TreeRowViewModel : ObservableObject
{
    private readonly Action<TreeRowViewModel, bool>? _onFolderCheckToggled;
    private bool _isExpanded;
    private bool? _folderCheckState;
    private string _folderSummary = string.Empty;

    public TreeRowViewModel(
        string key,
        string label,
        string fullPath,
        int depth,
        bool isExpanded,
        IReadOnlyList<RepoItemViewModel> descendantRepos,
        Action<TreeRowViewModel, bool> onFolderCheckToggled)
    {
        IsFolder = true;
        Key = key;
        Label = label;
        FullPath = fullPath;
        Depth = depth;
        _isExpanded = isExpanded;
        DescendantRepos = descendantRepos;
        _onFolderCheckToggled = onFolderCheckToggled;
        RefreshFolderCheckState();
    }

    public TreeRowViewModel(RepoItemViewModel repo, int depth)
    {
        IsFolder = false;
        Key = "repo:" + repo.Id;
        Label = repo.Name;
        FullPath = repo.Path;
        Depth = depth;
        Repo = repo;
        DescendantRepos = [repo];
    }

    public bool IsFolder { get; }
    public bool IsRepo => !IsFolder;
    public string Key { get; }
    public string Label { get; }
    public string FullPath { get; }
    public int Depth { get; }
    public Thickness IndentMargin => new(Depth * 22, 0, 0, 0);

    public RepoItemViewModel? Repo { get; }
    public IReadOnlyList<RepoItemViewModel> DescendantRepos { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public bool? FolderCheckState
    {
        get => _folderCheckState;
        set
        {
            if (!IsFolder) return;
            // 三态勾选框点击逻辑：原本全选 -> 改为全不选；原本未选或半选 -> 改为全选
            var targetChecked = _folderCheckState != true;
            _onFolderCheckToggled?.Invoke(this, targetChecked);
        }
    }

    public string FolderSummary
    {
        get => _folderSummary;
        private set => SetProperty(ref _folderSummary, value);
    }

    public void RefreshFolderCheckState()
    {
        if (!IsFolder) return;
        var total = DescendantRepos.Count;
        var checkedCount = DescendantRepos.Count(r => r.IsChecked);

        bool? nextState = checkedCount == 0
            ? false
            : checkedCount == total
                ? true
                : null;

        SetProperty(ref _folderCheckState, nextState, nameof(FolderCheckState));
        FolderSummary = $"{checkedCount} / {total}";
    }
}
