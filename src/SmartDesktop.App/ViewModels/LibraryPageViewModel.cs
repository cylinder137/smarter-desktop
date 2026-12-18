using System.Collections.ObjectModel;
using System.IO;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 快捷方式库页的筛选条件（6.3）。</summary>
public enum LibraryFilter
{
    /// <summary>全部。</summary>
    All,

    /// <summary>这个图标用不了了。</summary>
    Broken,

    /// <summary>已移除。</summary>
    Removed,

    /// <summary>所有人都能看到的桌面图标。</summary>
    Common
}

/// <summary>
/// 快捷方式库页（DESIGN.md 6.3）。
/// </summary>
/// <remarks>
/// 工具栏：【更新链接库】主按钮、新建、移除所选、搜索、筛选；
/// 右侧详情面板；底部状态栏。进入本页时先做一次轻量对账（7.2.5）。
/// </remarks>
public sealed class LibraryPageViewModel : ViewModelBase
{
    private readonly IAppServices _services;
    private readonly List<LibraryItemViewModel> _all = [];
    private LibraryItemViewModel? _selectedItem;
    private string _searchText = string.Empty;
    private LibraryFilter _filter = LibraryFilter.All;
    private string _lastUpdatedText = "还没更新过";
    private int _brokenCount;

    /// <summary>构造链接库页。</summary>
    /// <param name="services">依赖集合。</param>
    public LibraryPageViewModel(IAppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;

        UpdateLibraryCommand = new AsyncRelayCommand(UpdateLibraryAsync, () => IsNotBusy);
        CheckIconsCommand = new AsyncRelayCommand(CheckIconsAsync, () => IsNotBusy);
        CreateShortcutCommand = new AsyncRelayCommand(CreateShortcutAsync, () => IsNotBusy);
        RemoveSelectedCommand = new AsyncRelayCommand(RemoveSelectedAsync, () => IsNotBusy);
        RemoveBrokenCommand = new AsyncRelayCommand(RemoveBrokenAsync, () => IsNotBusy && BrokenCount > 0);
        AddToDesktopCommand = new AsyncRelayCommand(AddToDesktopAsync, _ => IsNotBusy);
        SetCommonCommand = new AsyncRelayCommand(SetCommonAsync, _ => IsNotBusy);
        RenameItemCommand = new AsyncRelayCommand(RenameItemAsync, _ => IsNotBusy);
        LocateCommand = new RelayCommand(Locate, _ => SelectedItem is not null);
        OpenLibraryFolderCommand = new RelayCommand(OpenLibraryFolder);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => IsNotBusy);
    }

    /// <summary>当前筛选后的条目。</summary>
    public ObservableCollection<LibraryItemViewModel> Items { get; } = [];

    /// <summary>搜索关键字。</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilter();
            }
        }
    }

    /// <summary>筛选条件。</summary>
    public LibraryFilter Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                OnPropertyChanged(nameof(FilterIndex));
                ApplyFilter();
            }
        }
    }

    /// <summary>筛选下拉框的选中序号（0 全部 / 1 失效 / 2 已移除 / 3 通用）。</summary>
    public int FilterIndex
    {
        get => (int)_filter;
        set => Filter = (LibraryFilter)Math.Clamp(value, 0, 3);
    }

    /// <summary>当前选中的条目（详情面板）。</summary>
    public LibraryItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (SetProperty(ref _selectedItem, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                LocateCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>是否有选中项。</summary>
    public bool HasSelection => _selectedItem is not null;

    /// <summary>条目总数。</summary>
    public int TotalCount => _all.Count;

    /// <summary>失效数量。</summary>
    public int BrokenCount
    {
        get => _brokenCount;
        private set
        {
            if (SetProperty(ref _brokenCount, value))
            {
                RemoveBrokenCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>上次更新时间文案。</summary>
    public string LastUpdatedText
    {
        get => _lastUpdatedText;
        private set => SetProperty(ref _lastUpdatedText, value);
    }

    /// <summary>链接库目录路径（状态栏可点击打开）。</summary>
    public string LibraryPath => string.IsNullOrWhiteSpace(_services.Settings.Current.RootPath)
        ? "（还没设置仓库位置）"
        : RepositoryLayout.GetLinksDirectory(_services.Settings.Current.RootPath);

    /// <summary>状态栏汇总文案。</summary>
    public string StatusText => $"共 {TotalCount} 个图标 · {BrokenCount} 个{Copy.BrokenIcon} · 上次更新：{LastUpdatedText}";

    /// <summary>【更新链接库】主按钮。</summary>
    public AsyncRelayCommand UpdateLibraryCommand { get; }

    /// <summary>【检查图标】。</summary>
    public AsyncRelayCommand CheckIconsCommand { get; }

    /// <summary>【新建快捷方式】。</summary>
    public AsyncRelayCommand CreateShortcutCommand { get; }

    /// <summary>【移除所选】。</summary>
    public AsyncRelayCommand RemoveSelectedCommand { get; }

    /// <summary>【移除失效项】批量操作（5.7）。</summary>
    public AsyncRelayCommand RemoveBrokenCommand { get; }

    /// <summary>加入某个桌面（参数为条目）。</summary>
    public AsyncRelayCommand AddToDesktopCommand { get; }

    /// <summary>设为通用 / 取消通用（参数为条目）。</summary>
    public AsyncRelayCommand SetCommonCommand { get; }

    /// <summary>重命名（参数为条目）。</summary>
    public AsyncRelayCommand RenameItemCommand { get; }

    /// <summary>定位（打开目标所在文件夹）。</summary>
    public RelayCommand LocateCommand { get; }

    /// <summary>打开链接库目录。</summary>
    public RelayCommand OpenLibraryFolderCommand { get; }

    /// <summary>重新读取链接库。</summary>
    public AsyncRelayCommand RefreshCommand { get; }

    /// <summary>进入本页：先轻量对账，再刷新列表（7.2.5）。</summary>
    /// <returns>异步任务。</returns>
    public async Task EnterAsync()
    {
        LibraryReconcileReport? report = null;

        await RunLongOperationAsync(
            (_, _) =>
            {
                report = _services.LibraryItems.Reconcile();
                return Task.CompletedTask;
            },
            "正在核对图标…").ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);

        if (report is not null && (report.MissingItemIds.Count > 0 || report.OrphanFileNames.Count > 0))
        {
            var lines = new List<string>();

            if (report.MissingItemIds.Count > 0)
            {
                lines.Add($"有 {report.MissingItemIds.Count} 个图标在仓库里找不到文件了，已标记为{Copy.BrokenIcon}。");
            }

            if (report.OrphanFileNames.Count > 0)
            {
                lines.Add($"仓库里有 {report.OrphanFileNames.Count} 个文件没登记过：");
                lines.AddRange(report.OrphanFileNames.Select(f => "· " + f));
            }

            _services.Dialogs.ShowReport(new ReportRequest(
                "仓库里有点不一致",
                "程序核对了一遍仓库，发现下面这些情况。文件都没动，只是告诉你一声。",
                lines));
        }
    }

    /// <summary>重新读取并应用筛选。</summary>
    /// <returns>异步任务。</returns>
    public async Task RefreshAsync()
    {
        var items = new List<LibraryItem>();
        IReadOnlySet<string> common = new HashSet<string>();

        await RunLongOperationAsync(
            (_, _) =>
            {
                items.AddRange(_services.Library.GetItems(includeRemoved: true));
                common = _services.LibraryItems.GetCommonItemIds();
                return Task.CompletedTask;
            },
            "正在读取图标…").ConfigureAwait(true);

        // 集合变更必须回到 UI 线程做（后台线程改 ObservableCollection 会让绑定崩）。
        _all.Clear();
        foreach (LibraryItem item in items)
        {
            _all.Add(new LibraryItemViewModel(item, common.Contains(item.Id)));
        }

        ApplyFilterOnUiThread();
        BrokenCount = _all.Count(i => i.IsBroken);
        OnPropertiesChanged(nameof(TotalCount), nameof(StatusText), nameof(LibraryPath));
    }

    private void ApplyFilter()
    {
        ApplyFilterOnUiThread();
        OnPropertyChanged(nameof(StatusText));
    }

    private void ApplyFilterOnUiThread()
    {
        string keyword = SearchText.Trim();

        IEnumerable<LibraryItemViewModel> query = _all;

        query = Filter switch
        {
            LibraryFilter.Broken => query.Where(i => i.IsBroken),
            LibraryFilter.Removed => query.Where(i => i.IsRemoved),
            LibraryFilter.Common => query.Where(i => i.IsCommon),
            _ => query
        };

        if (keyword.Length > 0)
        {
            query = query.Where(i =>
                i.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || i.TargetPath.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        string? selectedId = SelectedItem?.Id;

        Items.Clear();
        foreach (LibraryItemViewModel item in query)
        {
            Items.Add(item);
        }

        SelectedItem = selectedId is null ? null : Items.FirstOrDefault(i => i.Id == selectedId);
    }

    private async Task UpdateLibraryAsync()
    {
        LinkUpdateReport? report = null;

        bool completed = await RunLongOperationAsync(
            (progress, ct) =>
            {
                IReadOnlyList<string> roots = BuildScanRoots();
                progress.Report(new ProgressInfo("正在扫描各个桌面…"));
                report = _services.Library.UpdateLibrary(roots, ct);

                progress.Report(new ProgressInfo("正在检查图标还有效吗…"));
                return Task.CompletedTask;
            },
            "正在更新图标仓库…",
            "更新完成。").ConfigureAwait(true);

        if (!completed || report is null)
        {
            return;
        }

        LastUpdatedText = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        await RefreshAsync().ConfigureAwait(true);

        _services.Dialogs.ShowReport(BuildReportRequest(report));

        if (report.BrokenCount > 0)
        {
            bool remove = _services.Dialogs.Confirm(new ConfirmRequest(
                "要移除用不了的图标吗？",
                $"有 {report.BrokenCount} 个图标{Copy.BrokenIcon}。\n\n移除只是把它们从桌面上收起来，文件不会删掉，以后还能恢复。",
                "移除失效项",
                "先留着"));

            if (remove)
            {
                await RemoveBrokenAsync().ConfigureAwait(true);
            }
        }
    }

    private async Task CheckIconsAsync()
    {
        ReachabilityAudit? audit = null;

        bool completed = await RunLongOperationAsync(
            (progress, ct) =>
            {
                progress.Report(new ProgressInfo("正在检查图标还有效吗…"));
                audit = _services.Library.AuditReachability(ct);
                return Task.CompletedTask;
            },
            "正在检查图标…",
            "检查完成。").ConfigureAwait(true);

        if (!completed || audit is null)
        {
            return;
        }

        LastUpdatedText = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        await RefreshAsync().ConfigureAwait(true);

        var lines = new List<string>
        {
            $"检查了 {audit.TotalCount} 个图标。",
            $"正常 {audit.ReachableCount} 个 · {Copy.BrokenIcon} {audit.BrokenCount} 个 · 没有目标 {audit.NoTargetCount} 个 · 网络路径未检测 {audit.UncheckedCount} 个"
        };

        lines.AddRange(audit.BrokenItems.Select(i =>
            $"· {i.DisplayName} → {i.Reachability.TargetPath ?? "（没有目标）"}（{i.Reachability.Reason ?? "目标不见了"}）"));

        _services.Dialogs.ShowReport(new ReportRequest("检查结果", "只做了存在性检查，没有启动任何程序。", lines));
    }

    private async Task CreateShortcutAsync()
    {
        string? target = _services.Dialogs.Input(new InputRequest(
            "新建快捷方式",
            "这个图标要指向哪里？（填完整的文件或文件夹路径）",
            string.Empty,
            "下一步",
            ValidateTargetPath));

        if (target is null)
        {
            return;
        }

        string defaultName = Path.GetFileNameWithoutExtension(target.TrimEnd(Path.DirectorySeparatorChar));
        string? name = _services.Dialogs.Input(new InputRequest(
            "新建快捷方式",
            "给它起个名字：",
            string.IsNullOrWhiteSpace(defaultName) ? "新图标" : defaultName,
            "创建",
            n => string.IsNullOrWhiteSpace(n) ? "名字不能为空。" : null));

        if (name is null)
        {
            return;
        }

        string? error = null;
        await RunLongOperationAsync(
            (_, _) =>
            {
                _services.LibraryItems.TryCreateShortcut(target, name, out error);
                return Task.CompletedTask;
            },
            "正在创建图标…").ConfigureAwait(true);

        if (error is not null)
        {
            _services.Dialogs.ShowError("没能创建", error);
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task RemoveSelectedAsync()
    {
        List<LibraryItemViewModel> selected = _all.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0)
        {
            _services.Dialogs.ShowInfo("没有选中项", "先在列表里勾选要移除的图标。");
            return;
        }

        bool confirmed = _services.Dialogs.Confirm(new ConfirmRequest(
            "移除所选",
            $"要把选中的 {selected.Count} 个图标移除吗？\n\n文件不会删掉，只是不再出现在桌面上，以后能在「已移除」里恢复。",
            "移除",
            "取消"));

        if (!confirmed)
        {
            return;
        }

        await RunLongOperationAsync(
            (_, _) =>
            {
                foreach (LibraryItemViewModel item in selected)
                {
                    _services.Library.SetRemoved(item.Id, true);
                }

                return Task.CompletedTask;
            },
            "正在移除…").ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task RemoveBrokenAsync()
    {
        List<LibraryItemViewModel> broken = _all.Where(i => i.IsBroken && !i.IsRemoved).ToList();
        if (broken.Count == 0)
        {
            return;
        }

        await RunLongOperationAsync(
            (_, _) =>
            {
                foreach (LibraryItemViewModel item in broken)
                {
                    _services.Library.SetRemoved(item.Id, true);
                }

                return Task.CompletedTask;
            },
            "正在移除失效图标…").ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task AddToDesktopAsync(object? parameter)
    {
        LibraryItemViewModel? item = ResolveItem(parameter);
        if (item is null)
        {
            return;
        }

        IReadOnlyList<DesktopDefinition> desktops = _services.Desktops.GetDesktops();
        if (desktops.Count == 0)
        {
            _services.Dialogs.ShowInfo("还没有桌面", "先去「桌面」页建一套桌面吧。");
            return;
        }

        string? desktopId = _services.Dialogs.ChooseDesktop(new ChooseDesktopRequest(
            "加入桌面",
            $"把「{item.DisplayName}」加到哪套桌面？",
            desktops.Select(d => (d.Id, d.DisplayName)).ToList()));

        if (desktopId is null)
        {
            return;
        }

        await RunLongOperationAsync(
            (_, _) =>
            {
                _services.DesktopLinks.AddShortcuts(desktopId, [item.Id]);
                return Task.CompletedTask;
            },
            "正在加入桌面…").ConfigureAwait(true);

        _services.Dialogs.ShowInfo("已加入", $"「{item.DisplayName}」已经加到那套桌面了。");
    }

    private async Task SetCommonAsync(object? parameter)
    {
        LibraryItemViewModel? item = ResolveItem(parameter);
        if (item is null)
        {
            return;
        }

        bool makeCommon = !item.IsCommon;

        string message = makeCommon
            ? $"把「{item.DisplayName}」放回公共桌面吗？\n\n放回去之后，所有人、所有桌面都能看到它。这一步需要管理员授权。"
            : $"把「{item.DisplayName}」从公共桌面收走吗？\n\n收走之后它不再出现在所有桌面上，需要你手动分配到具体桌面。这一步需要管理员授权。";

        if (!_services.Dialogs.Confirm(new ConfirmRequest("设为通用", message, makeCommon ? "放回公共桌面" : "从公共桌面收走", "取消")))
        {
            return;
        }

        string? error = null;
        await RunLongOperationAsync(
            (_, _) =>
            {
                _services.LibraryItems.TrySetCommon(item.Id, makeCommon, out error);
                return Task.CompletedTask;
            },
            "正在处理…").ConfigureAwait(true);

        if (error is not null)
        {
            _services.Dialogs.ShowError("没能完成", error);
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task RenameItemAsync(object? parameter)
    {
        LibraryItemViewModel? item = ResolveItem(parameter);
        if (item is null)
        {
            return;
        }

        string? name = _services.Dialogs.Input(new InputRequest(
            "重命名",
            $"「{item.DisplayName}」改成什么名字？（只改名字，不改它指向哪里）",
            item.DisplayName,
            "改名",
            n => string.IsNullOrWhiteSpace(n) ? "名字不能为空。" : null));

        if (name is null || string.Equals(name, item.DisplayName, StringComparison.Ordinal))
        {
            return;
        }

        await RunLongOperationAsync(
            (_, _) =>
            {
                _services.LibraryItems.Rename(item.Id, name);
                return Task.CompletedTask;
            },
            "正在改名…").ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);
    }

    private void Locate(object? parameter)
    {
        LibraryItemViewModel? item = ResolveItem(parameter) ?? SelectedItem;
        if (item is null)
        {
            return;
        }

        string target = item.Item.TargetPath;
        string? folder = Directory.Exists(target) ? target : Path.GetDirectoryName(target);

        string? error = null;
        bool opened = !string.IsNullOrWhiteSpace(folder) && _services.Shell.TryOpen(folder!, out error);

        if (!opened)
        {
            _services.Dialogs.ShowError("定位不了", error ?? "这个图标指向的位置不存在。");
        }
    }

    private void OpenLibraryFolder()
    {
        if (!_services.Shell.TryOpen(LibraryPath, out string? error))
        {
            _services.Dialogs.ShowError("打不开", error ?? "打不开仓库文件夹。");
        }
    }

    private LibraryItemViewModel? ResolveItem(object? parameter)
    {
        if (parameter is LibraryItemViewModel item)
        {
            return item;
        }

        if (parameter is string id)
        {
            return _all.FirstOrDefault(i => i.Id == id);
        }

        return SelectedItem;
    }

    private IReadOnlyList<string> BuildScanRoots()
    {
        var roots = new List<string>();

        foreach (DesktopDefinition desktop in _services.Desktops.GetDesktops())
        {
            roots.Add(desktop.Path);
        }

        string original = _services.Settings.Current.OriginalDesktopPath;
        if (!string.IsNullOrWhiteSpace(original))
        {
            roots.Add(original);
        }
        else
        {
            roots.Add(_services.KnownFolders.GetDesktopPath());
        }

        roots.Add(_services.KnownFolders.GetPublicDesktopPath());

        return roots.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static ReportRequest BuildReportRequest(LinkUpdateReport report)
    {
        var lines = new List<string>
        {
            $"新增 {report.AddedCount} 个 · 更新 {report.UpdatedCount} 个 · 已移除 {report.RemovedCount} 个 · {Copy.BrokenIcon} {report.BrokenCount} 个"
        };

        if (report.IgnoredCount > 0)
        {
            lines.Add(string.Empty);
            lines.Add($"有 {report.IgnoredCount} 个你移除过的图标又出现了，已忽略，想用可手动恢复。");
        }

        if (report.BrokenCount > 0)
        {
            lines.Add(string.Empty);
            lines.Add($"{Copy.BrokenIcon}的图标：");
            lines.AddRange(report.Audit.BrokenItems.Select(i =>
                $"· {i.DisplayName} → {i.Reachability.TargetPath ?? "（没有目标）"}"));
        }

        if (report.Errors.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("过程中遇到的问题：");
            lines.AddRange(report.Errors.Select(e => "· " + e));
        }

        return new ReportRequest("更新完成", $"{Copy.LibraryName}已经更新好了。", lines);
    }

    private static string? ValidateTargetPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "先填一个路径。";
        }

        return Path.IsPathRooted(path) ? null : "需要完整的路径，比如 D:\\Program Files\\App\\app.exe。";
    }
}
