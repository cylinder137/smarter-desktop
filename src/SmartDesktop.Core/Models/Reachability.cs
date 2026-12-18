namespace SmartDesktop.Core.Models;

/// <summary>
/// 可达性判定结果（DESIGN.md 7.3.2）。
/// </summary>
/// <remarks>
/// 判定只做存在性检查，<strong>绝不执行目标程序</strong>。
/// </remarks>
public sealed record Reachability
{
    /// <summary>判定状态。</summary>
    public ReachabilityStatus Status { get; init; }

    /// <summary>参与判定的目标路径（规范化后）；无目标时为 <see langword="null"/>。</summary>
    public string? TargetPath { get; init; }

    /// <summary>判定原因，用于报告展示（例如"目标文件不存在"）。</summary>
    public string? Reason { get; init; }

    /// <summary>是否判定为可用。</summary>
    public bool IsReachable => Status == ReachabilityStatus.Reachable;

    /// <summary>是否判定为失效（不含"未检测"与"无目标"）。</summary>
    public bool IsBroken => Status == ReachabilityStatus.Broken;

    /// <summary>构造"正常"结果。</summary>
    /// <param name="targetPath">目标路径。</param>
    /// <returns>可达结果。</returns>
    public static Reachability Reachable(string? targetPath) => new()
    {
        Status = ReachabilityStatus.Reachable,
        TargetPath = targetPath
    };

    /// <summary>构造"已失效"结果。</summary>
    /// <param name="targetPath">目标路径。</param>
    /// <param name="reason">判定原因。</param>
    /// <returns>失效结果。</returns>
    public static Reachability Broken(string? targetPath, string? reason = null) => new()
    {
        Status = ReachabilityStatus.Broken,
        TargetPath = targetPath,
        Reason = reason
    };

    /// <summary>构造"无目标"结果。</summary>
    /// <returns>无目标结果。</returns>
    public static Reachability NoTarget() => new()
    {
        Status = ReachabilityStatus.NoTarget,
        Reason = "这个快捷方式没有目标"
    };

    /// <summary>构造"未检测（网络路径）"结果。</summary>
    /// <param name="targetPath">UNC 目标路径。</param>
    /// <returns>未检测结果。</returns>
    public static Reachability UncheckedNetwork(string? targetPath) => new()
    {
        Status = ReachabilityStatus.UncheckedNetwork,
        TargetPath = targetPath,
        Reason = "网络路径，未检测"
    };
}
