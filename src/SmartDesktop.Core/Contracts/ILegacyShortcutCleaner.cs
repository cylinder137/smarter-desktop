using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 清理旧桌面文件夹里的残留快捷方式（DESIGN.md 6.4 桌面仓库组、ADR-017 G7）。
/// </summary>
public interface ILegacyShortcutCleaner
{
    /// <summary>删除 <paramref name="oldDesktopPath"/> 下残留的快捷方式（.lnk / .url）。</summary>
    /// <param name="oldDesktopPath">旧桌面文件夹绝对路径（对应 settings.originalDesktopPath）。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>清理报告；旧桌面文件夹不存在时按零残留返回，不算失败。</returns>
    LegacyCleanupReport Cleanup(string oldDesktopPath, CancellationToken ct = default);
}
