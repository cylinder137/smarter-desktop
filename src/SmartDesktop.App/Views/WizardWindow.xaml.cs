using System.ComponentModel;
using System.Windows;
using SmartDesktop.App.ViewModels;
using Wpf.Ui.Controls;

namespace SmartDesktop.App.Views;

/// <summary>
/// 初始化向导窗口（DESIGN.md 第 4 章）。
/// </summary>
/// <remarks>
/// 窗口只负责显示与关闭；步骤逻辑全在 <see cref="WizardViewModel"/> 与各步骤视图模型里。
/// </remarks>
public partial class WizardWindow : FluentWindow
{
    private readonly WizardViewModel _viewModel;

    /// <summary>构造向导窗口。</summary>
    /// <param name="viewModel">向导视图模型。</param>
    public WizardWindow(WizardViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();

        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += OnLoaded;
    }

    /// <summary>是否允许用户中途退出。</summary>
    public bool AllowCancel
    {
        get => _viewModel.AllowCancel;
        set => _viewModel.AllowCancel = value;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.StartAsync().ConfigureAwait(true);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(WizardViewModel.IsCompleted) or nameof(WizardViewModel.IsCancelled)))
        {
            return;
        }

        if (_viewModel.IsCompleted)
        {
            DialogResult = true;
        }
        else if (_viewModel.IsCancelled)
        {
            DialogResult = false;
        }
    }
}
