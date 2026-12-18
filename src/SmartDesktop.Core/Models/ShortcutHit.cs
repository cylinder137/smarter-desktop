namespace SmartDesktop.Core.Models;

/// <summary>
/// 扫描命中的一条快捷方式（DESIGN.md 4.4 / 5.7）。
/// </summary>
public sealed record ShortcutHit
{
    /// <summary>快捷方式文件绝对路径。</summary>
    public string LnkPath { get; init; } = string.Empty;

    /// <summary>文件名（含扩展名）。</summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>发现该文件的扫描根目录。</summary>
    public string SourceRoot { get; init; } = string.Empty;

    /// <summary>文件最后写入时间（UTC），用于"取最新"判定（4.4）。</summary>
    public DateTime LastWriteTimeUtc { get; init; }

    /// <summary>文件大小（字节），用于差异比较（R-05）。</summary>
    public long SizeBytes { get; init; }

    /// <summary>快捷方式类型。</summary>
    public ShortcutKind Kind { get; init; } = ShortcutKind.Lnk;

    /// <summary>解析结果；解析失败时各项为默认值且 <see cref="ShortcutInfo.HasTarget"/> 为 <see langword="false"/>。</summary>
    public ShortcutInfo Info { get; init; } = new();
}
