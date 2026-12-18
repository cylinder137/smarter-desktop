using System.Collections.ObjectModel;
using System.IO;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels.Wizard;

/// <summary>
/// 步骤 2 里的一行可迁移项。
/// </summary>
public sealed class MigrationItemViewModel : ObservableObject
{
    private bool _isSelected;

    /// <summary>构造行视图模型。</summary>
    /// <param name="item">迁移计划项。</param>
    public MigrationItemViewModel(MigrationPlanItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        Item = item;
        _isSelected = item.Selected;
    }

    /// <summary>底层计划项。</summary>
    public MigrationPlanItem Item { get; }

    /// <summary>名称。</summary>
    public string Name => Item.Name;

    /// <summary>类型文案。</summary>
    public string KindText => Item.Kind switch
    {
        MigrationItemKind.Directory => "文件夹",
        MigrationItemKind.NetworkShortcut => "网址图标",
        _ => "文件"
    };

    /// <summary>大小文案。</summary>
    public string SizeText
    {
        get
        {
            double bytes = Item.SizeBytes;
            if (bytes <= 0)
            {
                return "—";
            }

            double gb = bytes / 1024d / 1024d / 1024d;
            return gb >= 1 ? $"{gb:0.#} GB" : $"{bytes / 1024d / 1024d:0.#} MB";
        }
    }

    /// <summary>修改时间（本地时间）。</summary>
    public string ModifiedText => Item.LastWriteTimeUtc == default
        ? "—"
        : Item.LastWriteTimeUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    /// <summary>所在桌面。</summary>
    public string LocationText => Item.RequiresElevation ? "公共桌面（需要管理员授权）" : "我的桌面";

    /// <summary>是否需要提权。</summary>
    public bool RequiresElevation => Item.RequiresElevation;

    /// <summary>是否勾选迁移。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                SelectionChanged?.Invoke();
            }
        }
    }

    /// <summary>勾选变化时通知步骤刷新合计。</summary>
    public event Action? SelectionChanged;
}

/// <summary>
/// 步骤 2：把桌面上的大文件挪走（DESIGN.md 4.3）。
/// </summary>
/// <remarks>
/// 默认全选、逐项可取消；单文件失败不中断整批；用户可整体跳过。
/// 公共桌面里的文件需要管理员授权，而 7.5 目前只登记了"把图标收进仓库"一种授权动作，
/// 所以这类文件在本步只列出、不移动（ADR-014 提案）。
/// </remarks>
public sealed class MoveFilesStepViewModel : WizardStepViewModel
{
    private readonly List<MigrationPlanItem> _loaded = [];
    private MigrationPlan? _plan;
    private MigrationResult? _applied;
    private string _summaryText = string.Empty;
    private string _selectedSummaryText = string.Empty;

    /// <summary>构造步骤 2。</summary>
    /// <param name="services">依赖集合。</param>
    /// <param name="context">向导上下文。</param>
    public MoveFilesStepViewModel(IAppServices services, WizardContext context)
        : base(services, context)
    {
        SelectAllCommand = new RelayCommand(() => SetAll(true));
        SelectNoneCommand = new RelayCommand(() => SetAll(false));
    }

    /// <inheritdoc/>
    public override string Title => "把桌面上的大文件挪走";

    /// <inheritdoc/>
    public override string Description =>
        "桌面上除了图标之外的文件（安装包、素材、临时文件）可以挪到仓库里，给 C 盘腾地方。挪走的文件不再出现在桌面上。";

    /// <summary>可迁移项。</summary>
    public ObservableCollection<MigrationItemViewModel> Items { get; } = [];

    /// <summary>合计文案。</summary>
    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    /// <summary>已勾选合计文案。</summary>
    public string SelectedSummaryText
    {
        get => _selectedSummaryText;
        private set => SetProperty(ref _selectedSummaryText, value);
    }

    /// <summary>【全选】。</summary>
    public RelayCommand SelectAllCommand { get; }

    /// <summary>【全不选】。</summary>
    public RelayCommand SelectNoneCommand { get; }

    /// <inheritdoc/>
    public override Task LoadAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在看看桌面上有什么…"));

        var roots = new List<string>
        {
            Services.KnownFolders.GetDesktopPath(),
            Services.KnownFolders.GetPublicDesktopPath()
        };

        _plan = Services.FileMigration.Plan(roots);

        _loaded.Clear();
        _loaded.AddRange(_plan.Items);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override void ApplyLoaded()
    {
        Items.Clear();
        foreach (MigrationPlanItem item in _loaded)
        {
            var vm = new MigrationItemViewModel(item);
            vm.SelectionChanged += UpdateSelectedSummary;
            Items.Add(vm);
        }

        SummaryText = Items.Count == 0
            ? "桌面上没有需要挪走的文件。"
            : $"一共找到 {Items.Count} 项。";

        UpdateSelectedSummary();
    }

    /// <inheritdoc/>
    public override Task<StepOutcome> CommitAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        if (_plan is null)
        {
            return Task.FromResult(StepOutcome.Fail("还没扫描桌面，请稍等一下再试。"));
        }

        List<MigrationPlanItem> selected = Items
            .Where(i => i.IsSelected && !i.RequiresElevation)
            .Select(i => i.Item with { Selected = true })
            .ToList();

        List<MigrationPlanItem> skippedByElevation = Items
            .Where(i => i.IsSelected && i.RequiresElevation)
            .Select(i => i.Item with { Selected = true })
            .ToList();

        if (selected.Count == 0)
        {
            return Task.FromResult(StepOutcome.Ok(new ReportRequest(
                "这一步跳过了",
                "没有勾选要挪走的文件，桌面保持原样。",
                skippedByElevation.Count > 0
                    ? [$"有 {skippedByElevation.Count} 项在公共桌面，需要管理员授权，这次没有动它们。"]
                    : [])));
        }

        progress.Report(new ProgressInfo($"正在挪 {selected.Count} 项…"));

        var plan = _plan with
        {
            Items = selected,
            TargetDirectory = string.IsNullOrWhiteSpace(_plan.TargetDirectory)
                ? RepositoryLayout.GetFilesDirectory(Context.RootPath)
                : _plan.TargetDirectory
        };

        _applied = Services.FileMigration.Execute(plan, useRecycleBin: true);

        var lines = new List<string>
        {
            $"成功挪走 {_applied.MovedCount} 项 · 失败 {_applied.FailedCount} 项 · 跳过 {_applied.SkippedCount} 项"
        };

        foreach (MigrationResultItem failed in _applied.Items.Where(i => i.Status == MigrationStatus.Failed))
        {
            lines.Add($"· {Path.GetFileName(failed.SourcePath)}：{failed.Error ?? "没能挪走"}");
        }

        if (skippedByElevation.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add($"有 {skippedByElevation.Count} 项在公共桌面，需要管理员授权，这次没有动它们。");
        }

        MarkCommitted();
        RollbackNote = "回退会把刚才挪走的文件放回桌面原位置。";

        return Task.FromResult(StepOutcome.Ok(new ReportRequest(
            "挪完了",
            _applied.HasFailures ? "有些文件没能挪走，原文件都还在。" : "文件已经挪到仓库里。",
            lines)));
    }

    /// <inheritdoc/>
    public override Task<string?> RollbackAsync(CancellationToken ct)
    {
        IsCommitted = false;

        if (_applied is null || _applied.MovedCount == 0)
        {
            return Task.FromResult<string?>(null);
        }

        try
        {
            // 4.7：把已移动的文件移回原处。用同一套迁移契约构造一个"反向计划"，
            // 依赖实现方按每项的 PlannedTargetPath 落盘（ADR-014 中已注明该假设）。
            List<MigrationResultItem> moved = _applied.Items
                .Where(i => i.Status == MigrationStatus.Moved && !string.IsNullOrWhiteSpace(i.TargetPath))
                .ToList();

            var reverseItems = moved
                .Select(i => new MigrationPlanItem
                {
                    SourcePath = i.TargetPath!,
                    SourceRoot = Path.GetDirectoryName(i.SourcePath) ?? string.Empty,
                    Name = Path.GetFileName(i.SourcePath),
                    Kind = Directory.Exists(i.TargetPath) ? MigrationItemKind.Directory : MigrationItemKind.File,
                    SizeBytes = i.MovedBytes,
                    LastWriteTimeUtc = DateTime.UtcNow,
                    RequiresElevation = false,
                    PlannedTargetPath = i.SourcePath,
                    Selected = true
                })
                .ToList();

            var reversePlan = new MigrationPlan
            {
                CreatedAt = DateTime.UtcNow,
                TargetDirectory = Path.GetDirectoryName(moved[0].SourcePath) ?? Context.OriginalDesktopPath,
                SourceRoots = reverseItems.Select(i => i.SourceRoot).Distinct().ToList(),
                Items = reverseItems
            };

            MigrationResult result = Services.FileMigration.Execute(reversePlan, useRecycleBin: true);
            _applied = null;

            return Task.FromResult<string?>(result.HasFailures
                ? $"有 {result.FailedCount} 项没能放回原处，可以到仓库文件夹里手动取回。"
                : "刚才挪走的文件已经放回桌面。");
        }
        catch (Exception ex)
        {
            return Task.FromResult<string?>($"没能自动放回：{ex.Message}。可以到仓库文件夹里手动取回。");
        }
    }

    private void SetAll(bool selected)
    {
        foreach (MigrationItemViewModel item in Items)
        {
            item.IsSelected = selected;
        }
    }

    private void UpdateSelectedSummary()
    {
        int count = Items.Count(i => i.IsSelected && !i.RequiresElevation);
        long bytes = Items.Where(i => i.IsSelected && !i.RequiresElevation).Sum(i => i.Item.SizeBytes);

        double gb = bytes / 1024d / 1024d / 1024d;
        string size = gb >= 1 ? $"{gb:0.#} GB" : $"{bytes / 1024d / 1024d:0.#} MB";

        SelectedSummaryText = count == 0
            ? "没有勾选任何文件（可以直接点下一步跳过这一步）。"
            : $"已选 {count} 项，合计 {size}。这些文件将不再出现在桌面上。";
    }
}
