namespace SmartDesktop.Core.Models;

/// <summary>
/// 提权子进程中单个操作的执行结果（DESIGN.md 7.5）。
/// </summary>
public sealed record ElevationOperationResult
{
    /// <summary>对应 payload 中的操作。</summary>
    public ElevationOperation Operation { get; init; } = new();

    /// <summary>是否执行成功。</summary>
    public bool IsSuccess { get; init; }

    /// <summary>失败原因（面向用户的中文文案）；成功时为 <see langword="null"/>。</summary>
    public string? Error { get; init; }
}
