using System.Text;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Shortcuts;

/// <summary>
/// <see cref="IShortcutParser"/> 的默认实现：用 <c>IShellLinkW</c> 读取 .lnk，并按
/// DESIGN.md 7.3.1 做目标规范化、7.3.2 做可达性判定。
/// </summary>
public sealed class ShortcutParser : IShortcutParser
{
    private const int DefaultBufferCapacity = 4096;

    /// <summary>
    /// <c>shell:</c> 前缀到 <see cref="Environment.SpecialFolder"/> 的映射（7.3.1 步骤 4）。
    /// </summary>
    /// <remarks>
    /// 覆盖常见的已知文件夹别名；未知前缀保持原样不做猜测性展开。
    /// </remarks>
    private static readonly Dictionary<string, Environment.SpecialFolder> ShellFolderMap =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Personal"] = Environment.SpecialFolder.Personal,
            ["MyDocuments"] = Environment.SpecialFolder.Personal,
            ["My Documents"] = Environment.SpecialFolder.Personal,
            ["Desktop"] = Environment.SpecialFolder.DesktopDirectory,
            ["DesktopDirectory"] = Environment.SpecialFolder.DesktopDirectory,
            ["Startup"] = Environment.SpecialFolder.Startup,
            ["Programs"] = Environment.SpecialFolder.Programs,
            ["Start Menu"] = Environment.SpecialFolder.StartMenu,
            ["Common Desktop"] = Environment.SpecialFolder.CommonDesktopDirectory,
            ["Common Start Menu"] = Environment.SpecialFolder.CommonStartMenu,
            ["Common Programs"] = Environment.SpecialFolder.CommonPrograms,
            ["Common Startup"] = Environment.SpecialFolder.CommonStartup,
            ["AppData"] = Environment.SpecialFolder.ApplicationData,
            ["Local AppData"] = Environment.SpecialFolder.LocalApplicationData,
            ["Common AppData"] = Environment.SpecialFolder.CommonApplicationData,
            ["Fonts"] = Environment.SpecialFolder.Fonts,
            ["My Pictures"] = Environment.SpecialFolder.MyPictures,
            ["My Music"] = Environment.SpecialFolder.MyMusic,
            ["My Video"] = Environment.SpecialFolder.MyVideos,
            ["SendTo"] = Environment.SpecialFolder.SendTo,
            ["Recent"] = Environment.SpecialFolder.Recent
        };

    /// <inheritdoc/>
    public ShortcutInfo Parse(string lnkPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkPath);

        string fullPath = Path.GetFullPath(lnkPath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("快捷方式文件不存在。", fullPath);
        }

        // ADR-16：COM 声明统一取自 Core/Native，HRESULT 一律显式判负，不依赖运行时隐式异常转换。
        using var apartment = new ShellLinkInterop.ComApartment();
        ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
        var persist = (ShellLinkInterop.IPersistFile)link;

        int loadHr = persist.Load(fullPath, ShellConstants.StgmRead);
        if (ShellHResult.Failed(loadHr))
        {
            throw new InvalidOperationException($"无法读取快捷方式文件：{ShellHResult.Describe(loadHr)}");
        }

        string target = ReadString((sb, cch) => link.GetPath(sb, cch, 0, ShellConstants.SlgpRawPath));
        string arguments = ReadString((sb, cch) => link.GetArguments(sb, cch));
        string workingDirectory = ReadString((sb, cch) => link.GetWorkingDirectory(sb, cch));
        string description = ReadString((sb, cch) => link.GetDescription(sb, cch));

        ReadIconLocation(link, out string iconPath, out int iconIndex);

        string? targetPath = string.IsNullOrWhiteSpace(target) ? null : target;

        return new ShortcutInfo
        {
            TargetPath = targetPath,
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            Description = description,
            IconPath = string.IsNullOrWhiteSpace(iconPath) ? null : iconPath,
            IconIndex = iconIndex,
            IsFolder = targetPath is not null && Directory.Exists(Environment.ExpandEnvironmentVariables(targetPath))
        };
    }

    /// <inheritdoc/>
    public string? NormalizeTarget(ShortcutInfo info, string lnkPath)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkPath);

        string? target = info.TargetPath;
        if (string.IsNullOrWhiteSpace(target))
        {
            return null;
        }

        // 7.3.1 步骤 2：展开环境变量。
        target = Environment.ExpandEnvironmentVariables(target);

        // 7.3.1 步骤 4：shell: 前缀映射。必须先于相对路径判断（"shell:X" 含冒号，会被误判为相对路径）。
        if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
        {
            target = ResolveShellPrefix(target);
        }
        else if (!Path.IsPathRooted(target))
        {
            // 7.3.1 步骤 3：相对路径三级尝试（工作目录 → .lnk 所在目录 → 保持原样）。
            target = ResolveRelativePath(target, info.WorkingDirectory, lnkPath);
        }

        return NormalizeSeparatorsAndCase(target);
    }

    /// <inheritdoc/>
    public Reachability Check(ShortcutInfo info, string lnkPath)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkPath);

        string? normalized = NormalizeTarget(info, lnkPath);
        if (normalized is null)
        {
            return Reachability.NoTarget();
        }

        // UNC 网络路径不判定，不计入失效（7.3.2）；\\?\ 长路径前缀仍按本地路径判定。
        if (IsUncNetworkPath(normalized))
        {
            return Reachability.UncheckedNetwork(normalized);
        }

        if (info.IsFolder)
        {
            return Directory.Exists(normalized)
                ? Reachability.Reachable(normalized)
                : Reachability.Broken(normalized, "目标文件夹不存在");
        }

        return File.Exists(normalized)
            ? Reachability.Reachable(normalized)
            : Reachability.Broken(normalized, "目标文件不存在");
    }

    private static string ResolveRelativePath(string target, string workingDirectory, string lnkPath)
    {
        string? baseDirectory = !string.IsNullOrWhiteSpace(workingDirectory)
            ? workingDirectory
            : Path.GetDirectoryName(lnkPath);

        if (!string.IsNullOrWhiteSpace(baseDirectory) && Path.IsPathRooted(baseDirectory))
        {
            return Path.GetFullPath(Path.Combine(baseDirectory, target));
        }

        // 工作目录与 .lnk 目录都无法构成绝对基址时，保持相对原样（7.3.1 步骤 3.c）。
        return target;
    }

    private static string ResolveShellPrefix(string target)
    {
        string remainder = target["shell:".Length..];
        int separator = remainder.IndexOfAny(['\\', '/']);
        string name = separator < 0 ? remainder : remainder[..separator];
        string subPath = separator < 0 ? string.Empty : remainder[(separator + 1)..];

        if (!ShellFolderMap.TryGetValue(name, out Environment.SpecialFolder folder))
        {
            return target;
        }

        string resolved = Environment.GetFolderPath(folder);
        if (string.IsNullOrEmpty(resolved))
        {
            return target;
        }

        return subPath.Length == 0 ? resolved : Path.Combine(resolved, subPath);
    }

    private static string NormalizeSeparatorsAndCase(string path)
    {
        // 7.3.1 步骤 5：规范分隔符、去尾部反斜杠、"C:" 与 "C:\" 视为同一形式。
        path = path.Replace('/', '\\');
        path = path.TrimEnd('\\');
        if (path.Length == 2 && path[1] == ':')
        {
            path += '\\';
        }

        // 7.3.1 步骤 6：转小写作为去重键（Windows 路径大小写不敏感）。
        path = path.ToLowerInvariant();

        // 7.3.1 步骤 7：UNC 路径去掉尾部空格（Windows 会吞掉 UNC 尾部空格）。
        if (IsUncNetworkPath(path))
        {
            path = path.TrimEnd(' ');
        }

        return path;
    }

    private static bool IsUncNetworkPath(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal)
        && !path.StartsWith(@"\\?\", StringComparison.Ordinal);

    private static string ReadString(Func<StringBuilder, int, int> read)
    {
        var builder = new StringBuilder(DefaultBufferCapacity);
        int hr = read(builder, DefaultBufferCapacity);
        if (ShellHResult.Failed(hr))
        {
            throw new InvalidOperationException($"读取快捷方式属性失败：{ShellHResult.Describe(hr)}");
        }

        return builder.ToString();
    }

    private static void ReadIconLocation(ShellLinkInterop.IShellLinkW link, out string path, out int index)
    {
        var builder = new StringBuilder(DefaultBufferCapacity);
        int hr = link.GetIconLocation(builder, DefaultBufferCapacity, out index);
        if (ShellHResult.Failed(hr))
        {
            throw new InvalidOperationException($"读取快捷方式图标失败：{ShellHResult.Describe(hr)}");
        }

        path = builder.ToString();
    }
}
