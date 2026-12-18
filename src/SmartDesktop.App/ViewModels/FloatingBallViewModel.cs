using System.Collections.ObjectModel;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Services;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 悬浮球（DESIGN.md 5.2）。
/// </summary>
/// <remarks>
/// 鼠标进入展开桌面列表（当前桌面高亮 + 显示名 + 图标数），底部固定【管理桌面】；
/// 点击某项执行切换；位置按百分比记录并吸附最近屏幕边缘。
/// 视图层只负责窗口样式与鼠标事件，切换与位置换算都在这里或 <see cref="BallPlacementCalculator"/>。
/// </remarks>
public sealed class FloatingBallViewModel : ViewModelBase
{
    private readonly IAppServices _services;
    private bool _isExpanded;
    private bool _isWarning;
    private BallPlacement _placement = BallPlacement.Default;

    /// <summary>构造悬浮球视图模型。</summary>
    /// <param name="services">依赖集合。</param>
    public FloatingBallViewModel(IAppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;

        SwitchCommand = new AsyncRelayCommand(SwitchAsync, _ => IsNotBusy);
        ManageCommand = new RelayCommand(() => _services.Windows.ShowMainWindow());
        ExitCommand = new RelayCommand(() => _services.Windows.RequestShutdown());
    }

    /// <summary>桌面列表。</summary>
    public ObservableCollection<BallDesktopItem> Desktops { get; } = [];

    /// <summary>是否展开列表。</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    /// <summary>是否处于警示态（健康检查发现问题，5.5）。</summary>
    public bool IsWarning
    {
        get => _isWarning;
        private set => SetProperty(ref _isWarning, value);
    }

    /// <summary>警示态提示文案。</summary>
    public string WarningText { get; private set; } = string.Empty;

    /// <summary>当前停靠位置（百分比）。</summary>
    public BallPlacement Placement
    {
        get => _placement;
        private set => SetProperty(ref _placement, value);
    }

    /// <summary>点击某个桌面 → 切换。</summary>
    public AsyncRelayCommand SwitchCommand { get; }

    /// <summary>【管理桌面】。</summary>
    public RelayCommand ManageCommand { get; }

    /// <summary>退出程序。</summary>
    public RelayCommand ExitCommand { get; }

    /// <summary>重新读取桌面列表、当前桌面与健康状态。</summary>
    /// <param name="workArea">主显示器工作区（设备无关像素）。</param>
    /// <param name="ballSize">悬浮球窗口尺寸。</param>
    /// <returns>异步任务。</returns>
    public async Task RefreshAsync(System.Windows.Rect workArea, System.Windows.Size ballSize)
    {
        var desktops = new List<DesktopDefinition>();
        string? currentId = null;
        HealthReport? health = null;

        await RunLongOperationAsync(
            (_, _) =>
            {
                desktops.AddRange(_services.Desktops.GetDesktops());
                currentId = _services.Settings.Current.CurrentDesktopId;
                health = _services.Health.Check();
                return Task.CompletedTask;
            },
            "正在读取桌面…").ConfigureAwait(true);

        Desktops.Clear();
        foreach (DesktopDefinition desktop in desktops)
        {
            BallDesktopItem? item = null;
            item = new BallDesktopItem(
                desktop.Id,
                desktop.DisplayName,
                desktop.ShortcutIds.Count,
                desktop.Id == currentId,
                new AsyncRelayCommand(() => SwitchAsync(item!)));

            Desktops.Add(item);
        }

        Placement = BallPlacementCalculator.FromSettings(_services.Settings.Current.FloatingBall, workArea, ballSize);

        bool warning = health is { IsHealthy: false } && health.IsInitialized;
        IsWarning = warning;
        WarningText = warning && health is not null
            ? string.Join("；", health.Issues.Select(i => i.Message))
            : string.Empty;

        OnPropertyChanged(nameof(WarningText));
    }

    /// <summary>把拖动后的位置落盘（按停靠角 + 像素偏移写回设置）。</summary>
    /// <param name="placement">吸附后的位置。</param>
    /// <param name="workArea">主显示器工作区。</param>
    /// <param name="ballSize">悬浮球窗口尺寸。</param>
    public void CommitPlacement(BallPlacement placement, System.Windows.Rect workArea, System.Windows.Size ballSize)
    {
        ArgumentNullException.ThrowIfNull(placement);

        Placement = placement;

        try
        {
            AppSettings settings = _services.Settings.Current;
            FloatingBallSettings updated = BallPlacementCalculator.ToSettings(placement, settings.FloatingBall, workArea, ballSize);
            _services.Settings.Save(settings with { FloatingBall = updated });
        }
        catch (Exception ex)
        {
            _services.Dialogs.ShowError("没能记住位置", ex.Message);
        }
    }

    private async Task SwitchAsync(object? parameter)
    {
        BallDesktopItem? item = parameter as BallDesktopItem;
        if (item is null || item.IsCurrent)
        {
            return;
        }

        bool switched = false;
        string? error = null;

        await RunLongOperationAsync(
            (_, _) =>
            {
                switched = _services.Desktops.SwitchTo(item.Id, out error);
                return Task.CompletedTask;
            },
            $"正在换到「{item.DisplayName}」…").ConfigureAwait(true);

        if (!switched)
        {
            _services.Dialogs.ShowError("没能换桌面", error ?? "换桌面失败了，桌面保持原样。");
        }

        IsExpanded = false;
    }
}
