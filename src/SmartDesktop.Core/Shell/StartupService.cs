using System.Runtime.InteropServices;
using System.Text;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// <see cref="IStartupService"/> 的实现：维护"启动"文件夹下的 <c>SmartDesktop.lnk</c>。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 5.1：在 <c>%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup</c>
/// （即 <c>FOLDERID_Startup</c>）下创建名为 <c>SmartDesktop.lnk</c> 的快捷方式，
/// 指向当前可执行文件，自启参数 <c>--tray</c>（仅启动悬浮球）。
/// </para>
/// <para>
/// 运行时以程序设置为准，安装器选项只是镜像（5.1）；因此本类只负责 .lnk 的存在性，
/// 是否调用 <see cref="Enable"/> / <see cref="Disable"/> 由设置页（E 轨）决定。
/// </para>
/// <para>
/// MSDN：https://learn.microsoft.com/windows/win32/shell/links
/// </para>
/// </remarks>
public sealed class StartupService : IStartupService
{
    private readonly string? _executablePath;
    private readonly string? _startupFolderOverride;

    /// <summary>自启快捷方式文件名（5.1）。</summary>
    public const string ShortcutFileName = ShellConstants.StartupShortcutFileName;

    /// <summary>自启参数（5.1）。</summary>
    public const string TrayArgument = ShellConstants.TraySwitch;

    /// <summary>构造自启服务。</summary>
    /// <param name="executablePath">
    /// 可执行文件路径；为 <see langword="null"/> 时取 <see cref="Environment.ProcessPath"/>。
    /// 显式传入便于 F 轨（卸载还原）与自测使用。
    /// </param>
    public StartupService(string? executablePath = null)
        : this(executablePath, null)
    {
    }

    /// <summary>内部构造：允许注入「启动」目录，供单测在临时目录内验证，不触碰真实启动文件夹。</summary>
    /// <param name="executablePath">可执行文件路径；为 <see langword="null"/> 时取 <see cref="Environment.ProcessPath"/>。</param>
    /// <param name="startupFolderOverride">「启动」目录覆盖值；为 <see langword="null"/> 时取 <c>FOLDERID_Startup</c>。</param>
    internal StartupService(string? executablePath, string? startupFolderOverride)
    {
        _executablePath = executablePath;
        _startupFolderOverride = startupFolderOverride;
    }

    /// <summary>自启快捷方式的完整路径。</summary>
    public string ShortcutPath => Path.Combine(_startupFolderOverride ?? GetStartupFolder(), ShortcutFileName);

    /// <inheritdoc/>
    public bool IsEnabled()
    {
        string path = ShortcutPath;
        if (!File.Exists(path))
        {
            return false;
        }

        string? executable = ResolveExecutablePath();
        if (executable is null)
        {
            AppLog.Warn(AppLogCategories.Shell, "IsEnabled：无法确定当前可执行文件路径，按未启用处理。");
            return false;
        }

        if (!TryReadShortcutTarget(path, out string? target) || target is null)
        {
            AppLog.Warn(AppLogCategories.Shell, $"IsEnabled：无法解析自启快捷方式目标，按未启用处理：{path}");
            return false;
        }

        // 目标指向别处（例如程序被移动过）视为未启用，UI 会引导用户重新开启。
        bool matches = string.Equals(target, executable, StringComparison.OrdinalIgnoreCase);
        if (!matches)
        {
            AppLog.Warn(AppLogCategories.Shell, $"IsEnabled：自启快捷方式目标与当前程序不一致（{target}），按未启用处理。");
        }

        return matches;
    }

    /// <inheritdoc/>
    public void Enable()
    {
        string executable = ResolveExecutablePath()
            ?? throw new InvalidOperationException("无法确定当前可执行文件路径，未创建自启快捷方式。");

        if (!File.Exists(executable))
        {
            throw new InvalidOperationException($"可执行文件不存在，未创建自启快捷方式：{executable}");
        }

        string path = ShortcutPath;

        // 7.7：覆盖已有 .lnk 属于破坏性操作，先写日志再执行。
        AppLog.Intent(AppLogCategories.Shell, "EnableAutoStart", $"shortcut={path} target={executable} args={TrayArgument}");

        string directory = Path.GetDirectoryName(path) ?? throw new InvalidOperationException("自启目录路径异常。");
        Directory.CreateDirectory(directory);

        // 目标位置可能不可写（只读属性）或被一个目录占用；这两种情况 IPersistFile.Save
        // 都会返回 E_ACCESSDENIED，事先处理并给出可诊断的原因，而不是把裸 HRESULT 抛给调用方。
        FileAttributes? originalAttributes = PrepareDestination(path);

        int saveHr;
        try
        {
            using (new ShellLinkInterop.ComApartment())
            {
                ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();

                CheckHr(link.SetPath(executable), "SetPath");
                CheckHr(link.SetArguments(TrayArgument), "SetArguments");
                CheckHr(link.SetWorkingDirectory(Path.GetDirectoryName(executable) ?? executable), "SetWorkingDirectory");
                CheckHr(link.SetDescription("SmartDesktop 开机自启（仅悬浮球）"), "SetDescription");
                CheckHr(link.SetShowCmd(ShellConstants.SwShowNormal), "SetShowCmd");

                var persist = (ShellLinkInterop.IPersistFile)link;
                saveHr = persist.Save(path, true);
            }
        }
        catch
        {
            RestoreAttributes(path, originalAttributes);
            throw;
        }

        if (ShellHResult.Failed(saveHr))
        {
            RestoreAttributes(path, originalAttributes);
            throw new InvalidOperationException(DescribeSaveFailure(saveHr, path));
        }

        if (!File.Exists(path))
        {
            throw new IOException($"自启快捷方式保存后仍不存在：{path}");
        }

        AppLog.Info(AppLogCategories.Shell, $"已启用开机自启：{path}");
    }

    /// <inheritdoc/>
    public void Disable()
    {
        string path = ShortcutPath;

        if (!File.Exists(path))
        {
            return;
        }

        // 7.7：删除前先写日志。
        AppLog.Intent(AppLogCategories.Shell, "DisableAutoStart", $"shortcut={path}");

        File.Delete(path);
        AppLog.Info(AppLogCategories.Shell, $"已关闭开机自启：{path}");
    }

    private string? ResolveExecutablePath()
    {
        string? executable = _executablePath ?? Environment.ProcessPath;
        return string.IsNullOrWhiteSpace(executable) ? null : Path.GetFullPath(executable);
    }

    private static string GetStartupFolder()
    {
        int hr = ShellNativeMethods.SHGetKnownFolderPath(
            KnownFolderIds.Startup,
            ShellConstants.KfFlagDefault,
            0,
            out nint buffer);

        if (!ShellHResult.Failed(hr) && buffer != 0)
        {
            try
            {
                string? value = Marshal.PtrToStringUni(buffer);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
            finally
            {
                ShellNativeMethods.CoTaskMemFree(buffer);
            }
        }
        else if (buffer != 0)
        {
            ShellNativeMethods.CoTaskMemFree(buffer);
        }

        AppLog.Warn(AppLogCategories.Shell, $"SHGetKnownFolderPath(FOLDERID_Startup) 失败：{ShellHResult.Describe(hr)}，改用 Environment.SpecialFolder.Startup。");

        string managed = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if (string.IsNullOrWhiteSpace(managed))
        {
            throw new InvalidOperationException("无法确定「启动」文件夹路径。");
        }

        return managed;
    }

    private static bool TryReadShortcutTarget(string shortcutPath, out string? target)
    {
        target = null;

        try
        {
            using (new ShellLinkInterop.ComApartment())
            {
                ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
                var persist = (ShellLinkInterop.IPersistFile)link;

                int loadHr = persist.Load(shortcutPath, ShellConstants.StgmRead);
                if (ShellHResult.Failed(loadHr))
                {
                    AppLog.Warn(AppLogCategories.Shell, $"读取 .lnk 失败（Load）：{ShellHResult.Describe(loadHr)}");
                    return false;
                }

                var buffer = new StringBuilder(ShellConstants.PathBufferLength);
                int hr = link.GetPath(buffer, buffer.Capacity, 0, ShellConstants.SlgpDefault);
                if (ShellHResult.Failed(hr))
                {
                    AppLog.Warn(AppLogCategories.Shell, $"读取 .lnk 失败（GetPath）：{ShellHResult.Describe(hr)}");
                    return false;
                }

                string value = buffer.ToString();
                if (string.IsNullOrWhiteSpace(value))
                {
                    return false;
                }

                target = Path.GetFullPath(value);
                return true;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"解析 .lnk 目标失败：{shortcutPath}", ex);
            return false;
        }
    }

    /// <summary>
    /// 保存前检查并整理目标位置，使其可写。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 实测（2026-12-19，隔离实验）<c>IPersistFile.Save</c> 返回 <c>E_ACCESSDENIED</c>(0x80070005)
    /// 只有两种目标位置成因：**已存在的 .lnk 带只读属性**，或**该路径已被一个目录占用**；
    /// 目标 exe 是否正在运行、是否被 <c>FileShare.None</c> 占住都**不影响** Save
    /// （Save 过程中并不打开目标文件），被其他进程占用时返回的是
    /// <c>ERROR_SHARING_VIOLATION</c>(0x80070020) 而不是拒绝访问。
    /// </para>
    /// <para>
    /// 因此这里只做两件事：路径被目录占用时**不做任何改动**、直接抛出可诊断的异常；
    /// 已存在且只读时清除只读属性（7.7：改属性属于破坏性操作，先写日志再执行），
    /// 并把原属性返回给调用方，保存失败时原样恢复。
    /// </para>
    /// </remarks>
    /// <param name="path">自启快捷方式路径。</param>
    /// <returns>被本方法改动过的原始文件属性；未改动时为 <see langword="null"/>。</returns>
    /// <exception cref="InvalidOperationException">该路径已被一个目录占用。</exception>
    private static FileAttributes? PrepareDestination(string path)
    {
        if (Directory.Exists(path))
        {
            throw new InvalidOperationException(
                $"自启快捷方式路径已被一个目录占用，无法创建快捷方式（未做任何改动）：{path}");
        }

        if (!File.Exists(path))
        {
            return null;
        }

        FileAttributes attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) == 0)
        {
            return null;
        }

        // 7.7：改文件属性属于破坏性操作，先写日志再执行。
        AppLog.Intent(AppLogCategories.Shell, "ClearReadOnlyAttribute", $"shortcut={path} attributes={attributes}");

        File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        AppLog.Info(AppLogCategories.Shell, $"已清除自启快捷方式的只读属性：{path}");

        return attributes;
    }

    /// <summary>保存失败时把 <see cref="PrepareDestination"/> 改过的属性原样恢复。</summary>
    /// <param name="path">自启快捷方式路径。</param>
    /// <param name="originalAttributes">被改动前的属性；未改动时为 <see langword="null"/>。</param>
    private static void RestoreAttributes(string path, FileAttributes? originalAttributes)
    {
        if (originalAttributes is null || !File.Exists(path))
        {
            return;
        }

        try
        {
            File.SetAttributes(path, originalAttributes.Value);
            AppLog.Warn(AppLogCategories.Shell, $"写入自启快捷方式失败，已恢复原文件属性：{path}");
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"恢复自启快捷方式属性失败：{path}", ex);
        }
    }

    /// <summary>把 Save 失败的 HRESULT 翻译成面向用户的原因。</summary>
    /// <param name="hr">Save 返回的 HRESULT。</param>
    /// <param name="path">自启快捷方式路径。</param>
    /// <returns>可诊断的中文错误消息。</returns>
    private static string DescribeSaveFailure(int hr, string path)
    {
        string reason = hr switch
        {
            ShellConstants.HrAccessDenied => "目标位置不可写（权限不足，或该路径被占用且无法覆盖）",
            ShellConstants.HrSharingViolation => "目标 .lnk 正被其他程序占用",
            ShellConstants.HrPathNotFound => "目标目录不存在",
            _ => "未知原因"
        };

        return $"写入自启快捷方式失败（{reason}）：{path}；{ShellHResult.Describe(hr)}";
    }

    private static void CheckHr(int hr, string operation)
    {
        if (ShellHResult.Failed(hr))
        {
            throw new InvalidOperationException($"快捷方式操作 {operation} 失败：{ShellHResult.Describe(hr)}");
        }
    }
}
