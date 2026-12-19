using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// <c>settings.json</c> 文档根（DESIGN.md 3.4）。
/// </summary>
/// <remarks>
/// 字段集合与 3.4 的示例严格一致，顺序也一致；
/// A2 波次按 ADR-013（主题 / 界面语言 / 开机延迟）、ADR-014（系统默认桌面路径）
/// 与 ADR-018 §6（启动时自动切换上次桌面、悬浮球摆放位置）补齐了缺失字段。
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
    /// 语义是"回退到上次可用位置"，**不是**"系统默认桌面"（3.4、ADR-14）。
    /// </summary>
    [JsonPropertyName("originalDesktopPath")]
    public string OriginalDesktopPath { get; init; } = string.Empty;

    /// <summary>
    /// 系统默认桌面路径，取 <c>%USERPROFILE%\Desktop</c>，不随用户既有重定向而变。
    /// "恢复系统默认桌面"与卸载还原只用它（3.4、ADR-14）。
    /// </summary>
    [JsonPropertyName("systemDefaultDesktopPath")]
    public string? SystemDefaultDesktopPath { get; init; }

    /// <summary>是否开机自启（默认开启）。</summary>
    [JsonPropertyName("autoStartEnabled")]
    public bool AutoStartEnabled { get; init; } = true;

    /// <summary>健康检查发现仓库盘不可用时是否自动回退原桌面（默认开启）。</summary>
    [JsonPropertyName("fallbackToOriginalDesktop")]
    public bool FallbackToOriginalDesktop { get; init; } = true;

    /// <summary>启动时自动切换到上次桌面（6.4 通用组，默认关闭）。</summary>
    [JsonPropertyName("restoreLastDesktopOnStartup")]
    public bool RestoreLastDesktopOnStartup { get; init; }

    /// <summary>主题：跟随系统 / 浅色 / 深色（ADR-13、6.4 外观组）。</summary>
    [JsonPropertyName("theme")]
    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>界面语言，当前仅简体中文（ADR-13、6.4 外观组）。</summary>
    [JsonPropertyName("uiLanguage")]
    public string UiLanguage { get; init; } = "zh-CN";

    /// <summary>开机后悬浮球延迟出现的秒数（ADR-13、6.4 悬浮球组）。</summary>
    [JsonPropertyName("startupDelaySeconds")]
    public int StartupDelaySeconds { get; init; }

    /// <summary>悬浮球设置。</summary>
    [JsonPropertyName("floatingBall")]
    public FloatingBallSettings FloatingBall { get; init; } = new();

    /// <summary>
    /// 是否已展示过「会读取并备份其他用户桌面」的告知（ADR-022 / ADR-026）。
    /// </summary>
    /// <remarks>
    /// 隐私告知义务：跨用户备份前必须明示并取得用户同意。
    /// </remarks>
    [JsonPropertyName("crossUserConsentShown")]
    public bool CrossUserConsentShown { get; init; }

    /// <summary>启动时是否自动执行一次维护（ADR-027 决策 5）。</summary>
    /// <remarks>
    /// 自动维护仍受备份闸门约束：备份缺失或校验失败时只允许只读扫描。
    /// </remarks>
    [JsonPropertyName("autoMaintainOnStartup")]
    public bool AutoMaintainOnStartup { get; init; }

    /// <summary>是否已提示过"清理旧桌面文件夹残留快捷方式"。</summary>
    [JsonPropertyName("legacyCleanupPrompted")]
    public bool LegacyCleanupPrompted { get; init; }

    /// <summary>是否已提示过 OneDrive 桌面备份冲突。</summary>
    [JsonPropertyName("oneDriveConflictWarned")]
    public bool OneDriveConflictWarned { get; init; }
}
