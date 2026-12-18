using System.Windows;
using SmartDesktop.App.Ports;

namespace SmartDesktop.App.Services;

/// <summary>
/// <see cref="IWindowHost"/> 的 WPF 实现：负责主窗口与向导窗口的创建、显示与复用。
/// </summary>
/// <remarks>
/// 窗口工厂由 App 启动流程在依赖装配完成后注入（<see cref="Configure"/>），
/// 这样 <c>IAppServices</c> 与窗口之间不会出现循环构造。
/// </remarks>
public sealed class WindowHost : IWindowHost
{
    private Func<Window>? _mainWindowFactory;
    private Func<Window>? _wizardFactory;
    private Window? _mainWindow;

    /// <summary>注入窗口工厂。</summary>
    /// <param name="mainWindowFactory">创建主窗口（每次调用都应返回新实例或复用实例）。</param>
    /// <param name="wizardFactory">创建向导窗口。</param>
    public void Configure(Func<Window> mainWindowFactory, Func<Window> wizardFactory)
    {
        ArgumentNullException.ThrowIfNull(mainWindowFactory);
        ArgumentNullException.ThrowIfNull(wizardFactory);

        _mainWindowFactory = mainWindowFactory;
        _wizardFactory = wizardFactory;
    }

    /// <summary>已创建的主窗口（未创建时为 <see langword="null"/>）。</summary>
    public Window? MainWindow => _mainWindow;

    /// <inheritdoc/>
    public void ShowMainWindow()
    {
        if (_mainWindowFactory is null)
        {
            return;
        }

        if (_mainWindow is null || !_mainWindow.IsLoaded)
        {
            _mainWindow = _mainWindowFactory();
            _mainWindow.Closed += (_, _) => _mainWindow = null;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    /// <inheritdoc/>
    public bool ShowWizard(bool allowCancel)
    {
        if (_wizardFactory is null)
        {
            return false;
        }

        Window wizard = _wizardFactory();

        if (wizard is Views.WizardWindow typed)
        {
            typed.AllowCancel = allowCancel;
        }

        Window? owner = _mainWindow is { IsVisible: true } ? _mainWindow : Application.Current?.MainWindow;
        if (owner is not null && !ReferenceEquals(owner, wizard))
        {
            wizard.Owner = owner;
        }

        return wizard.ShowDialog() == true;
    }

    /// <inheritdoc/>
    public void RequestShutdown() => Application.Current?.Shutdown();
}
