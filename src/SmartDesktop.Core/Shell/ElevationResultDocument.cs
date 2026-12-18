using System.Text.Json.Serialization;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// 提权子进程写出的 result 文件内容（DESIGN.md 7.5：<c>payloadPath + ".result"</c>）。
/// </summary>
/// <remarks>
/// <para>
/// 7.5 只规定了 result 文件的位置与"父进程轮询读取并提示每项成功 / 失败"，
/// 未规定字段形状；本类型是 B 轨对该文件格式的落地定义，读写双方都在 <c>Core/Shell</c> 内，
/// 不涉及任何已冻结接口。
/// </para>
/// <para>
/// 与 <see cref="ElevationResult"/> 的区别：result 文件由子进程写、只含子进程视角的字段；
/// <see cref="ElevationResult"/> 是父进程视角的完整结果（含是否被 UAC 取消、退出码等）。
/// </para>
/// </remarks>
public sealed record ElevationResultDocument
{
    /// <summary>本次执行的 payload 路径；父进程据此确认结果与请求对应。</summary>
    [JsonPropertyName("payloadPath")]
    public string PayloadPath { get; init; } = string.Empty;

    /// <summary>子进程开始时间（UTC）。</summary>
    [JsonPropertyName("startedAt")]
    public DateTime StartedAt { get; init; }

    /// <summary>子进程完成时间（UTC）。</summary>
    [JsonPropertyName("completedAt")]
    public DateTime CompletedAt { get; init; }

    /// <summary>逐项结果；顺序与 payload 中的 operations 一致。</summary>
    [JsonPropertyName("operations")]
    public List<ElevationOperationResult> Operations { get; init; } = [];

    /// <summary>整体错误（payload 无法读取、公共桌面无法定位等）；正常执行时为 <see langword="null"/>。</summary>
    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; init; }
}
