using System.Collections.ObjectModel;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.App.ViewModels.Wizard;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 初始化向导（DESIGN.md 第 4 章）：5 步，每步可回退，失败可中断且不破坏系统状态。
/// </summary>
/// <remarks>
/// <para>
/// 步骤顺序：选择仓库位置 → 把桌面上的大文件挪走 → 把图标收进仓库 → 收拾公共桌面 → 建立默认桌面。
/// </para>
/// <para>
/// 「下一步」= 后台执行本步的落盘动作，成功后进入下一步；
/// 「上一步」= 先回退本步已提交的内容（回退失败不阻塞返回），再回到上一步；
/// 「中断」= 停在当前状态，已完成的步骤保持不变，用户可以随时重新走向导。
/// </para>
/// </remarks>
public sealed class WizardViewModel : ViewModelBase
{
    private readonly IAppServices _services;
    private int _currentIndex;
    private bool _isCompleted;
    private bool _isCancelled;
    private bool _allowCancel = true;

    /// <summary>构造向导。</summary>
    /// <param name="services">依赖集合。</param>
    public WizardViewModel(IAppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;

        var context = new WizardContext();

        Steps =
        [
            new ChooseRootStepViewModel(services, context),
            new MoveFilesStepViewModel(services, context),
            new CollectShortcutsStepViewModel(services, context),
            new PublicDesktopStepViewModel(services, context),
            new CreateDefaultDesktopStepViewModel(services, context)
        ];

        NextCommand = new AsyncRelayCommand(NextAsync, () => IsNotBusy);
        BackCommand = new AsyncRelayCommand(BackAsync, () => IsNotBusy && CanGoBack);
        AbortCommand = new RelayCommand(Abort, () => IsNotBusy && AllowCancel);
    }

    /// <summary>全部步骤。</summary>
    public IReadOnlyList<WizardStepViewModel> Steps { get; }

    /// <summary>当前步骤序号。</summary>
    public int CurrentIndex
    {
        get => _currentIndex;
        private set
        {
            if (SetProperty(ref _currentIndex, value))
            {
                OnPropertiesChanged(nameof(CurrentStep), nameof(StepCounterText), nameof(CanGoBack), nameof(IsLastStep), nameof(NextButtonText));
                BackCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>当前步骤。</summary>
    public WizardStepViewModel CurrentStep => Steps[_currentIndex];

    /// <summary>步骤序号文案。</summary>
    public string StepCounterText => $"第 {CurrentIndex + 1} 步 / 共 {Steps.Count} 步";

    /// <summary>是否可以返回上一步。</summary>
    public bool CanGoBack => _currentIndex > 0;

    /// <summary>是否最后一步。</summary>
    public bool IsLastStep => _currentIndex == Steps.Count - 1;

    /// <summary>「下一步」按钮文案。</summary>
    public string NextButtonText => IsLastStep ? "完成" : "下一步";

    /// <summary>是否允许中途退出。</summary>
    public bool AllowCancel
    {
        get => _allowCancel;
        set
        {
            if (SetProperty(ref _allowCancel, value))
            {
                AbortCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>向导是否已完整走完。</summary>
    public bool IsCompleted
    {
        get => _isCompleted;
        private set => SetProperty(ref _isCompleted, value);
    }

    /// <summary>用户是否中途退出。</summary>
    public bool IsCancelled
    {
        get => _isCancelled;
        private set => SetProperty(ref _isCancelled, value);
    }

    /// <summary>【下一步 / 完成】。</summary>
    public AsyncRelayCommand NextCommand { get; }

    /// <summary>【上一步】。</summary>
    public AsyncRelayCommand BackCommand { get; }

    /// <summary>【中断】。</summary>
    public RelayCommand AbortCommand { get; }

    /// <summary>加载第一步。</summary>
    /// <returns>异步任务。</returns>
    public async Task StartAsync()
    {
        CurrentIndex = 0;
        await LoadCurrentStepAsync().ConfigureAwait(true);
    }

    private async Task NextAsync()
    {
        if (IsBusy)
        {
            return;
        }

        WizardStepViewModel step = CurrentStep;
        StepOutcome? outcome = null;

        bool completed = await RunLongOperationAsync(
            async (progress, ct) =>
            {
                outcome = await step.CommitAsync(progress, ct).ConfigureAwait(false);
            },
            $"正在执行：{step.Title}").ConfigureAwait(true);

        if (!completed)
        {
            // 被取消或抛异常：停在当前步，系统状态未被改动。
            return;
        }

        if (outcome is null)
        {
            return;
        }

        if (!outcome.Success)
        {
            _services.Dialogs.ShowError(step.Title, outcome.Error ?? "这一步没能完成。");
            return;
        }

        if (outcome.Report is not null)
        {
            _services.Dialogs.ShowReport(outcome.Report);
        }

        if (IsLastStep)
        {
            IsCompleted = true;
            StatusMessage = "初始化完成。";
            return;
        }

        CurrentIndex++;
        await LoadCurrentStepAsync().ConfigureAwait(true);
    }

    private async Task BackAsync()
    {
        if (IsBusy || !CanGoBack)
        {
            return;
        }

        WizardStepViewModel step = CurrentStep;
        string? note = null;

        if (step.IsCommitted)
        {
            await RunLongOperationAsync(
                async (_, ct) => note = await step.RollbackAsync(ct).ConfigureAwait(false),
                $"正在回退：{step.Title}").ConfigureAwait(true);

            if (!string.IsNullOrWhiteSpace(note))
            {
                _services.Dialogs.ShowInfo("已回退", note!);
            }
        }

        CurrentIndex--;
        await LoadCurrentStepAsync().ConfigureAwait(true);
    }

    private void Abort()
    {
        if (!AllowCancel)
        {
            return;
        }

        bool confirmed = _services.Dialogs.Confirm(new ConfirmRequest(
            "中断初始化",
            "现在就停下来吗？\n\n已经做完的步骤会保留，你的桌面和文件不会被改动；" +
            "想继续的话随时可以再打开向导。",
            "先停下",
            "继续做"));

        if (confirmed)
        {
            IsCancelled = true;
        }
    }

    private async Task LoadCurrentStepAsync()
    {
        WizardStepViewModel step = CurrentStep;

        bool ok = await RunLongOperationAsync(
            (progress, ct) => step.LoadAsync(progress, ct),
            $"正在准备：{step.Title}").ConfigureAwait(true);

        // 集合变更必须回到 UI 线程做。
        step.ApplyLoaded();

        if (!ok)
        {
            StatusMessage = "这一步的数据没能准备好，可以重试或返回上一步。";
        }
    }
}
