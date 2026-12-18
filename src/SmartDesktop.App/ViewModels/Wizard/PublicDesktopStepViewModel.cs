using System.Collections.ObjectModel;
using System.IO;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels.Wizard;

/// <summary>
/// 步骤 4 里的一项公共桌面图标。
/// </summary>
public sealed class PublicShortcutItemViewModel : ObservableObject
{
    private bool _collectIntoLibrary;

    /// <summary>构造行视图模型。</summary>
    /// <param name="itemId">链接库条目 id；无法解析时为空串。</param>
    /// <param name="displayName">显示名。</param>
    /// <param name="lnkPath">公共桌面中的 .lnk 路径。</param>
    /// <param name="targetPath">指向位置。</param>
    public PublicShortcutItemViewModel(string itemId, string displayName, string lnkPath, string targetPath)
    {
        ItemId = itemId;
        DisplayName = displayName;
        LnkPath = lnkPath;
        TargetPath = targetPath;
    }

    /// <summary>链接库条目 id。</summary>
    public string ItemId { get; }

    /// <summary>显示名。</summary>
    public string DisplayName { get; }

    /// <summary>公共桌面中的 .lnk 路径。</summary>
    public string LnkPath { get; }

    /// <summary>指向位置。</summary>
    public string TargetPath { get; }

    /// <summary>是否"收进仓库"；不勾选表示留在公共桌面（所有人、所有桌面都能看到）。</summary>
    public bool CollectIntoLibrary
    {
        get => _collectIntoLibrary;
        set
        {
            if (SetProperty(ref _collectIntoLibrary, value))
            {
                OnPropertyChanged(nameof(ChoiceText));
            }
        }
    }

    /// <summary>当前选择的说明文案。</summary>
    public string ChoiceText => _collectIntoLibrary
        ? "收进仓库，由我自己分配到具体桌面"
        : $"留在公共桌面（{Copy.CommonItems}）";
}

/// <summary>
/// 步骤 4：收拾公共桌面（DESIGN.md 4.5）。
/// </summary>
/// <remarks>
/// 逐项决定：留在公共桌面（零权限，标记为通用项），或收进仓库（需要一次管理员授权）。
/// 用户拒绝授权时降级为"留在公共桌面"，流程不中断（R-03）。
/// </remarks>
public sealed class PublicDesktopStepViewModel : WizardStepViewModel
{
    private readonly List<PublicShortcutItemViewModel> _loaded = [];
    private readonly List<(string ItemId, string LnkPath)> _removed = [];
    private string _summaryText = string.Empty;

    /// <summary>构造步骤 4。</summary>
    /// <param name="services">依赖集合。</param>
    /// <param name="context">向导上下文。</param>
    public PublicDesktopStepViewModel(IAppServices services, WizardContext context)
        : base(services, context)
    {
    }

    /// <inheritdoc/>
    public override string Title => "收拾公共桌面";

    /// <inheritdoc/>
    public override string Description =>
        $"公共桌面里的图标会出现在所有桌面上。想让某套桌面干净一点，就把对应的图标收进仓库；" +
        $"收走需要一次管理员授权，不收也没问题。";

    /// <summary>公共桌面图标列表。</summary>
    public ObservableCollection<PublicShortcutItemViewModel> Items { get; } = [];

    /// <summary>汇总文案。</summary>
    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    /// <inheritdoc/>
    public override Task LoadAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在看看公共桌面上有什么…"));

        _loaded.Clear();

        string publicDesktop = Services.KnownFolders.GetPublicDesktopPath();
        IReadOnlyList<ShortcutHit> hits = Services.ShortcutScanner.Scan([publicDesktop], ct);

        foreach (ShortcutHit hit in hits)
        {
            string? normalized = Services.ShortcutParser.NormalizeTarget(hit.Info, hit.LnkPath);
            string itemId = normalized is null ? string.Empty : LinkId.FromNormalizedTarget(normalized);

            string displayName = Path.GetFileNameWithoutExtension(hit.FileName);
            _loaded.Add(new PublicShortcutItemViewModel(
                itemId,
                displayName,
                hit.LnkPath,
                hit.Info.TargetPath ?? "（没有目标）"));
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override void ApplyLoaded()
    {
        Items.Clear();
        foreach (PublicShortcutItemViewModel item in _loaded)
        {
            Items.Add(item);
        }

        SummaryText = Items.Count == 0
            ? "公共桌面上没有图标，这一步可以直接跳过。"
            : $"公共桌面上有 {Items.Count} 个图标。默认都留在公共桌面，想收走的自己勾。";
    }

    /// <inheritdoc/>
    public override async Task<StepOutcome> CommitAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        var lines = new List<string>();

        List<PublicShortcutItemViewModel> collect = Items.Where(i => i.CollectIntoLibrary).ToList();
        List<PublicShortcutItemViewModel> keep = Items.Where(i => !i.CollectIntoLibrary).ToList();

        // 4.5：留在公共桌面的项标记为通用项（零权限）。
        foreach (PublicShortcutItemViewModel item in keep.Where(i => !string.IsNullOrEmpty(i.ItemId)))
        {
            Services.LibraryItems.TrySetCommon(item.ItemId, true, out _);
        }

        if (collect.Count == 0)
        {
            MarkCommitted();
            return StepOutcome.Ok(new ReportRequest(
                "公共桌面保持原样",
                $"这 {keep.Count} 个图标留在公共桌面，所有桌面都能看到。",
                []));
        }

        progress.Report(new ProgressInfo("正在请求管理员授权…"));

        var operations = collect
            .Select(i => new ElevationOperation
            {
                Op = ElevationOperationKinds.MoveToLibrary,
                SourcePath = i.LnkPath,
                TargetName = Path.GetFileName(i.LnkPath)
            })
            .ToList();

        string? payloadPath = Services.ElevationPayloads.WritePayload(operations);
        if (payloadPath is null)
        {
            return StepOutcome.Fail("没能准备好授权任务。");
        }

        ElevationResult result;
        try
        {
            result = await Services.Elevation.RunElevatedAsync(payloadPath, ct).ConfigureAwait(false);
        }
        finally
        {
            Services.ElevationPayloads.Cleanup(payloadPath);
        }

        _removed.Clear();

        if (result.IsCancelled)
        {
            // R-03：拒绝授权 → 降级为"留在公共桌面"，流程不中断。
            lines.Add("你没有同意管理员授权，这些图标都留在公共桌面了。");
        }
        else
        {
            foreach (ElevationOperationResult op in result.Operations.Where(o => o.IsSuccess))
            {
                PublicShortcutItemViewModel? item = collect.FirstOrDefault(i =>
                    string.Equals(i.LnkPath, op.Operation.SourcePath, StringComparison.OrdinalIgnoreCase));

                if (item is not null && !string.IsNullOrEmpty(item.ItemId))
                {
                    _removed.Add((item.ItemId, item.LnkPath));
                    Context.CollectedItemIds.Add(item.ItemId);
                }
            }

            lines.Add($"收进仓库 {result.SucceededCount} 个 · 失败 {result.FailedCount} 个");

            foreach (ElevationOperationResult failed in result.Operations.Where(o => !o.IsSuccess))
            {
                lines.Add($"· {Path.GetFileName(failed.Operation.SourcePath)}：{failed.Error ?? "没能收走"}");
            }
        }

        // 4.5：收进来的条目至少加入一个桌面的清单。
        if (Context.CollectedItemIds.Count > 0)
        {
            string? targetDesktopId = ResolveTargetDesktopId();
            if (targetDesktopId is null)
            {
                lines.Add("现在还没有桌面可以放这些图标，下一步建好默认桌面时会放进去。");
            }
            else
            {
                Services.DesktopLinks.AddShortcuts(targetDesktopId, Context.CollectedItemIds);
            }
        }

        MarkCommitted();
        RollbackNote = "已经收进仓库的图标不能自动放回公共桌面（缺少对应的授权动作）。" +
            $"想放回去，可以之后在{Copy.LibraryName}里对它们点「设为通用」。";

        return StepOutcome.Ok(new ReportRequest("公共桌面收拾好了", "剩下的图标都还在公共桌面上。", lines));
    }

    /// <inheritdoc/>
    public override Task<string?> RollbackAsync(CancellationToken ct)
    {
        IsCommitted = false;

        if (_removed.Count == 0)
        {
            return Task.FromResult<string?>(null);
        }

        string note = RollbackNote;
        _removed.Clear();
        return Task.FromResult<string?>(note);
    }

    private string? ResolveTargetDesktopId()
    {
        IReadOnlyList<DesktopDefinition> desktops = Services.Desktops.GetDesktops();

        DesktopDefinition? target = desktops.FirstOrDefault(d =>
                string.Equals(d.DisplayName, RepositoryLayout.DefaultDesktopDisplayName, StringComparison.Ordinal))
            ?? desktops.FirstOrDefault(d => d.Kind == DesktopKind.Normal);

        return target?.Id;
    }
}
