using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// 卸载还原入口：同一 exe 以 <c>--uninstall-restore</c> 启动后由本类接管（F 轨「卸载还原逻辑」，DESIGN.md 8.7 / 9.1）。
/// </summary>
/// <remarks>
/// <para>
/// <strong>为什么不能复用 <see cref="IHealthService.TryRestoreOriginalDesktop"/>。</strong>
/// 该方法的工厂要 <c>ISettingsStore</c> → 要仓库根目录（<c>CoreServiceProvider.RequireRepositoryRoot()</c>）。
/// 卸载时仓库盘可能已掉线、仓库目录可能已被用户删除，此时连 <see cref="IHealthService"/> 都解析不出来，
/// 桌面会一直指向一个即将消失的目录 —— 用户卸载后看到的是空白桌面。
/// </para>
/// <para>
/// 因此本类<strong>只依赖三样东西</strong>：本地状态指针（ADR-14，<c>%LOCALAPPDATA%\SmartDesktop\state.json</c>）、
/// 已知文件夹读写、Shell 刷新。三者都不需要仓库根目录，卸载场景下始终可用。
/// </para>
/// <para>
/// <strong>只做两件事</strong>（8.7：卸载<strong>不自动</strong>删除仓库数据）：
/// </para>
/// <list type="number">
/// <item><description>把当前用户桌面重定向回初始化时记录的原始桌面（<c>originalDesktopPath</c>，其次 <c>systemDefaultDesktopPath</c>）。</description></item>
/// <item><description>删除「启动」文件夹下的自启快捷方式（5.1），避免留下指向已删除程序的 .lnk。</description></item>
/// </list>
/// <para>
/// <strong>绝不做的事</strong>：不移动、不复制、不删除任何用户文件；不碰公共桌面；
/// 不读 <c>settings.json</c>；不要求管理员权限（<c>FOLDERID_Desktop</c> 属于当前用户，7.1）。
/// </para>
/// <para>
/// <strong>可重复执行</strong>：桌面已指向原始位置时不再调用 <c>TrySetDesktopPath</c>，自启 .lnk 不存在时静默跳过，
/// 因此安装器重复调用本入口是安全的。
/// </para>
/// <para>
/// 入口接线：本类位于 Core 实现层，App 不得直接引用（8.4），由组合根暴露
/// <c>CoreServiceProvider.RunUninstallRestore(string[])</c> 供进程入口反射调用。
/// </para>
/// </remarks>
public static class UninstallRestoreRunner
{
    /// <summary>卸载还原命令行开关。</summary>
    public const string Switch = "--uninstall-restore";

    /// <summary>退出码：桌面已还原（或本就无需还原）且自启已清理。</summary>
    public const int ExitSuccess = 0;

    /// <summary>退出码：已知还原目标，但重定向桌面失败。</summary>
    public const int ExitRestoreFailed = 1;

    /// <summary>退出码：本地状态指针没有记录任何原始桌面路径 —— 未动桌面（无法确定该还原到哪）。</summary>
    public const int ExitNoOriginalDesktop = 2;

    /// <summary>退出码：指针记录的原始桌面目录都已不存在 —— 未动桌面。</summary>
    public const int ExitTargetMissing = 3;

    /// <summary>退出码：命令行不含本开关，未执行任何操作。</summary>
    public const int ExitInvalidInvocation = 4;

    /// <summary>退出码：桌面已还原，但删除自启快捷方式失败（需安装器兜底删除）。</summary>
    public const int ExitAutoStartCleanupFailed = 5;

    /// <summary>判断当前命令行是否为卸载还原调用。</summary>
    /// <param name="args">进程启动参数。</param>
    /// <returns>含 <see cref="Switch"/> 时返回 <see langword="true"/>。</returns>
    public static bool IsUninstallRestoreInvocation(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        foreach (string arg in args)
        {
            if (string.Equals(arg, Switch, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>执行卸载还原。</summary>
    /// <param name="args">进程启动参数。</param>
    /// <param name="localState">本地状态指针（ADR-14），还原目标的唯一来源。</param>
    /// <param name="knownFolders">已知文件夹读写。</param>
    /// <param name="refresh">Shell 刷新，用于重定向后通知桌面重新枚举。</param>
    /// <param name="startup">开机自启，用于删除「启动」文件夹下的 .lnk。</param>
    /// <returns>进程退出码。</returns>
    public static int Run(
        string[] args,
        LocalStateStore localState,
        IKnownFolderService knownFolders,
        IShellRefreshService refresh,
        IStartupService startup)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(localState);
        ArgumentNullException.ThrowIfNull(knownFolders);
        ArgumentNullException.ThrowIfNull(refresh);
        ArgumentNullException.ThrowIfNull(startup);

        if (!IsUninstallRestoreInvocation(args))
        {
            AppLog.Error(AppLogCategories.Shell, $"卸载还原参数非法：{string.Join(' ', args)}");
            return ExitInvalidInvocation;
        }

        AppLog.Info(AppLogCategories.Shell, "卸载还原启动。");

        LocalStateSnapshot pointer = ReadPointer(localState);
        int restoreCode = RestoreDesktop(pointer, knownFolders, refresh);

        // 自启清理与桌面还原互不依赖：还原失败也必须删掉 .lnk，否则会留下指向已删除程序的启动项。
        bool autoStartCleaned = TryDisableAutoStart(startup);

        if (restoreCode != ExitSuccess)
        {
            return restoreCode;
        }

        return autoStartCleaned ? ExitSuccess : ExitAutoStartCleanupFailed;
    }

    /// <summary>读取本地状态指针；读取失败按空指针处理，不抛异常。</summary>
    private static LocalStateSnapshot ReadPointer(LocalStateStore localState)
    {
        try
        {
            return localState.Read();
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "卸载还原读取本地状态指针失败，按空指针处理", ex);
            return new LocalStateSnapshot();
        }
    }

    private static int RestoreDesktop(
        LocalStateSnapshot pointer,
        IKnownFolderService knownFolders,
        IShellRefreshService refresh)
    {
        string? recorded = NullIfWhiteSpace(pointer.OriginalDesktopPath);
        string? systemDefault = NullIfWhiteSpace(pointer.SystemDefaultDesktopPath);

        if (recorded is null && systemDefault is null)
        {
            AppLog.Warn(AppLogCategories.Shell,
                "卸载还原：本地状态指针没有记录原始桌面路径，未改动桌面（无法确定该还原到哪）。");
            return ExitNoOriginalDesktop;
        }

        string? target = FirstExistingDirectory(recorded, systemDefault);
        if (target is null)
        {
            AppLog.Warn(AppLogCategories.Shell,
                $"卸载还原：记录的原始桌面目录都不存在，未改动桌面（original={recorded} systemDefault={systemDefault}）。");
            return ExitTargetMissing;
        }

        string? current = TryGetDesktopPath(knownFolders);
        if (current is not null && IsSamePath(current, target))
        {
            AppLog.Info(AppLogCategories.Shell, $"卸载还原：当前桌面已是原始位置，无需还原：{target}");
            return ExitSuccess;
        }

        // 7.7：系统级操作先写日志再执行。
        AppLog.Intent(AppLogCategories.Shell, "UninstallRestoreDesktop", $"from={current ?? "(未知)"} target={target}");

        if (!knownFolders.TrySetDesktopPath(target, out string? error))
        {
            AppLog.Error(AppLogCategories.Shell, $"卸载还原：重定向桌面失败：{error ?? "未知原因"}");
            return ExitRestoreFailed;
        }

        refresh.NotifyAssociationsChanged();
        AppLog.Info(AppLogCategories.Shell, $"卸载还原：已把桌面还原到 {target}");
        return ExitSuccess;
    }

    private static bool TryDisableAutoStart(IStartupService startup)
    {
        try
        {
            // StartupService.Disable() 在 .lnk 不存在时直接返回，天然幂等。
            startup.Disable();
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "卸载还原：删除自启快捷方式失败（需安装器兜底删除）", ex);
            return false;
        }
    }

    private static string? TryGetDesktopPath(IKnownFolderService knownFolders)
    {
        try
        {
            return knownFolders.GetDesktopPath();
        }
        catch (Exception ex)
        {
            AppLog.Warn(AppLogCategories.Shell, $"卸载还原：读取当前桌面路径失败，按未知处理（{ex.GetType().Name}）");
            return null;
        }
    }

    private static string? FirstExistingDirectory(params string?[] candidates)
    {
        foreach (string? candidate in candidates)
        {
            if (candidate is not null && Directory.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    private static bool IsSamePath(string left, string right)
    {
        try
        {
            return string.Equals(
                TrimTrailingSeparator(Path.GetFullPath(left)),
                TrimTrailingSeparator(Path.GetFullPath(right)),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            // 非法路径（例如包含无效字符）无法规范化：按"不相同"处理，让后续重定向自己判定。
            return false;
        }
    }

    private static string TrimTrailingSeparator(string path)
        => path.Length > 3 ? path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : path;

    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value;
}
