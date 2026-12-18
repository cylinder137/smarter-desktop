using System.Windows.Input;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 桌面页中的一行（6.2）。
/// </summary>
/// <remarks>
/// 行内按钮直接绑定行自己的命令，命令由页面在构造行时传入，
/// 这样 XAML 里不需要跨层找页面视图模型（避免 RelativeSource 链）。
/// </remarks>
public sealed class DesktopRowViewModel : ObservableObject
{
    private bool _isDropTarget;

    /// <summary>构造行视图模型。</summary>
    /// <param name="definition">桌面定义。</param>
    /// <param name="isCurrent">是否为当前桌面。</param>
    /// <param name="switchCommand">【切换】。</param>
    /// <param name="editLinksCommand">【编辑链接】。</param>
    /// <param name="renameCommand">【重命名】。</param>
    /// <param name="deleteCommand">【删除】。</param>
    /// <param name="openFolderCommand">打开文件夹。</param>
    public DesktopRowViewModel(
        DesktopDefinition definition,
        bool isCurrent,
        ICommand switchCommand,
        ICommand editLinksCommand,
        ICommand renameCommand,
        ICommand deleteCommand,
        ICommand openFolderCommand)
    {
        ArgumentNullException.ThrowIfNull(definition);

        Definition = definition;
        IsCurrent = isCurrent;
        SwitchCommand = switchCommand;
        EditLinksCommand = editLinksCommand;
        RenameCommand = renameCommand;
        DeleteCommand = deleteCommand;
        OpenFolderCommand = openFolderCommand;
    }

    /// <summary>底层桌面定义。</summary>
    public DesktopDefinition Definition { get; }

    /// <summary>桌面 id。</summary>
    public string Id => Definition.Id;

    /// <summary>显示名。</summary>
    public string DisplayName => Definition.DisplayName;

    /// <summary>桌面文件夹路径。</summary>
    public string Path => Definition.Path;

    /// <summary>快捷方式数量。</summary>
    public int ShortcutCount => Definition.ShortcutIds.Count;

    /// <summary>是否为文件仓库（不可删除，5.6）。</summary>
    public bool IsFiles => Definition.Kind == DesktopKind.Files;

    /// <summary>是否为当前桌面。</summary>
    public bool IsCurrent { get; }

    /// <summary>类型文案。</summary>
    public string KindText => IsFiles ? Copy.FilesDesktop : "普通桌面";

    /// <summary>图标数量文案。</summary>
    public string CountText => $"共 {ShortcutCount} 个图标";

    /// <summary>是否可删除。</summary>
    public bool CanDelete => !IsFiles;

    /// <summary>【切换】命令。</summary>
    public ICommand SwitchCommand { get; }

    /// <summary>【编辑链接】命令。</summary>
    public ICommand EditLinksCommand { get; }

    /// <summary>【重命名】命令。</summary>
    public ICommand RenameCommand { get; }

    /// <summary>【删除】命令。</summary>
    public ICommand DeleteCommand { get; }

    /// <summary>打开文件夹命令。</summary>
    public ICommand OpenFolderCommand { get; }

    /// <summary>拖拽悬停高亮（6.2 拖拽链接到桌面行）。</summary>
    public bool IsDropTarget
    {
        get => _isDropTarget;
        set => SetProperty(ref _isDropTarget, value);
    }
}

/// <summary>
/// 悬浮球下拉列表中的一项（5.2）。
/// </summary>
/// <remarks>
/// 自带 <see cref="SwitchCommand"/>：弹出的列表不在窗口视觉树里，
/// 跨树找视图模型不可靠，所以命令直接挂在条目上。
/// </remarks>
public sealed class BallDesktopItem : ObservableObject
{
    /// <summary>构造列表项。</summary>
    /// <param name="id">桌面 id。</param>
    /// <param name="displayName">显示名。</param>
    /// <param name="shortcutCount">图标数量。</param>
    /// <param name="isCurrent">是否为当前桌面。</param>
    /// <param name="switchCommand">点击后执行的切换命令。</param>
    public BallDesktopItem(string id, string displayName, int shortcutCount, bool isCurrent, ICommand switchCommand)
    {
        Id = id;
        DisplayName = displayName;
        ShortcutCount = shortcutCount;
        IsCurrent = isCurrent;
        SwitchCommand = switchCommand;
    }

    /// <summary>桌面 id。</summary>
    public string Id { get; }

    /// <summary>显示名。</summary>
    public string DisplayName { get; }

    /// <summary>图标数量。</summary>
    public int ShortcutCount { get; }

    /// <summary>是否为当前桌面。</summary>
    public bool IsCurrent { get; }

    /// <summary>点击执行切换。</summary>
    public ICommand SwitchCommand { get; }

    /// <summary>列表项文案：显示名 + 图标数量。</summary>
    public string Summary => $"{DisplayName} · {ShortcutCount} 个图标";
}
