namespace SmartDesktop.Core.Models;

/// <summary>
/// 扫描命中的快捷方式类型。
/// </summary>
/// <remarks>
/// DESIGN.md 对 .url 的处理存在待定项：5.3 提到同步"只管理 .lnk 与 .url"，
/// 而 T-02 写明"v1 按普通项处理并提示"。因此本枚举只做类型标注，
/// <strong>是否扫描 / 同步 .url 由 C 轨道按 ADR 结论决定</strong>，此处不做实现承诺。
/// </remarks>
public enum ShortcutKind
{
    /// <summary>Windows 快捷方式（.lnk）。</summary>
    Lnk,

    /// <summary>网络快捷方式（.url）。</summary>
    Url
}
