using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 备份清单契约（DESIGN.md 3.2、ADR-026）。
/// </summary>
/// <remarks>
/// 备份<strong>本体</strong>在 <c>&lt;root&gt;\links</c>（复用既有 <see cref="ILibraryService"/>），
/// 本契约只管<strong>索引与判据</strong>：清单文件为 <c>&lt;root&gt;\.smartsd\backup-manifest.json</c>。
/// 不另建备份目录。
/// </remarks>
public interface IBackupManifestStore
{
    /// <summary>读取备份清单；不存在时返回 null（= 首次运行）。</summary>
    BackupManifest? TryRead();

    /// <summary>校验清单有效性：可解析 + 每个条目的 links 副本存在且哈希匹配。</summary>
    /// <returns>校验结果；失败项给出面向用户的中文原因。</returns>
    BackupManifestValidation Validate();

    /// <summary>写入清单（原子写）。</summary>
    void Write(BackupManifest manifest);

    /// <summary>判断某源路径是否已被备份覆盖（删除闸门用）。</summary>
    /// <param name="sourcePath">待删除 .lnk 的源绝对路径。</param>
    /// <param name="entry">命中时返回对应条目。</param>
    /// <returns>是否覆盖且副本完好。</returns>
    bool TryGetCoveredEntry(string sourcePath, out BackupManifestEntry? entry);
}
