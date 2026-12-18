using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels.Wizard;

/// <summary>
/// 步骤 5：建立默认桌面（DESIGN.md 4.6）。
/// </summary>
/// <remarks>
/// 创建 <c>&lt;root&gt;\默认桌面</c>（已存在则沿用）、设为当前桌面并执行一次切换、
/// 按设置写开机自启、落盘 <c>settings.json</c>。
/// </remarks>
public sealed class CreateDefaultDesktopStepViewModel : WizardStepViewModel
{
    private string _planText = string.Empty;
    private bool _defaultDesktopExists;
    private bool _filesDesktopExists;

    /// <summary>构造步骤 5。</summary>
    /// <param name="services">依赖集合。</param>
    /// <param name="context">向导上下文。</param>
    public CreateDefaultDesktopStepViewModel(IAppServices services, WizardContext context)
        : base(services, context)
    {
    }

    /// <inheritdoc/>
    public override string Title => "建立默认桌面";

    /// <inheritdoc/>
    public override string Description =>
        "最后一步：建一套「默认桌面」并换过去，再按你的设置决定开机要不要自动启动。";

    /// <summary>本步将要做什么的说明。</summary>
    public string PlanText
    {
        get => _planText;
        private set => SetProperty(ref _planText, value);
    }

    /// <inheritdoc/>
    public override Task LoadAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在确认现状…"));

        IReadOnlyList<DesktopDefinition> desktops = Services.Desktops.GetDesktops();

        _defaultDesktopExists = desktops.Any(d =>
            string.Equals(d.DisplayName, RepositoryLayout.DefaultDesktopDisplayName, StringComparison.Ordinal));
        _filesDesktopExists = desktops.Any(d => d.Kind == DesktopKind.Files);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override void ApplyLoaded()
    {
        var lines = new List<string>
        {
            _defaultDesktopExists
                ? $"已经有一套「{RepositoryLayout.DefaultDesktopDisplayName}」，直接沿用。"
                : $"新建一套「{RepositoryLayout.DefaultDesktopDisplayName}」。",
            "把它设为当前桌面，并执行一次切换。",
            Services.Settings.Current.AutoStartEnabled
                ? "开机自动启动：开启（之后可以在设置里关掉）。"
                : "开机自动启动：关闭。"
        };

        if (Context.CollectedItemIds.Count > 0)
        {
            lines.Add($"把刚才收进仓库的 {Context.CollectedItemIds.Count} 个图标放进这套桌面。");
        }

        if (!_filesDesktopExists)
        {
            lines.Add($"注意：还没看到「{Copy.FilesDesktop}」这套桌面，它由仓库初始化负责建立。");
        }

        PlanText = string.Join(Environment.NewLine, lines.Select(l => "· " + l));
    }

    /// <inheritdoc/>
    public override Task<StepOutcome> CommitAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在建默认桌面…"));

        IReadOnlyList<DesktopDefinition> desktops = Services.Desktops.GetDesktops();
        DesktopDefinition? target = desktops.FirstOrDefault(d =>
            string.Equals(d.DisplayName, RepositoryLayout.DefaultDesktopDisplayName, StringComparison.Ordinal));

        var lines = new List<string>();

        if (target is null)
        {
            target = Services.Desktops.Create(
                RepositoryLayout.DefaultDesktopDisplayName,
                Context.CollectedItemIds.Count > 0 ? Context.CollectedItemIds : null);

            Context.CreatedDesktopId = target.Id;
            lines.Add($"已新建「{target.DisplayName}」。");
        }
        else if (Context.CollectedItemIds.Count > 0)
        {
            Services.DesktopLinks.AddShortcuts(target.Id, Context.CollectedItemIds);
            lines.Add($"已沿用现有的「{target.DisplayName}」。");
        }

        progress.Report(new ProgressInfo("正在换到默认桌面…"));

        if (!Services.Desktops.SwitchTo(target.Id, out string? error))
        {
            return Task.FromResult(StepOutcome.Fail(error ?? "没能换到默认桌面，桌面保持原样。"));
        }

        progress.Report(new ProgressInfo("正在保存设置…"));

        AppSettings settings = Services.Settings.Current;

        if (settings.AutoStartEnabled)
        {
            Services.Startup.Enable();
        }
        else
        {
            Services.Startup.Disable();
        }

        Services.Settings.Save(settings with { CurrentDesktopId = target.Id });

        lines.Add($"当前桌面已换成「{target.DisplayName}」。");
        lines.Add(settings.AutoStartEnabled ? "开机自动启动已开启。" : "开机自动启动已关闭。");

        if (!_filesDesktopExists)
        {
            lines.Add($"「{Copy.FilesDesktop}」这套桌面还没建立，初始化契约补齐后会自动出现。");
        }

        MarkCommitted();
        RollbackNote = "回退会删掉这次新建的默认桌面（里面的文件会保留），并把桌面换回原来的位置。";

        return Task.FromResult(StepOutcome.Ok(new ReportRequest(
            "初始化完成",
            "以后用右下角的悬浮球就能换桌面；想管理桌面，点悬浮球里的【管理桌面】。",
            lines)));
    }

    /// <inheritdoc/>
    public override Task<string?> RollbackAsync(CancellationToken ct)
    {
        IsCommitted = false;

        var notes = new List<string>();

        try
        {
            if (Context.CreatedDesktopId is { } createdId)
            {
                Services.Desktops.Delete(createdId, keepFiles: true);
                Context.CreatedDesktopId = null;
                notes.Add("这次新建的默认桌面已删除，里面的文件保留在文件仓库。");
            }

            if (Services.Health.TryRestoreOriginalDesktop(out string? error))
            {
                notes.Add("桌面已换回原来的位置。");
            }
            else if (error is not null)
            {
                notes.Add($"桌面没能换回原来的位置：{error}");
            }

            AppSettings settings = Services.Settings.Current;
            Services.Settings.Save(settings with
            {
                CurrentDesktopId = Context.PreviousCurrentDesktopId,
                RootPath = string.IsNullOrWhiteSpace(Context.PreviousRootPath) ? settings.RootPath : Context.PreviousRootPath
            });
        }
        catch (Exception ex)
        {
            notes.Add($"回退过程中出了点问题：{ex.Message}");
        }

        return Task.FromResult<string?>(notes.Count == 0 ? null : string.Join(Environment.NewLine, notes));
    }
}
