using System.Windows.Controls;

namespace SmartDesktop.App.Controls;

/// <summary>
/// 长耗时操作的状态条：进度 + 说明 + 取消。
/// </summary>
/// <remarks>
/// 只做绑定，不含逻辑；绑定目标是当前 DataContext 上的
/// <c>IsBusy</c> / <c>StatusMessage</c> / <c>ProgressPercent</c> /
/// <c>IsProgressIndeterminate</c> / <c>CancelCommand</c>（见 <c>ViewModelBase</c>）。
/// </remarks>
public partial class OperationStatusBar : UserControl
{
    /// <summary>构造控件。</summary>
    public OperationStatusBar()
    {
        InitializeComponent();
    }
}
