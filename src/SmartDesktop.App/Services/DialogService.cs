using System.Windows;
using SmartDesktop.App.Ports;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.App.ViewModels;
using SmartDesktop.App.Views;

namespace SmartDesktop.App.Services;

/// <summary>
/// <see cref="IDialogService"/> 的 WPF 实现：把请求翻译成 <see cref="DialogViewModel"/> 并模态显示。
/// </summary>
/// <remarks>
/// 全部方法必须在 UI 线程调用；ViewModel 只依赖接口，不接触窗口类型（8.6）。
/// </remarks>
public sealed class DialogService : IDialogService
{
    /// <inheritdoc/>
    public void ShowInfo(string title, string message) => ShowMessage(title, message, "知道了");

    /// <inheritdoc/>
    public void ShowWarning(string title, string message) => ShowMessage(title, message, "知道了");

    /// <inheritdoc/>
    public void ShowError(string title, string message) => ShowMessage(title, message, "知道了");

    /// <inheritdoc/>
    public bool Confirm(ConfirmRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var vm = new DialogViewModel(request.Title, request.Message)
        {
            AcceptText = request.AcceptText,
            CancelText = request.CancelText,
            IsDangerous = request.IsDangerous,
            ShowCancel = true
        };

        return Show(vm) && vm.IsAccepted;
    }

    /// <inheritdoc/>
    public string? Input(InputRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var vm = new DialogViewModel(request.Title, request.Prompt)
        {
            AcceptText = request.AcceptText,
            IsInput = true,
            InputText = request.DefaultValue,
            Validate = request.Validate
        };

        return Show(vm) && vm.IsAccepted ? vm.InputText : null;
    }

    /// <inheritdoc/>
    public string? ChooseDesktop(ChooseDesktopRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var vm = new DialogViewModel(request.Title, request.Prompt)
        {
            AcceptText = "确定",
            IsChooseDesktop = true
        };

        foreach ((string id, string displayName) in request.Options)
        {
            vm.DesktopOptions.Add(new DesktopOptionViewModel(id, displayName));
        }

        vm.SelectedDesktopOption = vm.DesktopOptions.FirstOrDefault();

        return Show(vm) && vm.IsAccepted ? vm.SelectedDesktopOption?.Id : null;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string>? PickLinks(LinkPickerRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var vm = new DialogViewModel(request.Title, request.Prompt)
        {
            AcceptText = "保存",
            IsPickLinks = true
        };

        foreach (LinkPickerItem item in request.Items)
        {
            var row = new LinkPickerItemViewModel(
                item.Id,
                item.DisplayName,
                item.TargetPath,
                item.IsCommon,
                item.IsBroken,
                request.SelectedIds.Contains(item.Id));

            if (item.IsCommon)
            {
                vm.CommonLinks.Add(row);
            }
            else
            {
                vm.NormalLinks.Add(row);
            }
        }

        return Show(vm) && vm.IsAccepted ? vm.GetSelectedLinkIds() : null;
    }

    /// <inheritdoc/>
    public void ShowReport(ReportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var vm = new DialogViewModel(request.Title, request.Summary)
        {
            AcceptText = request.AcceptText,
            ShowCancel = false,
            IsReport = request.Lines.Count > 0
        };

        foreach (string line in request.Lines)
        {
            vm.ReportLines.Add(line);
        }

        Show(vm);
    }

    private static void ShowMessage(string title, string message, string acceptText)
    {
        var vm = new DialogViewModel(title, message)
        {
            AcceptText = acceptText,
            ShowCancel = false
        };

        Show(vm);
    }

    private static bool Show(DialogViewModel vm)
    {
        var window = new DialogWindow(vm);

        Window? owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
            ?? Application.Current?.MainWindow;

        if (owner is not null && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
        }

        window.ShowDialog();
        return true;
    }
}
