using System.IO;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 快捷方式仓库中的一行（6.3 列表 + 详情面板）。
/// </summary>
public sealed class LibraryItemViewModel : ObservableObject
{
    private bool _isSelected;

    /// <summary>构造行视图模型。</summary>
    /// <param name="item">链接库条目。</param>
    /// <param name="isCommon">是否为"所有人都能看到的桌面图标"。</param>
    public LibraryItemViewModel(LibraryItem item, bool isCommon)
    {
        ArgumentNullException.ThrowIfNull(item);

        Item = item;
        IsCommon = isCommon;
    }

    /// <summary>底层条目（不可变值语义）。</summary>
    public LibraryItem Item { get; }

    /// <summary>条目 id。</summary>
    public string Id => Item.Id;

    /// <summary>显示名。</summary>
    public string DisplayName => Item.DisplayName;

    /// <summary>指向位置。</summary>
    public string TargetPath => string.IsNullOrWhiteSpace(Item.TargetPath) ? "（没有目标）" : Item.TargetPath;

    /// <summary>来源（第一条来源路径的目录）。</summary>
    public string SourceText => Item.SourcePaths.Count == 0
        ? "（未记录来源）"
        : string.Join("；", Item.SourcePaths.Select(Path.GetDirectoryName).Distinct());

    /// <summary>是否为通用项。</summary>
    public bool IsCommon { get; }

    /// <summary>这个图标是否用不了了。</summary>
    public bool IsBroken => Item.IsBroken;

    /// <summary>是否已被用户移除。</summary>
    public bool IsRemoved => Item.Removed;

    /// <summary>状态文案（6.5：不说"失效"，说"这个图标用不了了"）。</summary>
    public string StatusText => Item.Removed
        ? "已移除"
        : Item.IsBroken ? Copy.BrokenIcon : "正常";

    /// <summary>是否通用（列表列）。</summary>
    public string CommonText => IsCommon ? "是" : "否";

    /// <summary>启动参数。</summary>
    public string Arguments => string.IsNullOrWhiteSpace(Item.Arguments) ? "（无）" : Item.Arguments;

    /// <summary>工作目录。</summary>
    public string WorkingDirectory => string.IsNullOrWhiteSpace(Item.WorkingDirectory) ? "（无）" : Item.WorkingDirectory;

    /// <summary>说明。</summary>
    public string Description => string.IsNullOrWhiteSpace(Item.Description) ? "（无）" : Item.Description;

    /// <summary>原始来源列表。</summary>
    public string SourcePathsText => Item.SourcePaths.Count == 0
        ? "（未记录来源）"
        : string.Join(Environment.NewLine, Item.SourcePaths);

    /// <summary>上次核验 / 扫描时间（本地时间）。</summary>
    public string LastSeenText => Item.LastSeenAt == default
        ? "（未核验）"
        : Item.LastSeenAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    /// <summary>是否被勾选（用于【移除所选】）。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
