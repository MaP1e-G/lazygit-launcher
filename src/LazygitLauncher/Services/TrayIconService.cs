using System.IO;
using System.Windows;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace LazygitLauncher.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly Drawing.Icon _icon;
    private bool _disposed;

    public event Action? ShowRequested;
    public event Action? LaunchRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _icon = LoadEmbeddedIcon();

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("显示主窗口", null, (_, _) => ShowRequested?.Invoke());
        menu.Items.Add("立即启动已勾选仓库", null, (_, _) => LaunchRequested?.Invoke());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("退出 Lazygit Launcher", null, (_, _) => ExitRequested?.Invoke());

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
    }

    public void Show(bool showHintTip = false)
    {
        if (_disposed) return;
        _notifyIcon.Visible = true;
        if (showHintTip)
        {
            _notifyIcon.ShowBalloonTip(
                2200,
                "Lazygit Launcher 已最小化到托盘",
                "点击托盘图标可随时恢复窗口，右键可直接启动或退出。",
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
        if (_disposed) return;
        var text = checkedCount > 0
            ? $"Lazygit Launcher (已勾选 {checkedCount} 个仓库)"
            : "Lazygit Launcher";
        // NotifyIcon.Text 上限 63 字符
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
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}
