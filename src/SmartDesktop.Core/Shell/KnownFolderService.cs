using System.Runtime.InteropServices;
using Microsoft.Win32;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// <see cref="IKnownFolderService"/> 的实现：已知文件夹读取与桌面路径重定向。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 7.1：
/// </para>
/// <list type="bullet">
/// <item><description>7.1.1：<c>FOLDERID_Desktop</c> 用户权限即可重定向，<c>FOLDERID_PublicDesktop</c> 需管理员。</description></item>
/// <item><description>7.1.2：<c>SHGetKnownFolderPath</c> / <c>SHSetKnownFolderPath</c> 调用契约；传入路径必须真实存在且可访问。</description></item>
/// <item><description>7.1.4：四级兜底 —— 重试一次 → 写注册表 → 广播 <c>WM_SETTINGCHANGE("ShellState")</c> → 报错且不改状态。</description></item>
/// </list>
/// <para>
/// MSDN：https://learn.microsoft.com/windows/win32/api/shlobj_core/nf-shlobj_core-shsetknownfolderpath
/// （最小支持 Windows Vista）。
/// </para>
/// <para>
/// <strong>状态边界</strong>：本类只改系统桌面路径，<strong>不写</strong> <c>settings.json</c>。
/// 5.3 第 5 步（更新 <c>currentDesktopId</c>）与第 6 步（失败回滚）由调用方（D 轨 <c>IDesktopService</c>）负责。
/// </para>
/// </remarks>
public sealed class KnownFolderService : IKnownFolderService
{
    /// <inheritdoc/>
    public string GetDesktopPath() => ReadKnownFolder(
        KnownFolderIds.Desktop,
        "用户桌面",
        Environment.SpecialFolder.DesktopDirectory,
        allowRegistryFallback: true);

    /// <inheritdoc/>
    public string GetPublicDesktopPath() => ReadKnownFolder(
        KnownFolderIds.PublicDesktop,
        "公共桌面",
        Environment.SpecialFolder.CommonDesktopDirectory,
        allowRegistryFallback: false);

    /// <inheritdoc/>
    public bool TrySetDesktopPath(string path, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "目标路径为空，未修改桌面。";
            return false;
        }

        if (!Path.IsPathFullyQualified(path))
        {
            error = "目标路径必须是绝对路径，未修改桌面。";
            return false;
        }

        string target;
        try
        {
            target = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"规范化桌面目标路径失败：{path}", ex);
            error = "目标路径不是合法的 Windows 路径，未修改桌面。";
            return false;
        }

        // 7.1.2：传入路径必须真实存在且可访问，否则调用失败；这里提前拦下，避免写坏注册表。
        if (!Directory.Exists(target))
        {
            error = $"目标目录不存在或不可访问：{target}";
            return false;
        }

        // 7.7：系统级破坏性操作先写日志再执行。
        AppLog.Intent(AppLogCategories.Shell, "SetDesktopPath", $"target={target}");

        // 第 0 级：官方 API。
        if (TrySetViaShellApi(target))
        {
            AppLog.Info(AppLogCategories.Shell, $"SetDesktopPath 成功（SHSetKnownFolderPath）：{target}");
            return true;
        }

        // 第 1 级：重试一次（7.1.4：部分失败是瞬时的）。
        AppLog.Warn(AppLogCategories.Shell, "SHSetKnownFolderPath 首次失败，重试一次。");
        if (TrySetViaShellApi(target))
        {
            AppLog.Info(AppLogCategories.Shell, $"SetDesktopPath 成功（SHSetKnownFolderPath 重试）：{target}");
            return true;
        }

        // 第 2 级：写注册表（7.1.4）。
        AppLog.Warn(AppLogCategories.Shell, "SHSetKnownFolderPath 仍失败，改用注册表兜底（7.1.4 第 2 步）。");
        if (!TryWriteDesktopRegistry(target, out string? registryError))
        {
            // 第 4 级：全部失败 → 明确报错，保持原桌面路径不变。
            AppLog.Error(AppLogCategories.Shell, $"注册表兜底失败，保持原桌面路径不变：{registryError}");
            error = $"无法修改系统桌面路径，已保持原桌面不变（{registryError}）";
            return false;
        }

        // 第 3 级：广播 WM_SETTINGCHANGE("ShellState")（7.1.4 第 3 步）。
        bool broadcast = ShellNotifier.BroadcastShellStateChanged();

        if (!IsDesktopPathEqualTo(target))
        {
            AppLog.Error(AppLogCategories.Shell, $"注册表已写入但读回的桌面路径与目标不一致，放弃切换：{target}");
            error = "写入注册表后系统桌面路径仍与目标不一致，已放弃切换。";
            return false;
        }

        AppLog.Info(AppLogCategories.Shell, $"SetDesktopPath 成功（注册表兜底，广播完成={broadcast}）：{target}");
        return true;
    }

    private static bool TrySetViaShellApi(string target)
    {
        int hr = ShellNativeMethods.SHSetKnownFolderPath(
            KnownFolderIds.Desktop,
            ShellConstants.KfFlagDefault,
            0,
            target);

        if (ShellHResult.Failed(hr))
        {
            AppLog.Warn(AppLogCategories.Shell, $"SHSetKnownFolderPath 失败：{ShellHResult.Describe(hr)}");
            return false;
        }

        // 读回校验：个别系统上 API 返回成功但注册表没落盘，此时继续走兜底。
        if (!IsDesktopPathEqualTo(target))
        {
            AppLog.Warn(AppLogCategories.Shell, "SHSetKnownFolderPath 返回成功，但读回的桌面路径与目标不一致。");
            return false;
        }

        return true;
    }

    private static bool IsDesktopPathEqualTo(string target)
    {
        try
        {
            string current = ReadKnownFolder(
                KnownFolderIds.Desktop,
                "用户桌面",
                Environment.SpecialFolder.DesktopDirectory,
                allowRegistryFallback: true);

            return PathsEqual(current, target);
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "读回桌面路径失败", ex);
            return false;
        }
    }

    private static bool PathsEqual(string left, string right)
    {
        static string Normalize(string value)
        {
            string trimmed = value.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return trimmed.Length == 0 ? value : trimmed;
        }

        return string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 写注册表兜底（附录 B）：<c>User Shell Folders\Desktop</c> 用 REG_EXPAND_SZ，
    /// <c>Shell Folders\Desktop</c> 用 REG_SZ。
    /// </summary>
    /// <param name="target">目标桌面路径。</param>
    /// <param name="error">失败原因（面向用户的中文文案）。</param>
    /// <returns>是否两个键都写成功。</returns>
    /// <remarks>
    /// 先读旧值再写：第二个键写失败时把第一个键还原，避免留下"两个键不一致"的半成品状态。
    /// </remarks>
    private static bool TryWriteDesktopRegistry(string target, out string? error)
    {
        error = null;
        string? oldUserShellValue = null;
        RegistryValueKind oldUserShellKind = RegistryValueKind.ExpandString;

        try
        {
            AppLog.Intent(AppLogCategories.Shell, "WriteDesktopRegistry", $"target={target}");

            using (RegistryKey? userShellFolders = Registry.CurrentUser.OpenSubKey(ShellConstants.UserShellFoldersKey, writable: true))
            {
                if (userShellFolders is null)
                {
                    error = "无法打开注册表项 User Shell Folders";
                    return false;
                }

                object? existing = userShellFolders.GetValue(ShellConstants.DesktopValueName);
                if (existing is string existingText)
                {
                    oldUserShellValue = existingText;
                    oldUserShellKind = userShellFolders.GetValueKind(ShellConstants.DesktopValueName);
                }

                userShellFolders.SetValue(ShellConstants.DesktopValueName, target, RegistryValueKind.ExpandString);
            }

            using (RegistryKey? shellFolders = Registry.CurrentUser.OpenSubKey(ShellConstants.ShellFoldersKey, writable: true))
            {
                if (shellFolders is null)
                {
                    RestoreUserShellFoldersValue(oldUserShellValue, oldUserShellKind);
                    error = "无法打开注册表项 Shell Folders";
                    return false;
                }

                shellFolders.SetValue(ShellConstants.DesktopValueName, target, RegistryValueKind.String);
            }

            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "写注册表兜底失败", ex);
            RestoreUserShellFoldersValue(oldUserShellValue, oldUserShellKind);
            error = "写入注册表失败（权限或策略限制）";
            return false;
        }
    }

    private static void RestoreUserShellFoldersValue(string? oldValue, RegistryValueKind oldKind)
    {
        if (oldValue is null)
        {
            return;
        }

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(ShellConstants.UserShellFoldersKey, writable: true);
            key?.SetValue(ShellConstants.DesktopValueName, oldValue, oldKind);
            AppLog.Warn(AppLogCategories.Shell, "已还原 User Shell Folders\\Desktop 为修改前的值。");
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "还原 User Shell Folders\\Desktop 失败", ex);
        }
    }

    private static string ReadKnownFolder(
        Guid folderId,
        string displayName,
        Environment.SpecialFolder fallback,
        bool allowRegistryFallback)
    {
        int hr = ShellNativeMethods.SHGetKnownFolderPath(
            folderId,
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
        else
        {
            if (buffer != 0)
            {
                ShellNativeMethods.CoTaskMemFree(buffer);
            }

            AppLog.Warn(AppLogCategories.Shell, $"SHGetKnownFolderPath({displayName}) 失败：{ShellHResult.Describe(hr)}");
        }

        if (allowRegistryFallback && TryReadDesktopFromRegistry(out string? registryPath) && registryPath is not null)
        {
            AppLog.Warn(AppLogCategories.Shell, $"改用注册表读取{displayName}路径：{registryPath}");
            return registryPath;
        }

        string managed = Environment.GetFolderPath(fallback);
        if (!string.IsNullOrWhiteSpace(managed))
        {
            AppLog.Warn(AppLogCategories.Shell, $"改用 Environment.SpecialFolder 读取{displayName}路径：{managed}");
            return managed;
        }

        throw new InvalidOperationException($"无法读取{displayName}路径：系统接口与兜底手段均失败。");
    }

    private static bool TryReadDesktopFromRegistry(out string? path)
    {
        path = null;

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(ShellConstants.UserShellFoldersKey, writable: false);
            if (key?.GetValue(ShellConstants.DesktopValueName) is not string raw || string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string expanded = Environment.ExpandEnvironmentVariables(raw);
            if (string.IsNullOrWhiteSpace(expanded))
            {
                return false;
            }

            path = expanded;
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "从注册表读取桌面路径失败", ex);
            return false;
        }
    }
}
