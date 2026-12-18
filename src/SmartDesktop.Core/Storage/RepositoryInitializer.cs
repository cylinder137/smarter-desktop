using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// <see cref="IRepositoryInitializer"/> 的实现：建目录结构与初始 JSON（DESIGN.md 4.2、ADR-18 §5）。
/// </summary>
/// <remarks>
/// 失败时回滚自己创建的目录，不留半成品结构；
/// 重复执行不会产生重复条目（已存在的 JSON 不覆盖）。
/// </remarks>
public sealed class RepositoryInitializer : IRepositoryInitializer
{
    private readonly IJsonStore _store;
    private readonly LocalStateStore? _localState;

    /// <summary>构造仓库初始化器。</summary>
    /// <param name="store">JSON 存储。</param>
    /// <param name="localState">本地状态指针；初始化成功后用它写一次指针（可为空）。</param>
    public RepositoryInitializer(IJsonStore store, LocalStateStore? localState = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _localState = localState;
    }

    /// <inheritdoc/>
    public bool TryInitialize(string rootPath, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(rootPath))
        {
            error = "还没选好存放位置。";
            return false;
        }

        string root;
        try
        {
            root = Path.GetFullPath(rootPath);
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Storage, $"仓库根目录路径非法：{rootPath}", ex);
            error = "这个存放位置不是一个有效的文件夹。";
            return false;
        }

        // 4.2：不在 C 盘根。
        if (IsDriveRoot(root))
        {
            error = "不能把仓库放在磁盘根目录，请选一个专门的文件夹。";
            return false;
        }

        // 4.2：不与已知仓库根冲突。
        LocalStateSnapshot snapshot = _localState?.Read() ?? new LocalStateSnapshot();
        if (!string.IsNullOrWhiteSpace(snapshot.RootPath)
            && !string.Equals(snapshot.RootPath.TrimEnd(Path.DirectorySeparatorChar), root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            error = "这个位置和你已有的仓库不是同一个地方，请换一个文件夹。";
            return false;
        }

        List<string> created = [];
        try
        {
            EnsureDirectory(RepositoryLayout.GetLinksDirectory(root), created);
            EnsureDirectory(RepositoryLayout.GetFilesDirectory(root), created);
            EnsureDirectory(RepositoryLayout.GetDataDirectory(root), created);

            SaveIfMissing(RepositoryLayout.GetLinksFilePath(root), new LinkLibraryDocument { UpdatedAt = DateTime.UtcNow });
            SaveIfMissing(RepositoryLayout.GetDesktopsFilePath(root), new DesktopCatalogDocument());
            SaveIfMissing(RepositoryLayout.GetSettingsFilePath(root), BuildInitialSettings(root));

            AppLog.Info(AppLogCategories.Storage, $"仓库初始化完成：{root}");

            if (_localState is not null)
            {
                try
                {
                    _localState.Write(LocalStateStore.FromSettings(BuildInitialSettings(root)));
                }
                catch (Exception ex)
                {
                    AppLog.Error(AppLogCategories.Storage, "写本地状态指针失败，不影响仓库初始化。", ex);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Storage, $"仓库初始化失败，回滚已创建的目录：{root}", ex);
            foreach (string directory in created)
            {
                TryDeleteDirectory(directory);
            }

            error = "没能在这个位置建好仓库，换个文件夹再试一次。";
            return false;
        }
    }

    private static bool IsDriveRoot(string path)
    {
        string? root = Path.GetPathRoot(path);
        return !string.IsNullOrEmpty(root)
            && string.Equals(root.TrimEnd(Path.DirectorySeparatorChar), path.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsureDirectory(string path, List<string> created)
    {
        if (Directory.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(path);
        created.Add(path);
    }

    private void SaveIfMissing<T>(string path, T document)
        where T : class
    {
        if (File.Exists(path))
        {
            return;
        }

        _store.Save(path, document);
    }

    private static AppSettings BuildInitialSettings(string root)
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return new AppSettings
        {
            RootPath = root,
            CurrentDesktopId = null,
            OriginalDesktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            SystemDefaultDesktopPath = string.IsNullOrWhiteSpace(userProfile)
                ? null
                : Path.Combine(userProfile, "Desktop"),
            AutoStartEnabled = true,
            FallbackToOriginalDesktop = true,
        };
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Storage, $"回滚目录失败（可能有文件被占用）：{path}", ex);
        }
    }
}
