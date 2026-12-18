using System.Windows;
using SmartDesktop.App.ViewModels;
using Wpf.Ui.Controls;

namespace SmartDesktop.App.Views;

/// <summary>
/// 通用对话框窗口：确认 / 输入 / 选桌面 / 勾图标 / 报告共用。
/// </summary>
/// <remarks>
/// 窗口本身不含业务判断（8.6），只负责把 <see cref="DialogViewModel"/> 的结果交给
/// <c>DialogService</c>。
/// </remarks>
public partial class DialogWindow : FluentWindow
{
    /// <summary>构造对话框。</summary>
    /// <param name="viewModel">对话框视图模型。</param>
    public DialogWindow(DialogViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();

        DataContext = viewModel;
        viewModel.RequestClose += OnRequestClose;
    }

    private void OnRequestClose()
    {
        if (DataContext is DialogViewModel vm)
        {
            vm.RequestClose -= OnRequestClose;
        }

        Close();
    }
}
