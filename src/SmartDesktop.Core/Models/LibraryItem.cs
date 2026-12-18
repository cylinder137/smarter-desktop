using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 链接库条目，对应 <c>links.json</c> 中 <c>items</c> 数组的一个元素（DESIGN.md 3.2）。
/// </summary>
/// <remarks>
/// 字段名与 JSON 键一一对应并显式标注，避免序列化选项差异导致落盘格式漂移。
/// 条目是不可变值语义：修改请用 <c>with</c> 生成新实例。
/// </remarks>
public sealed record LibraryItem
{
    /// <summary>稳定标识：由 <see cref="NormalizedTarget"/> 计算得到（<see cref="LinkId"/>）。</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>显示名。</summary>
    [JsonPropertyName("displayName")]
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>在 links 目录内的实际文件名；不同目标同名时追加父目录名。</summary>
    [JsonPropertyName("fileName")]
    public string FileName { get; init; } = string.Empty;

    /// <summary>.lnk 中记录的原始目标路径。</summary>
    [JsonPropertyName("targetPath")]
    public string TargetPath { get; init; } = string.Empty;

    /// <summary>去重键：小写化、去尾部反斜杠、展开环境变量与相对路径后的目标路径。</summary>
    [JsonPropertyName("normalizedTarget")]
    public string NormalizedTarget { get; init; } = string.Empty;

    /// <summary>启动参数。</summary>
    [JsonPropertyName("arguments")]
    public string Arguments { get; init; } = string.Empty;

    /// <summary>工作目录。</summary>
    [JsonPropertyName("workingDirectory")]
    public string WorkingDirectory { get; init; } = string.Empty;

    /// <summary>说明文字。</summary>
    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;

    /// <summary>目标是否为文件夹。</summary>
    [JsonPropertyName("isFolder")]
    public bool IsFolder { get; init; }

    /// <summary>图标路径；无自定义图标时为 <see langword="null"/>。</summary>
    [JsonPropertyName("iconPath")]
    public string? IconPath { get; init; }

    /// <summary>用户手动移除标记。为 <see langword="true"/> 时"更新链接库"不再回填该目标（7.2.4）。</summary>
    [JsonPropertyName("removed")]
    public bool Removed { get; init; }

    /// <summary>上次可达性核验判定目标不可达。仅标记，不自动删除（7.3.3）。</summary>
    [JsonPropertyName("isBroken")]
    public bool IsBroken { get; init; }

    /// <summary>通用项标记：为 true 表示仍是"所有人都能看到的桌面图标"（仍在公共桌面，6.3、ADR-03）。</summary>
    [JsonPropertyName("isCommon")]
    public bool IsCommon { get; init; }

    /// <summary>首次入库时间（UTC）。</summary>
    [JsonPropertyName("addedAt")]
    public DateTime AddedAt { get; init; }

    /// <summary>上次扫描到该目标的时间（UTC）。</summary>
    [JsonPropertyName("lastSeenAt")]
    public DateTime LastSeenAt { get; init; }

    /// <summary>本次扫描发现该目标的全部位置，用于 UI 展示"来自哪里"与冲突提示。</summary>
    [JsonPropertyName("sourcePaths")]
    public List<string> SourcePaths { get; init; } = [];
}
