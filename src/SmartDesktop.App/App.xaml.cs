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
            // 提权子进程入口（B 轨交付，DESIGN.md 2.2 / 7.5）。
            // App 层不得直接引用 ElevatedApplyRunner（8.4），因此按方法名反射调用组合根入口。
            if (!AppServicesLoader.TryRunElevatedApply(args, out int exitCode))
            {
                exitCode = 1;
            }

            Shutdown(exitCode);
            return;
        }

        if (!SingleInstance.TryAcquire(out _singleInstance) || _singleInstance is null)
        {
            // 2.2：第二个实例把激活参数转发给已有实例，然后直接退出。
            SingleInstance.TryForward(args, TimeSpan.FromSeconds(3));
            Shutdown();
            return;
        }

        _windowHost = new WindowHost();

        IAppServices loaded;
        try
        {
            // 延迟解析：未初始化或某项能力未交付都不再让进程退出，改为用到时才报。
            loaded = AppServicesLoader.LoadForStartup(args, _windowHost);
        }
        catch (AppServicesUnavailableException ex)
        {
            MessageBox.Show(ex.Message, Copy.NotReady, MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        _services = loaded;

        _windowHost.Configure(CreateMainWindow, () => new WizardWindow(new WizardViewModel(_services!)));

        ThemeManager.Apply(AppTheme.System);

        _singleInstance.StartListening(_ => Dispatcher.Invoke(() => _windowHost.ShowMainWindow()));

        // 悬浮球与主窗口都依赖仓库根目录，未初始化时取不到；
        // 因此改由 RunStartupFlowAsync 在确认已初始化之后再创建。
        await RunStartupFlowAsync(args).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void ShowFloatingBall()
    {
        if (_ballWindow is not null)
        {
            return;
        }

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
        HealthReport? report = await TryCheckHealthAsync().ConfigureAwait(true);

        if (report is null || !report.IsInitialized)
        {
            // 4.x：未初始化时先走向导。
            // 此时不创建悬浮球与主窗口：二者都要读仓库根目录，未初始化时取不到。
            _windowHost!.ShowWizard(allowCancel: true);

            // 向导第 1 步建好仓库后，延迟解析的契约即可成功；重新检查一次。
            report = await TryCheckHealthAsync().ConfigureAwait(true);
        }

        if (report is null || !report.IsInitialized)
        {
            // 向导被中断且仓库仍未建好：没有可管理的桌面，直接退出。
            _services!.Dialogs.ShowInfo(
                "还没初始化",
                "初始化没有完成，程序先退出了。\n下次打开时会重新走向导。");

            Shutdown();
            return;
        }

        if (report.RequiresFallback)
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

        ShowFloatingBall();

        if (!AppServicesLoader.HasFlag(args, "--tray"))
        {
            _windowHost!.ShowMainWindow();
        }
    }

    /// <summary>执行一次健康检查；未初始化导致契约取不到时返回 <see langword="null"/>。</summary>
    /// <returns>检查结果；仓库尚未初始化时为 <see langword="null"/>。</returns>
    private async Task<HealthReport?> TryCheckHealthAsync()
    {
        try
        {
            return await Task.Run(() => _services!.Health.Check()).ConfigureAwait(true);
        }
        catch (AppServicesUnavailableException)
        {
            // 未初始化：需要仓库根目录的契约取不到，健康检查本身跑不起来。
            // 这不是故障，按 4.x 走向导。
            return null;
        }
        catch (Exception ex)
        {
            _services!.Dialogs.ShowError("启动检查失败", ex.Message);
            return null;
        }
    }
}
