namespace SmartDesktop.Core.Models;

/// <summary>
/// 健康检查发现的问题类型（DESIGN.md 5.5）。
/// </summary>
public enum HealthIssueCode
{
    /// <summary>尚未初始化（<c>settings.json</c> 不存在或无仓库根目录）。</summary>
    NotInitialized,

    /// <summary>仓库所在卷不可用（盘未就绪 / 被拔出）。</summary>
    RootVolumeUnavailable,

    /// <summary>当前桌面目录不存在。</summary>
    CurrentDesktopMissing,

    /// <summary>原始桌面路径不存在，无法回退。</summary>
    OriginalDesktopMissing,

    /// <summary>设置文件损坏或无法读取。</summary>
    SettingsUnreadable
}
