using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// UAC 提权子进程契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 7.5：同一 exe 以 <c>--elevated-apply &lt;payload.json&gt;</c> 重新启动并使用
/// <c>runas</c> 动词；子进程把结果写入 <c>payloadPath + ".result"</c>，父进程轮询读取。
/// 子进程必须校验参数：只允许操作 payload 中明确列出的、且位于公共桌面目录内的路径。
/// 用户拒绝 UAC 时返回 <see cref="ElevationResult.IsCancelled"/>，调用方降级处理（R-03）。
/// </remarks>
public interface IElevationService
{
    /// <summary>以提权方式执行一个 payload 文件。</summary>
    /// <param name="payloadPath">payload JSON 文件绝对路径。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>提权执行结果，含逐项成功 / 失败明细。</returns>
    Task<ElevationResult> RunElevatedAsync(string payloadPath, CancellationToken ct);
}
