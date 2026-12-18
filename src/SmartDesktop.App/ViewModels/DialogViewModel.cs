using System.Collections.ObjectModel;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 桌面选择对话框中的一项。
/// </summary>
/// <param name="Id">桌面 id。</param>
/// <param name="DisplayName">显示名。</param>
public sealed record DesktopOptionViewModel(string Id, string DisplayName);

/// <summary>
/// 链接勾选面板中的一行。
/// </summary>
public sealed class LinkPickerItemViewModel : ObservableObject
{
    private bool _isSelected;

    /// <summary>构造行视图模型。</summary>
    /// <param name="id">条目 id。</param>
    /// <param name="displayName">显示名。</param>
    /// <param name="targetPath">指向位置。</param>
    /// <param name="isCommon">是否为通用项。</param>
    /// <param name="isBroken">这个图标是否用不了了。</param>
    /// <param name="isSelected">初始是否勾选。</param>
    public LinkPickerItemViewModel(string id, string displayName, string targetPath, bool isCommon, bool isBroken, bool isSelected)
    {
        Id = id;
        DisplayName = displayName;
        TargetPath = targetPath;
        IsCommon = isCommon;
        IsBroken = isBroken;
        _isSelected = isSelected;
    }

    /// <summary>条目 id。</summary>
    public string Id { get; }

    /// <summary>显示名。</summary>
    public string DisplayName { get; }

    /// <summary>指向位置。</summary>
    public string TargetPath { get; }

    /// <summary>是否为"所有人都能看到的桌面图标"。</summary>
    public bool IsCommon { get; }

    /// <summary>这个图标是否用不了了。</summary>
    public bool IsBroken { get; }

    /// <summary>状态文案。</summary>
    public string StatusText => IsBroken ? Copy.BrokenIcon : string.Empty;

    /// <summary>是否勾选。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// 通用对话框视图模型：确认 / 输入 / 选桌面 / 勾图标 / 报告共用一个窗口。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 8.6「弹窗一律用 MVVM 对话框服务抽象」：
/// ViewModel 只认 <c>IDialogService</c>，窗口由 <c>DialogService</c> 创建。
/// </remarks>
public sealed class DialogViewModel : ObservableObject
{
    private string _inputText = string.Empty;
    private string? _validationError;
    private DesktopOptionViewModel? _selectedDesktopOption;

    /// <summary>构造对话框视图模型。</summary>
    /// <param name="title">标题。</param>
    /// <param name="message">正文。</param>
    public DialogViewModel(string title, string message)
    {
        Title = title;
        Message = message;

        AcceptCommand = new RelayCommand(Accept);
        CancelCommand = new RelayCommand(() => RequestClose?.Invoke());
    }

    /// <summary>请求关闭窗口。</summary>
    public event Action? RequestClose;

    /// <summary>标题。</summary>
    public string Title { get; }

    /// <summary>正文。</summary>
    public string Message { get; }

    /// <summary>确认按钮文案。</summary>
    public string AcceptText { get; set; } = "确定";

    /// <summary>取消按钮文案。</summary>
    public string CancelText { get; set; } = "取消";

    /// <summary>是否显示取消按钮。</summary>
    public bool ShowCancel { get; set; } = true;

    /// <summary>是否为危险操作（确认按钮用警示色）。</summary>
    public bool IsDangerous { get; set; }

    /// <summary>是否显示输入框。</summary>
    public bool IsInput { get; set; }

    /// <summary>输入框内容。</summary>
    public string InputText
    {
        get => _inputText;
        set
        {
            if (SetProperty(ref _inputText, value))
            {
                ValidationError = null;
            }
        }
    }

    /// <summary>输入校验错误；通过时为 <see langword="null"/>。</summary>
    public string? ValidationError
    {
        get => _validationError;
        private set => SetProperty(ref _validationError, value);
    }

    /// <summary>输入校验函数。</summary>
    public Func<string, string?>? Validate { get; set; }

    /// <summary>是否显示桌面选择列表。</summary>
    public bool IsChooseDesktop { get; set; }

    /// <summary>可选桌面。</summary>
    public ObservableCollection<DesktopOptionViewModel> DesktopOptions { get; } = [];

    /// <summary>选中的桌面。</summary>
    public DesktopOptionViewModel? SelectedDesktopOption
    {
        get => _selectedDesktopOption;
        set => SetProperty(ref _selectedDesktopOption, value);
    }

    /// <summary>是否显示图标勾选面板。</summary>
    public bool IsPickLinks { get; set; }

    /// <summary>通用项（所有人都能看到的桌面图标）。</summary>
    public ObservableCollection<LinkPickerItemViewModel> CommonLinks { get; } = [];

    /// <summary>普通条目。</summary>
    public ObservableCollection<LinkPickerItemViewModel> NormalLinks { get; } = [];

    /// <summary>是否显示报告明细。</summary>
    public bool IsReport { get; set; }

    /// <summary>报告明细行。</summary>
    public ObservableCollection<string> ReportLines { get; } = [];

    /// <summary>用户是否点了确认。</summary>
    public bool IsAccepted { get; private set; }

    /// <summary>【确认】。</summary>
    public RelayCommand AcceptCommand { get; }

    /// <summary>【取消】。</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>当前勾选的条目 id。</summary>
    /// <returns>勾选的条目 id 列表。</returns>
    public IReadOnlyList<string> GetSelectedLinkIds() =>
        CommonLinks.Concat(NormalLinks).Where(i => i.IsSelected).Select(i => i.Id).ToList();

    private void Accept()
    {
        if (IsInput && Validate is not null)
        {
            string? error = Validate(InputText);
            if (error is not null)
            {
                ValidationError = error;
                return;
            }
        }

        if (IsChooseDesktop && SelectedDesktopOption is null)
        {
            ValidationError = "先选一套桌面。";
            return;
        }

        IsAccepted = true;
        RequestClose?.Invoke();
    }
}
