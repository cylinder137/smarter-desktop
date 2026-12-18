using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Migration;

/// <summary>
/// <see cref="IFileMigrationService"/> 的实现：普通文件迁移的计划与执行（DESIGN.md 4.3 / 7.6）。
/// </summary>
/// <remarks>
/// <para>
/// <strong>计划</strong>（<see cref="Plan"/>）：只读扫描 <c>%USERPROFILE%\Desktop</c> 与公共桌面下的
/// <strong>非 .lnk 项</strong>；<c>.url</c> 单列为一组（<see cref="MigrationItemKind.NetworkShortcut"/>），
/// 由用户在界面上逐项取消；默认全选；同名冲突在计划阶段就分配好 <c>(2)</c> / <c>(3)</c> 后缀。
/// </para>
/// <para>
/// <strong>执行</strong>（<see cref="Execute"/>）：按<strong>每项的 <see cref="MigrationPlanItem.PlannedTargetPath"/>
/// 落盘</strong>（ADR-17 记载的 E 轨实现假设），而不是统一落到 <c>TargetDirectory</c>；
/// 单项失败不中断整批；跨卷失败必须保留原文件（7.6）。
/// </para>
/// <para>
/// <strong>提权</strong>：位于公共桌面的项标记 <see cref="MigrationPlanItem.RequiresElevation"/>，
/// 执行时合并为一次 UAC（7.5 批量 payload），payload 形状遵循 ADR-15 的 <c>moveToFile</c> + <c>targetDirectory</c>。
/// UAC 被拒 → 该项降级为"留在公共桌面"，不阻断其余项（R-03）。
/// </para>
/// <para>
/// <strong>快照</strong>：<see cref="Execute"/> 全程维护状态快照（4.7），可通过 <see cref="LastSnapshot"/> 取得并回退。
/// </para>
/// </remarks>
public sealed class FileMigrationService : IFileMigrationService
{
    private readonly string _rootPath;
    private readonly IKnownFolderService _knownFolders;
    private readonly IElevationService? _elevation;
    private readonly IFileMoveBackend _backend;

    /// <summary>构造迁移服务。</summary>
    /// <param name="rootPath">仓库根目录；迁入目标为 <c>&lt;root&gt;\files</c>。</param>
    /// <param name="knownFolders">
    /// 已知文件夹服务；<strong>必填</strong>——用于判定某项是否位于公共桌面（决定是否需要提权）。
    /// 缺了它就无法区分"用户桌面项"与"公共桌面项"，公共桌面项会在执行期按普通文件移动、绕过提权
    /// 与目标白名单校验（7.5 / ADR-15），因此不接受 <see langword="null"/>。
    /// </param>
    /// <param name="elevation">
    /// 提权服务；为 <see langword="null"/> 时，公共桌面项在执行期直接降级为"留在公共桌面"，
    /// 不发起提权（7.5 的批量 payload 需要它）。
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="rootPath"/> 为空。</exception>
    /// <exception cref="ArgumentNullException"><paramref name="knownFolders"/> 为 <see langword="null"/>。</exception>
    public FileMigrationService(
        string rootPath,
        IKnownFolderService knownFolders,
        IElevationService? elevation = null)
        : this(rootPath, knownFolders, elevation, PhysicalFileMoveBackend.Instance)
    {
    }

    /// <summary>构造迁移服务并指定移动后端（测试用：用于模拟跨卷失败）。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <param name="knownFolders">已知文件夹服务（必填）。</param>
    /// <param name="elevation">提权服务。</param>
    /// <param name="backend">移动后端。</param>
    /// <exception cref="ArgumentException"><paramref name="rootPath"/> 为空。</exception>
    /// <exception cref="ArgumentNullException"><paramref name="knownFolders"/> 或 <paramref name="backend"/> 为 <see langword="null"/>。</exception>
    internal FileMigrationService(
        string rootPath,
        IKnownFolderService knownFolders,
        IElevationService? elevation,
        IFileMoveBackend backend)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        ArgumentNullException.ThrowIfNull(knownFolders);
        ArgumentNullException.ThrowIfNull(backend);

        _rootPath = Path.GetFullPath(rootPath);
        _knownFolders = knownFolders;
        _elevation = elevation;
        _backend = backend;
    }

    /// <summary>最近一次 <see cref="Execute"/> 的状态快照（4.7）；未执行过时为 <see langword="null"/>。</summary>
    internal MigrationSnapshot? LastSnapshot { get; private set; }

    /// <inheritdoc/>
    public MigrationPlan Plan(IReadOnlyList<string> sourceRoots)
    {
        ArgumentNullException.ThrowIfNull(sourceRoots);

        string targetDirectory = RepositoryLayout.GetFilesDirectory(_rootPath);
        var resolver = new TargetPathResolver(targetDirectory);
        var items = new List<MigrationPlanItem>();

        // 7.5 / ADR-15：读不到公共桌面路径时**绝不静默降级**。
        // 否则公共桌面项会漏掉 RequiresElevation，在执行期按普通文件移动，绕过提权与目标白名单校验。
        string? publicDesktop = TryGetPublicDesktopPath(out string? publicDesktopError);
        if (publicDesktop is null)
        {
            EnsureRootsProvablyNotPublic(sourceRoots, publicDesktopError);
        }

        foreach (string root in sourceRoots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                continue;
            }

            string fullRoot = Path.GetFullPath(root);

            foreach (string entry in EnumerateTopLevelEntries(fullRoot))
            {
                MigrationPlanItem? item = TryCreatePlanItem(entry, fullRoot, publicDesktop, resolver);
                if (item is not null)
                {
                    items.Add(item);
                }
            }
        }

        return new MigrationPlan
        {
            CreatedAt = DateTime.UtcNow,
            TargetDirectory = targetDirectory,
            SourceRoots = sourceRoots.Where(r => !string.IsNullOrWhiteSpace(r)).ToList(),
            Items = items
        };
    }

    /// <inheritdoc/>
    public MigrationResult Execute(MigrationPlan plan, bool useRecycleBin)
    {
        ArgumentNullException.ThrowIfNull(plan);

        DateTime startedAt = DateTime.UtcNow;
        var snapshot = new MigrationSnapshot();
        LastSnapshot = snapshot;

        var results = new List<MigrationResultItem>();
        var elevatedItems = new List<MigrationPlanItem>();

        foreach (MigrationPlanItem item in plan.Items)
        {
            if (!item.Selected)
            {
                results.Add(new MigrationResultItem
                {
                    SourcePath = item.SourcePath,
                    Status = MigrationStatus.Skipped,
                    Error = "未勾选，已跳过。"
                });

                continue;
            }

            if (item.RequiresElevation)
            {
                // 公共桌面项合并进一次提权（7.5），先不逐项处理。
                elevatedItems.Add(item);
                continue;
            }

            results.Add(ExecuteSingle(item, useRecycleBin, snapshot));
        }

        if (elevatedItems.Count > 0)
        {
            results.AddRange(ExecuteElevated(elevatedItems, plan.TargetDirectory, snapshot));
        }

        return new MigrationResult
        {
            StartedAt = startedAt,
            CompletedAt = DateTime.UtcNow,
            Items = results
        };
    }

    /// <summary>把最近一次执行的状态快照反向回退（4.7：仅在用户明确要求时调用）。</summary>
    /// <returns>回退结果；原路径被占用时提示且不覆盖。</returns>
    internal MigrationRollbackReport RollbackLast() =>
        LastSnapshot?.Rollback() ?? new MigrationRollbackReport();

    private MigrationResultItem ExecuteSingle(
        MigrationPlanItem item,
        bool useRecycleBin,
        MigrationSnapshot snapshot)
    {
        bool isDirectory = item.Kind == MigrationItemKind.Directory;

        if (!string.IsNullOrWhiteSpace(item.PlannedTargetPath)
            && (File.Exists(item.PlannedTargetPath) || Directory.Exists(item.PlannedTargetPath)))
        {
            return new MigrationResultItem
            {
                SourcePath = item.SourcePath,
                Status = MigrationStatus.Failed,
                Error = "目标路径已存在同名项，为避免覆盖已放弃移动。"
            };
        }

        MoveOutcome outcome = FileMover.TryMove(
            item.SourcePath,
            item.PlannedTargetPath,
            isDirectory,
            useRecycleBin,
            out string? error,
            _backend);

        if (outcome == MoveOutcome.Moved)
        {
            snapshot.Record(item.SourcePath, item.PlannedTargetPath, isDirectory);
        }

        return new MigrationResultItem
        {
            SourcePath = item.SourcePath,
            TargetPath = outcome == MoveOutcome.Moved ? item.PlannedTargetPath : null,
            Status = outcome == MoveOutcome.Moved ? MigrationStatus.Moved : MigrationStatus.Failed,
            Error = outcome == MoveOutcome.Moved ? null : error,
            MovedBytes = outcome == MoveOutcome.Moved ? item.SizeBytes : 0
        };
    }

    private IEnumerable<MigrationResultItem> ExecuteElevated(
        List<MigrationPlanItem> items,
        string targetDirectory,
        MigrationSnapshot snapshot)
    {
        if (_elevation is null)
        {
            // 没有提权能力时不得绕过权限：这些项原样留在公共桌面（R-03 的降级语义）。
            return items.Select(item => new MigrationResultItem
            {
                SourcePath = item.SourcePath,
                Status = MigrationStatus.Skipped,
                Error = "该项位于公共桌面，需要管理员权限；当前未提供提权能力，已保留在公共桌面。"
            }).ToList();
        }

        var results = new List<MigrationResultItem>();

        // 7.5 / PublicDesktopPathGuard：v1 的提权子进程只处理文件，目录一律拒绝。
        var payloadItems = new List<MigrationPlanItem>();
        foreach (MigrationPlanItem item in items)
        {
            if (item.Kind == MigrationItemKind.Directory)
            {
                results.Add(new MigrationResultItem
                {
                    SourcePath = item.SourcePath,
                    Status = MigrationStatus.Failed,
                    Error = "v1 不支持迁移公共桌面中的文件夹，已保留在公共桌面。"
                });

                continue;
            }

            payloadItems.Add(item);
        }

        if (payloadItems.Count == 0)
        {
            return results;
        }

        string payloadPath = WritePayload(payloadItems, targetDirectory);

        ElevationResult elevationResult;
        try
        {
            // 契约的 Execute 是同步方法；用 Task.Run 隔离同步上下文，避免 UI 线程死锁。
            elevationResult = Task.Run(() => _elevation.RunElevatedAsync(payloadPath, CancellationToken.None))
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Migration, "提权执行异常", ex);
            results.AddRange(payloadItems.Select(item => new MigrationResultItem
            {
                SourcePath = item.SourcePath,
                Status = MigrationStatus.Failed,
                Error = "提权执行失败，已保留在公共桌面。"
            }));

            return results;
        }

        var bySource = new Dictionary<string, ElevationOperationResult>(StringComparer.OrdinalIgnoreCase);
        foreach (ElevationOperationResult operation in elevationResult.Operations)
        {
            bySource[operation.Operation.SourcePath] = operation;
        }

        foreach (MigrationPlanItem item in payloadItems)
        {
            results.Add(MapElevatedResult(item, elevationResult, bySource, snapshot));
        }

        return results;
    }

    private MigrationResultItem MapElevatedResult(
        MigrationPlanItem item,
        ElevationResult elevationResult,
        Dictionary<string, ElevationOperationResult> bySource,
        MigrationSnapshot snapshot)
    {
        if (elevationResult.IsCancelled)
        {
            // R-03：UAC 被拒 → 该项降级为"留在公共桌面"，不阻断其余项。
            return new MigrationResultItem
            {
                SourcePath = item.SourcePath,
                Status = MigrationStatus.Skipped,
                Error = "已取消提权，该项保留在公共桌面。"
            };
        }

        if (!bySource.TryGetValue(item.SourcePath, out ElevationOperationResult? operation))
        {
            return new MigrationResultItem
            {
                SourcePath = item.SourcePath,
                Status = MigrationStatus.Failed,
                Error = elevationResult.ErrorMessage ?? "提权子进程未返回该项的结果，已保留在公共桌面。"
            };
        }

        if (!operation.IsSuccess)
        {
            return new MigrationResultItem
            {
                SourcePath = item.SourcePath,
                Status = MigrationStatus.Failed,
                Error = operation.Error ?? "提权移动失败，已保留在公共桌面。"
            };
        }

        bool isDirectory = item.Kind == MigrationItemKind.Directory;
        if (File.Exists(item.PlannedTargetPath) || Directory.Exists(item.PlannedTargetPath))
        {
            snapshot.Record(item.SourcePath, item.PlannedTargetPath, isDirectory);
        }

        return new MigrationResultItem
        {
            SourcePath = item.SourcePath,
            TargetPath = item.PlannedTargetPath,
            Status = MigrationStatus.Moved,
            MovedBytes = item.SizeBytes
        };
    }

    private static string WritePayload(List<MigrationPlanItem> items, string targetDirectory)
    {
        var payload = new MigrationElevationPayload
        {
            Operations = items.Select(item => new MigrationElevationOperation
            {
                Op = MigrationElevationOperationKinds.MoveToFile,
                SourcePath = item.SourcePath,
                TargetName = Path.GetFileName(item.PlannedTargetPath),
                TargetDirectory = targetDirectory
            }).ToList()
        };

        // payload 不允许放进仓库 .smartsd 数据目录（7.5 / ElevatedApplyRunner 的硬性拒绝），
        // 因此写到系统临时目录下的独立子目录。
        string directory = Path.Combine(Path.GetTempPath(), "SmartDesktop", "elevation");
        Directory.CreateDirectory(directory);

        string payloadPath = Path.Combine(directory, $"migration-{Guid.NewGuid():N}.json");
        string json = JsonSerializer.Serialize(payload, PayloadOptions);
        File.WriteAllText(payloadPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        AppLog.Intent(AppLogCategories.Migration, "WriteMigrationPayload", $"payload={payloadPath} operations={items.Count}");
        return payloadPath;
    }

    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        WriteIndented = true
    };

    private MigrationPlanItem? TryCreatePlanItem(
        string entryPath,
        string sourceRoot,
        string? publicDesktop,
        TargetPathResolver resolver)
    {
        string name = Path.GetFileName(entryPath);
        bool isDirectory = Directory.Exists(entryPath);

        if (!isDirectory)
        {
            string extension = Path.GetExtension(entryPath);

            // 4.3：.lnk 由链接库负责（4.4），不参与普通文件迁移。
            if (extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        MigrationItemKind kind = isDirectory
            ? MigrationItemKind.Directory
            : Path.GetExtension(entryPath).Equals(".url", StringComparison.OrdinalIgnoreCase)
                ? MigrationItemKind.NetworkShortcut
                : MigrationItemKind.File;

        DateTime lastWriteTimeUtc;
        long sizeBytes;
        try
        {
            if (isDirectory)
            {
                lastWriteTimeUtc = Directory.GetLastWriteTimeUtc(entryPath);
                sizeBytes = TryComputeDirectorySize(entryPath);
            }
            else
            {
                var info = new FileInfo(entryPath);
                lastWriteTimeUtc = info.LastWriteTimeUtc;
                sizeBytes = info.Length;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn(AppLogCategories.Migration, $"读取迁移候选项失败，已跳过：{entryPath}（{ex.GetType().Name}）");
            return null;
        }

        return new MigrationPlanItem
        {
            SourcePath = entryPath,
            SourceRoot = sourceRoot,
            Name = name,
            Kind = kind,
            SizeBytes = sizeBytes,
            LastWriteTimeUtc = lastWriteTimeUtc,
            RequiresElevation = IsUnderDirectory(entryPath, publicDesktop),
            PlannedTargetPath = resolver.Resolve(name),
            Selected = true
        };
    }

    private static IEnumerable<string> EnumerateTopLevelEntries(string root)
    {
        IEnumerable<string> entries;
        try
        {
            entries = Directory.EnumerateFileSystemEntries(root, "*", SearchOption.TopDirectoryOnly)
                .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn(AppLogCategories.Migration, $"枚举目录失败，已跳过：{root}（{ex.GetType().Name}）");
            yield break;
        }

        foreach (string entry in entries)
        {
            yield return entry;
        }
    }

    private static long TryComputeDirectorySize(string directory)
    {
        long total = 0;

        try
        {
            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // 单个文件读不到大小不影响合计，继续。
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn(AppLogCategories.Migration, $"统计目录大小失败，按 0 计：{directory}（{ex.GetType().Name}）");
        }

        return total;
    }

    private string? TryGetPublicDesktopPath(out string? error)
    {
        try
        {
            error = null;
            return Path.GetFullPath(_knownFolders.GetPublicDesktopPath());
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name;
            AppLog.Error(AppLogCategories.Migration, "读取公共桌面路径失败", ex);
            return null;
        }
    }

    private string? TryGetUserDesktopPath(out string? error)
    {
        try
        {
            error = null;
            return Path.GetFullPath(_knownFolders.GetDesktopPath());
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name;
            AppLog.Error(AppLogCategories.Migration, "读取用户桌面路径失败", ex);
            return null;
        }
    }

    /// <summary>
    /// 公共桌面路径不可读时的兜底校验（7.5 / ADR-15）：只放行<strong>能证明不在公共桌面内</strong>的源根
    /// （即位于用户桌面之下），其余一律中止计划——绝不把公共桌面项当普通文件规划。
    /// </summary>
    /// <exception cref="InvalidOperationException">存在无法证明的源根，或连用户桌面路径也读不到。</exception>
    private void EnsureRootsProvablyNotPublic(IReadOnlyList<string> sourceRoots, string? publicDesktopError)
    {
        string? userDesktop = TryGetUserDesktopPath(out string? userDesktopError);

        if (userDesktop is null)
        {
            throw new InvalidOperationException(
                $"无法读取公共桌面路径（{publicDesktopError}）与用户桌面路径（{userDesktopError}），已中止迁移计划：" +
                "无法判断哪些项需要提权，按普通文件移动会绕过提权校验。请稍后重试。");
        }

        List<string> unprovable = sourceRoots
            .Where(root => !string.IsNullOrWhiteSpace(root) && Directory.Exists(root))
            .Select(Path.GetFullPath)
            .Where(root => !IsUnderDirectory(root, userDesktop))
            .ToList();

        if (unprovable.Count > 0)
        {
            throw new InvalidOperationException(
                $"无法读取公共桌面路径（{publicDesktopError}），已中止迁移计划：{string.Join("、", unprovable)} " +
                "无法证明不在公共桌面内，按普通文件移动会绕过提权校验。请稍后重试，或只扫描用户桌面。");
        }

        AppLog.Warn(AppLogCategories.Migration, $"公共桌面路径读取失败（{publicDesktopError}）；本次计划只含用户桌面下的项，无需提权。");
    }

    /// <summary>判断 <paramref name="path"/> 是否就是 <paramref name="directory"/> 或位于其之下。</summary>
    private static bool IsUnderDirectory(string path, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string root = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return string.Equals(full, root, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// D 轨提权 payload 的 <c>op</c> 取值（ADR-15）。
/// </summary>
/// <remarks>
/// <c>Core/Models/ElevationOperationKinds</c> 归 A2 轨扩展；A2 落地前，D 轨在自己目录内
/// 按 ADR-15 已批准的取值构造 payload，<strong>不修改 Core/Models</strong>。
/// </remarks>
internal static class MigrationElevationOperationKinds
{
    /// <summary>把公共桌面的普通文件移到目标目录（ADR-15）。</summary>
    internal const string MoveToFile = "moveToFile";
}

/// <summary>
/// D 轨提权 payload 中的一个操作（ADR-15 形状）。
/// </summary>
/// <remarks>
/// 属性刻意声明为 public：<c>System.Text.Json</c> 默认只序列化 public 成员，
/// 类型本身仍是 internal，不会扩大对外可见面。
/// </remarks>
internal sealed record MigrationElevationOperation
{
    /// <summary>操作类型。</summary>
    [JsonPropertyName("op")]
    public string Op { get; init; } = string.Empty;

    /// <summary>源路径；必须位于公共桌面目录内，由子进程校验。</summary>
    [JsonPropertyName("sourcePath")]
    public string SourcePath { get; init; } = string.Empty;

    /// <summary>目标文件名。</summary>
    [JsonPropertyName("targetName")]
    public string? TargetName { get; init; }

    /// <summary>目标目录；必须落在子进程按本地状态指针校验的白名单内（ADR-15）。</summary>
    [JsonPropertyName("targetDirectory")]
    public string? TargetDirectory { get; init; }
}

/// <summary>
/// D 轨提权 payload 文件内容（ADR-15 形状）。
/// </summary>
internal sealed record MigrationElevationPayload
{
    /// <summary>待执行的操作列表；同一子进程内批量执行，合并为一次 UAC。</summary>
    [JsonPropertyName("operations")]
    public List<MigrationElevationOperation> Operations { get; init; } = [];
}
