using System.Windows;
using System.Windows.Input;
using SmartDesktop.App.ViewModels;
using Wpf.Ui.Controls;

namespace SmartDesktop.App.Views;

/// <summary>
/// 主程序窗口（DESIGN.md 6.1）。
/// </summary>
/// <remarks>
/// Code-Behind 只做纯视图层的事：拖拽手势与事件转发（8.4：不在 Code-Behind 中调用 P/Invoke）。
/// 业务动作全部落到 <see cref="DesktopsPageViewModel"/>。
/// </remarks>
public partial class MainWindow : FluentWindow
{
    private Point _dragStartPoint;
    private LibraryItemViewModel? _dragCandidate;

    /// <summary>构造主窗口。</summary>
    /// <param name="viewModel">主窗口视图模型。</param>
    public MainWindow(MainViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();

        DataContext = viewModel;
    }

    private DesktopsPageViewModel? DesktopsPage => (DataContext as MainViewModel)?.Desktops;

    private void OnLibraryItemPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
        _dragCandidate = (sender as FrameworkElement)?.DataContext as LibraryItemViewModel;
    }

    private void OnLibraryItemMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragCandidate is null)
        {
            return;
        }

        Point current = e.GetPosition(null);
        Vector delta = current - _dragStartPoint;

        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        // 6.2：把链接库条目拖到某个桌面行上。
        string id = _dragCandidate.Id;
        _dragCandidate = null;

        DragDrop.DoDragDrop((DependencyObject)sender, id, DragDropEffects.Copy);
    }

    private void OnDesktopRowDragEnter(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.Text))
        {
            e.Effects = DragDropEffects.None;
            return;
        }

        e.Effects = DragDropEffects.Copy;
        SetDropTarget(sender, true);
        e.Handled = true;
    }

    private void OnDesktopRowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.Text) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDesktopRowDragLeave(object sender, DragEventArgs e) => SetDropTarget(sender, false);

    private void OnDesktopRowDrop(object sender, DragEventArgs e)
    {
        SetDropTarget(sender, false);

        if (!e.Data.GetDataPresent(DataFormats.Text))
        {
            return;
        }

        if ((sender as FrameworkElement)?.DataContext is not DesktopRowViewModel row)
        {
            return;
        }

        string? id = e.Data.GetData(DataFormats.Text) as string;
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        DesktopsPage?.DropLinksOnRow(row.Id, [id!]);
        e.Handled = true;
    }

    private static void SetDropTarget(object sender, bool isTarget)
    {
        if ((sender as FrameworkElement)?.DataContext is DesktopRowViewModel row)
        {
            row.IsDropTarget = isTarget;
        }
    }
}
