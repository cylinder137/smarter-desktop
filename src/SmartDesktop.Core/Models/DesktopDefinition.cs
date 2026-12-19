using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 一个【桌面】的定义，对应 <c>desktops.json</c> 中 <c>desktops</c> 数组的一个元素（DESIGN.md 3.3）。
/// </summary>
/// <remarks>
/// 本程序管理的"桌面"是仓库根目录下的一个一级子文件夹，与 Windows 任务视图的虚拟桌面无关（0.2）。
/// </remarks>
public sealed record DesktopDefinition
{
    /// <summary>桌面 id，例如 <c>d-0001</c>。</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>显示名；与目录名解耦，允许重命名显示名而不动磁盘结构。</summary>
    [JsonPropertyName("displayName")]
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>桌面文件夹名（根目录下的一级子文件夹名）。</summary>
    [JsonPropertyName("folderName")]
    public string FolderName { get; init; } = string.Empty;

    /// <summary>桌面文件夹绝对路径。</summary>
    [JsonPropertyName("path")]
    public string Path { get; init; } = string.Empty;

    /// <summary>桌面类型。</summary>
    [JsonPropertyName("kind")]
    public DesktopKind Kind { get; init; } = DesktopKind.Normal;

    /// <summary>
    /// 所属用户名（ADR-023）；仓库内桌面为 <see langword="null"/>。
    /// </summary>
    /// <remarks>
    /// 只有 <see cref="DesktopKind.External"/> 会带用户名；
    /// 旧 <c>desktops.json</c> 没有该字段时按 <see langword="null"/> 读取（向后兼容）。
    /// </remarks>
    [JsonPropertyName("owner")]
    public string? Owner { get; init; }

    /// <summary>该桌面包含的链接库条目 id 集合。</summary>
    [JsonPropertyName("shortcutIds")]
    public List<string> ShortcutIds { get; init; } = [];

    /// <summary>创建时间（UTC）。</summary>
    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; init; }
}
