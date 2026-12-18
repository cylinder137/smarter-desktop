using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Sync;

/// <summary>
/// <see cref="ILibraryItemEditor"/> 的默认实现：链接库条目治理（重命名 / 通用项标记 / 新建快捷方式 / 轻量对账）。
/// </summary>
/// <remarks>
/// <para>与 <see cref="LibraryService"/> 共用同一个 <see cref="LibraryLinksStore"/>，
/// 避免两个实例并发「读-改-写」互相丢更新（任务书 §5）。</para>
/// </remarks>
internal sealed class LibraryItemEditor : ILibraryItemEditor
{
    private readonly LibraryLinksStore _links;
    private readonly IShortcutParser _parser;
    private readonly IElevationService _elevation;
    private readonly IKnownFolderService _knownFolders;
    private readonly ILibraryService _library;

    public LibraryItemEditor(
        LibraryLinksStore links,
        IShortcutParser parser,
        IElevationService elevation,
        IKnownFolderService knownFolders,
        ILibraryService library)
    {
        _links = links ?? throw new ArgumentNullException(nameof(links));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _elevation = elevation ?? throw new ArgumentNullException(nameof(elevation));
        _knownFolders = knownFolders ?? throw new ArgumentNullException(nameof(knownFolders));
        _library = library ?? throw new ArgumentNullException(nameof(library));
    }

    /// <inheritdoc/>
    public void Rename(string itemId, string newDisplayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);

        string? displayName = SanitizeDisplayName(newDisplayName);
        if (displayName is null)
        {
            AppLog.Warn(AppLogCategories.Sync, $"重命名被拒绝：显示名非法或为空（{newDisplayName}）。");
            return;
        }

        string desiredFileName = displayName + ".lnk";
        string? movedFrom = null;
        string? movedTo = null;

        try
        {
            _links.Update(document =>
            {
                LibraryItem? item = document.Items.FirstOrDefault(i => i.Id == itemId);
                if (item is null)
                {
                    AppLog.Warn(AppLogCategories.Sync, $"重命名失败：条目不存在（{itemId}）。");
                    return;
                }

                string oldPath = Path.Combine(_links.LinksDirectory, item.FileName);
                string newFileName = LibraryService.EnsureUniqueFileName(desiredFileName, itemId, oldPath, document.Items);
                string newPath = Path.Combine(_links.LinksDirectory, newFileName);

                if (string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase))
                {
                    // 仅显示名变化（文件名相同），只改显示名，不动文件。
                    Replace(document, item with { DisplayName = displayName });
                    return;
                }

                AppLog.Intent(AppLogCategories.Sync, "RenameLibraryItem", $"{oldPath} -> {newPath}");

                try
                {
                    File.Move(oldPath, newPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AppLog.Warn(AppLogCategories.Sync, $"重命名失败：文件被占用或权限不足（{oldPath}，{ex.GetType().Name}）。");
                    return;
                }

                movedFrom = oldPath;
                movedTo = newPath;
                Replace(document, item with { FileName = newFileName, DisplayName = displayName });
            });
        }
        catch (Exception ex)
        {
            // 写回 JSON 失败：把文件改回去，不留半改状态。
            if (movedFrom is not null && movedTo is not null)
            {
                try
                {
                    File.Move(movedTo, movedFrom);
                }
                catch (Exception revertEx) when (revertEx is IOException or UnauthorizedAccessException)
                {
                    AppLog.Error(AppLogCategories.Sync, $"重命名回滚失败：{movedTo} -> {movedFrom}", revertEx);
                }
            }

            AppLog.Error(AppLogCategories.Sync, "重命名写回链接库失败", ex);
        }
    }

    /// <inheritdoc/>
    public IReadOnlySet<string> GetCommonItemIds()
    {
        LinkLibraryDocument document = _links.LoadDocument();
        return new HashSet<string>(
            document.Items.Where(i => i.IsCommon).Select(i => i.Id),
            StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public bool TrySetCommon(string itemId, bool isCommon, out string? error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        error = null;

        LibraryItem? item = _links.LoadDocument().Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            error = "链接库里没有这个条目。";
            return false;
        }

        if (!isCommon)
        {
            // ADR-18 §2：取消通用只改标记，不动文件、不提权。
            SetCommonFlag(itemId, false);
            return true;
        }

        // isCommon = true：公共桌面已有同名文件 → 零权限直接置标记（向导第 4 步）。
        string? publicDesktop = TryGetPublicDesktopPath();
        if (publicDesktop is not null && File.Exists(Path.Combine(publicDesktop, item.FileName)))
        {
            SetCommonFlag(itemId, true);
            return true;
        }

        // 公共桌面没有同名文件 → 走提权通道把 links 副本复制回公共桌面。
        ElevationResult result = RunElevatedRestore(item);

        if (result.IsCancelled)
        {
            error = "已取消授权，条目未设为通用。";
            return false;
        }

        if (!result.IsSuccess)
        {
            error = result.ErrorMessage ?? "写入公共桌面失败。";
            return false;
        }

        SetCommonFlag(itemId, true);
        return true;
    }

    /// <inheritdoc/>
    public bool TryCreateShortcut(string targetPath, string displayName, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(targetPath))
        {
            error = "目标路径不能为空。";
            return false;
        }

        if (!Path.IsPathFullyQualified(targetPath))
        {
            error = "目标路径必须是绝对路径。";
            return false;
        }

        bool targetExists;
        try
        {
            targetExists = File.Exists(targetPath) || Directory.Exists(targetPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            AppLog.Warn(AppLogCategories.Sync, $"判断目标是否存在失败：{targetPath}（{ex.GetType().Name}）");
            error = "无法判断目标是否存在。";
            return false;
        }

        if (!targetExists)
        {
            error = "目标不存在。";
            return false;
        }

        string? name = SanitizeDisplayName(displayName);
        if (name is null)
        {
            error = "显示名非法或为空。";
            return false;
        }

        string tempLnk = Path.Combine(Path.GetTempPath(), $"smartsd-create-{Guid.NewGuid():N}.lnk");

        try
        {
            CreateLnkFile(tempLnk, targetPath);

            ShortcutInfo info = _parser.Parse(tempLnk);
            string? normalized = _parser.NormalizeTarget(info, tempLnk);
            if (normalized is null)
            {
                error = "无法解析目标路径。";
                return false;
            }

            string id = LinkId.FromNormalizedTarget(normalized);

            if (_links.LoadDocument().Items.Any(i => i.Id == id))
            {
                error = "链接库里已经有指向这个位置的图标了。";
                return false;
            }

            var item = new LibraryItem
            {
                DisplayName = name,
                FileName = name + ".lnk",
                TargetPath = info.TargetPath ?? targetPath,
                NormalizedTarget = normalized,
                Arguments = info.Arguments,
                WorkingDirectory = info.WorkingDirectory,
                Description = info.Description,
                IsFolder = info.IsFolder,
                IconPath = info.IconPath,
                IsCommon = false
            };

            _library.Upsert(item, tempLnk);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Error(AppLogCategories.Sync, $"创建快捷方式失败：{targetPath}", ex);
            error = $"创建快捷方式失败：{ex.Message}";
            return false;
        }
        finally
        {
            TryDeleteTempLnk(tempLnk);
        }
    }

    /// <inheritdoc/>
    public LibraryReconcileReport Reconcile()
    {
        var missingItemIds = new List<string>();
        var orphanFileNames = new List<string>();
        int checkedCount = 0;

        _links.Update(document =>
        {
            checkedCount = document.Items.Count;

            var knownFileNames = new HashSet<string>(
                document.Items.Select(i => i.FileName),
                StringComparer.OrdinalIgnoreCase);

            // 缺失：JSON 有、links 目录里没有（非 removed）→ 同时标记 isBroken（7.2.5 只标记不删除）。
            foreach (LibraryItem item in document.Items.ToList())
            {
                if (item.Removed || string.IsNullOrWhiteSpace(item.FileName))
                {
                    continue;
                }

                string copyPath = Path.Combine(_links.LinksDirectory, item.FileName);
                if (!File.Exists(copyPath))
                {
                    missingItemIds.Add(item.Id);
                    Replace(document, item with { IsBroken = true });
                }
            }

            // 孤儿：links 目录里存在、JSON 无对应 fileName 的 .lnk（只报告，不删除、不登记）。
            if (Directory.Exists(_links.LinksDirectory))
            {
                foreach (string lnkPath in Directory.EnumerateFiles(
                             _links.LinksDirectory, "*.lnk", SearchOption.TopDirectoryOnly))
                {
                    string fileName = Path.GetFileName(lnkPath);
                    if (!knownFileNames.Contains(fileName))
                    {
                        orphanFileNames.Add(fileName);
                    }
                }
            }
        });

        return new LibraryReconcileReport
        {
            CheckedCount = checkedCount,
            MissingItemIds = missingItemIds,
            OrphanFileNames = orphanFileNames
        };
    }

    private void SetCommonFlag(string itemId, bool isCommon)
    {
        _links.Update(document =>
        {
            LibraryItem? item = document.Items.FirstOrDefault(i => i.Id == itemId);
            if (item is not null)
            {
                Replace(document, item with { IsCommon = isCommon });
            }
        });
    }

    private ElevationResult RunElevatedRestore(LibraryItem item)
    {
        string sourcePath = Path.Combine(_links.LinksDirectory, item.FileName);

        var payload = new ElevationPayload
        {
            Operations =
            [
                new ElevationOperation
                {
                    Op = ElevationOperationKinds.RestoreToPublicDesktop,
                    SourcePath = sourcePath,
                    TargetName = item.FileName
                    // TargetDirectory 不写（ADR-19 决策 3，子进程会直接判失败）。
                }
            ]
        };

        string payloadPath = WritePayload(payload);

        try
        {
            // 契约是同步方法；用 Task.Run 隔离同步上下文，避免 UI 线程死锁（参照 FileMigrationService）。
            return Task.Run(() => _elevation.RunElevatedAsync(payloadPath, CancellationToken.None))
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Sync, "提权执行异常", ex);
            return new ElevationResult
            {
                PayloadPath = payloadPath,
                IsSuccess = false,
                ErrorMessage = "提权执行失败，未做任何改动。",
                StartedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow
            };
        }
    }

    private string? TryGetPublicDesktopPath()
    {
        try
        {
            return Path.GetFullPath(_knownFolders.GetPublicDesktopPath());
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Sync, "读取公共桌面路径失败", ex);
            return null;
        }
    }

    private static string WritePayload(ElevationPayload payload)
    {
        // payload 不允许放进仓库 .smartsd 数据目录（ElevatedApplyRunner 硬拒），写到系统临时目录。
        string directory = Path.Combine(Path.GetTempPath(), "SmartDesktop", "elevation");
        Directory.CreateDirectory(directory);

        string payloadPath = Path.Combine(directory, $"restore-{Guid.NewGuid():N}.json");
        string json = JsonSerializer.Serialize(payload, PayloadOptions);
        File.WriteAllText(payloadPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        AppLog.Intent(AppLogCategories.Sync, "WriteRestorePayload", $"payload={payloadPath} operations={payload.Operations.Count}");
        return payloadPath;
    }

    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static void CreateLnkFile(string lnkPath, string targetPath)
    {
        using var apartment = new ShellLinkInterop.ComApartment();
        ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();

        int setHr = link.SetPath(targetPath);
        if (ShellHResult.Failed(setHr))
        {
            throw new InvalidOperationException($"设置快捷方式目标失败：{ShellHResult.Describe(setHr)}");
        }

        var persist = (ShellLinkInterop.IPersistFile)link;
        int saveHr = persist.Save(lnkPath, fRemember: true);
        if (ShellHResult.Failed(saveHr))
        {
            throw new InvalidOperationException($"保存快捷方式失败：{ShellHResult.Describe(saveHr)}");
        }
    }

    private static string? SanitizeDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return null;
        }

        char[] invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(displayName.Length);
        foreach (char c in displayName)
        {
            if (Array.IndexOf(invalid, c) < 0)
            {
                builder.Append(c);
            }
        }

        string name = builder.ToString().Trim().TrimEnd('.', ' ');
        if (name.Length == 0)
        {
            return null;
        }

        if (RepositoryLayout.IsReservedFolderName(name))
        {
            return null;
        }

        return name;
    }

    private static void TryDeleteTempLnk(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn(AppLogCategories.Sync, $"清理临时快捷方式失败：{path}（{ex.GetType().Name}）");
        }
    }

    private static void Replace(LinkLibraryDocument document, LibraryItem updated)
    {
        int index = document.Items.FindIndex(i => i.Id == updated.Id);
        if (index >= 0)
        {
            document.Items[index] = updated;
        }
    }
}
