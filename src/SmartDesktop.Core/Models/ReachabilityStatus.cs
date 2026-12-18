namespace SmartDesktop.Core.Models;

/// <summary>
/// 可达性判定状态（DESIGN.md 7.3.2）。
/// </summary>
public enum ReachabilityStatus
{
    /// <summary>正常：目标存在。</summary>
    Reachable,

    /// <summary>已失效：目标不存在。</summary>
    Broken,

    /// <summary>无目标：.lnk 没有目标路径。</summary>
    NoTarget,

    /// <summary>未检测：UNC 网络路径不做判定，不计入失效。</summary>
    UncheckedNetwork
}
