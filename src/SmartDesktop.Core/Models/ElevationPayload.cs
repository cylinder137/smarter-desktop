using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 提权 payload 文件内容（DESIGN.md 7.5）。
/// </summary>
/// <remarks>
/// 形状：<c>{ "operations": [ { "op": "moveToLibrary", "sourcePath": "...", "targetName": "..." } ] }</c>。
/// payload 与 <c>payloadPath + ".result"</c> 由父子进程通过文件通信，不做共享内存。
/// </remarks>
public sealed record ElevationPayload
{
    /// <summary>待执行的操作列表；同一子进程内批量执行，合并为一次 UAC。</summary>
    [JsonPropertyName("operations")]
    public List<ElevationOperation> Operations { get; init; } = [];
}
