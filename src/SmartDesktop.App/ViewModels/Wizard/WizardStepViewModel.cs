using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;

namespace SmartDesktop.App.ViewModels.Wizard;

/// <summary>
/// 向导各步之间共享的上下文（DESIGN.md 第 4 章）。
/// </summary>
/// <remarks>
/// 只放"后面的步骤需要知道"的东西；每一步的撤销信息也记在这里，
/// 保证中断或回退时能还原（4.7）。
/// </remarks>
public sealed class WizardContext
{
    /// <summary>本次向导选定的仓库根目录。</summary>
    public string RootPath { get; set; } = string.Empty;

    /// <summary>初始化前捕获的原始桌面路径（3.4）。</summary>
    public string OriginalDesktopPath { get; set; } = string.Empty;

    /// <summary>进入向导前的仓库根目录，用于回退。</summary>
    public string PreviousRootPath { get; set; } = string.Empty;

    /// <summary>进入向导前的当前桌面 id，用于回退。</summary>
    public string? PreviousCurrentDesktopId { get; set; }

    /// <summary>步骤 4 中"收进仓库"的图标 id，步骤 5 建默认桌面时用。</summary>
    public List<string> CollectedItemIds { get; } = [];

    /// <summary>步骤 5 新建的默认桌面 id；不是本次新建时为 <see langword="null"/>。</summary>
    public string? CreatedDesktopId { get; set; }
}

/// <summary>
/// 一步向导提交后的结果。
/// </summary>
/// <param name="Success">是否成功；失败时向导停在当前步。</param>
/// <param name="Error">失败原因（面向用户的中文文案）。</param>
/// <param name="Report">成功后要展示给用户的报告；无报告时为 <see langword="null"/>。</param>
public sealed record StepOutcome(bool Success, string? Error = null, ReportRequest? Report = null)
{
    /// <summary>成功且无报告。</summary>
    public static StepOutcome Ok(ReportRequest? report = null) => new(true, null, report);

    /// <summary>失败。</summary>
    /// <param name="error">面向用户的中文原因。</param>
    public static StepOutcome Fail(string error) => new(false, error);
}

/// <summary>
/// 向导单步基类。
/// </summary>
/// <remarks>
/// <para>
/// 三个方法的线程约定（8.6 / 8.8）：
/// </para>
/// <list type="bullet">
/// <item><description><see cref="LoadAsync"/> 与 <see cref="CommitAsync"/> 在后台线程执行，只做 IO 与计算，<strong>不弹窗、不改可绑定集合</strong>。</description></item>
/// <item><description><see cref="ApplyLoaded"/> 在 UI 线程执行，把后台读到的数据灌进可绑定集合。</description></item>
/// </list>
/// </remarks>
public abstract class WizardStepViewModel : ViewModelBase
{
    /// <summary>构造步骤。</summary>
    /// <param name="services">依赖集合。</param>
    /// <param name="context">向导共享上下文。</param>
    protected WizardStepViewModel(IAppServices services, WizardContext context)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(context);

        Services = services;
        Context = context;
    }

    /// <summary>步骤标题。</summary>
    public abstract string Title { get; }

    /// <summary>步骤说明（面向用户的文案，6.5）。</summary>
    public abstract string Description { get; }

    /// <summary>依赖集合。</summary>
    protected IAppServices Services { get; }

    /// <summary>向导共享上下文。</summary>
    protected WizardContext Context { get; }

    /// <summary>本步是否已经提交过（提交过才需要回退）。</summary>
    public bool IsCommitted { get; protected set; }

    /// <summary>本步回退后给用户的说明；为空表示无话可说。</summary>
    public string RollbackNote { get; protected set; } = string.Empty;

    /// <summary>后台加载本步需要的数据。</summary>
    /// <param name="progress">进度上报器。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public abstract Task LoadAsync(IProgress<ProgressInfo> progress, CancellationToken ct);

    /// <summary>把后台读到的数据灌进可绑定集合（UI 线程）。</summary>
    public abstract void ApplyLoaded();

    /// <summary>后台执行本步的落盘动作。</summary>
    /// <param name="progress">进度上报器。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>执行结果。</returns>
    public abstract Task<StepOutcome> CommitAsync(IProgress<ProgressInfo> progress, CancellationToken ct);

    /// <summary>回退本步已提交的内容。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>回退说明；完全无话可说时为 <see langword="null"/>。回退失败不阻塞用户返回上一步。</returns>
    public virtual Task<string?> RollbackAsync(CancellationToken ct)
    {
        IsCommitted = false;
        return Task.FromResult<string?>(null);
    }

    /// <summary>标记本步已提交。</summary>
    protected void MarkCommitted()
    {
        IsCommitted = true;
    }
}
