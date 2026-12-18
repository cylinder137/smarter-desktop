using SmartDesktop.App.Ports;
using SmartDesktop.Core.Contracts;

namespace SmartDesktop.App.Services;

/// <summary>
/// <see cref="IDesktopLinkEditor"/> 的转发实现。
/// </summary>
/// <remarks>
/// <para>
/// ADR-18 §3 已把本端口的两个成员并入 <see cref="IDesktopService"/>
/// （<c>SetShortcutIds</c> / <c>AddShortcuts</c>，签名一致），D 轨实现位于
/// <c>Core/Desktops/**</c>。端口本身因此不再有独立职责。
/// </para>
/// <para>
/// 保留转发而不是直接删除端口：E 轨有 5 处视图模型引用 <c>IAppServices.DesktopLinks</c>
/// （桌面页编辑/拖拽、链接库加入清单、向导两步），删除需要连带改动视图模型；
/// 本轮只做端口接线，不扩散到视图模型。
/// </para>
/// <para>
/// 端口已无独立职责，后续可按 ADR-17 决策 1「冻结后 App 侧端口可整体删除」清理。
/// </para>
/// </remarks>
public sealed class DesktopLinkEditorAdapter : IDesktopLinkEditor
{
    private readonly IDesktopService _desktops;

    /// <summary>构造转发器。</summary>
    /// <param name="desktops">桌面服务（唯一实现来源）。</param>
    /// <exception cref="ArgumentNullException"><paramref name="desktops"/> 为 <see langword="null"/>。</exception>
    public DesktopLinkEditorAdapter(IDesktopService desktops)
    {
        ArgumentNullException.ThrowIfNull(desktops);
        _desktops = desktops;
    }

    /// <inheritdoc/>
    public void SetShortcutIds(string desktopId, IReadOnlyCollection<string> shortcutIds) =>
        _desktops.SetShortcutIds(desktopId, shortcutIds);

    /// <inheritdoc/>
    public void AddShortcuts(string desktopId, IReadOnlyCollection<string> shortcutIds) =>
        _desktops.AddShortcuts(desktopId, shortcutIds);
}
