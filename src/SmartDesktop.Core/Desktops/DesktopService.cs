using System.Globalization;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Migration;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;
using SmartDesktop.Core.Sync;

namespace SmartDesktop.Core.Desktops;

/// <summary>
/// <see cref="IDesktopService"/> 的实现：【桌面】的增删改查与切换（ADR-10 授权 D 轨实现）。
/// </summary>
/// <remarks>
/// <para>
/// <strong>Create</strong> 按 ADR-12 定名：显示名允许重名，<strong>目录名必须唯一</strong>，
/// 冲突追加 <c> (2)</c> 序号；显示名为空时取 <c>新建桌面n</c>（n 为最小可用整数）。
/// </para>
/// <para>
/// <strong>Rename</strong> 只改显示名，不动磁盘目录名（3.1 显示名与目录名解耦）。
/// </para>
/// <para>
/// <strong>Delete</strong> 的执行顺序：只读校验 → 删的是当前桌面则<strong>先切到备用桌面并确认成功</strong>
/// → 备份全部 .lnk 进 links → 保留则归档非快捷方式文件到 <c>files\&lt;同名&gt;</c> 子目录
/// → 删除桌面文件夹 → 重新读取后移除 JSON 条目。文件仓库桌面不可删除。
/// </para>
/// <para>
/// <strong>为什么把切换前置到所有变更动作之前</strong>：5.6 把"切到默认/剩余桌面"列在删除之后，
/// 但那是<strong>结果要求</strong>而不是执行顺序。删除当前桌面时系统桌面路径仍指向待删目录，
/// 若先删目录再切换，一旦切换失败，系统与两个 <c>currentDesktopId</c> 就会指向一个已不存在的目录，
/// 且调用方收不到失败（<c>Delete</c> 无返回值）。
/// </para>
/// <para>
/// 更进一步：备份会往 links 写副本、归档会把普通文件<strong>移出</strong>待删桌面，两者都是变更动作。
/// 若它们先执行、切换后失败，待删桌面里的文件已被搬进 <c>files</c>，"中止删除"就名不副实。
/// 因此<strong>切换之前只做只读校验与意图日志</strong>：切换失败即抛 <see cref="IOException"/> 中止，
/// 待删桌面零改动（目录、文件、links、JSON 条目、设置全部原样）。
/// </para>
/// <para>
/// 切换成功之后的各步若失败，仍中止删除：待删桌面目录与 JSON 条目保留，
/// 只是当前桌面已切到备用桌面（有效且安全的状态），异常消息里会写明。
/// </para>
/// <para>
/// <strong>SwitchTo</strong> 严格按 5.3 的六步：校验 → 同步 .lnk → 改已知文件夹路径 → 刷新 Shell →
/// 更新两个 <c>currentDesktopId</c> → 失败回滚。<strong>不重启 explorer.exe</strong>（5.4）。
/// </para>
/// <para>
/// <strong>files 的双重身份</strong>（7.4）：快捷方式同步只写 files 根目录；归档一律进子目录。
/// </para>
/// </remarks>
public sealed class DesktopService : IDesktopService
{
    private const string DefaultDesktopPrefix = "新建桌面";

    private readonly IJsonStore _store;
    private readonly ISettingsStore _settings;
    private readonly ILibraryService _library;
    private readonly IShortcutParser _parser;
    private readonly IKnownFolderService _knownFolders;
    private readonly IShellRefreshService _refresh;
    private readonly string _rootPath;
    private readonly string _linksDirectory;
    private readonly string _desktopsFilePath;
    private readonly DesktopLinkSynchronizer _synchronizer;
    private readonly IFileMoveBackend _backend;
    private readonly object _sync = new();

    /// <summary>构造桌面服务。</summary>
    /// <param name="store">JSON 存储（<c>desktops.json</c> 的唯一读写入口，3.5）。</param>
    /// <param name="rootPath">仓库根目录。</param>
    /// <param name="settings">设置存储（切换成功后更新 <c>settings.currentDesktopId</c>）。</param>
    /// <param name="library">链接库服务（删除桌面前备份 .lnk，5.6 第 1 步）。</param>
    /// <param name="parser">.lnk 解析器（备份时计算去重键）。</param>
    /// <param name="knownFolders">已知文件夹服务（切换系统桌面路径）。</param>
    /// <param name="refresh">Shell 刷新服务（两级刷新，不重启 explorer）。</param>
    /// <exception cref="ArgumentNullException">任一依赖为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentException"><paramref name="rootPath"/> 为空。</exception>
    public DesktopService(
        IJsonStore store,
        string rootPath,
        ISettingsStore settings,
        ILibraryService library,
        IShortcutParser parser,
        IKnownFolderService knownFolders,
        IShellRefreshService refresh)
        : this(store, rootPath, settings, library, parser, knownFolders, refresh, PhysicalFileMoveBackend.Instance)
    {
    }

    /// <summary>构造桌面服务并指定移动后端（测试用：用于模拟跨卷失败）。</summary>
    /// <param name="store">JSON 存储。</param>
    /// <param name="rootPath">仓库根目录。</param>
    /// <param name="settings">设置存储。</param>
    /// <param name="library">链接库服务。</param>
    /// <param name="parser">.lnk 解析器。</param>
    /// <param name="knownFolders">已知文件夹服务。</param>
    /// <param name="refresh">Shell 刷新服务。</param>
    /// <param name="backend">移动后端。</param>
    /// <exception cref="ArgumentNullException">任一依赖为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentException"><paramref name="rootPath"/> 为空。</exception>
    internal DesktopService(
        IJsonStore store,
        string rootPath,
        ISettingsStore settings,
        ILibraryService library,
        IShortcutParser parser,
        IKnownFolderService knownFolders,
        IShellRefreshService refresh,
        IFileMoveBackend backend)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(knownFolders);
        ArgumentNullException.ThrowIfNull(refresh);
        ArgumentNullException.ThrowIfNull(backend);

        _store = store;
        _rootPath = Path.GetFullPath(rootPath);
        _settings = settings;
        _library = library;
        _parser = parser;
        _knownFolders = knownFolders;
        _refresh = refresh;
        _linksDirectory = RepositoryLayout.GetLinksDirectory(_rootPath);
        _desktopsFilePath = RepositoryLayout.GetDesktopsFilePath(_rootPath);
        _synchronizer = new DesktopLinkSynchronizer(_linksDirectory);
        _backend = backend;
    }

    /// <inheritdoc/>
    public IReadOnlyList<DesktopDefinition> GetDesktops()
    {
        lock (_sync)
        {
            return LoadCatalog(out _).Desktops.ToList();
        }
    }

    /// <inheritdoc/>
    public DesktopDefinition Create(string displayName, IEnumerable<string>? initialShortcutIds = null)
    {
        lock (_sync)
        {
            DesktopCatalogDocument document = LoadCatalogForWrite();
            List<DesktopDefinition> desktops = document.Desktops;

            string resolvedDisplayName = string.IsNullOrWhiteSpace(displayName)
                ? NextDefaultDisplayName(desktops)
                : displayName.Trim();

            string folderName = AllocateFolderName(desktops, resolvedDisplayName);
            string path = Path.Combine(_rootPath, folderName);

            List<string> shortcutIds = initialShortcutIds is null
                ? CurrentDesktopShortcutIds(document)
                : initialShortcutIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();

            // 7.7：建目录属于会改动仓库结构的操作，先写意图日志再执行。
            AppLog.Intent(AppLogCategories.Desktops, "CreateDesktop", $"folder={folderName} display={resolvedDisplayName}");

            Directory.CreateDirectory(path);

            var created = new DesktopDefinition
            {
                Id = NextDesktopId(desktops),
                DisplayName = resolvedDisplayName,
                FolderName = folderName,
                Path = path,
                Kind = DesktopKind.Normal,
                ShortcutIds = shortcutIds,
                CreatedAt = DateTime.UtcNow
            };

            desktops.Add(created);
            SaveCatalog(document);
            return created;
        }
    }

    /// <inheritdoc/>
    public void Rename(string desktopId, string newDisplayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(desktopId);
        ArgumentException.ThrowIfNullOrWhiteSpace(newDisplayName);

        lock (_sync)
        {
            DesktopCatalogDocument document = LoadCatalogForWrite();
            int index = FindIndex(document, desktopId);
            DesktopDefinition existing = document.Desktops[index];

            // 3.1：显示名与目录名解耦，只改显示名。
            document.Desktops[index] = existing with { DisplayName = newDisplayName.Trim() };
            SaveCatalog(document);
        }
    }

    /// <inheritdoc/>
    public void Delete(string desktopId, bool keepFiles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(desktopId);

        lock (_sync)
        {
            DesktopCatalogDocument document = LoadCatalogForWrite();
            int index = FindIndex(document, desktopId);
            DesktopDefinition target = document.Desktops[index];

            if (target.Kind == DesktopKind.Files)
            {
                throw new InvalidOperationException("文件仓库桌面不可删除。");
            }

            // 7.7：破坏性操作先写意图日志再执行。
            AppLog.Intent(AppLogCategories.Desktops, "DeleteDesktop", $"id={target.Id} path={target.Path} keepFiles={keepFiles}");

            // 5.6 第 4 步（**前置到所有变更动作之前**）：删的是当前桌面 → 先切到备用桌面并确认成功。
            //
            // 为什么必须排在备份与归档之前：
            //   备份会往 links 写副本、归档会把普通文件**移出**待删桌面——两者都是变更动作。
            //   若它们先执行、切换后失败，待删桌面里的文件就已被搬进 files，"中止删除"名不副实。
            //   因此切换之前只做只读校验与意图日志，切换失败时待删桌面**零改动**。
            //
            // 切换之后的各步（备份 / 归档 / 删目录）若失败，仍中止删除：待删桌面目录与 JSON 条目保留，
            // 只是当前桌面已经切到备用桌面——这是一个有效且安全的状态，异常消息里会写明。
            bool deletedCurrent =
                string.Equals(document.CurrentDesktopId, target.Id, StringComparison.Ordinal)
                || string.Equals(_settings.Current.CurrentDesktopId, target.Id, StringComparison.Ordinal);

            if (deletedCurrent)
            {
                List<DesktopDefinition> remaining = document.Desktops
                    .Where(d => !string.Equals(d.Id, target.Id, StringComparison.Ordinal))
                    .ToList();

                DesktopDefinition? fallback = FindDefaultDesktop(remaining) ?? remaining.FirstOrDefault();

                if (fallback is null)
                {
                    throw new InvalidOperationException(
                        "这是最后一个桌面，删除后没有可切换的桌面；已中止删除，原桌面与设置均未改动。");
                }

                if (!SwitchTo(fallback.Id, out string? switchError))
                {
                    AppLog.Error(AppLogCategories.Desktops,
                        $"删除中止：切换到备用桌面「{fallback.DisplayName}」失败（{switchError}）；" +
                        "待删桌面的目录、文件、links、JSON 条目与 currentDesktopId 均未改动。");

                    throw new IOException(
                        $"已中止删除：切换到备用桌面「{fallback.DisplayName}」失败（{switchError}）。" +
                        "原桌面与设置均未改动，请稍后重试。");
                }
            }

            // 5.6 第 1 步：备份该桌面全部 .lnk 进 links（缺失则补入并记录来源路径）。
            if (!BackupShortcuts(target))
            {
                // AC-05 要求删除后全部 .lnk 可在 links 中找到；备份不全就不许往下删。
                throw new IOException(
                    $"「{target.DisplayName}」中有快捷方式备份失败，为避免丢失数据已中止删除；请检查日志后重试。" +
                    (deletedCurrent ? "注意：当前桌面已切换到备用桌面，待删桌面本身仍然保留。" : string.Empty));
            }

            // 5.6 第 2~3 步：保留则归档非快捷方式文件到 files\<同名> 子目录。
            if (keepFiles && !ArchiveNonShortcutFiles(target))
            {
                // 归档有失败项时绝不能删桌面文件夹，否则就是丢数据（5.6 的"可恢复"承诺）。
                throw new IOException(
                    $"「{target.DisplayName}」中有文件归档失败，为避免丢失数据已中止删除；请检查日志后重试。" +
                    (deletedCurrent ? "注意：当前桌面已切换到备用桌面，待删桌面本身仍然保留。" : string.Empty));
            }

            // 5.6 第 3/4 步：删除桌面文件夹（此时系统桌面已不再指向它）。
            DeleteDirectory(target);

            // 5.6：删除 JSON 条目；链接库条目保留（其他桌面可能仍在用）。
            // SwitchTo 已经把 currentDesktopId 写进 desktops.json / settings，这里必须重新读取，
            // 不能用删除前的旧快照覆盖，否则会把刚切换成功的当前桌面改回被删桌面。
            DesktopCatalogDocument latest = LoadCatalogForWrite();
            latest.Desktops.RemoveAt(FindIndex(latest, target.Id));
            SaveCatalog(latest);
        }
    }

    /// <inheritdoc/>
    public bool SwitchTo(string desktopId, out string? error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(desktopId);

        lock (_sync)
        {
            error = null;
            DesktopCatalogDocument document = LoadCatalogForWrite();
            DesktopDefinition? target = document.Desktops.FirstOrDefault(d =>
                string.Equals(d.Id, desktopId, StringComparison.Ordinal));

            if (target is null)
            {
                error = "找不到这个桌面，可能已被删除。";
                return false;
            }

            // 5.3 第 1 步：校验目标目录存在且可写 —— 失败即中止，不改动系统。
            if (!TryValidateDirectory(target.Path, out error))
            {
                return false;
            }

            string previousPath;
            try
            {
                previousPath = _knownFolders.GetDesktopPath();
            }
            catch (Exception ex)
            {
                error = $"无法读取当前系统桌面路径，未做任何改动（{ex.GetType().Name}）。";
                return false;
            }

            // 5.3 第 2 步：按清单同步 .lnk（只动 .lnk / .url，普通文件永不被删）。
            IReadOnlyList<string> syncErrors = Synchronize(target);
            if (syncErrors.Count > 0)
            {
                AppLog.Warn(AppLogCategories.Desktops, $"切换到「{target.DisplayName}」时同步出现问题：{string.Join("；", syncErrors)}");
            }

            // 7.7：系统级操作先写日志再执行。
            AppLog.Intent(AppLogCategories.Desktops, "SwitchDesktop", $"id={target.Id} from={previousPath} to={target.Path}");

            // 5.3 第 3 步：改已知文件夹路径。
            if (!_knownFolders.TrySetDesktopPath(target.Path, out string? setError))
            {
                // 5.3 第 6 步：第 3 步失败时尝试把桌面路径改回切换前的值。
                error = setError ?? "无法修改系统桌面路径，已保持原桌面不变。";
                TryRollbackDesktopPath(previousPath);
                return false;
            }

            // 5.3 第 4 步：刷新 Shell（不重启 explorer）。
            try
            {
                _refresh.NotifyPathChanged(target.Path);
                _refresh.NotifyAssociationsChanged();
            }
            catch (Exception ex)
            {
                error = $"桌面路径已切换，但刷新桌面时出错（{ex.GetType().Name}）。";
                TryRollbackDesktopPath(previousPath);
                return false;
            }

            // 5.3 第 5 步：成功后同时更新两个 currentDesktopId（E 轨依赖这条）。
            _settings.Save(_settings.Current with { CurrentDesktopId = target.Id });
            SaveCatalog(document with { CurrentDesktopId = target.Id });

            AppLog.Info(AppLogCategories.Desktops, $"切换成功：{target.DisplayName}（{target.Path}）");
            return true;
        }
    }

    /// <summary>
    /// 整体替换某桌面的链接清单并落盘（ADR-18 §3 冻结签名）。
    /// </summary>
    /// <param name="desktopId">桌面 id。</param>
    /// <param name="shortcutIds">新的链接库条目 id 集合。</param>
    /// <exception cref="ArgumentException"><paramref name="desktopId"/> 为空。</exception>
    /// <exception cref="ArgumentNullException"><paramref name="shortcutIds"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="InvalidOperationException">找不到该桌面。</exception>
    public void SetShortcutIds(string desktopId, IReadOnlyCollection<string> shortcutIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(desktopId);
        ArgumentNullException.ThrowIfNull(shortcutIds);

        lock (_sync)
        {
            DesktopCatalogDocument document = LoadCatalogForWrite();
            int index = FindIndex(document, desktopId);

            List<string> ids = shortcutIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            document.Desktops[index] = document.Desktops[index] with { ShortcutIds = ids };
            SaveCatalog(document);

            SyncIfCurrent(document, document.Desktops[index]);
        }
    }

    /// <summary>
    /// 把若干链接库条目加入某桌面的清单（ADR-18 §3 冻结签名：批量、复数）。
    /// </summary>
    /// <param name="desktopId">桌面 id。</param>
    /// <param name="shortcutIds">要加入的链接库条目 id 集合；已在清单内的忽略（幂等）。</param>
    /// <exception cref="ArgumentException"><paramref name="desktopId"/> 为空。</exception>
    /// <exception cref="ArgumentNullException"><paramref name="shortcutIds"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="InvalidOperationException">找不到该桌面。</exception>
    public void AddShortcuts(string desktopId, IReadOnlyCollection<string> shortcutIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(desktopId);
        ArgumentNullException.ThrowIfNull(shortcutIds);

        lock (_sync)
        {
            DesktopCatalogDocument document = LoadCatalogForWrite();
            int index = FindIndex(document, desktopId);
            DesktopDefinition existing = document.Desktops[index];

            List<string> ids = [.. existing.ShortcutIds];
            bool changed = false;

            foreach (string id in shortcutIds)
            {
                if (string.IsNullOrWhiteSpace(id) || ids.Contains(id, StringComparer.Ordinal))
                {
                    continue;
                }

                ids.Add(id);
                changed = true;
            }

            if (!changed)
            {
                return;
            }

            document.Desktops[index] = existing with { ShortcutIds = ids };
            SaveCatalog(document);

            SyncIfCurrent(document, document.Desktops[index]);
        }
    }

    private void SyncIfCurrent(DesktopCatalogDocument document, DesktopDefinition desktop)
    {
        string? currentId = _settings.Current.CurrentDesktopId ?? document.CurrentDesktopId;
        if (!string.Equals(currentId, desktop.Id, StringComparison.Ordinal))
        {
            return;
        }

        // 2.3 治理流：变更归属后若当前桌面受影响则立即同步一次。
        IReadOnlyList<string> errors = Synchronize(desktop);
        if (errors.Count > 0)
        {
            AppLog.Warn(AppLogCategories.Desktops, $"清单变更后同步「{desktop.DisplayName}」出现问题：{string.Join("；", errors)}");
        }
    }

    private IReadOnlyList<string> Synchronize(DesktopDefinition desktop)
    {
        Dictionary<string, LibraryItem> byId = _library.GetItems(includeRemoved: true)
            .Where(item => !item.Removed)
            .ToDictionary(item => item.Id, StringComparer.Ordinal);

        var manifest = new List<LibraryItem>();
        foreach (string id in desktop.ShortcutIds)
        {
            if (byId.TryGetValue(id, out LibraryItem? item))
            {
                manifest.Add(item);
            }
        }

        // 7.4：files 作为桌面时，同步只写 files 根目录（同步器只写传入目录的顶层）。
        return _synchronizer.Synchronize(desktop.Path, manifest);
    }

    private bool BackupShortcuts(DesktopDefinition desktop)
    {
        if (!Directory.Exists(desktop.Path))
        {
            return true;
        }

        IReadOnlyList<LibraryItem> existing = _library.GetItems(includeRemoved: true);
        var byId = existing.ToDictionary(item => item.Id, StringComparer.Ordinal);

        IEnumerable<string> lnkFiles;
        try
        {
            lnkFiles = Directory.EnumerateFiles(desktop.Path, "*.lnk", SearchOption.TopDirectoryOnly).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error(AppLogCategories.Desktops, $"枚举桌面快捷方式失败：{desktop.Path}", ex);
            return false;
        }

        bool allBackedUp = true;

        foreach (string lnkPath in lnkFiles)
        {
            try
            {
                ShortcutInfo info;
                string? normalized;
                try
                {
                    info = _parser.Parse(lnkPath);
                    normalized = _parser.NormalizeTarget(info, lnkPath);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // 解析失败仍要备份文件本体，去重键退化为文件名。
                    AppLog.Warn(AppLogCategories.Desktops, $"解析快捷方式失败，按文件名去重：{lnkPath}（{ex.GetType().Name}）");
                    info = new ShortcutInfo();
                    normalized = null;
                }

                string fileName = Path.GetFileName(lnkPath);
                string id = LinkId.FromNormalizedTarget(normalized ?? fileName.ToLowerInvariant());

                if (byId.TryGetValue(id, out LibraryItem? known)
                    && !string.IsNullOrWhiteSpace(known.FileName)
                    && File.Exists(Path.Combine(_linksDirectory, known.FileName)))
                {
                    // 5.6 第 1 步：links 中已有副本，无需补入。
                    continue;
                }

                var item = new LibraryItem
                {
                    Id = id,
                    DisplayName = Path.GetFileNameWithoutExtension(fileName),
                    FileName = fileName,
                    TargetPath = info.TargetPath ?? string.Empty,
                    NormalizedTarget = normalized ?? string.Empty,
                    Arguments = info.Arguments,
                    WorkingDirectory = info.WorkingDirectory,
                    Description = info.Description,
                    IsFolder = info.IsFolder,
                    IconPath = info.IconPath,
                    SourcePaths = [lnkPath]
                };

                // Upsert 会把副本复制进 links 并记录来源路径。
                LibraryItem stored = _library.Upsert(item, lnkPath);
                byId[stored.Id] = stored;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Error(AppLogCategories.Desktops, $"备份快捷方式失败：{lnkPath}", ex);
                allBackedUp = false;
            }
        }

        return allBackedUp;
    }

    private bool ArchiveNonShortcutFiles(DesktopDefinition desktop)
    {
        if (!Directory.Exists(desktop.Path))
        {
            return true;
        }

        string filesDirectory = RepositoryLayout.GetFilesDirectory(_rootPath);
        Directory.CreateDirectory(filesDirectory);

        // 7.4：归档一律进 files 的子目录，绝不与 files 根目录的快捷方式同步混淆。
        string archiveDirectory = AllocateArchiveDirectory(filesDirectory, desktop.FolderName);
        Directory.CreateDirectory(archiveDirectory);

        AppLog.Intent(AppLogCategories.Desktops, "ArchiveDesktopFiles", $"from={desktop.Path} to={archiveDirectory}");

        bool allArchived = true;

        foreach (string entry in Directory.EnumerateFileSystemEntries(desktop.Path, "*", SearchOption.TopDirectoryOnly).ToList())
        {
            bool isDirectory = Directory.Exists(entry);

            if (!isDirectory && IsShortcutFile(entry))
            {
                // 5.6：只归档非快捷方式文件；.lnk 已在第 1 步备份进 links。
                continue;
            }

            string destination = Path.Combine(archiveDirectory, Path.GetFileName(entry));

            if (File.Exists(destination) || Directory.Exists(destination))
            {
                AppLog.Warn(AppLogCategories.Desktops, $"归档目标已存在同名项，跳过：{destination}");
                allArchived = false;
                continue;
            }

            if (FileMover.TryMove(entry, destination, isDirectory, useRecycleBin: false, out string? error, _backend) != MoveOutcome.Moved)
            {
                AppLog.Error(AppLogCategories.Desktops, $"归档失败：{entry}（{error}）");
                allArchived = false;
            }
        }

        return allArchived;
    }

    private static string AllocateArchiveDirectory(string filesDirectory, string folderName)
    {
        string candidate = Path.Combine(filesDirectory, folderName);
        if (!Directory.Exists(candidate) && !File.Exists(candidate))
        {
            return candidate;
        }

        // 5.6：已存在则追加时间戳后缀，如 `工作桌面 (20261218-160500)`。
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        candidate = Path.Combine(filesDirectory, $"{folderName} ({stamp})");

        int n = 2;
        while (Directory.Exists(candidate) || File.Exists(candidate))
        {
            candidate = Path.Combine(filesDirectory, $"{folderName} ({stamp}) ({n++})");
        }

        return candidate;
    }

    private static void DeleteDirectory(DesktopDefinition desktop)
    {
        if (!Directory.Exists(desktop.Path))
        {
            return;
        }

        try
        {
            Directory.Delete(desktop.Path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error(AppLogCategories.Desktops, $"删除桌面文件夹失败：{desktop.Path}", ex);
            throw new IOException($"无法删除桌面文件夹「{desktop.Path}」：{ex.Message}", ex);
        }
    }

    private static bool IsShortcutFile(string path)
    {
        string extension = Path.GetExtension(path);
        return extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".url", StringComparison.OrdinalIgnoreCase);
    }

    private bool TryValidateDirectory(string path, out string? error)
    {
        error = null;

        if (!Directory.Exists(path))
        {
            error = "这个桌面文件夹不见了，请先重建。";
            return false;
        }

        // 5.3 第 1 步要求"存在且可写"：用一次即建即删的探针判断可写性。
        string probe = Path.Combine(path, $".smartdesktop-probe-{Guid.NewGuid():N}");
        try
        {
            using (FileStream stream = File.Create(probe, 1, FileOptions.DeleteOnClose))
            {
                _ = stream;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"目标桌面目录不可写：{path}";
            AppLog.Warn(AppLogCategories.Desktops, $"桌面目录可写性校验失败：{path}（{ex.GetType().Name}）");
            return false;
        }

        return true;
    }

    private void TryRollbackDesktopPath(string previousPath)
    {
        try
        {
            if (_knownFolders.TrySetDesktopPath(previousPath, out string? rollbackError))
            {
                AppLog.Info(AppLogCategories.Desktops, $"已把桌面路径回滚为：{previousPath}");
            }
            else
            {
                AppLog.Error(AppLogCategories.Desktops, $"回滚桌面路径失败：{rollbackError}");
            }
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Desktops, "回滚桌面路径时抛异常", ex);
        }
    }

    private static DesktopDefinition? FindDefaultDesktop(List<DesktopDefinition> desktops) =>
        desktops.FirstOrDefault(d =>
            string.Equals(d.DisplayName, RepositoryLayout.DefaultDesktopDisplayName, StringComparison.OrdinalIgnoreCase));

    private static int FindIndex(DesktopCatalogDocument document, string desktopId)
    {
        int index = document.Desktops.FindIndex(d => string.Equals(d.Id, desktopId, StringComparison.Ordinal));
        if (index < 0)
        {
            throw new InvalidOperationException($"找不到 id 为「{desktopId}」的桌面。");
        }

        return index;
    }

    private List<string> CurrentDesktopShortcutIds(DesktopCatalogDocument document)
    {
        // 3.3：两个 currentDesktopId 冗余保存，**以 settings 为准**。
        string? currentId = _settings.Current.CurrentDesktopId ?? document.CurrentDesktopId;
        if (string.IsNullOrWhiteSpace(currentId))
        {
            return [];
        }

        DesktopDefinition? current = document.Desktops.FirstOrDefault(d =>
            string.Equals(d.Id, currentId, StringComparison.Ordinal));

        return current is null ? [] : [.. current.ShortcutIds];
    }

    private static string NextDefaultDisplayName(List<DesktopDefinition> desktops)
    {
        // ADR-12 第 3 条：显示名取 新建桌面n，n 为目录名不冲突的最小整数。
        for (int n = 1; n < int.MaxValue; n++)
        {
            string candidate = $"{DefaultDesktopPrefix}{n}";
            if (!FolderNameTaken(desktops, candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("无法分配默认桌面名。");
    }

    private static string AllocateFolderName(List<DesktopDefinition> desktops, string displayName)
    {
        string baseName = RepositoryLayout.SanitizeFolderName(displayName);

        if (!FolderNameTaken(desktops, baseName))
        {
            return baseName;
        }

        // ADR-12 第 2 / 5 条：冲突追加序号；保留名 links / files / .smartsd 同样按序号避开。
        for (int n = 2; n < int.MaxValue; n++)
        {
            string candidate = $"{baseName} ({n})";
            if (!FolderNameTaken(desktops, candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"无法为「{displayName}」分配唯一的目录名。");
    }

    private static bool FolderNameTaken(List<DesktopDefinition> desktops, string folderName) =>
        RepositoryLayout.IsReservedFolderName(folderName)
        || desktops.Any(d => string.Equals(d.FolderName, folderName, StringComparison.OrdinalIgnoreCase));

    private static string NextDesktopId(List<DesktopDefinition> desktops)
    {
        int max = 0;
        foreach (DesktopDefinition desktop in desktops)
        {
            if (desktop.Id.StartsWith("d-", StringComparison.Ordinal)
                && int.TryParse(desktop.Id.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            {
                max = Math.Max(max, value);
            }
        }

        return $"d-{(max + 1):D4}";
    }

    private DesktopCatalogDocument LoadCatalog(out JsonLoadStatus status)
    {
        JsonLoadResult<DesktopCatalogDocument> result = _store.Load<DesktopCatalogDocument>(_desktopsFilePath);
        status = result.Status;
        return result.Value;
    }

    private DesktopCatalogDocument LoadCatalogForWrite()
    {
        DesktopCatalogDocument document = LoadCatalog(out JsonLoadStatus status);

        // 3.5：状态非 Loaded（损坏 / 版本不受支持）时不覆盖原文件。
        if (status is JsonLoadStatus.Corrupted or JsonLoadStatus.UnsupportedVersion)
        {
            throw new InvalidOperationException(
                $"desktops.json 无法安全读取（状态：{status}），为避免覆盖用户数据已中止本次操作。");
        }

        return document;
    }

    private void SaveCatalog(DesktopCatalogDocument document) =>
        _store.Save(_desktopsFilePath, document);
}
