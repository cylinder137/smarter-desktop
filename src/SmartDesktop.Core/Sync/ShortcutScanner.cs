using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Sync;

/// <summary>
/// <see cref="IShortcutScanner"/> 的默认实现：扫描若干根目录下的快捷方式（DESIGN.md 4.4 / 5.7）。
/// </summary>
/// <remarks>
/// 只扫描根目录的顶层项（桌面目录是扁平的），不递归进入子目录。收集 <c>.lnk</c> 与
/// <c>.url</c> 两类；<c>.lnk</c> 用 <see cref="IShortcutParser"/> 填充 <see cref="ShortcutHit.Info"/>，
/// <c>.url</c> 只做类型标注（T-02 待定，v1 不进链接库）。单条解析失败不中断整批扫描。
/// </remarks>
public sealed class ShortcutScanner : IShortcutScanner
{
    private readonly IShortcutParser _parser;

    /// <summary>构造扫描器。</summary>
    /// <param name="parser">用于解析 .lnk 的解析器。</param>
    /// <exception cref="ArgumentNullException"><paramref name="parser"/> 为 <see langword="null"/>。</exception>
    public ShortcutScanner(IShortcutParser parser)
    {
        ArgumentNullException.ThrowIfNull(parser);
        _parser = parser;
    }

    /// <inheritdoc/>
    public IReadOnlyList<ShortcutHit> Scan(IEnumerable<string> roots, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(roots);

        var hits = new List<ShortcutHit>();

        foreach (string root in roots)
        {
            ct.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                continue;
            }

            string fullRoot = Path.GetFullPath(root);

            foreach (string file in Directory.EnumerateFiles(fullRoot, "*", SearchOption.TopDirectoryOnly)
                         .OrderBy(static f => f, StringComparer.OrdinalIgnoreCase))
            {
                ct.ThrowIfCancellationRequested();

                string extension = Path.GetExtension(file);
                if (!IsShortcutExtension(extension))
                {
                    continue;
                }

                ShortcutKind kind = extension.Equals(".url", StringComparison.OrdinalIgnoreCase)
                    ? ShortcutKind.Url
                    : ShortcutKind.Lnk;

                ShortcutInfo info = new();
                if (kind == ShortcutKind.Lnk)
                {
                    try
                    {
                        info = _parser.Parse(file);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // 单条 .lnk 解析失败不中断整批，Info 保持默认值（HasTarget = false）。
                        info = new ShortcutInfo();
                    }
                }

                var fileInfo = new FileInfo(file);
                hits.Add(new ShortcutHit
                {
                    LnkPath = file,
                    FileName = Path.GetFileName(file),
                    SourceRoot = fullRoot,
                    LastWriteTimeUtc = fileInfo.LastWriteTimeUtc,
                    SizeBytes = fileInfo.Length,
                    Kind = kind,
                    Info = info
                });
            }
        }

        return hits;
    }

    private static bool IsShortcutExtension(string extension) =>
        extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
        || extension.Equals(".url", StringComparison.OrdinalIgnoreCase);
}
