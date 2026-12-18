using System.Collections.ObjectModel;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 桌面页（DESIGN.md 6.2）。
/// </summary>
/// <remarks>
/// 顶部是当前桌面指示条 + 【换到这套桌面】主按钮；列表每行提供 切换 / 编辑链接 / 重命名 / 删除；
/// 新建桌面默认沿用当前桌面的图标清单；支持把右侧仓库条目拖到桌面行上。
/// 所有磁盘操作都经契约 / 端口，ViewModel 自身不做 IO（8.8）。
/// </remarks>
public sealed class DesktopsPageViewModel : ViewModelBase
{
    private readonly IAppServices _services;
    private DesktopRowViewModel? _selectedRow;
    private string _currentSummary = "还没有桌面。";

    /// <summary>构造桌面页。</summary>
    /// <param name="services">依赖集合。</param>
    public DesktopsPageViewModel(IAppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;

        SwitchCommand = new AsyncRelayCommand(SwitchToSelectedAsync, () => SelectedRow is not null && IsNotBusy);
        CreateCommand = new AsyncRelayCommand(CreateDesktopAsync, () => IsNotBusy);
        RenameCommand = new AsyncRelayCommand(RenameAsync, _ => IsNotBusy);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, _ => IsNotBusy);
        EditLinksCommand = new AsyncRelayCommand(EditLinksAsync, _ => IsNotBusy);
        OpenFolderCommand = new RelayCommand(
            () =>
            {
                if (SelectedRow is { } row)
                {
                    OpenFolder(row);
                }
            },
            () => SelectedRow is not null);
    }

    /// <summary>桌面行列表。</summary>
    public ObservableCollection<DesktopRowViewModel> Rows { get; } = [];

    /// <summary>右侧可拖拽的仓库条目（6.2 拖拽来源）。</summary>
    public ObservableCollection<LibraryItemViewModel> LibraryItems { get; } = [];

    /// <summary>当前选中的桌面行。</summary>
    public DesktopRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (SetProperty(ref _selectedRow, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(CanSwitchToSelected));
                SwitchCommand.RaiseCanExecuteChanged();
                OpenFolderCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>是否有选中行。</summary>
    public bool HasSelection => _selectedRow is not null;

    /// <summary>【换到这套桌面】是否可用（选中行不是当前桌面）。</summary>
    public bool CanSwitchToSelected => _selectedRow is not null && !_selectedRow.IsCurrent;

    /// <summary>当前桌面指示条文案（6.2："现在你在:游戏桌面 · 共 12 个图标"）。</summary>
    public string CurrentSummary
    {
        get => _currentSummary;
        private set => SetProperty(ref _currentSummary, value);
    }

    /// <summary>【换到这套桌面】主按钮。</summary>
    public AsyncRelayCommand SwitchCommand { get; }

    /// <summary>新建桌面。</summary>
    public AsyncRelayCommand CreateCommand { get; }

    /// <summary>重命名（参数为桌面行）。</summary>
    public AsyncRelayCommand RenameCommand { get; }

    /// <summary>删除（参数为桌面行）。</summary>
    public AsyncRelayCommand DeleteCommand { get; }

    /// <summary>编辑链接（参数为桌面行）。</summary>
    public AsyncRelayCommand EditLinksCommand { get; }

    /// <summary>打开选中桌面的文件夹。</summary>
    public RelayCommand OpenFolderCommand { get; }

    /// <summary>重新读取桌面列表与仓库条目。</summary>
    /// <returns>异步任务。</returns>
    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }

        string? previousSelection = SelectedRow?.Id;

        var desktops = new List<DesktopDefinition>();
        var items = new List<LibraryItem>();
        IReadOnlySet<string> common = new HashSet<string>();
        string? currentId = null;

        await RunLongOperationAsync(
            (_, _) =>
            {
                desktops.AddRange(_services.Desktops.GetDesktops());
                items.AddRange(_services.Library.GetItems());
                common = _services.LibraryItems.GetCommonItemIds();
                currentId = _services.Settings.Current.CurrentDesktopId;
                return Task.CompletedTask;
            },
            "正在读取桌面…",
            "桌面列表已更新。").ConfigureAwait(true);

        // 集合变更必须回到 UI 线程做。
        ApplySnapshot(desktops, items, common, currentId);

        SelectedRow = previousSelection is null
            ? Rows.FirstOrDefault(r => r.IsCurrent) ?? Rows.FirstOrDefault()
            : Rows.FirstOrDefault(r => r.Id == previousSelection) ?? Rows.FirstOrDefault();
    }

    /// <summary>把仓库条目拖到某个桌面行上（6.2）。</summary>
    /// <param name="desktopId">目标桌面 id。</param>
    /// <param name="itemIds">被拖入的条目 id。</param>
    public void DropLinksOnRow(string desktopId, IReadOnlyList<string> itemIds)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        if (itemIds.Count == 0)
        {
            return;
        }

        DesktopRowViewModel? row = Rows.FirstOrDefault(r => r.Id == desktopId);
        if (row is null)
        {
            return;
        }

        try
        {
            _services.DesktopLinks.AddShortcuts(desktopId, itemIds);
            _services.Dialogs.ShowInfo(
                "已加入",
                $"已把 {itemIds.Count} 个图标加到「{row.DisplayName}」。");
        }
        catch (Exception ex)
        {
            _services.Dialogs.ShowError("没能加入", ex.Message);
        }

        _ = RefreshAsync();
    }

    private void ApplySnapshot(
        IReadOnlyList<DesktopDefinition> desktops,
        IReadOnlyList<LibraryItem> items,
        IReadOnlySet<string> common,
        string? currentId)
    {
        Rows.Clear();
        foreach (DesktopDefinition definition in desktops)
        {
            DesktopRowViewModel? row = null;

            // 行内按钮直接绑行自己的命令，命令内部再回到页面逻辑。
            row = new DesktopRowViewModel(
                definition,
                definition.Id == currentId,
                new AsyncRelayCommand(() => SwitchToRowAsync(row!)),
                new AsyncRelayCommand(() => EditLinksAsync(row!)),
                new AsyncRelayCommand(() => RenameAsync(row!)),
                new AsyncRelayCommand(() => DeleteAsync(row!)),
                new RelayCommand(() => OpenFolder(row!)));

            Rows.Add(row);
        }

        LibraryItems.Clear();
        foreach (LibraryItem item in items.Where(i => !i.Removed))
        {
            LibraryItems.Add(new LibraryItemViewModel(item, common.Contains(item.Id)));
        }

        DesktopRowViewModel? current = Rows.FirstOrDefault(r => r.IsCurrent);
        CurrentSummary = current is null
            ? "还没有桌面。点【新建桌面】建一套吧。"
            : $"现在你在：{current.DisplayName} · {current.CountText}";
    }

    private async Task SwitchToSelectedAsync()
    {
        if (SelectedRow is { } selected)
        {
            await SwitchToRowAsync(selected).ConfigureAwait(true);
        }
    }

    private async Task SwitchToRowAsync(DesktopRowViewModel row)
    {
        if (row.IsCurrent)
        {
            return;
        }

        SelectedRow = row;

        bool switched = false;
        string? switchError = null;

        bool ok = await RunLongOperationAsync(
            (_, _) =>
            {
                // 对话框只能在 UI 线程弹（8.6），所以错误先存下来，等回到 UI 线程再提示。
                switched = _services.Desktops.SwitchTo(row.Id, out switchError);
                return Task.CompletedTask;
            },
            $"正在换到「{row.DisplayName}」…",
            "换好了。").ConfigureAwait(true);

        if (!switched)
        {
            _services.Dialogs.ShowError("没能换桌面", switchError ?? "换桌面失败了，桌面保持原样。");
            return;
        }

        if (ok)
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }

    private async Task CreateDesktopAsync()
    {
        string defaultName = SuggestNewDesktopName();

        string? name = _services.Dialogs.Input(new InputRequest(
            "新建桌面",
            "给这套桌面起个名字：",
            defaultName,
            "创建",
            ValidateDesktopName));

        if (name is null)
        {
            return;
        }

        string? createdId = null;

        await RunLongOperationAsync(
            (_, _) =>
            {
                string? currentId = _services.Settings.Current.CurrentDesktopId;
                DesktopDefinition? current = _services.Desktops.GetDesktops()
                    .FirstOrDefault(d => d.Id == currentId);

                // 6.2：新建时默认勾选当前桌面的图标清单。
                DesktopDefinition created = _services.Desktops.Create(
                    name,
                    current?.ShortcutIds ?? []);

                createdId = created.Id;
                return Task.CompletedTask;
            },
            "正在新建桌面…").ConfigureAwait(true);

        if (createdId is null)
        {
            return;
        }

        await RefreshAsync().ConfigureAwait(true);

        // 6.2：创建后立即弹出链接勾选面板供用户调整。
        DesktopRowViewModel? row = Rows.FirstOrDefault(r => r.Id == createdId);
        if (row is not null)
        {
            SelectedRow = row;
            await EditLinksAsync(row).ConfigureAwait(true);
        }
    }

    private async Task RenameAsync(object? parameter)
    {
        DesktopRowViewModel? row = ResolveRow(parameter);
        if (row is null)
        {
            return;
        }

        string? name = _services.Dialogs.Input(new InputRequest(
            "重命名",
            $"「{row.DisplayName}」改成什么名字？",
            row.DisplayName,
            "改名",
            ValidateDesktopName));

        if (name is null || string.Equals(name, row.DisplayName, StringComparison.Ordinal))
        {
            return;
        }

        await RunLongOperationAsync(
            (_, _) =>
            {
                _services.Desktops.Rename(row.Id, name);
                return Task.CompletedTask;
            },
            "正在改名…").ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task DeleteAsync(object? parameter)
    {
        DesktopRowViewModel? row = ResolveRow(parameter);
        if (row is null)
        {
            return;
        }

        if (!row.CanDelete)
        {
            _services.Dialogs.ShowWarning("删不掉", $"「{row.DisplayName}」是{Copy.FilesDesktop}，不能删除。");
            return;
        }

        bool confirmed = _services.Dialogs.Confirm(new ConfirmRequest(
            "删除桌面",
            $"确定要删除「{row.DisplayName}」吗？\n\n里面的图标会先备份到{Copy.LibraryName}，不会丢。",
            "删除",
            "取消",
            IsDangerous: true));

        if (!confirmed)
        {
            return;
        }

        // 5.6：询问是否保留这个桌面里的文件。
        bool keepFiles = _services.Dialogs.Confirm(new ConfirmRequest(
            "要保留里面的文件吗？",
            $"「{row.DisplayName}」里除了图标之外的文件要保留吗？\n\n保留：挪到{Copy.FilesDesktop}里，不会丢。\n不保留：连文件一起删掉。",
            "保留文件",
            "不保留"));

        await RunLongOperationAsync(
            (_, _) =>
            {
                _services.Desktops.Delete(row.Id, keepFiles);
                return Task.CompletedTask;
            },
            "正在删除…").ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task EditLinksAsync(object? parameter)
    {
        DesktopRowViewModel? row = ResolveRow(parameter);
        if (row is null)
        {
            return;
        }

        IReadOnlyList<LibraryItem> items = _services.Library.GetItems();
        IReadOnlySet<string> common = _services.LibraryItems.GetCommonItemIds();

        var pickerItems = items
            .Where(i => !i.Removed)
            .Select(i => new LinkPickerItem(i.Id, i.DisplayName, i.TargetPath, common.Contains(i.Id), i.IsBroken))
            .ToList();

        IReadOnlyList<string>? selected = _services.Dialogs.PickLinks(new LinkPickerRequest(
            $"编辑「{row.DisplayName}」的图标",
            $"勾选这套桌面要显示的图标。{Copy.CommonItems}会出现在所有桌面上，不用勾。",
            pickerItems,
            row.Definition.ShortcutIds.ToHashSet()));

        if (selected is null)
        {
            return;
        }

        await RunLongOperationAsync(
            (_, _) =>
            {
                _services.DesktopLinks.SetShortcutIds(row.Id, selected);
                return Task.CompletedTask;
            },
            "正在保存图标清单…").ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);
    }

    private void OpenFolder(DesktopRowViewModel row)
    {
        if (!_services.Shell.TryOpen(row.Path, out string? error))
        {
            _services.Dialogs.ShowError("打不开", error ?? "打不开这个文件夹。");
        }
    }

    private DesktopRowViewModel? ResolveRow(object? parameter)
    {
        if (parameter is DesktopRowViewModel row)
        {
            return row;
        }

        if (parameter is string id)
        {
            return Rows.FirstOrDefault(r => r.Id == id);
        }

        return SelectedRow;
    }

    private string SuggestNewDesktopName()
    {
        var used = _services.Desktops.GetDesktops()
            .Select(d => d.FolderName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        for (int n = 1; n < 1000; n++)
        {
            string display = $"新建桌面{n}";
            string folder = RepositoryLayout.SanitizeFolderName(display, n);

            if (!used.Contains(folder) && !RepositoryLayout.IsReservedFolderName(folder))
            {
                return display;
            }
        }

        return "新建桌面";
    }

    private string? ValidateDesktopName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "名字不能为空。";
        }

        if (RepositoryLayout.IsReservedFolderName(RepositoryLayout.SanitizeFolderName(name)))
        {
            return "这个名字被程序占用了，换一个。";
        }

        return null;
    }
}
