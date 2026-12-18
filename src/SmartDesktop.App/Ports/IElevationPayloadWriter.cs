using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Ports;

/// <summary>
/// 提权 payload 写盘端口（DESIGN.md 7.5）。
/// </summary>
/// <remarks>
/// <para>
/// 7.5 规定父进程写 payload JSON、子进程写 <c>payloadPath + ".result"</c>，
/// 但 8.4 的 <c>IElevationService</c> 只接收 payload 路径，不负责生成 payload；
/// ViewModel 又不允许做 IO（8.8），因此由本端口承担写盘。
/// </para>
/// <para>
/// payload 内容只允许 <see cref="ElevationOperationKinds"/> 中已登记的 op，
/// 新增 op 必须走 ADR（7.5）。
/// </para>
/// </remarks>
public interface IElevationPayloadWriter
{
    /// <summary>把操作列表写成 payload 文件。</summary>
    /// <param name="operations">待执行的操作；为空时返回 <see langword="null"/>。</param>
    /// <returns>payload 文件绝对路径；无操作时为 <see langword="null"/>。</returns>
    string? WritePayload(IReadOnlyList<ElevationOperation> operations);

    /// <summary>清理 payload 与 result 文件。</summary>
    /// <param name="payloadPath">payload 文件绝对路径。</param>
    void Cleanup(string? payloadPath);
}
