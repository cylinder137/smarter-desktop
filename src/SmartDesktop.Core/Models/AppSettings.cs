using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// <c>settings.json</c> 文档根（DESIGN.md 3.4）。
/// </summary>
/// <remarks>
/// 字段集合与 3.4 的示例严格一致，未做扩充；
/// 6.4 设置页提到但 3.4 未落盘的项（主题、界面语言、开机后延迟出现秒数）暂未建模，
/// 需要时走 ADR 补充字段。
/// </remarks>
public sealed record AppSettings : ISchemaVersioned
{
    /// <inheritdoc/>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = SchemaVersions.Current;

    /// <summary>仓库根目录（用户初始化时选定）。</summary>
    [JsonPropertyName("rootPath")]
    public string RootPath { get; init; } = string.Empty;

    /// <summary>当前桌面 id；<c>desktops.json</c> 的同名字段以本字段为准（3.3）。</summary>
    [JsonPropertyName("currentDesktopId")]
    public string? CurrentDesktopId { get; init; }

    /// <summary>
    /// 首次初始化时、任何切换发生之前捕获的用户原始桌面路径。
    /// 这是"恢复系统默认桌面"的唯一可靠依据（3.4）。
    /// </summary>
    [JsonPropertyName("originalDesktopPath")]
    public string OriginalDesktopPath { get; init; } = string.Empty;

    /// <summary>是否开机自启（默认开启）。</summary>
    [JsonPropertyName("autoStartEnabled")]
    public bool AutoStartEnabled { get; init; } = true;

    /// <summary>健康检查发现仓库盘不可用时是否自动回退原桌面（默认开启）。</summary>
    [JsonPropertyName("fallbackToOriginalDesktop")]
    public bool FallbackToOriginalDesktop { get; init; } = true;

    /// <summary>悬浮球设置。</summary>
    [JsonPropertyName("floatingBall")]
    public FloatingBallSettings FloatingBall { get; init; } = new();

    /// <summary>是否已提示过"清理旧桌面文件夹残留快捷方式"。</summary>
    [JsonPropertyName("legacyCleanupPrompted")]
    public bool LegacyCleanupPrompted { get; init; }

    /// <summary>是否已提示过 OneDrive 桌面备份冲突。</summary>
    [JsonPropertyName("oneDriveConflictWarned")]
    public bool OneDriveConflictWarned { get; init; }
}
