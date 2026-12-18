using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using SmartDesktop.App.Ports;
using SmartDesktop.App.Services;
using SmartDesktop.App.ViewModels;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Views;

/// <summary>
/// 悬浮球窗口（DESIGN.md 2.2 / 5.2 / 8.6）。
/// </summary>
/// <remarks>
/// <para>
/// 窗口属性：无边框、透明、不进任务栏、置顶；
/// <c>WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW</c> 通过 <see cref="IWindowStyleService"/> 端口追加，
/// App 层不出现 P/Invoke（8.4 / 8.8）。
/// </para>
/// <para>
/// 位置：按主显示器工作区百分比换算（T-03：v1 限制在主显示器）；
/// 拖动松手后吸附最近屏幕边缘并落盘（5.2）。
/// </para>
/// </remarks>
public partial class FloatingBallWindow : Window
{
    private static readonly Size BallSize = new(48, 48);

    private readonly FloatingBallViewModel _viewModel;
    private readonly IWindowStyleService _windowStyles;
    private readonly DispatcherTimer _closeTimer;

    /// <summary>构造悬浮球窗口。</summary>
    /// <param name="viewModel">悬浮球视图模型。</param>
    /// <param name="windowStyles">窗口样式端口。</param>
    public FloatingBallWindow(FloatingBallViewModel viewModel, IWindowStyleService windowStyles)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(windowStyles);

        InitializeComponent();

        _viewModel = viewModel;
        _windowStyles = windowStyles;
        DataContext = viewModel;

        _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _closeTimer.Tick += OnCloseTimerTick;

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
    }

    /// <summary>主显示器工作区（设备无关像素）。</summary>
    private static Rect WorkArea => SystemParameters.WorkArea;

    /// <summary>重新读取桌面列表并按设置重新摆放。</summary>
    /// <returns>异步任务。</returns>
    public async Task RefreshAsync()
    {
        await _viewModel.RefreshAsync(WorkArea, BallSize).ConfigureAwait(true);
        ApplyPlacement(_viewModel.Placement);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var helper = new WindowInteropHelper(this);

        // 端口未接通时返回 false：悬浮球照常可用，只是点击会抢焦点。
        _windowStyles.TryApplyFloatingBallStyles(helper.Handle, out _);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyPlacement(_viewModel.Placement);
        await RefreshAsync().ConfigureAwait(true);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FloatingBallViewModel.IsExpanded))
        {
            UpdatePopupPlacement();
        }
    }

    private void OnBallMouseEnter(object sender, MouseEventArgs e)
    {
        _closeTimer.Stop();
        UpdatePopupPlacement();
        _viewModel.IsExpanded = true;
    }

    private void OnBallMouseLeave(object sender, MouseEventArgs e)
    {
        _closeTimer.Start();
    }

    private void OnPopupMouseEnter(object sender, MouseEventArgs e) => _closeTimer.Stop();

    private void OnPopupMouseLeave(object sender, MouseEventArgs e) => _closeTimer.Start();

    private void OnBallMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 1)
        {
            return;
        }

        Point before = new(Left, Top);
        _viewModel.IsExpanded = false;

        try
        {
            // DragMove 由系统接管拖动，跨 DPI 与多显示器都不会算错坐标。
            DragMove();
        }
        catch (InvalidOperationException)
        {
            return;
        }

        Point after = new(Left, Top);

        // 只是点了一下、没有真的拖动：不做吸附，避免点一下球就跳到边上。
        if (Math.Abs(after.X - before.X) < 1 && Math.Abs(after.Y - before.Y) < 1)
        {
            return;
        }

        BallPlacement placement = BallPlacementCalculator.Snap(after, WorkArea, BallSize);
        ApplyPlacement(placement);
        _viewModel.CommitPlacement(placement, WorkArea, BallSize);

        e.Handled = true;
    }

    private void OnCloseTimerTick(object? sender, EventArgs e)
    {
        _closeTimer.Stop();
        _viewModel.IsExpanded = false;
    }

    private void UpdatePopupPlacement()
    {
        bool dockedBottom = _viewModel.Placement.Corner is FloatingBallPosition.BottomLeft
            or FloatingBallPosition.BottomRight;

        ListPopup.Placement = dockedBottom ? System.Windows.Controls.Primitives.PlacementMode.Top
            : System.Windows.Controls.Primitives.PlacementMode.Bottom;
    }

    private void ApplyPlacement(BallPlacement placement)
    {
        Point topLeft = BallPlacementCalculator.ToTopLeft(placement, WorkArea, BallSize);
        Left = topLeft.X;
        Top = topLeft.Y;
    }
}
