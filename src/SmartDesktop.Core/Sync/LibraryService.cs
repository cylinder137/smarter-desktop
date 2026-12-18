using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Sync;

/// <summary>
/// <see cref="ILibraryService"/> 的默认实现：链接库（links）的读写、去重、同步与核验。
/// </summary>
/// <remarks>
/// <para>数据落盘统一走 <see cref="IJsonStore"/>（DESIGN.md 3.5 原子写 + 串行化）；
/// 本类另加进程内锁，保证「读-改-写」整体原子，避免两个 Upsert 并发时互相覆盖。</para>
/// <para>去重键 = <see cref="LinkId.FromNormalizedTarget(string)"/>（3.2）；规范化由
/// <see cref="IShortcutParser.NormalizeTarget"/> 完成，本类不自行规范化。</para>
/// </remarks>
public sealed class LibraryService : ILibraryService
{
    private readonly IJsonStore _store;
    private readonly IShortcutParser _parser;
    private readonly IShortcutScanner _scanner;
    private readonly string _linksDirectory;
    private readonly string _linksFilePath;
    private readonly object _sync = new();

    /// <summary>构造链接库服务。</summary>
    /// <param name="store">JSON 存储。</param>
    /// <param name="rootPath">仓库根目录；用于派生 links 目录与 links.json 路径。</param>
    /// <param name="parser">.lnk 解析器。</param>
    /// <param name="scanner">快捷方式扫描器。</param>
    public LibraryService(IJsonStore store, string rootPath, IShortcutParser parser, IShortcutScanner scanner)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(scanner);

        _store = store;
        _parser = parser;
        _scanner = scanner;
        _linksDirectory = RepositoryLayout.GetLinksDirectory(rootPath);
        _linksFilePath = RepositoryLayout.GetLinksFilePath(rootPath);
    }

    /// <inheritdoc/>
    public IReadOnlyList<LibraryItem> GetItems(bool includeRemoved = false)
    {
        lock (_sync)
        {
            LinkLibraryDocument document = LoadDocument();
            return includeRemoved
                ? document.Items.ToList()
                : document.Items.Where(i => !i.Removed).ToList();
        }
    }

    /// <inheritdoc/>
    public LibraryItem Upsert(LibraryItem item, string lnkSourcePath)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkSourcePath);

        lock (_sync)
        {
            LinkLibraryDocument document = LoadDocument();
            DateTime now = DateTime.UtcNow;

            string id = ComputeId(item);
            LibraryItem? existing = document.Items.FirstOrDefault(i => i.Id == id);

            if (existing is null)
            {
                string fileName = EnsureUniqueFileName(item.FileName, id, lnkSourcePath, document.Items);
                var created = item with
                {
                    Id = id,
                    FileName = fileName,
                    Removed = false,
                    IsBroken = false,
                    AddedAt = now,
                    LastSeenAt = now,
                    SourcePaths = MergePaths(item.SourcePaths, [lnkSourcePath])
                };

                CopyIntoLinks(lnkSourcePath, fileName);
                document.Items.Add(created);
                SaveDocument(document);
                return created;
            }

            // 已存在：保留 id / fileName / AddedAt / Removed，刷新其余元数据并收进最新副本。
            var updated = existing with
            {
                DisplayName = item.DisplayName,
                TargetPath = item.TargetPath,
                NormalizedTarget = item.NormalizedTarget,
                Arguments = item.Arguments,
                WorkingDirectory = item.WorkingDirectory,
                Description = item.Description,
                IsFolder = item.IsFolder,
                IconPath = item.IconPath,
                LastSeenAt = now,
                SourcePaths = MergePaths(existing.SourcePaths, item.SourcePaths.Concat([lnkSourcePath]))
            };

            CopyIntoLinks(lnkSourcePath, existing.FileName);
            Replace(document, updated);
            SaveDocument(document);
            return updated;
        }
    }

    /// <inheritdoc/>
    public void SetRemoved(string id, bool removed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        lock (_sync)
        {
            LinkLibraryDocument document = LoadDocument();
            LibraryItem? existing = document.Items.FirstOrDefault(i => i.Id == id);
            if (existing is null)
            {
                return;
            }

            Replace(document, existing with { Removed = removed });
            SaveDocument(document);
        }
    }

    /// <inheritdoc/>
    public LinkUpdateReport UpdateLibrary(IEnumerable<string> scanRoots, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scanRoots);

        lock (_sync)
        {
            var report = new LinkUpdateReport { StartedAt = DateTime.UtcNow };
            IReadOnlyList<ShortcutHit> hits = _scanner.Scan(scanRoots, ct);
            LinkLibraryDocument document = LoadDocument();
            DateTime now = DateTime.UtcNow;

            foreach (ShortcutHit hit in hits)
            {
                ct.ThrowIfCancellationRequested();

                // .url 待定（T-02），v1 不进链接库，按普通项处理。
                if (hit.Kind != ShortcutKind.Lnk)
                {
                    continue;
                }

                string? normalized = _parser.NormalizeTarget(hit.Info, hit.LnkPath);
                string dedupKey = normalized ?? hit.FileName.ToLowerInvariant();
                string id = LinkId.FromNormalizedTarget(dedupKey);

                LibraryItem? existing = document.Items.FirstOrDefault(i => i.Id == id);

                if (existing is { Removed: true })
                {
                    // 7.2.4：removed 条目不回填，仅在报告中提示「被忽略的重新出现项」。
                    report.Ignored.Add(new IgnoredShortcutEntry
                    {
                        ItemId = existing.Id,
                        DisplayName = existing.DisplayName,
                        LnkPath = hit.LnkPath,
                        NormalizedTarget = normalized
                    });
                    continue;
                }

                if (existing is null)
                {
                    LibraryItem created = CreateItem(hit, normalized, id, now, document.Items);
                    if (TryCopyIntoLinks(hit.LnkPath, created.FileName, report))
                    {
                        document.Items.Add(created);
                        report.Added.Add(created);
                    }

                    continue;
                }

                string linksCopy = Path.Combine(_linksDirectory, existing.FileName);
                DateTime existingWriteTime = File.Exists(linksCopy)
                    ? File.GetLastWriteTimeUtc(linksCopy)
                    : DateTime.MinValue;

                if (hit.LastWriteTimeUtc > existingWriteTime)
                {
                    // 4.4：取最新——来源比 links 副本更新时覆盖副本并刷新元数据。
                    LibraryItem updated = UpdateItemFromHit(existing, hit, normalized, now);
                    if (TryCopyIntoLinks(hit.LnkPath, existing.FileName, report))
                    {
                        Replace(document, updated);
                        report.Updated.Add(updated);
                    }

                    continue;
                }

                // 未更新：仅合并来源、刷新 lastSeenAt，不复制副本。
                Replace(document, existing with
                {
                    LastSeenAt = now,
                    SourcePaths = MergePaths(existing.SourcePaths, [hit.LnkPath])
                });
            }

            report.Removed.AddRange(document.Items.Where(i => i.Removed));
            ReachabilityAudit audit = AuditReachabilityCore(document, ct);

            SaveDocument(document);
            return report with { Audit = audit, CompletedAt = DateTime.UtcNow };
        }
    }

    /// <inheritdoc/>
    public ReachabilityAudit AuditReachability(CancellationToken ct)
    {
        lock (_sync)
        {
            LinkLibraryDocument document = LoadDocument();
            ReachabilityAudit audit = AuditReachabilityCore(document, ct);
            SaveDocument(document);
            return audit;
        }
    }

    private ReachabilityAudit AuditReachabilityCore(LinkLibraryDocument document, CancellationToken ct)
    {
        var audit = new ReachabilityAudit { CheckedAt = DateTime.UtcNow };

        // 7.2.5 轻量对账：JSON 条目的 .lnk 副本缺失时标记 isBroken，而不是默默消失。
        // 用快照遍历，避免下方 Replace 修改列表元素时使枚举器失效。
        foreach (LibraryItem item in document.Items.ToList())
        {
            if (item.Removed || string.IsNullOrWhiteSpace(item.FileName))
            {
                continue;
            }

            string copyPath = Path.Combine(_linksDirectory, item.FileName);
            if (!File.Exists(copyPath))
            {
                Replace(document, item with { IsBroken = true });
                audit.Items.Add(new ReachabilityAuditItem
                {
                    ItemId = item.Id,
                    DisplayName = item.DisplayName,
                    FileName = item.FileName,
                    LnkPath = copyPath,
                    Reachability = Reachability.Broken(item.NormalizedTarget, "链接库副本缺失")
                });
            }
        }

        // 5.7 第 3 步：遍历 links 下全部 .lnk，判定目标可达性（只做存在性判断，绝不启动目标）。
        if (Directory.Exists(_linksDirectory))
        {
            foreach (string lnkPath in Directory.EnumerateFiles(_linksDirectory, "*.lnk", SearchOption.TopDirectoryOnly)
                         .OrderBy(static f => f, StringComparer.OrdinalIgnoreCase))
            {
                ct.ThrowIfCancellationRequested();

                ShortcutInfo info;
                try
                {
                    info = _parser.Parse(lnkPath);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    info = new ShortcutInfo();
                }

                Reachability reachability = _parser.Check(info, lnkPath);

                string fileName = Path.GetFileName(lnkPath);
                LibraryItem? item = document.Items.FirstOrDefault(i =>
                    i.FileName.Equals(fileName, StringComparison.OrdinalIgnoreCase));

                if (item is not null)
                {
                    Replace(document, item with { IsBroken = reachability.Status == ReachabilityStatus.Broken });
                }

                audit.Items.Add(new ReachabilityAuditItem
                {
                    ItemId = item?.Id ?? string.Empty,
                    DisplayName = item?.DisplayName ?? fileName,
                    FileName = fileName,
                    LnkPath = lnkPath,
                    Reachability = reachability
                });
            }
        }

        return audit;
    }

    private LibraryItem CreateItem(
        ShortcutHit hit,
        string? normalized,
        string id,
        DateTime now,
        IReadOnlyList<LibraryItem> existingItems)
    {
        string fileName = EnsureUniqueFileName(hit.FileName, id, hit.LnkPath, existingItems);
        return new LibraryItem
        {
            Id = id,
            DisplayName = Path.GetFileNameWithoutExtension(hit.FileName),
            FileName = fileName,
            TargetPath = hit.Info.TargetPath ?? string.Empty,
            NormalizedTarget = normalized ?? string.Empty,
            Arguments = hit.Info.Arguments,
            WorkingDirectory = hit.Info.WorkingDirectory,
            Description = hit.Info.Description,
            IsFolder = hit.Info.IsFolder,
            IconPath = hit.Info.IconPath,
            Removed = false,
            IsBroken = false,
            AddedAt = now,
            LastSeenAt = now,
            SourcePaths = [hit.LnkPath]
        };
    }

    private static LibraryItem UpdateItemFromHit(LibraryItem existing, ShortcutHit hit, string? normalized, DateTime now) =>
        existing with
        {
            DisplayName = Path.GetFileNameWithoutExtension(hit.FileName),
            TargetPath = hit.Info.TargetPath ?? string.Empty,
            NormalizedTarget = normalized ?? string.Empty,
            Arguments = hit.Info.Arguments,
            WorkingDirectory = hit.Info.WorkingDirectory,
            Description = hit.Info.Description,
            IsFolder = hit.Info.IsFolder,
            IconPath = hit.Info.IconPath,
            LastSeenAt = now,
            SourcePaths = MergePaths(existing.SourcePaths, [hit.LnkPath])
        };

    private static string ComputeId(LibraryItem item) =>
        LinkId.FromNormalizedTarget(
            string.IsNullOrEmpty(item.NormalizedTarget)
                ? item.FileName.ToLowerInvariant()
                : item.NormalizedTarget);

    private void CopyIntoLinks(string lnkSourcePath, string fileName)
    {
        Directory.CreateDirectory(_linksDirectory);
        string destination = Path.Combine(_linksDirectory, fileName);
        File.Copy(lnkSourcePath, destination, overwrite: true);
    }

    private bool TryCopyIntoLinks(string lnkSourcePath, string fileName, LinkUpdateReport report)
    {
        try
        {
            CopyIntoLinks(lnkSourcePath, fileName);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report.Errors.Add($"收进链接库失败：{fileName} - {ex.Message}");
            return false;
        }
    }

    private static string EnsureUniqueFileName(
        string desiredFileName,
        string selfId,
        string sourcePath,
        IReadOnlyList<LibraryItem> items)
    {
        if (string.IsNullOrWhiteSpace(desiredFileName))
        {
            return desiredFileName;
        }

        var taken = new HashSet<string>(
            items.Where(i => i.Id != selfId).Select(i => i.FileName),
            StringComparer.OrdinalIgnoreCase);

        if (!taken.Contains(desiredFileName))
        {
            return desiredFileName;
        }

        // 7.2.3：不同目标同名时，后者文件名追加来源父目录名，如 chrome.lnk → chrome (Google).lnk。
        string name = Path.GetFileNameWithoutExtension(desiredFileName);
        string extension = Path.GetExtension(desiredFileName);
        string parent = Path.GetFileName(Path.GetDirectoryName(sourcePath) ?? string.Empty);
        string stem = string.IsNullOrEmpty(parent) ? name : $"{name} ({parent})";

        string candidate = $"{stem}{extension}";
        int n = 2;
        while (taken.Contains(candidate))
        {
            candidate = $"{stem} ({n++}){extension}";
        }

        return candidate;
    }

    private static List<string> MergePaths(IEnumerable<string> existing, IEnumerable<string> additional)
    {
        var merged = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in existing.Concat(additional))
        {
            if (seen.Add(path))
            {
                merged.Add(path);
            }
        }

        return merged;
    }

    private static void Replace(LinkLibraryDocument document, LibraryItem updated)
    {
        int index = document.Items.FindIndex(i => i.Id == updated.Id);
        if (index >= 0)
        {
            document.Items[index] = updated;
        }
    }

    private LinkLibraryDocument LoadDocument()
    {
        JsonLoadResult<LinkLibraryDocument> result = _store.Load<LinkLibraryDocument>(_linksFilePath);
        return result.Value;
    }

    private void SaveDocument(LinkLibraryDocument document)
    {
        _store.Save(_linksFilePath, document with { UpdatedAt = DateTime.UtcNow });
    }
}
