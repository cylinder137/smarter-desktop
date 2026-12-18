using SmartDesktop.App.Composition;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 主程序窗口（DESIGN.md 6.1）：左侧导航 + 右侧内容区，三个页签。
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly IAppServices _services;
    private int _selectedPageIndex;
    private string _healthMessage = string.Empty;
    private bool _hasHealthIssue;

    /// <summary>构造主窗口视图模型。</summary>
    /// <param name="services">依赖集合。</param>
    public MainViewModel(IAppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;

        Desktops = new DesktopsPageViewModel(services);
        Library = new LibraryPageViewModel(services);
        Settings = new SettingsPageViewModel(services);

        ShowDesktopsCommand = new RelayCommand(() => SelectedPageIndex = 0);
        ShowLibraryCommand = new RelayCommand(() => SelectedPageIndex = 1);
        ShowSettingsCommand = new RelayCommand(() => SelectedPageIndex = 2);
        RefreshCommand = new AsyncRelayCommand(RefreshAllAsync, () => IsNotBusy);
        RerunWizardCommand = new RelayCommand(RerunWizard);
        RestoreDesktopCommand = new RelayCommand(RestoreDesktop);

        Settings.SettingsChanged += () => SettingsChanged?.Invoke();
    }

    /// <summary>桌面页。</summary>
    public DesktopsPageViewModel Desktops { get; }

    /// <summary>快捷方式库页。</summary>
    public LibraryPageViewModel Library { get; }

    /// <summary>设置页。</summary>
    public SettingsPageViewModel Settings { get; }

    /// <summary>设置被保存时触发（供悬浮球刷新位置）。</summary>
    public event Action? SettingsChanged;

    /// <summary>当前页签序号（0 桌面 / 1 快捷方式库 / 2 设置）。</summary>
    public int SelectedPageIndex
    {
        get => _selectedPageIndex;
        set
        {
            if (!SetProperty(ref _selectedPageIndex, Math.Clamp(value, 0, 2)))
            {
                return;
            }

            OnPropertyChanged(nameof(IsDesktopsPage));
            OnPropertyChanged(nameof(IsLibraryPage));
            OnPropertyChanged(nameof(IsSettingsPage));

            if (_selectedPageIndex == 1)
            {
                // 7.2.5：每次进入链接库页先做一次轻量对账。
                _ = Library.EnterAsync();
            }
        }
    }

    /// <summary>是否在桌面页。</summary>
    public bool IsDesktopsPage => _selectedPageIndex == 0;

    /// <summary>是否在快捷方式库页。</summary>
    public bool IsLibraryPage => _selectedPageIndex == 1;

    /// <summary>是否在设置页。</summary>
    public bool IsSettingsPage => _selectedPageIndex == 2;

    /// <summary>健康检查提示文案（5.5）。</summary>
    public string HealthMessage
    {
        get => _healthMessage;
        private set => SetProperty(ref _healthMessage, value);
    }

    /// <summary>是否存在健康问题。</summary>
    public bool HasHealthIssue
    {
        get => _hasHealthIssue;
        private set => SetProperty(ref _hasHealthIssue, value);
    }

    /// <summary>切到桌面页。</summary>
    public RelayCommand ShowDesktopsCommand { get; }

    /// <summary>切到快捷方式库页。</summary>
    public RelayCommand ShowLibraryCommand { get; }

    /// <summary>切到设置页。</summary>
    public RelayCommand ShowSettingsCommand { get; }

    /// <summary>刷新当前数据。</summary>
    public AsyncRelayCommand RefreshCommand { get; }

    /// <summary>重新初始化。</summary>
    public RelayCommand RerunWizardCommand { get; }

    /// <summary>恢复系统默认桌面。</summary>
    public RelayCommand RestoreDesktopCommand { get; }

    /// <summary>启动时加载：健康检查 + 首屏数据。</summary>
    /// <returns>异步任务。</returns>
    public async Task InitializeAsync()
    {
        await RefreshHealthAsync().ConfigureAwait(true);
        await Desktops.RefreshAsync().ConfigureAwait(true);
        Settings.Reload();
    }

    /// <summary>重新执行健康检查。</summary>
    /// <returns>异步任务。</returns>
    public async Task RefreshHealthAsync()
    {
        HealthReport? report = null;

        await RunLongOperationAsync(
            (_, _) =>
            {
                report = _services.Health.Check();
                return Task.CompletedTask;
            },
            "正在检查桌面状态…").ConfigureAwait(true);

        if (report is null)
        {
            return;
        }

        HasHealthIssue = !report.IsHealthy;

        if (report.IsHealthy)
        {
            HealthMessage = string.Empty;
            return;
        }

        if (!report.IsInitialized)
        {
            HealthMessage = "还没初始化。点【重新初始化】走一遍向导。";
            return;
        }

        HealthMessage = string.Join("；", report.Issues.Select(i => i.Message));
        if (report.RequiresFallback)
        {
            HealthMessage += "。可以点【恢复默认桌面】先把桌面换回去。";
        }
    }

    private async Task RefreshAllAsync()
    {
        await RefreshHealthAsync().ConfigureAwait(true);
        await Desktops.RefreshAsync().ConfigureAwait(true);

        if (IsLibraryPage)
        {
            await Library.RefreshAsync().ConfigureAwait(true);
        }

        Settings.Reload();
    }

    private void RerunWizard()
    {
        _services.Windows.ShowWizard(allowCancel: true);
        _ = InitializeAsync();
    }

    private void RestoreDesktop()
    {
        if (_services.Health.TryRestoreOriginalDesktop(out string? error))
        {
            _services.Dialogs.ShowInfo("已恢复", "桌面已经换回系统默认位置。");
            _ = RefreshHealthAsync();
        }
        else
        {
            _services.Dialogs.ShowError("没能恢复", error ?? "恢复失败，桌面保持原样。");
        }
    }
}
