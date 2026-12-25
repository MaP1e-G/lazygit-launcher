using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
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
    private readonly DispatcherTimer _saveDebounceTimer;
    private readonly HashSet<string> _collapsedFolderKeys = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressSave;
    private bool _hasPendingSave;
    private bool _listViewDirty = true;
    private bool _cardsViewDirty = true;
    private bool _treeViewDirty = true;
    private List<RepoItemViewModel> _orderedVisible = [];
    private HashSet<string> _visibleIdSet = new(StringComparer.Ordinal);

    private NavSection _activeSection = NavSection.Repos;
    private string _language = LocalizationService.ZhCn;
    private AppThemeMode _themeMode = AppThemeMode.Light;
    private bool _isEffectiveDarkTheme;
    private string _searchQuery = string.Empty;
    private bool _isSidebarCollapsed;
    private RepoViewMode _viewMode;
    private RepoSortField _sortField;
    private bool _sortDescending;
    private LaunchWindowMode _launchMode;
    private CloseButtonBehavior _closeBehavior;
    private RepoDoubleClickBehavior _doubleClickBehavior;
    private string _accentColorHex = AccentPaletteGenerator.DefaultAccentHex;
    private string _customHexInput = AccentPaletteGenerator.DefaultAccentHex;
    private string _dedicatedWindowName = "lazygit-launcher";
    private string _lazygitCommand = "lazygit";
    private string _tabTitleTemplate = "{name} - Lazygit";
    private int _defaultScanDepth = 2;

    private string _scanRootPath = string.Empty;
    private bool _isScanning;
    private bool _hasScanResult;
    private string _scanStatusText = string.Empty;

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

        _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _saveDebounceTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            FlushPendingSaveAsync();
        };

        AccentPresets = new ObservableCollection<AccentPresetViewModel>(
            AccentPaletteGenerator.Presets.Select(p => new AccentPresetViewModel(p.Name, p.Hex)));

        DoubleClickOptions = new ObservableCollection<DoubleClickOptionViewModel>
        {
            new(RepoDoubleClickBehavior.None, string.Empty),
            new(RepoDoubleClickBehavior.LaunchRepo, string.Empty)
        };

        Repositories = new ObservableCollection<RepoItemViewModel>();
        ListRows = new ObservableCollection<RepoItemSlot>();
        CardRows = new ObservableCollection<RepoItemSlot>();
        VisibleTreeRows = new ObservableCollection<TreeRowViewModel>();
        ScanCandidates = new ObservableCollection<ScanCandidateViewModel>();

        LoadFromConfig();
    }

    public AppConfig Config { get; }
    public string ConfigFilePath => _configStore.ConfigFilePath;

    public ObservableCollection<RepoItemViewModel> Repositories { get; }
    public IReadOnlyList<RepoItemViewModel> VisibleRepositories => _orderedVisible;
    public ObservableCollection<RepoItemSlot> ListRows { get; }
    public ObservableCollection<RepoItemSlot> CardRows { get; }
    public ObservableCollection<TreeRowViewModel> VisibleTreeRows { get; }
    public ObservableCollection<ScanCandidateViewModel> ScanCandidates { get; }
    public ObservableCollection<AccentPresetViewModel> AccentPresets { get; }
    public ObservableCollection<DoubleClickOptionViewModel> DoubleClickOptions { get; }

    public event Action<int>? CheckedCountChanged;
    public event Action<bool>? SidebarCollapsedChanged;

    // ==================== 语言 i18n ====================
    public string Language
    {
        get => _language;
        set => SetLanguage(value, persist: true);
    }

    public bool IsZhCn
    {
        get => _language == LocalizationService.ZhCn;
        set { if (value) SetLanguage(LocalizationService.ZhCn, persist: true); }
    }

    public bool IsEnUs
    {
        get => _language == LocalizationService.EnUs;
        set { if (value) SetLanguage(LocalizationService.EnUs, persist: true); }
    }

    // ==================== 浅色 / 深色 / 跟随系统 主题 ====================
    public AppThemeMode ThemeMode
    {
        get => _themeMode;
        set => SetThemeMode(value, persist: true);
    }

    public bool IsLightTheme
    {
        get => _themeMode == AppThemeMode.Light;
        set { if (value) SetThemeMode(AppThemeMode.Light, persist: true); }
    }

    public bool IsDarkTheme
    {
        get => _themeMode == AppThemeMode.Dark;
        set { if (value) SetThemeMode(AppThemeMode.Dark, persist: true); }
    }

    public bool IsSystemTheme
    {
        get => _themeMode == AppThemeMode.System;
        set { if (value) SetThemeMode(AppThemeMode.System, persist: true); }
    }

    public bool IsEffectiveDarkTheme
    {
        get => _isEffectiveDarkTheme;
        private set
        {
            if (SetProperty(ref _isEffectiveDarkTheme, value))
            {
                OnPropertyChanged(nameof(QuickThemeToggleTooltip));
            }
        }
    }

    public string QuickThemeToggleTooltip => _isEffectiveDarkTheme
        ? LocalizationService.Get("Str_QuickThemeToLightTip", "Switch to Light mode")
        : LocalizationService.Get("Str_QuickThemeToDarkTip", "Switch to Dark mode");

    // ==================== 导航分区 ====================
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

    // ==================== 筛选与侧边栏 ====================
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

    public string SidebarToggleTooltip => _isSidebarCollapsed
        ? LocalizationService.Get("Str_SidebarExpandTip", "Expand sidebar")
        : LocalizationService.Get("Str_SidebarCollapseTip", "Collapse sidebar");

    // ==================== 视图模式（列表 / 卡片 / 树状） ====================
    public RepoViewMode ViewMode
    {
        get => _viewMode;
        set
        {
            if (SetProperty(ref _viewMode, value))
            {
                Config.ViewMode = value;
                SyncActiveViewCollection();
                SaveConfigSafe();
                OnPropertyChanged(nameof(IsListView));
                OnPropertyChanged(nameof(IsCardsView));
                OnPropertyChanged(nameof(IsTreeView));
                OnPropertyChanged(nameof(ShowListView));
                OnPropertyChanged(nameof(ShowCardsView));
                OnPropertyChanged(nameof(ShowTreeView));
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

    public bool IsTreeView
    {
        get => _viewMode == RepoViewMode.Tree;
        set { if (value) ViewMode = RepoViewMode.Tree; }
    }

    public bool ShowListView => IsListView && HasVisibleRepositories;
    public bool ShowCardsView => IsCardsView && HasVisibleRepositories;
    public bool ShowTreeView => IsTreeView && HasVisibleRepositories;

    // ==================== 列表表头排序 ====================
    public RepoSortField SortField
    {
        get => _sortField;
        private set
        {
            if (SetProperty(ref _sortField, value))
            {
                NotifySortProperties();
            }
        }
    }

    public bool SortDescending
    {
        get => _sortDescending;
        private set
        {
            if (SetProperty(ref _sortDescending, value))
            {
                NotifySortProperties();
            }
        }
    }

    public bool IsSortedByName => _sortField == RepoSortField.Name;
    public bool IsSortedByPath => _sortField == RepoSortField.Path;
    public string NameSortGlyph => _sortField == RepoSortField.Name ? (_sortDescending ? "▼" : "▲") : "⇅";
    public string PathSortGlyph => _sortField == RepoSortField.Path ? (_sortDescending ? "▼" : "▲") : "⇅";

    // ==================== 启动策略与关闭行为 ====================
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

    public string CloseBehaviorLabel => _closeBehavior == CloseButtonBehavior.MinimizeToTray
        ? LocalizationService.Get("Str_CloseToTrayShort", "Tray")
        : LocalizationService.Get("Str_CloseExitShort", "Exit");

    public string CloseButtonTooltip => _closeBehavior == CloseButtonBehavior.MinimizeToTray
        ? LocalizationService.Get("Str_CloseTipTray", "Close (Minimize to tray)")
        : LocalizationService.Get("Str_CloseTipExit", "Close (Exit)");

    public RepoDoubleClickBehavior DoubleClickBehavior
    {
        get => _doubleClickBehavior;
        set
        {
            if (SetProperty(ref _doubleClickBehavior, value))
            {
                Config.DoubleClickBehavior = value;
                SaveConfigSafe();
            }
        }
    }

    // ==================== 强调色与杂项配置 ====================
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

    // ==================== 汇总与动态本地化文案 ====================
    public int TotalCount => Repositories.Count;
    public int VisibleCount => _orderedVisible.Count;
    public int CheckedCount => Repositories.Count(r => r.IsChecked);
    public int HiddenCheckedCount => Repositories.Count(r => r.IsChecked && !_visibleIdSet.Contains(r.Id));
    public int HighlightedVisibleCount => _orderedVisible.Count(r => r.IsHighlighted);
    public bool HasHighlightedVisible => HighlightedVisibleCount > 0;
    public bool HasRepositories => Repositories.Count > 0;
    public bool HasVisibleRepositories => _orderedVisible.Count > 0;
    public bool CanLaunch => CheckedCount > 0;

    public string LaunchButtonText => LocalizationService.Format("Str_LaunchFmt", CheckedCount);

    public string InvertButtonText => HasHighlightedVisible
        ? LocalizationService.Format("Str_InvertSelectionCountFmt", HighlightedVisibleCount)
        : LocalizationService.Get("Str_InvertSelection", "Invert");

    public string CheckedSummaryText => $"{CheckedCount} / {TotalCount}";

    public string CollapsedCheckedTooltip =>
        LocalizationService.Format("Str_CollapsedCheckedTipFmt", CheckedSummaryText);

    public string HighlightBannerText =>
        LocalizationService.Format("Str_HighlightBannerFmt", HighlightedVisibleCount);

    public string ListHintText => HasSearchQuery
        ? LocalizationService.Format("Str_HintFilteredFmt", VisibleCount, TotalCount) +
          (HiddenCheckedCount > 0
              ? LocalizationService.Format("Str_HintHiddenCheckedFmt", HiddenCheckedCount)
              : string.Empty)
        : LocalizationService.Format("Str_HintDefaultFmt", TotalCount);

    private void LoadFromConfig()
    {
        _suppressSave = true;
        try
        {
            _isSidebarCollapsed = Config.SidebarCollapsed;
            _themeMode = Config.ThemeMode;
            _viewMode = Config.ViewMode;
            _sortField = Config.SortField;
            _sortDescending = Config.SortDescending;
            _launchMode = Config.LaunchMode;
            _closeBehavior = Config.CloseBehavior;
            _doubleClickBehavior = Config.DoubleClickBehavior;
            _dedicatedWindowName = Config.DedicatedWindowName;
            _lazygitCommand = Config.LazygitCommand;
            _tabTitleTemplate = Config.TabTitleTemplate;
            _defaultScanDepth = Config.DefaultScanDepth;

            SetLanguage(Config.Language, persist: false);

            Repositories.Clear();
            foreach (var entry in Config.Repositories)
            {
                Repositories.Add(new RepoItemViewModel(entry, OnItemCheckedChanged));
            }

            ApplyAccentColor(Config.AccentColorHex, persist: false);
            RebuildVisibleList();
            NotifyCounts();
            NotifySortProperties();
        }
        finally
        {
            _suppressSave = false;
        }
    }

    public void SetLanguage(string? language, bool persist = true)
    {
        var applied = LocalizationService.Apply(language);
        _language = applied;
        Config.Language = applied;

        foreach (var preset in AccentPresets)
        {
            preset.Name = LocalizationService.GetPresetColorLabel(preset.Hex);
        }

        foreach (var option in DoubleClickOptions)
        {
            option.Label = option.Value switch
            {
                RepoDoubleClickBehavior.LaunchRepo => LocalizationService.Get("Str_DoubleClickLaunch", "Launch Lazygit immediately"),
                _ => LocalizationService.Get("Str_DoubleClickNone", "No action")
            };
        }

        if (!_hasScanResult && !IsScanning)
        {
            ScanStatusText = LocalizationService.Get("Str_ScanIdle", "Select a parent folder to scan.");
        }

        OnPropertyChanged(nameof(Language));
        OnPropertyChanged(nameof(IsZhCn));
        OnPropertyChanged(nameof(IsEnUs));
        OnPropertyChanged(nameof(SidebarToggleTooltip));
        OnPropertyChanged(nameof(QuickThemeToggleTooltip));
        OnPropertyChanged(nameof(CloseBehaviorLabel));
        OnPropertyChanged(nameof(CloseButtonTooltip));
        NotifyCounts();
        NotifyHighlightProperties();

        if (persist)
        {
            SaveConfigSafe();
        }
    }

    public void SetThemeMode(AppThemeMode mode, bool persist = true)
    {
        _themeMode = mode;
        Config.ThemeMode = mode;

        var applied = ThemeAccentService.Apply(_accentColorHex, mode);
        IsEffectiveDarkTheme = applied.IsDark;

        OnPropertyChanged(nameof(ThemeMode));
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(IsSystemTheme));
        OnPropertyChanged(nameof(QuickThemeToggleTooltip));

        if (persist)
        {
            SaveConfigSafe();
        }
    }

    public void ToggleQuickTheme() =>
        SetThemeMode(_isEffectiveDarkTheme ? AppThemeMode.Light : AppThemeMode.Dark, persist: true);

    public void RefreshSystemThemeIfFollowing()
    {
        if (_themeMode == AppThemeMode.System)
        {
            SetThemeMode(AppThemeMode.System, persist: false);
        }
    }

    public void ApplyAccentColor(string? hex, bool persist = true)
    {
        if (!AccentPaletteGenerator.TryNormalizeHex(hex, out var normalized))
        {
            ShowToast(LocalizationService.Get("Str_ToastInvalidHex", "Invalid hex color"), isWarning: true);
            CustomHexInput = AccentColorHex;
            return;
        }

        var applied = ThemeAccentService.Apply(normalized, _themeMode);
        IsEffectiveDarkTheme = applied.IsDark;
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

    public void ToggleSort(RepoSortField field)
    {
        if (_sortField == field)
        {
            SortDescending = !_sortDescending;
        }
        else
        {
            SortField = field;
            SortDescending = false;
        }

        Config.SortField = _sortField;
        Config.SortDescending = _sortDescending;

        // 快速排序路径：不重新过滤、不触发冗余计数刷新，原地复用当前视图槽位
        _orderedVisible = RepoSortService.ApplySort(
            _orderedVisible,
            _sortField,
            _sortDescending,
            r => r.Name,
            r => r.Path);
        _listViewDirty = true;
        _cardsViewDirty = true;
        _treeViewDirty = true;
        SyncActiveViewCollection();
        SaveConfigSafe();

        var toastKey = (_sortField, _sortDescending) switch
        {
            (RepoSortField.Name, false) => "Str_ToastSortByNameAsc",
            (RepoSortField.Name, true) => "Str_ToastSortByNameDesc",
            (RepoSortField.Path, false) => "Str_ToastSortByPathAsc",
            _ => "Str_ToastSortByPathDesc"
        };
        ShowToast(LocalizationService.Get(toastKey));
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
            ShowToast(LocalizationService.Get("Str_ToastPathEmpty"), isWarning: true);
            return false;
        }

        if (Repositories.Any(r => PathNormalizer.AreSamePath(r.Path, normPath)))
        {
            ShowToast(LocalizationService.Format("Str_ToastPathExistsFmt", normPath), isWarning: true);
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
        ShowToast(LocalizationService.Format("Str_ToastAddedFmt", displayName));
        return true;
    }

    public bool TryUpdateRepository(RepoItemViewModel item, string newName, string rawPath)
    {
        var normPath = PathNormalizer.Normalize(rawPath);
        if (string.IsNullOrEmpty(normPath))
        {
            ShowToast(LocalizationService.Get("Str_ToastPathEmpty"), isWarning: true);
            return false;
        }

        if (Repositories.Any(r => r.Id != item.Id && PathNormalizer.AreSamePath(r.Path, normPath)))
        {
            ShowToast(LocalizationService.Format("Str_ToastOtherPathExistsFmt", normPath), isWarning: true);
            return false;
        }

        item.Name = string.IsNullOrWhiteSpace(newName)
            ? PathNormalizer.GetDefaultDisplayName(normPath)
            : newName.Trim();
        item.Path = normPath;

        RebuildVisibleList();
        SaveConfigSafe();
        ShowToast(LocalizationService.Format("Str_ToastUpdatedFmt", item.Name));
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
        ShowToast(LocalizationService.Format("Str_ToastRemovedFmt", item.Name));
    }

    public void MoveRepository(RepoItemViewModel item, int delta)
    {
        // 若当前处于名称/路径排序，先固化当前排序为手动顺序再上下移动，确保符合用户视觉直觉
        if (_sortField != RepoSortField.Manual)
        {
            var sorted = RepoSortService.ApplySort(Repositories, _sortField, _sortDescending, r => r.Name, r => r.Path);
            Repositories.Clear();
            Config.Repositories.Clear();
            foreach (var r in sorted)
            {
                Repositories.Add(r);
                Config.Repositories.Add(r.Model);
            }

            SortField = RepoSortField.Manual;
            SortDescending = false;
            Config.SortField = RepoSortField.Manual;
            Config.SortDescending = false;
        }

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
            var extra = skippedDuplicate > 0
                ? LocalizationService.Format("Str_ToastDropSkipDupFmt", skippedDuplicate)
                : string.Empty;
            ShowToast(LocalizationService.Format("Str_ToastDropAddedFmt", added, extra));
        }
        else if (skippedDuplicate > 0)
        {
            ShowToast(LocalizationService.Format("Str_ToastDropAllDupFmt", skippedDuplicate), isWarning: true);
        }
        else if (skippedInvalid > 0)
        {
            ShowToast(LocalizationService.Get("Str_ToastDropFoldersOnly"), isWarning: true);
        }
    }

    public void SelectAllVisible()
    {
        var models = VisibleRepositories.Select(v => v.Model).ToList();
        SelectionService.SelectAll(models);
        SyncCheckStatesFromModels();
        ShowToast(LocalizationService.Format("Str_ToastSelectAllFmt", VisibleRepositories.Count));
    }

    public void DeselectAllVisible()
    {
        var models = VisibleRepositories.Select(v => v.Model).ToList();
        SelectionService.DeselectAll(models);
        SyncCheckStatesFromModels();
        ShowToast(LocalizationService.Format("Str_ToastDeselectAllFmt", VisibleRepositories.Count));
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
            ShowToast(LocalizationService.Get("Str_ToastInvertEmpty"), isWarning: true);
        }
        else if (result.UsedHighlightedSubset)
        {
            ShowToast(LocalizationService.Format("Str_ToastInvertSubsetFmt", result.AffectedCount));
        }
        else
        {
            ShowToast(LocalizationService.Format("Str_ToastInvertAllFmt", result.AffectedCount));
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

    // ==================== 树状视图展开/折叠与目录批量勾选 ====================
    public void ToggleTreeFolder(TreeRowViewModel folder)
    {
        if (!folder.IsFolder) return;
        if (_collapsedFolderKeys.Contains(folder.Key))
        {
            _collapsedFolderKeys.Remove(folder.Key);
        }
        else
        {
            _collapsedFolderKeys.Add(folder.Key);
        }

        RebuildTreeRows();
    }

    public void ExpandAllTreeFolders()
    {
        if (_collapsedFolderKeys.Count == 0) return;
        _collapsedFolderKeys.Clear();
        RebuildTreeRows();
    }

    public void CollapseAllTreeFolders()
    {
        var visibleModels = VisibleRepositories.Select(v => v.Model).ToList();
        var roots = RepoTreeBuilder.Build(visibleModels, _sortField, _sortDescending);

        void CollectFolderKeys(IEnumerable<RepoTreeNode> nodes)
        {
            foreach (var n in nodes)
            {
                if (!n.IsFolder) continue;
                _collapsedFolderKeys.Add(n.Key);
                CollectFolderKeys(n.Children);
            }
        }

        CollectFolderKeys(roots);
        RebuildTreeRows();
    }

    private void OnTreeFolderCheckToggled(TreeRowViewModel folder, bool targetChecked)
    {
        foreach (var repo in folder.DescendantRepos)
        {
            repo.SetCheckedSilent(targetChecked);
        }

        RefreshTreeFolderStates();
        NotifyCounts();
        SaveConfigSafe();
    }

    private void RebuildTreeRows()
    {
        _treeViewDirty = false;
        VisibleTreeRows.Clear();
        if (_orderedVisible.Count == 0) return;

        var vmById = _orderedVisible.ToDictionary(v => v.Id, StringComparer.Ordinal);
        var visibleModels = _orderedVisible.Select(v => v.Model).ToList();
        var roots = RepoTreeBuilder.Build(visibleModels, _sortField, _sortDescending);

        static void CollectRepos(RepoTreeNode node, Dictionary<string, RepoItemViewModel> lookup, List<RepoItemViewModel> acc)
        {
            if (!node.IsFolder && node.Repo is not null && lookup.TryGetValue(node.Repo.Id, out var vm))
            {
                acc.Add(vm);
                return;
            }

            foreach (var child in node.Children)
            {
                CollectRepos(child, lookup, acc);
            }
        }

        void Flatten(IEnumerable<RepoTreeNode> nodes, int depth)
        {
            foreach (var node in nodes)
            {
                if (node.IsFolder)
                {
                    var descendants = new List<RepoItemViewModel>();
                    CollectRepos(node, vmById, descendants);
                    var expanded = !_collapsedFolderKeys.Contains(node.Key);

                    VisibleTreeRows.Add(new TreeRowViewModel(
                        node.Key,
                        node.Label,
                        node.FullPath,
                        depth,
                        expanded,
                        descendants,
                        OnTreeFolderCheckToggled));

                    if (expanded)
                    {
                        Flatten(node.Children, depth + 1);
                    }
                }
                else if (node.Repo is not null && vmById.TryGetValue(node.Repo.Id, out var repoVm))
                {
                    VisibleTreeRows.Add(new TreeRowViewModel(repoVm, depth));
                }
            }
        }

        Flatten(roots, 0);
    }

    private void RefreshTreeFolderStates()
    {
        if (_treeViewDirty || VisibleTreeRows.Count == 0) return;
        foreach (var row in VisibleTreeRows)
        {
            if (row.IsFolder)
            {
                row.RefreshFolderCheckState();
            }
        }
    }

    // ==================== 目录扫描导入 ====================
    public async Task ScanDirectoryAsync(string rootPath)
    {
        var norm = PathNormalizer.Normalize(rootPath);
        if (string.IsNullOrEmpty(norm) || !Directory.Exists(norm))
        {
            ShowToast(LocalizationService.Get("Str_ToastPickValidRoot"), isWarning: true);
            return;
        }

        ScanRootPath = norm;
        IsScanning = true;
        _hasScanResult = true;
        ScanStatusText = LocalizationService.Format("Str_ScanningFmt", norm, DefaultScanDepth);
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
                ? LocalizationService.Format("Str_ScanNoneFmt", norm, depth)
                : LocalizationService.Format("Str_ScanFoundFmt", found.Count, newCount);
        }
        catch (Exception ex)
        {
            ScanStatusText = LocalizationService.Format("Str_ScanFailedFmt", ex.Message);
            ShowToast(ScanStatusText, isWarning: true);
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
            ShowToast(LocalizationService.Get("Str_ToastPickAtLeastOneNew"), isWarning: true);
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
            ShowToast(LocalizationService.Format("Str_ToastImportedCountFmt", added));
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

    // ==================== 启动终端与打开目录 ====================
    public void LaunchCheckedRepos()
    {
        RefreshAllPaths();
        var checkedItems = RepoSortService.ApplySort(
            Repositories.Where(r => r.IsChecked),
            _sortField,
            _sortDescending,
            r => r.Name,
            r => r.Path);
        var checkedModels = checkedItems.Select(r => r.Model).ToList();

        var result = TerminalLauncherService.Launch(checkedModels, Config);
        if (!result.Succeeded)
        {
            ShowToast(result.ErrorMessage ?? "Launch failed", isWarning: true);
            return;
        }

        var missingTip = result.MissingRepos.Count > 0
            ? LocalizationService.Format("Str_ToastLaunchSkippedFmt", result.MissingRepos.Count)
            : string.Empty;
        var modeDesc = LaunchMode switch
        {
            LaunchWindowMode.NewWindow => LocalizationService.Get("Str_ModeDescNew"),
            LaunchWindowMode.ActiveWindow => LocalizationService.Get("Str_ModeDescActive"),
            _ => LocalizationService.Format("Str_ModeDescDedicatedFmt", Config.DedicatedWindowName)
        };

        ShowToast(LocalizationService.Format("Str_ToastLaunchOkFmt", modeDesc, result.LaunchedCount, missingTip));
    }

    public bool HandleRepoDoubleClick(RepoItemViewModel item)
    {
        switch (_doubleClickBehavior)
        {
            case RepoDoubleClickBehavior.LaunchRepo:
                LaunchSingleRepo(item);
                return true;
            default:
                return false;
        }
    }

    public void LaunchSingleRepo(RepoItemViewModel item)
    {
        item.RefreshPathExists();
        var result = TerminalLauncherService.Launch([item.Model], Config);
        if (!result.Succeeded)
        {
            ShowToast(result.ErrorMessage ?? "Launch failed", isWarning: true);
            return;
        }

        var modeDesc = LaunchMode switch
        {
            LaunchWindowMode.NewWindow => LocalizationService.Get("Str_ModeDescNew"),
            LaunchWindowMode.ActiveWindow => LocalizationService.Get("Str_ModeDescActive"),
            _ => LocalizationService.Format("Str_ModeDescDedicatedFmt", Config.DedicatedWindowName)
        };
        ShowToast(LocalizationService.Format("Str_ToastLaunchSingleOkFmt", modeDesc, item.Name));
    }

    public void OpenRepoFolderInExplorer(RepoItemViewModel item)
    {
        if (!Directory.Exists(item.Path))
        {
            item.RefreshPathExists();
            ShowToast(LocalizationService.Format("Str_ToastDirMissingFmt", item.Path), isWarning: true);
            return;
        }

        OpenDirectoryPathInExplorer(item.Path);
    }

    public void OpenDirectoryPathInExplorer(string folderPath)
    {
        var normalized = PathNormalizer.Normalize(folderPath);
        if (string.IsNullOrWhiteSpace(normalized) || !Directory.Exists(normalized))
        {
            ShowToast(LocalizationService.Format("Str_ToastDirMissingFmt", folderPath), isWarning: true);
            return;
        }

        var safePath = TerminalCommandBuilder.SanitizeExplorerPath(normalized);
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{safePath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowToast(LocalizationService.Format("Str_ToastOpenExplorerErrFmt", ex.Message), isWarning: true);
        }
    }

    public void OpenConfigFolder()
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigFilePath) ?? AppContext.BaseDirectory;
            var safeFile = TerminalCommandBuilder.SanitizeExplorerPath(ConfigFilePath);
            var safeDir = TerminalCommandBuilder.SanitizeExplorerPath(dir);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = File.Exists(ConfigFilePath) ? $"/select,\"{safeFile}\"" : $"\"{safeDir}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowToast(LocalizationService.Format("Str_ToastOpenConfigErrFmt", ex.Message), isWarning: true);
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
        RefreshTreeFolderStates();
        NotifyCounts();
        SaveConfigSafe();
    }

    private void SyncCheckStatesFromModels()
    {
        foreach (var vm in Repositories)
        {
            vm.SetCheckedSilent(vm.Model.IsChecked);
        }

        RefreshTreeFolderStates();
        NotifyCounts();
        SaveConfigSafe();
    }

    private void RebuildVisibleList()
    {
        var matchedIds = SelectionService
            .Filter(Config.Repositories, _searchQuery)
            .Select(r => r.Id)
            .ToHashSet(StringComparer.Ordinal);

        _visibleIdSet = matchedIds;
        var filteredVms = Repositories.Where(r => matchedIds.Contains(r.Id));
        _orderedVisible = RepoSortService.ApplySort(
            filteredVms,
            _sortField,
            _sortDescending,
            r => r.Name,
            r => r.Path);

        _listViewDirty = true;
        _cardsViewDirty = true;
        _treeViewDirty = true;

        SyncActiveViewCollection();
        NotifyCounts();
        NotifyHighlightProperties();
    }

    /// <summary>
    /// 仅同步当前激活的视图集合（隐藏视图推迟至切换时惰性同步），并原地复用槽位避免控件树销毁重建。
    /// </summary>
    private void SyncActiveViewCollection()
    {
        switch (_viewMode)
        {
            case RepoViewMode.List:
                if (_listViewDirty)
                {
                    SyncSlots(ListRows, _orderedVisible);
                    _listViewDirty = false;
                }
                break;

            case RepoViewMode.Cards:
                if (_cardsViewDirty)
                {
                    SyncSlots(CardRows, _orderedVisible);
                    _cardsViewDirty = false;
                }
                break;

            case RepoViewMode.Tree:
                if (_treeViewDirty)
                {
                    RebuildTreeRows();
                }
                break;
        }
    }

    private static void SyncSlots(ObservableCollection<RepoItemSlot> slots, IReadOnlyList<RepoItemViewModel> ordered)
    {
        var targetCount = ordered.Count;
        var common = Math.Min(slots.Count, targetCount);

        for (var i = 0; i < common; i++)
        {
            if (!ReferenceEquals(slots[i].Item, ordered[i]))
            {
                slots[i].Item = ordered[i];
            }
        }

        if (targetCount > slots.Count)
        {
            for (var i = slots.Count; i < targetCount; i++)
            {
                slots.Add(new RepoItemSlot(ordered[i]));
            }
        }
        else if (targetCount < slots.Count)
        {
            for (var i = slots.Count - 1; i >= targetCount; i--)
            {
                slots.RemoveAt(i);
            }
        }
    }

    private void NotifySortProperties()
    {
        OnPropertyChanged(nameof(IsSortedByName));
        OnPropertyChanged(nameof(IsSortedByPath));
        OnPropertyChanged(nameof(NameSortGlyph));
        OnPropertyChanged(nameof(PathSortGlyph));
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
        OnPropertyChanged(nameof(ShowTreeView));
        OnPropertyChanged(nameof(CanLaunch));
        OnPropertyChanged(nameof(LaunchButtonText));
        OnPropertyChanged(nameof(CheckedSummaryText));
        OnPropertyChanged(nameof(CollapsedCheckedTooltip));
        OnPropertyChanged(nameof(ListHintText));
        CheckedCountChanged?.Invoke(CheckedCount);
    }

    public void FlushPendingSaveSync()
    {
        _saveDebounceTimer.Stop();
        if (!_hasPendingSave) return;
        _hasPendingSave = false;

        try
        {
            _configStore.Save(Config);
        }
        catch
        {
            // Ignore write error on shutdown
        }
    }

    private void FlushPendingSaveAsync()
    {
        if (!_hasPendingSave) return;
        _hasPendingSave = false;

        string json;
        try
        {
            json = _configStore.SerializeSnapshot(Config);
        }
        catch (Exception ex)
        {
            ShowToast(LocalizationService.Format("Str_ToastSaveConfigErrFmt", ex.Message), isWarning: true);
            return;
        }

        _ = Task.Run(() =>
        {
            try
            {
                _configStore.SaveSerialized(json);
            }
            catch
            {
                // Best-effort background save
            }
        });
    }

    private void SaveConfigSafe()
    {
        if (_suppressSave) return;
        _hasPendingSave = true;
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }
}
