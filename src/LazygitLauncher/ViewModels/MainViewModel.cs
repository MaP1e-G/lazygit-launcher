using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using LazygitLauncher.Core.Models;
using LazygitLauncher.Core.Services;
using LazygitLauncher.Services;

namespace LazygitLauncher.ViewModels;

public enum NavSection
{
    Repos = 0,
    Import = 1,
    Settings = 2
}

public sealed class MainViewModel : ObservableObject
{
    private readonly ConfigStore _configStore;
    private readonly DispatcherTimer _toastTimer;
    private bool _suppressSave;

    private NavSection _activeSection = NavSection.Repos;
    private string _searchQuery = string.Empty;
    private bool _isSidebarCollapsed;
    private RepoViewMode _viewMode;
    private LaunchWindowMode _launchMode;
    private CloseButtonBehavior _closeBehavior;
    private string _accentColorHex = AccentPaletteGenerator.DefaultAccentHex;
    private string _customHexInput = AccentPaletteGenerator.DefaultAccentHex;
    private string _dedicatedWindowName = "lazygit-launcher";
    private string _lazygitCommand = "lazygit";
    private string _tabTitleTemplate = "{name} - Lazygit";
    private int _defaultScanDepth = 2;

    private string _scanRootPath = string.Empty;
    private bool _isScanning;
    private string _scanStatusText = "选择父目录后自动递归发现其中的 .git 仓库";

    private string _toastMessage = string.Empty;
    private bool _isToastVisible;
    private bool _isToastWarning;
    private double _cardItemWidth = 240;

    public MainViewModel(ConfigStore configStore)
    {
        _configStore = configStore;
        Config = _configStore.Load();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2800) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            IsToastVisible = false;
        };

        AccentPresets = new ObservableCollection<AccentPresetViewModel>(
            AccentPaletteGenerator.Presets.Select(p => new AccentPresetViewModel(p.Name, p.Hex)));

        Repositories = new ObservableCollection<RepoItemViewModel>();
        VisibleRepositories = new ObservableCollection<RepoItemViewModel>();
        ScanCandidates = new ObservableCollection<ScanCandidateViewModel>();

        LoadFromConfig();
    }

    public AppConfig Config { get; }
    public string ConfigFilePath => _configStore.ConfigFilePath;

    public ObservableCollection<RepoItemViewModel> Repositories { get; }
    public ObservableCollection<RepoItemViewModel> VisibleRepositories { get; }
    public ObservableCollection<ScanCandidateViewModel> ScanCandidates { get; }
    public ObservableCollection<AccentPresetViewModel> AccentPresets { get; }

    public event Action<int>? CheckedCountChanged;
    public event Action<bool>? SidebarCollapsedChanged;

    public NavSection ActiveSection
    {
        get => _activeSection;
        set
        {
            if (SetProperty(ref _activeSection, value))
            {
                OnPropertyChanged(nameof(IsReposSection));
                OnPropertyChanged(nameof(IsImportSection));
                OnPropertyChanged(nameof(IsSettingsSection));
            }
        }
    }

    public bool IsReposSection
    {
        get => _activeSection == NavSection.Repos;
        set { if (value) ActiveSection = NavSection.Repos; }
    }

    public bool IsImportSection
    {
        get => _activeSection == NavSection.Import;
        set { if (value) ActiveSection = NavSection.Import; }
    }

    public bool IsSettingsSection
    {
        get => _activeSection == NavSection.Settings;
        set { if (value) ActiveSection = NavSection.Settings; }
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                RebuildVisibleList();
                OnPropertyChanged(nameof(HasSearchQuery));
            }
        }
    }

    public bool HasSearchQuery => !string.IsNullOrWhiteSpace(_searchQuery);

    public bool IsSidebarCollapsed
    {
        get => _isSidebarCollapsed;
        set
        {
            if (SetProperty(ref _isSidebarCollapsed, value))
            {
                Config.SidebarCollapsed = value;
                SaveConfigSafe();
                SidebarCollapsedChanged?.Invoke(value);
                OnPropertyChanged(nameof(SidebarToggleTooltip));
            }
        }
    }

    public string SidebarToggleTooltip => _isSidebarCollapsed ? "展开侧边导航栏" : "收起侧边导航栏";

    public RepoViewMode ViewMode
    {
        get => _viewMode;
        set
        {
            if (SetProperty(ref _viewMode, value))
            {
                Config.ViewMode = value;
                SaveConfigSafe();
                OnPropertyChanged(nameof(IsListView));
                OnPropertyChanged(nameof(IsCardsView));
                OnPropertyChanged(nameof(ShowListView));
                OnPropertyChanged(nameof(ShowCardsView));
            }
        }
    }

    public bool IsListView
    {
        get => _viewMode == RepoViewMode.List;
        set { if (value) ViewMode = RepoViewMode.List; }
    }

    public bool IsCardsView
    {
        get => _viewMode == RepoViewMode.Cards;
        set { if (value) ViewMode = RepoViewMode.Cards; }
    }

    public bool ShowListView => IsListView && HasVisibleRepositories;
    public bool ShowCardsView => IsCardsView && HasVisibleRepositories;

    public LaunchWindowMode LaunchMode
    {
        get => _launchMode;
        set
        {
            if (SetProperty(ref _launchMode, value))
            {
                Config.LaunchMode = value;
                SaveConfigSafe();
                OnPropertyChanged(nameof(IsAppendDedicatedMode));
                OnPropertyChanged(nameof(IsNewWindowMode));
                OnPropertyChanged(nameof(IsActiveWindowMode));
                OnPropertyChanged(nameof(LaunchModeSummary));
            }
        }
    }

    public bool IsAppendDedicatedMode
    {
        get => _launchMode == LaunchWindowMode.AppendDedicated;
        set { if (value) LaunchMode = LaunchWindowMode.AppendDedicated; }
    }

    public bool IsNewWindowMode
    {
        get => _launchMode == LaunchWindowMode.NewWindow;
        set { if (value) LaunchMode = LaunchWindowMode.NewWindow; }
    }

    public bool IsActiveWindowMode
    {
        get => _launchMode == LaunchWindowMode.ActiveWindow;
        set { if (value) LaunchMode = LaunchWindowMode.ActiveWindow; }
    }

    public string LaunchModeSummary => _launchMode switch
    {
        LaunchWindowMode.NewWindow => "新开窗口",
        LaunchWindowMode.ActiveWindow => "当前窗口",
        _ => "追加专属"
    };

    public CloseButtonBehavior CloseBehavior
    {
        get => _closeBehavior;
        set
        {
            if (SetProperty(ref _closeBehavior, value))
            {
                Config.CloseBehavior = value;
                SaveConfigSafe();
                OnPropertyChanged(nameof(IsCloseMinimizeToTray));
                OnPropertyChanged(nameof(IsCloseExit));
                OnPropertyChanged(nameof(CloseBehaviorLabel));
                OnPropertyChanged(nameof(CloseButtonTooltip));
            }
        }
    }

    public bool IsCloseMinimizeToTray
    {
        get => _closeBehavior == CloseButtonBehavior.MinimizeToTray;
        set { if (value) CloseBehavior = CloseButtonBehavior.MinimizeToTray; }
    }

    public bool IsCloseExit
    {
        get => _closeBehavior == CloseButtonBehavior.Exit;
        set { if (value) CloseBehavior = CloseButtonBehavior.Exit; }
    }

    public string CloseBehaviorLabel => _closeBehavior == CloseButtonBehavior.MinimizeToTray ? "缩入托盘" : "直接退出";
    public string CloseButtonTooltip => _closeBehavior == CloseButtonBehavior.MinimizeToTray
        ? "关闭（当前配置：最小化缩入托盘）"
        : "关闭（当前配置：直接退出）";

    public string AccentColorHex
    {
        get => _accentColorHex;
        private set => SetProperty(ref _accentColorHex, value);
    }

    public string CustomHexInput
    {
        get => _customHexInput;
        set => SetProperty(ref _customHexInput, value);
    }

    public string DedicatedWindowName
    {
        get => _dedicatedWindowName;
        set
        {
            if (SetProperty(ref _dedicatedWindowName, value))
            {
                Config.DedicatedWindowName = TerminalCommandBuilder.SanitizeWindowName(value);
                SaveConfigSafe();
            }
        }
    }

    public string LazygitCommand
    {
        get => _lazygitCommand;
        set
        {
            if (SetProperty(ref _lazygitCommand, value))
            {
                Config.LazygitCommand = string.IsNullOrWhiteSpace(value) ? "lazygit" : value.Trim();
                SaveConfigSafe();
            }
        }
    }

    public string TabTitleTemplate
    {
        get => _tabTitleTemplate;
        set
        {
            if (SetProperty(ref _tabTitleTemplate, value))
            {
                Config.TabTitleTemplate = string.IsNullOrWhiteSpace(value) ? "{name} - Lazygit" : value;
                SaveConfigSafe();
            }
        }
    }

    public int DefaultScanDepth
    {
        get => _defaultScanDepth;
        set
        {
            var clamped = Math.Clamp(value, 1, 5);
            if (SetProperty(ref _defaultScanDepth, clamped))
            {
                Config.DefaultScanDepth = clamped;
                SaveConfigSafe();
                OnPropertyChanged(nameof(IsScanDepth1));
                OnPropertyChanged(nameof(IsScanDepth2));
                OnPropertyChanged(nameof(IsScanDepth3));
                OnPropertyChanged(nameof(IsScanDepth4));
            }
        }
    }

    public bool IsScanDepth1 { get => _defaultScanDepth == 1; set { if (value) DefaultScanDepth = 1; } }
    public bool IsScanDepth2 { get => _defaultScanDepth == 2; set { if (value) DefaultScanDepth = 2; } }
    public bool IsScanDepth3 { get => _defaultScanDepth == 3; set { if (value) DefaultScanDepth = 3; } }
    public bool IsScanDepth4 { get => _defaultScanDepth == 4; set { if (value) DefaultScanDepth = 4; } }

    public string ScanRootPath
    {
        get => _scanRootPath;
        set => SetProperty(ref _scanRootPath, value);
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set => SetProperty(ref _isScanning, value);
    }

    public string ScanStatusText
    {
        get => _scanStatusText;
        private set => SetProperty(ref _scanStatusText, value);
    }

    public string ToastMessage
    {
        get => _toastMessage;
        private set => SetProperty(ref _toastMessage, value);
    }

    public bool IsToastVisible
    {
        get => _isToastVisible;
        private set => SetProperty(ref _isToastVisible, value);
    }

    public bool IsToastWarning
    {
        get => _isToastWarning;
        private set => SetProperty(ref _isToastWarning, value);
    }

    public double CardItemWidth
    {
        get => _cardItemWidth;
        set => SetProperty(ref _cardItemWidth, value);
    }

    // 汇总状态属性
    public int TotalCount => Repositories.Count;
    public int VisibleCount => VisibleRepositories.Count;
    public int CheckedCount => Repositories.Count(r => r.IsChecked);
    public int HiddenCheckedCount => Repositories.Count(r => r.IsChecked && !VisibleRepositories.Contains(r));
    public int HighlightedVisibleCount => VisibleRepositories.Count(r => r.IsHighlighted);
    public bool HasHighlightedVisible => HighlightedVisibleCount > 0;
    public bool HasRepositories => Repositories.Count > 0;
    public bool HasVisibleRepositories => VisibleRepositories.Count > 0;
    public bool CanLaunch => CheckedCount > 0;
    public string LaunchButtonText => $"启动 ({CheckedCount})";
    public string InvertButtonText => HasHighlightedVisible ? $"选取反白 ({HighlightedVisibleCount})" : "选取反白";
    public string CheckedSummaryText => $"{CheckedCount} / {TotalCount}";
    public string HighlightBannerText => $"已拖选高亮 {HighlightedVisibleCount} 项 — 此时点击「选取反白」将仅翻转这 {HighlightedVisibleCount} 项";
    public string ListHintText => HasSearchQuery
        ? $"筛选结果 {VisibleCount} / {TotalCount} 项" + (HiddenCheckedCount > 0 ? $"（另有 {HiddenCheckedCount} 个已勾选项被筛选隐藏，启动时仍会一并打开）" : "")
        : $"按住鼠标左键拖拉/框选项目可局部反白，未拖选则反白全部可见项 · 共 {TotalCount} 项";

    private void LoadFromConfig()
    {
        _suppressSave = true;
        try
        {
            _isSidebarCollapsed = Config.SidebarCollapsed;
            _viewMode = Config.ViewMode;
            _launchMode = Config.LaunchMode;
            _closeBehavior = Config.CloseBehavior;
            _dedicatedWindowName = Config.DedicatedWindowName;
            _lazygitCommand = Config.LazygitCommand;
            _tabTitleTemplate = Config.TabTitleTemplate;
            _defaultScanDepth = Config.DefaultScanDepth;

            Repositories.Clear();
            foreach (var entry in Config.Repositories)
            {
                Repositories.Add(new RepoItemViewModel(entry, OnItemCheckedChanged));
            }

            ApplyAccentColor(Config.AccentColorHex, persist: false);
            RebuildVisibleList();
            NotifyCounts();
        }
        finally
        {
            _suppressSave = false;
        }
    }

    public void ApplyAccentColor(string? hex, bool persist = true)
    {
        if (!AccentPaletteGenerator.TryNormalizeHex(hex, out var normalized))
        {
            ShowToast("请输入有效的 6 位十六进制颜色，例如 #2D8CF0", isWarning: true);
            CustomHexInput = AccentColorHex;
            return;
        }

        ThemeAccentService.Apply(normalized);
        AccentColorHex = normalized;
        CustomHexInput = normalized;
        Config.AccentColorHex = normalized;

        foreach (var preset in AccentPresets)
        {
            preset.IsSelected = string.Equals(preset.Hex, normalized, StringComparison.OrdinalIgnoreCase);
        }

        if (persist)
        {
            SaveConfigSafe();
        }
    }

    public void ToggleSidebar() => IsSidebarCollapsed = !IsSidebarCollapsed;

    public void RefreshAllPaths()
    {
        foreach (var item in Repositories)
        {
            item.RefreshPathExists();
        }
    }

    public bool TryAddRepository(string name, string rawPath, bool checkNewItem = true)
    {
        var normPath = PathNormalizer.Normalize(rawPath);
        if (string.IsNullOrEmpty(normPath))
        {
            ShowToast("路径不能为空", isWarning: true);
            return false;
        }

        if (Repositories.Any(r => PathNormalizer.AreSamePath(r.Path, normPath)))
        {
            ShowToast($"仓库路径已存在：{normPath}", isWarning: true);
            return false;
        }

        var displayName = string.IsNullOrWhiteSpace(name)
            ? PathNormalizer.GetDefaultDisplayName(normPath)
            : name.Trim();

        var entry = new RepoEntry
        {
            Name = displayName,
            Path = normPath,
            IsChecked = checkNewItem
        };

        Config.Repositories.Add(entry);
        Repositories.Add(new RepoItemViewModel(entry, OnItemCheckedChanged));
        RebuildVisibleList();
        NotifyCounts();
        SaveConfigSafe();
        ShowToast($"已添加仓库「{displayName}」");
        return true;
    }

    public bool TryUpdateRepository(RepoItemViewModel item, string newName, string rawPath)
    {
        var normPath = PathNormalizer.Normalize(rawPath);
        if (string.IsNullOrEmpty(normPath))
        {
            ShowToast("路径不能为空", isWarning: true);
            return false;
        }

        if (Repositories.Any(r => r.Id != item.Id && PathNormalizer.AreSamePath(r.Path, normPath)))
        {
            ShowToast($"另一个仓库已使用该路径：{normPath}", isWarning: true);
            return false;
        }

        item.Name = string.IsNullOrWhiteSpace(newName)
            ? PathNormalizer.GetDefaultDisplayName(normPath)
            : newName.Trim();
        item.Path = normPath;

        RebuildVisibleList();
        SaveConfigSafe();
        ShowToast($"已更新仓库「{item.Name}」");
        return true;
    }

    public void DeleteRepository(RepoItemViewModel item)
    {
        var idx = Repositories.IndexOf(item);
        if (idx < 0) return;

        Repositories.RemoveAt(idx);
        Config.Repositories.Remove(item.Model);
        RebuildVisibleList();
        NotifyCounts();
        SaveConfigSafe();
        ShowToast($"已移除「{item.Name}」");
    }

    public void MoveRepository(RepoItemViewModel item, int delta)
    {
        var index = Repositories.IndexOf(item);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= Repositories.Count)
        {
            return;
        }

        Repositories.Move(index, target);
        var model = Config.Repositories[index];
        Config.Repositories.RemoveAt(index);
        Config.Repositories.Insert(target, model);

        RebuildVisibleList();
        SaveConfigSafe();
    }

    public void AddDroppedPaths(IEnumerable<string> droppedPaths)
    {
        var added = 0;
        var skippedDuplicate = 0;
        var skippedInvalid = 0;

        foreach (var raw in droppedPaths)
        {
            if (string.IsNullOrWhiteSpace(raw) || !Directory.Exists(raw))
            {
                skippedInvalid++;
                continue;
            }

            var norm = PathNormalizer.Normalize(raw);
            if (Repositories.Any(r => PathNormalizer.AreSamePath(r.Path, norm)))
            {
                skippedDuplicate++;
                continue;
            }

            var entry = new RepoEntry
            {
                Name = PathNormalizer.GetDefaultDisplayName(norm),
                Path = norm,
                IsChecked = true
            };
            Config.Repositories.Add(entry);
            Repositories.Add(new RepoItemViewModel(entry, OnItemCheckedChanged));
            added++;
        }

        if (added > 0)
        {
            RebuildVisibleList();
            NotifyCounts();
            SaveConfigSafe();
            ActiveSection = NavSection.Repos;
        }

        if (added > 0)
        {
            var extra = skippedDuplicate > 0 ? $"（跳过 {skippedDuplicate} 个重复）" : string.Empty;
            ShowToast($"已拖入并添加 {added} 个仓库{extra}");
        }
        else if (skippedDuplicate > 0)
        {
            ShowToast($"拖入的 {skippedDuplicate} 个文件夹均已在列表中", isWarning: true);
        }
        else if (skippedInvalid > 0)
        {
            ShowToast("请拖入本地文件夹（不支持单个文件）", isWarning: true);
        }
    }

    public void SelectAllVisible()
    {
        var models = VisibleRepositories.Select(v => v.Model).ToList();
        SelectionService.SelectAll(models);
        SyncCheckStatesFromModels();
        ShowToast($"已勾选当前可见全部 {VisibleRepositories.Count} 个仓库");
    }

    public void DeselectAllVisible()
    {
        var models = VisibleRepositories.Select(v => v.Model).ToList();
        SelectionService.DeselectAll(models);
        SyncCheckStatesFromModels();
        ShowToast($"已取消勾选当前可见 {VisibleRepositories.Count} 个仓库");
    }

    public void InvertVisibleSelection()
    {
        var models = VisibleRepositories.Select(v => v.Model).ToList();
        var highlightedIds = VisibleRepositories
            .Where(v => v.IsHighlighted)
            .Select(v => v.Id)
            .ToHashSet();

        var result = SelectionService.Invert(models, highlightedIds);
        SyncCheckStatesFromModels();

        if (result.AffectedCount == 0)
        {
            ShowToast("当前没有可反白的仓库", isWarning: true);
        }
        else if (result.UsedHighlightedSubset)
        {
            ShowToast($"已对拖选高亮的 {result.AffectedCount} 项执行反白");
        }
        else
        {
            ShowToast($"未拖选特定项目，已对全部可见 {result.AffectedCount} 项执行反白");
        }
    }

    public void SetHighlightedIds(IReadOnlySet<string> ids)
    {
        foreach (var item in Repositories)
        {
            item.IsHighlighted = ids.Contains(item.Id);
        }

        NotifyHighlightProperties();
    }

    public void ClearHighlights()
    {
        var changed = false;
        foreach (var item in Repositories)
        {
            if (item.IsHighlighted)
            {
                item.IsHighlighted = false;
                changed = true;
            }
        }

        if (changed)
        {
            NotifyHighlightProperties();
        }
    }

    public void NotifyHighlightProperties()
    {
        OnPropertyChanged(nameof(HighlightedVisibleCount));
        OnPropertyChanged(nameof(HasHighlightedVisible));
        OnPropertyChanged(nameof(InvertButtonText));
        OnPropertyChanged(nameof(HighlightBannerText));
    }

    public async Task ScanDirectoryAsync(string rootPath)
    {
        var norm = PathNormalizer.Normalize(rootPath);
        if (string.IsNullOrEmpty(norm) || !Directory.Exists(norm))
        {
            ShowToast("请选择有效的本地父目录", isWarning: true);
            return;
        }

        ScanRootPath = norm;
        IsScanning = true;
        ScanStatusText = $"正在扫描 {norm}（深度 {DefaultScanDepth} 层）…";
        ScanCandidates.Clear();

        try
        {
            var existingPaths = Repositories.Select(r => r.Path).ToList();
            var depth = DefaultScanDepth;
            var found = await Task.Run(() => RepoScannerService.Scan(norm, depth, existingPaths));

            foreach (var repo in found)
            {
                ScanCandidates.Add(new ScanCandidateViewModel(repo.Name, repo.Path, repo.AlreadyExists));
            }

            var newCount = found.Count(f => !f.AlreadyExists);
            ScanStatusText = found.Count == 0
                ? $"未在 {norm}（{depth} 层内）发现 .git 仓库"
                : $"共发现 {found.Count} 个 Git 仓库，其中 {newCount} 个为新仓库（已自动排除重复项）";
        }
        catch (Exception ex)
        {
            ScanStatusText = $"扫描失败：{ex.Message}";
            ShowToast($"扫描目录失败：{ex.Message}", isWarning: true);
        }
        finally
        {
            IsScanning = false;
        }
    }

    public void ImportSelectedScanCandidates()
    {
        var picks = ScanCandidates.Where(c => !c.AlreadyExists && c.IsSelected).ToList();
        if (picks.Count == 0)
        {
            ShowToast("请先勾选至少 1 个新发现的仓库", isWarning: true);
            return;
        }

        var added = 0;
        foreach (var pick in picks)
        {
            if (Repositories.Any(r => PathNormalizer.AreSamePath(r.Path, pick.Path)))
            {
                continue;
            }

            var entry = new RepoEntry
            {
                Name = pick.Name,
                Path = pick.Path,
                IsChecked = false
            };
            Config.Repositories.Add(entry);
            Repositories.Add(new RepoItemViewModel(entry, OnItemCheckedChanged));
            added++;
        }

        if (added > 0)
        {
            RebuildVisibleList();
            NotifyCounts();
            SaveConfigSafe();
            ShowToast($"已批量导入 {added} 个 Git 仓库");
            // 刷新扫描列表中的“已存在”标记
            var updated = ScanCandidates
                .Select(c => new ScanCandidateViewModel(
                    c.Name,
                    c.Path,
                    Repositories.Any(r => PathNormalizer.AreSamePath(r.Path, c.Path))))
                .ToList();
            ScanCandidates.Clear();
            foreach (var u in updated) ScanCandidates.Add(u);
            ActiveSection = NavSection.Repos;
        }
    }

    public void LaunchCheckedRepos()
    {
        RefreshAllPaths();
        var checkedModels = Repositories.Where(r => r.IsChecked).Select(r => r.Model).ToList();
        var result = TerminalLauncherService.Launch(checkedModels, Config);

        if (!result.Succeeded)
        {
            ShowToast(result.ErrorMessage ?? "启动失败", isWarning: true);
            return;
        }

        var missingTip = result.MissingRepos.Count > 0
            ? $"（已跳过 {result.MissingRepos.Count} 个失效路径）"
            : string.Empty;
        var modeDesc = LaunchMode switch
        {
            LaunchWindowMode.NewWindow => "新终端窗口",
            LaunchWindowMode.ActiveWindow => "当前活跃窗口",
            _ => $"专属窗口 {Config.DedicatedWindowName}"
        };

        ShowToast($"已在{modeDesc}拉起 {result.LaunchedCount} 个 Lazygit 标签页{missingTip}");
    }

    public void OpenRepoFolderInExplorer(RepoItemViewModel item)
    {
        if (!Directory.Exists(item.Path))
        {
            item.RefreshPathExists();
            ShowToast($"目录不存在：{item.Path}", isWarning: true);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{item.Path}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowToast($"无法打开资源管理器：{ex.Message}", isWarning: true);
        }
    }

    public void OpenConfigFolder()
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigFilePath) ?? AppContext.BaseDirectory;
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = File.Exists(ConfigFilePath) ? $"/select,\"{ConfigFilePath}\"" : $"\"{dir}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowToast($"无法打开配置目录：{ex.Message}", isWarning: true);
        }
    }

    public void PersistWindowBounds(double width, double height)
    {
        Config.WindowWidth = Math.Clamp(width, 720, 3840);
        Config.WindowHeight = Math.Clamp(height, 480, 2160);
        SaveConfigSafe();
    }

    public void ShowToast(string message, bool isWarning = false)
    {
        ToastMessage = message;
        IsToastWarning = isWarning;
        IsToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void OnItemCheckedChanged(RepoItemViewModel _)
    {
        NotifyCounts();
        SaveConfigSafe();
    }

    private void SyncCheckStatesFromModels()
    {
        foreach (var vm in Repositories)
        {
            vm.SetCheckedSilent(vm.Model.IsChecked);
        }

        NotifyCounts();
        SaveConfigSafe();
    }

    private void RebuildVisibleList()
    {
        var matchedIds = SelectionService
            .Filter(Config.Repositories, _searchQuery)
            .Select(r => r.Id)
            .ToHashSet();

        VisibleRepositories.Clear();
        foreach (var item in Repositories)
        {
            if (matchedIds.Contains(item.Id))
            {
                VisibleRepositories.Add(item);
            }
        }

        NotifyCounts();
        NotifyHighlightProperties();
    }

    private void NotifyCounts()
    {
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(CheckedCount));
        OnPropertyChanged(nameof(HiddenCheckedCount));
        OnPropertyChanged(nameof(HasRepositories));
        OnPropertyChanged(nameof(HasVisibleRepositories));
        OnPropertyChanged(nameof(ShowListView));
        OnPropertyChanged(nameof(ShowCardsView));
        OnPropertyChanged(nameof(CanLaunch));
        OnPropertyChanged(nameof(LaunchButtonText));
        OnPropertyChanged(nameof(CheckedSummaryText));
        OnPropertyChanged(nameof(ListHintText));
        CheckedCountChanged?.Invoke(CheckedCount);
    }

    private void SaveConfigSafe()
    {
        if (_suppressSave) return;
        try
        {
            _configStore.Save(Config);
        }
        catch (Exception ex)
        {
            ShowToast($"保存配置失败：{ex.Message}", isWarning: true);
        }
    }
}
