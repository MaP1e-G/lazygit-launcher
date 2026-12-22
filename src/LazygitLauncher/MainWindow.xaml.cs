using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LazygitLauncher.Core.Models;
using LazygitLauncher.Services;
using LazygitLauncher.ViewModels;
using LazygitLauncher.Views;
using Microsoft.Win32;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace LazygitLauncher;

public partial class MainWindow : Window
{
    private const double SidebarExpandedWidth = 192;
    private const double SidebarCollapsedWidth = 64;

    private readonly MainViewModel _vm;
    private TrayIconService? _tray;
    private bool _allowRealExit;
    private bool _trayHintShownOnce;

    // 列表与树状视图划选状态
    private bool _isListSwiping;
    private int _listSwipeAnchorIndex = -1;
    private bool _isTreeSwiping;
    private int _treeSwipeAnchorIndex = -1;
    private string? _lastAnchorId;

    // 卡片框选状态
    private bool _isCardMarqueeActive;
    private bool _cardMarqueeMoved;
    private Point _cardMarqueeStart;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();

        _vm = viewModel;
        DataContext = _vm;

        Width = _vm.Config.WindowWidth;
        Height = _vm.Config.WindowHeight;
        SidebarPanel.Width = _vm.IsSidebarCollapsed ? SidebarCollapsedWidth : SidebarExpandedWidth;

        _vm.CheckedCountChanged += count => _tray?.UpdateTooltip(count);
        _vm.SidebarCollapsedChanged += AnimateSidebar;

        StateChanged += MainWindow_StateChanged;
        Closing += MainWindow_Closing;
        SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
    }

    private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
        {
            Dispatcher.BeginInvoke(() => _vm.RefreshSystemThemeIfFollowing());
        }
    }

    private TrayIconService EnsureTray()
    {
        if (_tray is not null)
        {
            return _tray;
        }

        _tray = new TrayIconService();
        _tray.UpdateTooltip(_vm.CheckedCount);
        _tray.ShowRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _tray.LaunchRequested += () => Dispatcher.Invoke(_vm.LaunchCheckedRepos);
        _tray.ExitRequested += () => Dispatcher.Invoke(ExitApplication);
        return _tray;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TryEnableWindows11RoundedCorners();
        ThemeAccentService.ApplyWindowDarkFrame(this, _vm.IsEffectiveDarkTheme);
    }

    private void TryEnableWindows11RoundedCorners()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
            var preference = 2; // DWMWCP_ROUND
            _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows builds
        }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        RootGrid.Margin = WindowState == WindowState.Maximized
            ? new Thickness(7)
            : new Thickness(0);
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            _vm.PersistWindowBounds(ActualWidth, ActualHeight);
        }

        _vm.FlushPendingSaveSync();

        if (!_allowRealExit && _vm.CloseBehavior == CloseButtonBehavior.MinimizeToTray)
        {
            e.Cancel = true;
            MinimizeToTray();
            return;
        }

        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        _tray?.Dispose();
        Application.Current.Shutdown();
    }

    private void MinimizeToTray()
    {
        Hide();
        EnsureTray().Show(showHintTip: !_trayHintShownOnce);
        _trayHintShownOnce = true;
    }

    public void RestoreFromTray()
    {
        _tray?.Hide();
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        _vm.RefreshAllPaths();
    }

    private void ExitApplication()
    {
        _allowRealExit = true;
        Close();
    }

    // ==================== 侧边栏伸缩与卡片自适应 ====================
    private void AnimateSidebar(bool collapsed)
    {
        var targetWidth = collapsed ? SidebarCollapsedWidth : SidebarExpandedWidth;
        var animation = new DoubleAnimation
        {
            To = targetWidth,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        SidebarPanel.BeginAnimation(WidthProperty, animation);
    }

    private void CardsScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var avail = e.NewSize.Width - 10;
        if (avail < 220) return;
        const double gap = 12;
        var cols = avail >= 1040 ? 4 : avail >= 660 ? 3 : 2;
        var cardWidth = Math.Floor((avail - cols * gap) / cols);
        _vm.CardItemWidth = Math.Clamp(cardWidth, 210, 320);
    }

    private void ToggleSidebarButton_Click(object sender, RoutedEventArgs e) => _vm.ToggleSidebar();
    private void QuickThemeToggleButton_Click(object sender, RoutedEventArgs e) => _vm.ToggleQuickTheme();

    // ==================== 窗口标题栏按钮 ====================
    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    // ==================== 表头排序与树状展开控制 ====================
    private void SortByNameButton_Click(object sender, RoutedEventArgs e) => _vm.ToggleSort(RepoSortField.Name);
    private void SortByPathButton_Click(object sender, RoutedEventArgs e) => _vm.ToggleSort(RepoSortField.Path);

    private void ExpandAllTreeButton_Click(object sender, RoutedEventArgs e) => _vm.ExpandAllTreeFolders();
    private void CollapseAllTreeButton_Click(object sender, RoutedEventArgs e) => _vm.CollapseAllTreeFolders();

    private void ToggleTreeFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: TreeRowViewModel folder })
        {
            _vm.ToggleTreeFolder(folder);
        }
    }

    private void TreeFolderRow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInteractiveChild(e.OriginalSource as DependencyObject))
        {
            return;
        }

        if (sender is FrameworkElement { Tag: TreeRowViewModel folder } && folder.IsFolder)
        {
            _vm.ToggleTreeFolder(folder);
            e.Handled = true;
        }
    }

    private void OpenTreeFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path })
        {
            _vm.OpenDirectoryPathInExplorer(path);
        }
    }

    // ==================== 仓库操作与启动 ====================
    private void AddRepoButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new RepoEditDialog { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _vm.TryAddRepository(dialog.RepoName, dialog.RepoPath, checkNewItem: true);
        }
    }

    private void EditRepoButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: RepoItemViewModel item }) return;
        var dialog = new RepoEditDialog(item.Name, item.Path, isEdit: true) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _vm.TryUpdateRepository(item, dialog.RepoName, dialog.RepoPath);
        }
    }

    private void DeleteRepoButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: RepoItemViewModel item })
        {
            _vm.DeleteRepository(item);
        }
    }

    private void MoveUpButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: RepoItemViewModel item })
        {
            _vm.MoveRepository(item, -1);
        }
    }

    private void MoveDownButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: RepoItemViewModel item })
        {
            _vm.MoveRepository(item, +1);
        }
    }

    private void OpenRepoFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: RepoItemViewModel item })
        {
            _vm.OpenRepoFolderInExplorer(item);
        }
    }

    private void SelectAllButton_Click(object sender, RoutedEventArgs e) => _vm.SelectAllVisible();
    private void DeselectAllButton_Click(object sender, RoutedEventArgs e) => _vm.DeselectAllVisible();
    private void InvertSelectionButton_Click(object sender, RoutedEventArgs e) => _vm.InvertVisibleSelection();
    private void ClearHighlightsButton_Click(object sender, RoutedEventArgs e) => _vm.ClearHighlights();
    private void ClearSearchButton_Click(object sender, RoutedEventArgs e) => _vm.SearchQuery = string.Empty;
    private void LaunchButton_Click(object sender, RoutedEventArgs e) => _vm.LaunchCheckedRepos();
    private void GoToImportButton_Click(object sender, RoutedEventArgs e) => _vm.ActiveSection = NavSection.Import;

    // ==================== 扫描导入页按钮 ====================
    private async void BrowseAndScanButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = LocalizationService.Get("Str_ScanDialogTitle", "Select parent folder to scan"),
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(_vm.ScanRootPath) && Directory.Exists(_vm.ScanRootPath))
        {
            dialog.InitialDirectory = _vm.ScanRootPath;
        }

        if (dialog.ShowDialog(this) == true)
        {
            await _vm.ScanDirectoryAsync(dialog.FolderName);
        }
    }

    private async void RescanButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.ScanRootPath))
        {
            BrowseAndScanButton_Click(sender, e);
            return;
        }

        await _vm.ScanDirectoryAsync(_vm.ScanRootPath);
    }

    private void ImportScanCandidatesButton_Click(object sender, RoutedEventArgs e) =>
        _vm.ImportSelectedScanCandidates();

    // ==================== 外观与设置页按钮 ====================
    private void AccentPresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string hex })
        {
            _vm.ApplyAccentColor(hex);
        }
    }

    private void ApplyCustomHexButton_Click(object sender, RoutedEventArgs e) =>
        _vm.ApplyAccentColor(_vm.CustomHexInput);

    private void OpenColorDialogButton_Click(object sender, RoutedEventArgs e)
    {
        var current = Drawing.ColorTranslator.FromHtml(_vm.AccentColorHex);
        using var dialog = new WinForms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = current
        };

        if (dialog.ShowDialog() == WinForms.DialogResult.OK)
        {
            var c = dialog.Color;
            var hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            _vm.ApplyAccentColor(hex);
        }
    }

    private void OpenConfigFolderButton_Click(object sender, RoutedEventArgs e) => _vm.OpenConfigFolder();

    // ==================== 拖放文件夹导入 ====================
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            DropOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] dropped)
        {
            _vm.AddDroppedPaths(dropped);
        }
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _vm.HasHighlightedVisible)
        {
            _vm.ClearHighlights();
            e.Handled = true;
        }
    }

    // ==================== 列表视图：按住鼠标左键上下划选高亮 ====================
    private void ListArea_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInteractiveChild(e.OriginalSource as DependencyObject))
        {
            return;
        }

        var rowItem = FindRepoItemFromSource(e.OriginalSource as DependencyObject);
        if (rowItem is null)
        {
            _vm.ClearHighlights();
            return;
        }

        if (e.ClickCount == 2 && _vm.HandleRepoDoubleClick(rowItem))
        {
            e.Handled = true;
            return;
        }

        var visible = _vm.VisibleRepositories;
        var idx = IndexOfId(visible, rowItem.Id);
        if (idx < 0) return;

        if (TryHandleModifierMultiSelect(visible, rowItem, idx))
        {
            return;
        }

        _isListSwiping = true;
        _listSwipeAnchorIndex = idx;
        _lastAnchorId = rowItem.Id;
        _vm.SetHighlightedIds(new HashSet<string> { rowItem.Id });
        ListItemsHost.CaptureMouse();
    }

    private void ListArea_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isListSwiping || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var pos = e.GetPosition(ListItemsHost);
        var hit = VisualTreeHelper.HitTest(ListItemsHost, pos);
        var hovered = FindRepoItemFromSource(hit?.VisualHit);
        if (hovered is null) return;

        var visible = _vm.VisibleRepositories;
        var curIdx = IndexOfId(visible, hovered.Id);
        if (curIdx < 0 || _listSwipeAnchorIndex < 0) return;

        var lo = Math.Min(_listSwipeAnchorIndex, curIdx);
        var hi = Math.Max(_listSwipeAnchorIndex, curIdx);
        var range = new HashSet<string>();
        for (var i = lo; i <= hi; i++)
        {
            range.Add(visible[i].Id);
        }

        _vm.SetHighlightedIds(range);
    }

    private void ListArea_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isListSwiping) return;
        _isListSwiping = false;
        _listSwipeAnchorIndex = -1;
        if (ListItemsHost.IsMouseCaptured)
        {
            ListItemsHost.ReleaseMouseCapture();
        }
    }

    // ==================== 树状视图：跨文件夹顺滑上下划选仓库高亮 ====================
    private void TreeArea_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInteractiveChild(e.OriginalSource as DependencyObject))
        {
            return;
        }

        // 若点在文件夹分组行上，交由文件夹行处理展开/折叠，不触发划选
        if (FindTreeFolderRowFromSource(e.OriginalSource as DependencyObject) is not null)
        {
            return;
        }

        var rowItem = FindRepoItemFromSource(e.OriginalSource as DependencyObject);
        if (rowItem is null)
        {
            _vm.ClearHighlights();
            return;
        }

        if (e.ClickCount == 2 && _vm.HandleRepoDoubleClick(rowItem))
        {
            e.Handled = true;
            return;
        }

        var treeRepoSequence = GetExpandedTreeRepoOrder();
        var idx = treeRepoSequence.IndexOf(rowItem);
        if (idx < 0) return;

        if (TryHandleModifierMultiSelect(treeRepoSequence, rowItem, idx))
        {
            return;
        }

        _isTreeSwiping = true;
        _treeSwipeAnchorIndex = idx;
        _lastAnchorId = rowItem.Id;
        _vm.SetHighlightedIds(new HashSet<string> { rowItem.Id });
        TreeItemsHost.CaptureMouse();
    }

    private void TreeArea_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isTreeSwiping || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var pos = e.GetPosition(TreeItemsHost);
        var hit = VisualTreeHelper.HitTest(TreeItemsHost, pos);
        var hovered = FindRepoItemFromSource(hit?.VisualHit);
        if (hovered is null) return;

        var treeRepoSequence = GetExpandedTreeRepoOrder();
        var curIdx = treeRepoSequence.IndexOf(hovered);
        if (curIdx < 0 || _treeSwipeAnchorIndex < 0) return;

        var lo = Math.Min(_treeSwipeAnchorIndex, curIdx);
        var hi = Math.Max(_treeSwipeAnchorIndex, curIdx);
        var range = new HashSet<string>();
        for (var i = lo; i <= hi; i++)
        {
            range.Add(treeRepoSequence[i].Id);
        }

        _vm.SetHighlightedIds(range);
    }

    private void TreeArea_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isTreeSwiping) return;
        _isTreeSwiping = false;
        _treeSwipeAnchorIndex = -1;
        if (TreeItemsHost.IsMouseCaptured)
        {
            TreeItemsHost.ReleaseMouseCapture();
        }
    }

    private List<RepoItemViewModel> GetExpandedTreeRepoOrder() =>
        _vm.VisibleTreeRows
            .Where(r => r.IsRepo && r.Repo is not null)
            .Select(r => r.Repo!)
            .ToList();

    private bool TryHandleModifierMultiSelect(IReadOnlyList<RepoItemViewModel> sequence, RepoItemViewModel clicked, int idx)
    {
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (shift && _lastAnchorId is not null)
        {
            var anchorIdx = IndexOfId(sequence, _lastAnchorId);
            if (anchorIdx >= 0)
            {
                var set = ctrl
                    ? sequence.Where(v => v.IsHighlighted).Select(v => v.Id).ToHashSet()
                    : new HashSet<string>();
                var lo = Math.Min(anchorIdx, idx);
                var hi = Math.Max(anchorIdx, idx);
                for (var i = lo; i <= hi; i++) set.Add(sequence[i].Id);
                _vm.SetHighlightedIds(set);
                return true;
            }
        }

        if (ctrl)
        {
            clicked.IsHighlighted = !clicked.IsHighlighted;
            _lastAnchorId = clicked.Id;
            _vm.NotifyHighlightProperties();
            return true;
        }

        return false;
    }

    // ==================== 卡片视图：鼠标自由拉框 + 点选高亮 ====================
    private void CardsStage_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInteractiveChild(e.OriginalSource as DependencyObject))
        {
            return;
        }

        var clickedCard = FindRepoItemFromSource(e.OriginalSource as DependencyObject);
        if (e.ClickCount == 2 && clickedCard is not null && _vm.HandleRepoDoubleClick(clickedCard))
        {
            e.Handled = true;
            return;
        }

        _isCardMarqueeActive = true;
        _cardMarqueeMoved = false;
        _cardMarqueeStart = e.GetPosition(CardsStage);

        var visible = _vm.VisibleRepositories;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        if (clickedCard is not null)
        {
            var idx = IndexOfId(visible, clickedCard.Id);
            if (!TryHandleModifierMultiSelect(visible, clickedCard, idx))
            {
                _lastAnchorId = clickedCard.Id;
                _vm.SetHighlightedIds(new HashSet<string> { clickedCard.Id });
            }
        }
        else if (!ctrl)
        {
            _vm.ClearHighlights();
        }

        CardsStage.CaptureMouse();
    }

    private void CardsStage_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isCardMarqueeActive || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var cur = e.GetPosition(CardsStage);
        cur.X = Math.Clamp(cur.X, 0, CardsStage.ActualWidth);
        cur.Y = Math.Clamp(cur.Y, 0, CardsStage.ActualHeight);

        if (!_cardMarqueeMoved && (cur - _cardMarqueeStart).Length < 6)
        {
            return;
        }

        _cardMarqueeMoved = true;

        var left = Math.Min(_cardMarqueeStart.X, cur.X);
        var top = Math.Min(_cardMarqueeStart.Y, cur.Y);
        var width = Math.Abs(cur.X - _cardMarqueeStart.X);
        var height = Math.Abs(cur.Y - _cardMarqueeStart.Y);

        Canvas.SetLeft(MarqueeRect, left);
        Canvas.SetTop(MarqueeRect, top);
        MarqueeRect.Width = width;
        MarqueeRect.Height = height;
        MarqueeRect.Visibility = Visibility.Visible;

        var marqueeBounds = new Rect(left, top, width, height);
        var selected = new HashSet<string>();

        for (var i = 0; i < CardsItemsHost.Items.Count; i++)
        {
            if (CardsItemsHost.ItemContainerGenerator.ContainerFromIndex(i) is not ContentPresenter cp)
            {
                continue;
            }

            var cardBorder = FindVisualChild<Border>(cp);
            if (cardBorder?.Tag is not RepoItemViewModel item)
            {
                continue;
            }

            try
            {
                var topLeft = cardBorder.TransformToAncestor(CardsStage).Transform(new Point(0, 0));
                var cardRect = new Rect(topLeft, new Size(cardBorder.ActualWidth, cardBorder.ActualHeight));
                if (marqueeBounds.IntersectsWith(cardRect))
                {
                    selected.Add(item.Id);
                }
            }
            catch
            {
                // Ignore detached visual
            }
        }

        _vm.SetHighlightedIds(selected);
    }

    private void CardsStage_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isCardMarqueeActive) return;
        _isCardMarqueeActive = false;
        _cardMarqueeMoved = false;
        MarqueeRect.Visibility = Visibility.Collapsed;
        if (CardsStage.IsMouseCaptured)
        {
            CardsStage.ReleaseMouseCapture();
        }
    }

    // ==================== 可视树辅助方法 ====================
    private static bool IsInteractiveChild(DependencyObject? source)
    {
        var cur = source;
        while (cur is not null)
        {
            if (cur is ButtonBase or ScrollBar or TextBoxBase)
            {
                return true;
            }

            cur = VisualTreeHelper.GetParent(cur);
        }

        return false;
    }

    private static RepoItemViewModel? FindRepoItemFromSource(DependencyObject? source)
    {
        var cur = source;
        while (cur is not null)
        {
            if (cur is FrameworkElement { Tag: RepoItemViewModel item })
            {
                return item;
            }

            cur = VisualTreeHelper.GetParent(cur);
        }

        return null;
    }

    private static TreeRowViewModel? FindTreeFolderRowFromSource(DependencyObject? source)
    {
        var cur = source;
        while (cur is not null)
        {
            if (cur is FrameworkElement { Tag: TreeRowViewModel row } && row.IsFolder)
            {
                return row;
            }

            cur = VisualTreeHelper.GetParent(cur);
        }

        return null;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T matched)
            {
                return matched;
            }

            var deeper = FindVisualChild<T>(child);
            if (deeper is not null)
            {
                return deeper;
            }
        }

        return null;
    }

    private static int IndexOfId(IReadOnlyList<RepoItemViewModel> list, string id)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].Id == id) return i;
        }

        return -1;
    }
}
