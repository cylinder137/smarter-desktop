using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// <see cref="IHealthService"/> 的实现：启动健康检查与原桌面回退。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 5.5：
/// </para>
/// <list type="number">
/// <item><description>读取 settings；未初始化则引导初始化（本类只报告，不弹界面）。</description></item>
/// <item><description>检查仓库根目录所在卷是否就绪：<c>new DriveInfo(driveRoot).IsReady</c>，<strong>必须 try/catch</strong>（USB / 未挂载卷会抛异常）。</description></item>
/// <item><description>不可用时由调用方决定是否回退（<c>fallbackToOriginalDesktop</c>）；本类的 <see cref="TryRestoreOriginalDesktop"/> 负责真正恢复。</description></item>
/// <item><description>校验当前桌面目录是否存在。</description></item>
/// <item><description>每次检查结果写入日志（7.7）。</description></item>
/// </list>
/// <para>
/// <strong>实现取舍（需知悉）</strong>：
/// </para>
/// <list type="bullet">
/// <item><description><see cref="HealthReport.CurrentDesktopPath"/> 取<strong>系统当前桌面</strong>路径（<c>FOLDERID_Desktop</c>），而不是从 <c>desktops.json</c> 解析出的目标目录 —— 5.5 第 4 步要校验的正是"系统桌面现在指向的目录还在不在"。</description></item>
/// <item><description>仓库根目录是 UNC 路径时没有盘符，<see cref="DriveInfo"/> 无法判定；此时降级为"目录是否存在"，并在日志中记录，不把它误报为卷不可用。</description></item>
/// <item><description><c>fallbackToOriginalDesktop</c> 由调用方判断：契约把 <see cref="TryRestoreOriginalDesktop"/> 定义为"恢复原桌面"的动作本身，不重复做策略判断。</description></item>
/// </list>
/// </remarks>
public sealed class HealthService : IHealthService
{
    private readonly ISettingsStore _settings;
    private readonly IKnownFolderService _knownFolders;
    private readonly IShellRefreshService _refresh;
    private readonly LocalStateStore? _localState;

    /// <summary>构造健康检查服务。</summary>
    /// <param name="settings">设置存储（提供 <c>rootPath</c> / <c>originalDesktopPath</c>）。</param>
    /// <param name="knownFolders">已知文件夹服务。</param>
    /// <param name="refresh">Shell 刷新服务，用于回退后通知 Shell。</param>
    /// <param name="localState">
    /// 本地状态指针（ADR-14）。为 <see langword="null"/> 时退化为只看 <paramref name="settings"/>，
    /// 即仓库盘掉线时无法回退。组合根应始终注入。
    /// </param>
    public HealthService(
        ISettingsStore settings,
        IKnownFolderService knownFolders,
        IShellRefreshService refresh,
        LocalStateStore? localState = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(knownFolders);
        ArgumentNullException.ThrowIfNull(refresh);

        _settings = settings;
        _knownFolders = knownFolders;
        _refresh = refresh;
        _localState = localState;
    }

    /// <inheritdoc/>
    public HealthReport Check()
    {
        AppSettings settings = _settings.Current;
        LocalStateSnapshot pointer = ReadPointer();
        var issues = new List<HealthIssue>();

        if (IsSettingsUnreadable())
        {
            issues.Add(new HealthIssue
            {
                Code = HealthIssueCode.SettingsUnreadable,
                Message = "设置文件损坏或无法读取，已按默认设置运行。"
            });
        }

        // ADR-14：settings.json 是权威源；本地状态指针是仓库盘掉线时的只读兜底。
        string? settingsRoot = NullIfWhiteSpace(settings.RootPath);
        string? pointerRoot = NullIfWhiteSpace(pointer.RootPath);
        string? rootPath = settingsRoot ?? pointerRoot;

        // 仓库盘掉线时 RepositoryLayout.IsInitialized 必然为 false（数据目录不可达），
        // 但指针仍记录着 rootPath —— 此时属于「已初始化但仓库不可用」，不能报 NotInitialized：
        // 一旦报未初始化，HealthReport.RequiresFallback 恒为 false，AC-03 的自动回退永不触发（R-01）。
        bool layoutReady = rootPath is not null && RepositoryLayout.IsInitialized(rootPath);
        bool isInitialized = layoutReady || (settingsRoot is null && pointerRoot is not null);

        if (!isInitialized)
        {
            issues.Add(new HealthIssue
            {
                Code = HealthIssueCode.NotInitialized,
                Message = "尚未完成初始化，需要先选择仓库根目录。"
            });
        }
        else if (!layoutReady)
        {
            AppLog.Warn(AppLogCategories.Shell,
                $"settings 未记录仓库根目录，已改用本地状态指针兜底（仓库可能已掉线）：{pointerRoot}");
        }

        bool isRootVolumeReady = false;
        if (rootPath is not null)
        {
            isRootVolumeReady = IsVolumeReady(rootPath, out string? detail);
            if (!isRootVolumeReady)
            {
                issues.Add(new HealthIssue
                {
                    Code = HealthIssueCode.RootVolumeUnavailable,
                    Message = $"仓库所在磁盘不可用：{detail ?? rootPath}"
                });
            }
        }

        string? currentDesktopPath = TryGetDesktopPath(issues);
        bool isCurrentDesktopAvailable = currentDesktopPath is not null && Directory.Exists(currentDesktopPath);

        if (currentDesktopPath is not null && !isCurrentDesktopAvailable)
        {
            issues.Add(new HealthIssue
            {
                Code = HealthIssueCode.CurrentDesktopMissing,
                Message = $"当前桌面目录不存在：{currentDesktopPath}"
            });
        }

        string? originalDesktopPath = NullIfWhiteSpace(settings.OriginalDesktopPath)
            ?? NullIfWhiteSpace(pointer.OriginalDesktopPath);

        bool needsFallback = isInitialized && (!isRootVolumeReady || !isCurrentDesktopAvailable);
        if (needsFallback && (originalDesktopPath is null || !Directory.Exists(originalDesktopPath)))
        {
            issues.Add(new HealthIssue
            {
                Code = HealthIssueCode.OriginalDesktopMissing,
                Message = "原始桌面路径不存在或未记录，无法自动回退。"
            });
        }

        var report = new HealthReport
        {
            CheckedAt = DateTime.UtcNow,
            IsInitialized = isInitialized,
            RootPath = rootPath,
            CurrentDesktopId = NullIfWhiteSpace(settings.CurrentDesktopId) ?? NullIfWhiteSpace(pointer.CurrentDesktopId),
            CurrentDesktopPath = currentDesktopPath,
            OriginalDesktopPath = originalDesktopPath,
            IsRootVolumeReady = isRootVolumeReady,
            IsCurrentDesktopAvailable = isCurrentDesktopAvailable,
            Issues = issues
        };

        // 5.5 第 5 步：每次检查结果写入日志。
        AppLog.Info(AppLogCategories.Shell,
            $"健康检查：initialized={report.IsInitialized} rootVolumeReady={report.IsRootVolumeReady} " +
            $"desktopAvailable={report.IsCurrentDesktopAvailable} issues={report.Issues.Count} " +
            $"root={report.RootPath} desktop={report.CurrentDesktopPath} " +
            $"rootSource={(settingsRoot is not null ? "settings" : pointerRoot is not null ? "pointer" : "none")}");

        return report;
    }

    /// <inheritdoc/>
    public bool TryRestoreOriginalDesktop(out string? error)
    {
        AppSettings settings = _settings.Current;
        LocalStateSnapshot pointer = ReadPointer();

        // ADR-14：仓库盘掉线时 settings 读不到，回退依据只能来自本地状态指针。
        string? originalDesktopPath = NullIfWhiteSpace(settings.OriginalDesktopPath)
            ?? NullIfWhiteSpace(pointer.OriginalDesktopPath);

        if (originalDesktopPath is null)
        {
            error = "未记录原始桌面路径，无法恢复。";
            return false;
        }

        if (!Directory.Exists(originalDesktopPath))
        {
            error = $"原始桌面目录不存在，无法恢复：{originalDesktopPath}";
            return false;
        }

        // 7.7：先写日志再执行系统级操作。
        AppLog.Intent(AppLogCategories.Shell, "RestoreOriginalDesktop", $"target={originalDesktopPath}");

        if (!_knownFolders.TrySetDesktopPath(originalDesktopPath, out string? setError))
        {
            error = setError ?? "恢复原桌面失败。";
            return false;
        }

        _refresh.NotifyAssociationsChanged();
        AppLog.Info(AppLogCategories.Shell, $"已恢复原桌面：{originalDesktopPath}");

        error = null;
        return true;
    }

    /// <summary>
    /// 读取本地状态指针（ADR-14）；未注入或读取失败时按空指针处理，不抛异常。
    /// </summary>
    private LocalStateSnapshot ReadPointer()
    {
        if (_localState is null)
        {
            return new LocalStateSnapshot();
        }

        try
        {
            return _localState.Read();
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "读取本地状态指针失败，按空指针处理", ex);
            return new LocalStateSnapshot();
        }
    }

    /// <summary>空白字符串归一为 <see langword="null"/>，便于做「settings ?? 指针」的兜底链。</summary>
    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value;

    private bool IsSettingsUnreadable()
    {
        // ISettingsStore（已冻结）不暴露加载状态；若注入的是 A 轨的 SettingsStore，则读取其状态。
        return _settings is SettingsStore concrete
            && concrete.LoadStatus is JsonLoadStatus.Corrupted or JsonLoadStatus.UnsupportedVersion;
    }

    private string? TryGetDesktopPath(List<HealthIssue> issues)
    {
        try
        {
            return _knownFolders.GetDesktopPath();
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "健康检查读取桌面路径失败", ex);
            issues.Add(new HealthIssue
            {
                Code = HealthIssueCode.CurrentDesktopMissing,
                Message = "无法读取当前桌面路径。"
            });

            return null;
        }
    }

    /// <summary>
    /// 判断仓库根目录所在卷是否就绪（5.5 第 2 步）。
    /// </summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <param name="detail">不可用时的补充说明。</param>
    /// <returns>卷就绪返回 <see langword="true"/>。</returns>
    /// <remarks>
    /// <see cref="DriveInfo.IsReady"/> 在驱动器未就绪（USB 拔出、未挂载卷）时会抛
    /// <see cref="IOException"/>，盘符非法时抛 <see cref="ArgumentException"/>，因此必须整体 try/catch。
    /// </remarks>
    private static bool IsVolumeReady(string rootPath, out string? detail)
    {
        detail = null;

        try
        {
            string full = Path.GetFullPath(rootPath);
            string? driveRoot = Path.GetPathRoot(full);

            if (string.IsNullOrEmpty(driveRoot))
            {
                detail = $"无法解析盘符：{rootPath}";
                return false;
            }

            if (driveRoot.StartsWith(@"\\", StringComparison.Ordinal))
            {
                // UNC 没有盘符，DriveInfo 无法判定；降级为目录存在性判断。
                bool exists = Directory.Exists(full);
                if (!exists)
                {
                    detail = $"网络路径不可访问：{rootPath}";
                }
                else
                {
                    AppLog.Info(AppLogCategories.Shell, $"仓库根目录为 UNC 路径，改用目录存在性判定：{rootPath}");
                }

                return exists;
            }

            return new DriveInfo(driveRoot).IsReady;
        }
        catch (Exception ex)
        {
            // USB / 未挂载卷 / 非法盘符都会走到这里，一律按"卷不可用"处理。
            AppLog.Warn(AppLogCategories.Shell, $"卷就绪判定失败（{ex.GetType().Name}: {ex.Message}）：{rootPath}");
            detail = $"{rootPath}（{ex.GetType().Name}）";
            return false;
        }
    }
}
