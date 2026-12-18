using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 设置读写契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 3.4 / 3.5：<c>settings.json</c> 每次变更后立即落盘，
/// 写入必须经 <c>IJsonStore</c> 的进程内锁 + 文件级锁串行化。
/// </remarks>
public interface ISettingsStore
{
    /// <summary>当前设置快照。</summary>
    /// <remarks>
    /// 返回值按值语义使用：修改请用 <c>with</c> 生成新实例后调用 <see cref="Save"/>，
    /// 直接改属性不会落盘。
    /// </remarks>
    AppSettings Current { get; }

    /// <summary>保存设置并立即落盘。</summary>
    /// <param name="settings">待保存的设置。</param>
    void Save(AppSettings settings);
}
