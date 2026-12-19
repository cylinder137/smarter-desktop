namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 图标提取契约（DESIGN.md 6.3、ADR-024）。
/// </summary>
/// <remarks>
/// Core 不依赖 WPF，也不引入 <c>System.Drawing.Common</c>（8.2 / 8.4）：
/// 本契约只返回 PNG 字节，由 App 侧转成图像对象并冻结。
/// 原生实现收敛到 <c>Core/Native/**</c>（ADR-16）。
/// </remarks>
public interface IIconService
{
    /// <summary>提取图标并编码为 PNG。</summary>
    /// <param name="path">目标文件或 .lnk 路径。</param>
    /// <param name="iconPath">自定义图标路径（LibraryItem.IconPath）；无则为 null。</param>
    /// <param name="iconIndex">图标索引。</param>
    /// <param name="size">期望边长（像素）。</param>
    /// <param name="png">成功时返回 PNG 字节。</param>
    /// <returns>是否成功；失败不抛异常。</returns>
    /// <remarks>
    /// Core 不得依赖 WPF / System.Drawing.Common（8.2 / 8.4）。
    /// 跨用户无读权限时返回 false —— 不是错误，调用方不得弹窗或中断渲染。
    /// </remarks>
    bool TryGetIconPng(string path, string? iconPath, int iconIndex, int size, out byte[]? png);
}
