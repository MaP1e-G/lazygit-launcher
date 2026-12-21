using System.Windows;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace LazygitLauncher.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly Drawing.Icon _icon;
    private readonly WinForms.ToolStripMenuItem _showItem;
    private readonly WinForms.ToolStripMenuItem _launchItem;
    private readonly WinForms.ToolStripMenuItem _exitItem;
    private int _lastCheckedCount;
    private bool _disposed;

    public event Action? ShowRequested;
    public event Action? LaunchRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _icon = LoadEmbeddedIcon();

        _showItem = new WinForms.ToolStripMenuItem(string.Empty, null, (_, _) => ShowRequested?.Invoke());
        _launchItem = new WinForms.ToolStripMenuItem(string.Empty, null, (_, _) => LaunchRequested?.Invoke());
        _exitItem = new WinForms.ToolStripMenuItem(string.Empty, null, (_, _) => ExitRequested?.Invoke());

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(_showItem);
        menu.Items.Add(_launchItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _icon,
            Text = "Lazygit Launcher",
            ContextMenuStrip = menu,
            Visible = false
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left)
            {
                ShowRequested?.Invoke();
            }
        };

        _notifyIcon.DoubleClick += (_, _) => ShowRequested?.Invoke();

        RefreshLocalization();
        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged(string _) => RefreshLocalization();

    public void RefreshLocalization()
    {
        if (_disposed) return;
        _showItem.Text = LocalizationService.Get("Str_TrayShow", "Show Window");
        _launchItem.Text = LocalizationService.Get("Str_TrayLaunch", "Launch Checked Repos");
        _exitItem.Text = LocalizationService.Get("Str_TrayExit", "Exit Lazygit Launcher");
        UpdateTooltip(_lastCheckedCount);
    }

    public void Show(bool showHintTip = false)
    {
        if (_disposed) return;
        RefreshLocalization();
        _notifyIcon.Visible = true;
        if (showHintTip)
        {
            _notifyIcon.ShowBalloonTip(
                2200,
                LocalizationService.Get("Str_TrayBalloonTitle", "Lazygit Launcher"),
                LocalizationService.Get("Str_TrayBalloonBody", "Click the tray icon to restore."),
                WinForms.ToolTipIcon.None);
        }
    }

    public void Hide()
    {
        if (_disposed) return;
        _notifyIcon.Visible = false;
    }

    public void UpdateTooltip(int checkedCount)
    {
        _lastCheckedCount = checkedCount;
        if (_disposed) return;
        var text = checkedCount > 0
            ? LocalizationService.Format("Str_TrayTipCountFmt", checkedCount)
            : "Lazygit Launcher";
        _notifyIcon.Text = text.Length <= 63 ? text : text[..63];
    }

    private static Drawing.Icon LoadEmbeddedIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute);
            var streamInfo = Application.GetResourceStream(uri);
            if (streamInfo is not null)
            {
                using var stream = streamInfo.Stream;
                return new Drawing.Icon(stream);
            }
        }
        catch
        {
            // Fallback below
        }

        return (Drawing.Icon)Drawing.SystemIcons.Application.Clone();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}
