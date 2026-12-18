using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 快捷方式扫描契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 4.4 / 5.7：扫描若干根目录，只收集快捷方式。
/// 实现方（C 轨道）内部使用 <see cref="IShortcutParser"/> 填充
/// <see cref="ShortcutHit.Info"/>。
/// </remarks>
public interface IShortcutScanner
{
    /// <summary>扫描给定根目录下的全部快捷方式。</summary>
    /// <param name="roots">待扫描的根目录集合；不存在的目录由实现方跳过。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>扫描命中列表，按发现顺序排列。</returns>
    IReadOnlyList<ShortcutHit> Scan(IEnumerable<string> roots, CancellationToken ct);
}
