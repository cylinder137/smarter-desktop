namespace SmartDesktop.Core.Storage;

/// <summary>
/// <c>IJsonStore</c> 读取结果状态。
/// </summary>
public enum JsonLoadStatus
{
    /// <summary>正常读取。</summary>
    Loaded,

    /// <summary>文件不存在；返回默认值（首次初始化场景）。</summary>
    Missing,

    /// <summary>主文件损坏已隔离，并从 <c>.bak</c> 成功恢复。</summary>
    RecoveredFromBackup,

    /// <summary>主文件损坏已隔离，且 <c>.bak</c> 不可用；返回默认值。</summary>
    Corrupted,

    /// <summary>schema 版本不受支持（过新，或缺少迁移器）；返回默认值，调用方不应覆盖原文件。</summary>
    UnsupportedVersion
}
