using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using LazygitLauncher.Core.Services;
using LazygitLauncher.ViewModels;

namespace LazygitLauncher;

public partial class App : Application
{
    private const string MutexName = "Local\\LazygitLauncher_SingleInstance_Mutex";
    private const string WakeupEventName = "Local\\LazygitLauncher_SingleInstance_Wakeup";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _wakeupEvent;
    private CancellationTokenSource? _wakeupCts;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        // 纯 2D 轻量界面绕开现代核显的 D3D9-on-12 驱动转译开销，实现真正秒开与极低内存占用
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        base.OnStartup(e);

        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            TrySignalExistingInstance();
            Shutdown();
            return;
        }

        _wakeupEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeupEventName);
        _wakeupCts = new CancellationTokenSource();
        StartWakeupListener(_wakeupCts.Token);

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(
                $"发生未处理异常：{args.Exception.Message}",
                "Lazygit Launcher",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            args.Handled = true;
        };

        var store = ConfigStore.CreatePortableDefault();
        var viewModel = new MainViewModel(store);

        _mainWindow = new MainWindow(viewModel);
        MainWindow = _mainWindow;
        _mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _wakeupCts?.Cancel();
        _wakeupEvent?.Set();
        _wakeupEvent?.Dispose();
        _wakeupCts?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void StartWakeupListener(CancellationToken token)
    {
        var thread = new Thread(() =>
        {
            while (!token.IsCancellationRequested)
            {
                if (_wakeupEvent?.WaitOne() != true || token.IsCancellationRequested)
                {
                    break;
                }

                Dispatcher.BeginInvoke(() => _mainWindow?.RestoreFromTray());
            }
        })
        {
            IsBackground = true,
            Name = "SingleInstanceWakeup"
        };
        thread.Start();
    }

    private static void TrySignalExistingInstance()
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(WakeupEventName);
            ev.Set();
        }
        catch
        {
            // Ignore wakeup errors
        }
    }
}
