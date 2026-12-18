namespace SmartDesktop.Core.Models;

/// <summary>
/// .lnk 解析结果（DESIGN.md 7.3.1）。
/// </summary>
/// <remarks>
/// 只承载 .lnk 自身记录的信息，不含派生结果（规范化目标、可达性由
/// <c>IShortcutParser</c> 的另外两个方法给出）。
/// </remarks>
public sealed record ShortcutInfo
{
    /// <summary>目标路径；.lnk 无目标时为 <see langword="null"/>。</summary>
    public string? TargetPath { get; init; }

    /// <summary>启动参数。</summary>
    public string Arguments { get; init; } = string.Empty;

    /// <summary>工作目录。</summary>
    public string WorkingDirectory { get; init; } = string.Empty;

    /// <summary>说明文字。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>图标位置；无自定义图标时为 <see langword="null"/>。</summary>
    public string? IconPath { get; init; }

    /// <summary>图标索引。</summary>
    /// <remarks><c>links.json</c> v1 不持久化该字段（3.2 无对应键）。</remarks>
    public int IconIndex { get; init; }

    /// <summary>目标是否为文件夹。</summary>
    public bool IsFolder { get; init; }

    /// <summary>是否存在非空目标。</summary>
    public bool HasTarget => !string.IsNullOrWhiteSpace(TargetPath);
}
