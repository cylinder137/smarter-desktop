using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 健康检查与回退契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 5.5：启动时检查仓库所在卷是否就绪、当前桌面目录是否存在；
/// 不可用时按 <c>fallbackToOriginalDesktop</c> 恢复
/// <c>originalDesktopPath</c>（3.4：这是恢复系统默认桌面的唯一可靠依据）。
/// </remarks>
public interface IHealthService
{
    /// <summary>执行一次健康检查。</summary>
    /// <returns>检查结果；只读，不改动系统状态。</returns>
    HealthReport Check();

    /// <summary>把系统桌面路径恢复为 <c>originalDesktopPath</c>。</summary>
    /// <param name="error">失败时给出面向用户的中文错误文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否恢复成功。</returns>
    bool TryRestoreOriginalDesktop(out string? error);
}
