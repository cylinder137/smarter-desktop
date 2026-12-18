using System.Windows;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports;
using SmartDesktop.App.Services;
using SmartDesktop.App.ViewModels;
using SmartDesktop.App.Views;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App;

/// <summary>
/// 应用入口：单实例、依赖装配、健康检查、窗口编排。
/// </summary>
/// <remarks>
/// <para>
/// 启动顺序（DESIGN.md 2.2 / 5.5）：
/// 单实例互斥体 → 装配依赖 → 主题 → 悬浮球 → 健康检查 →
/// 未初始化走向导 / 需要回退则恢复默认桌面 → 非 <c>--tray</c> 时显示主窗口。
/// </para>
/// <para>
/// 约束（8.4 / 8.8）：App 层只依赖 Contracts 接口与端口，不引用 Core 实现类，不出现 P/Invoke。
/// </para>
/// </remarks>
public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private IAppServices? _services;
    private WindowHost? _windowHost;
    private FloatingBallWindow? _ballWindow;
    private MainViewModel? _mainViewModel;

    /// <inheritdoc/>
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 悬浮球常驻，主窗口关掉不等于退出程序（3.5：进程可能长期不退出）。
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        string[] args = e.Args;

        if (AppServicesLoader.HasFlag(args, "--elevated-apply"))
        {
            // 提权子进程入口属于 B / F 轨道（7.5），E 轨不实现。
            MessageBox.Show(
                "这一步需要由授权子进程完成，当前版本还没有接上。",
                Copy.NotReady,
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            Shutdown();
            return;
        }

        if (!SingleInstance.TryAcquire(out _singleInstance) || _singleInstance is null)
        {
            // 2.2：第二个实例把激活参数转发给已有实例，然后直接退出。
            SingleInstance.TryForward(args, TimeSpan.FromSeconds(3));
            Shutdown();
            return;
        }

        IAppServices loaded;
        try
        {
            loaded = AppServicesLoader.Load(args);
        }
        catch (AppServicesUnavailableException ex)
        {
            MessageBox.Show(ex.Message, Copy.NotReady, MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        _windowHost = new WindowHost();
        _services = WithWindowHost(loaded, _windowHost);

        _windowHost.Configure(CreateMainWindow, () => new WizardWindow(new WizardViewModel(_services!)));

        ThemeManager.Apply(AppTheme.System);

        _singleInstance.StartListening(_ => Dispatcher.Invoke(() => _windowHost.ShowMainWindow()));

        ShowFloatingBall();

        await RunStartupFlowAsync(args).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private static IAppServices WithWindowHost(IAppServices source, IWindowHost windows) => new AppServices(
        source.KnownFolders,
        source.ShellRefresh,
        source.ShortcutParser,
        source.ShortcutScanner,
        source.Library,
        source.Desktops,
        source.FileMigration,
        source.Startup,
        source.Health,
        source.Elevation,
        source.Settings,
        source.WindowStyles,
        source.DesktopLinks,
        source.LibraryItems,
        source.Repository,
        source.FileSystem,
        source.Shell,
        source.FolderPicker,
        source.Dialogs,
        source.ElevationPayloads,
        windows);

    private void ShowFloatingBall()
    {
        var viewModel = new FloatingBallViewModel(_services!);
        _ballWindow = new FloatingBallWindow(viewModel, _services!.WindowStyles);
        _ballWindow.Closed += (_, _) => Shutdown();
        _ballWindow.Show();
    }

    private Window CreateMainWindow()
    {
        if (_mainViewModel is null)
        {
            _mainViewModel = new MainViewModel(_services!);
            _mainViewModel.SettingsChanged += () => _ = _ballWindow?.RefreshAsync();
            _ = _mainViewModel.InitializeAsync();
        }

        return new MainWindow(_mainViewModel);
    }

    private async Task RunStartupFlowAsync(string[] args)
    {
        HealthReport? report = null;

        try
        {
            report = await Task.Run(() => _services!.Health.Check()).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _services!.Dialogs.ShowError("启动检查失败", ex.Message);
        }

        if (report is not null && report.IsInitialized && report.RequiresFallback)
        {
            // 5.5：仓库盘不可用时自动回退原桌面并提示。
            string? fallbackError = null;
            bool restored = _services!.Settings.Current.FallbackToOriginalDesktop
                && _services.Health.TryRestoreOriginalDesktop(out fallbackError);

            if (restored)
            {
                _services.Dialogs.ShowWarning(
                    "仓库磁盘不可用",
                    "存放桌面的那块盘现在用不了，已经把桌面换回系统默认位置。\n等盘回来了，可以在设置里重新选仓库位置。");
            }
            else if (fallbackError is not null)
            {
                _services.Dialogs.ShowError("仓库磁盘不可用", fallbackError);
            }
        }

        if (report is null || !report.IsInitialized)
        {
            // 4.x：未初始化时先走向导。
            _windowHost!.ShowWizard(allowCancel: true);
            await _ballWindow!.RefreshAsync().ConfigureAwait(true);
        }

        if (!AppServicesLoader.HasFlag(args, "--tray"))
        {
            _windowHost!.ShowMainWindow();
        }
    }
}
