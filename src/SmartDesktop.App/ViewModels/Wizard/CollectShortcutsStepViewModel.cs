using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels.Wizard;

/// <summary>
/// 步骤 3：收集快捷方式（DESIGN.md 4.4）。
/// </summary>
/// <remarks>
/// 扫描我的桌面、公共桌面和已有的桌面目录，解析每个图标的目标，
/// 与仓库比对后去重、取最新副本；此前被移除的图标不回填，只在报告里提示。
/// </remarks>
public sealed class CollectShortcutsStepViewModel : WizardStepViewModel
{
    private readonly List<string> _roots = [];
    private string _sourcesText = string.Empty;

    /// <summary>构造步骤 3。</summary>
    /// <param name="services">依赖集合。</param>
    /// <param name="context">向导上下文。</param>
    public CollectShortcutsStepViewModel(IAppServices services, WizardContext context)
        : base(services, context)
    {
    }

    /// <inheritdoc/>
    public override string Title => "把图标收进仓库";

    /// <inheritdoc/>
    public override string Description =>
        $"把桌面上的图标整理进{Copy.LibraryName}。{Copy.LibraryFirstTimeHint}";

    /// <summary>扫描来源说明。</summary>
    public string SourcesText
    {
        get => _sourcesText;
        private set => SetProperty(ref _sourcesText, value);
    }

    /// <inheritdoc/>
    public override Task LoadAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在确认要扫描哪些位置…"));

        _roots.Clear();
        _roots.Add(Services.KnownFolders.GetDesktopPath());
        _roots.Add(Services.KnownFolders.GetPublicDesktopPath());

        foreach (DesktopDefinition desktop in Services.Desktops.GetDesktops())
        {
            _roots.Add(desktop.Path);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override void ApplyLoaded()
    {
        SourcesText = "会扫描这些位置：" + Environment.NewLine +
            string.Join(Environment.NewLine, _roots.Distinct(StringComparer.OrdinalIgnoreCase).Select(r => "· " + r));
    }

    /// <inheritdoc/>
    public override Task<StepOutcome> CommitAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在整理图标…"));

        LinkUpdateReport report = Services.Library.UpdateLibrary(_roots, ct);

        var lines = new List<string>
        {
            $"新增 {report.AddedCount} 个 · 更新 {report.UpdatedCount} 个 · 已移除 {report.RemovedCount} 个 · {Copy.BrokenIcon} {report.BrokenCount} 个"
        };

        if (report.IgnoredCount > 0)
        {
            lines.Add($"有 {report.IgnoredCount} 个你移除过的图标又出现了，已忽略，想用可手动恢复。");
        }

        if (report.Errors.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("过程中遇到的问题：");
            lines.AddRange(report.Errors.Select(e => "· " + e));
        }

        MarkCommitted();
        RollbackNote = "这一步只是往仓库里复制副本，没有动你原来的图标，所以不需要撤销。";

        return Task.FromResult(StepOutcome.Ok(new ReportRequest(
            "图标整理好了",
            $"{Copy.LibraryName}里现在有 {Services.Library.GetItems(includeRemoved: true).Count} 个图标。",
            lines)));
    }

    /// <inheritdoc/>
    public override Task<string?> RollbackAsync(CancellationToken ct)
    {
        IsCommitted = false;
        return Task.FromResult<string?>(RollbackNote);
    }
}
