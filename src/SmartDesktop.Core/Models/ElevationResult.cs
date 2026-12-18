using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 一次提权执行的结果（DESIGN.md 7.5）。
/// </summary>
/// <remarks>
/// 某项失败（如文件被占用）时保留该项在公共桌面，报告给用户，不阻断其余项。
/// 用户拒绝 UAC 时 <see cref="IsCancelled"/> 为 <see langword="true"/>，调用方降级处理（R-03）。
/// </remarks>
public sealed record ElevationResult
{
    /// <summary>payload 文件绝对路径。</summary>
    public string PayloadPath { get; init; } = string.Empty;

    /// <summary>子进程写出的 result 文件路径；未生成时为 <see langword="null"/>。</summary>
    public string? ResultFilePath { get; init; }

    /// <summary>整体是否成功（子进程正常结束且全部操作成功）。</summary>
    public bool IsSuccess { get; init; }

    /// <summary>用户是否拒绝了 UAC 提权。</summary>
    public bool IsCancelled { get; init; }

    /// <summary>子进程退出码。</summary>
    public int ExitCode { get; init; }

    /// <summary>整体错误信息（面向用户的中文文案）；无错误时为 <see langword="null"/>。</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>开始时间（UTC）。</summary>
    public DateTime StartedAt { get; init; }

    /// <summary>完成时间（UTC）；未完成时为 <see langword="null"/>。</summary>
    public DateTime? CompletedAt { get; init; }

    /// <summary>逐项结果。</summary>
    public List<ElevationOperationResult> Operations { get; init; } = [];

    /// <summary>成功项数量。</summary>
    [JsonIgnore]
    public int SucceededCount => Operations.Count(o => o.IsSuccess);

    /// <summary>失败项数量。</summary>
    [JsonIgnore]
    public int FailedCount => Operations.Count(o => !o.IsSuccess);
}
