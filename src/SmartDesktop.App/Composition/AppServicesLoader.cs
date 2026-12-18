using System.IO;
using System.Reflection;
using SmartDesktop.App.Ports;
using SmartDesktop.Core.Contracts;

namespace SmartDesktop.App.Composition;

/// <summary>
/// 依赖加载失败。
/// </summary>
/// <remarks>
/// 消息面向用户（8.5：技术细节只写日志），因此不含堆栈与类型名。
/// </remarks>
public sealed class AppServicesUnavailableException : Exception
{
    /// <summary>构造异常。</summary>
    /// <param name="message">面向用户的中文说明。</param>
    public AppServicesUnavailableException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// 依赖加载器：把"组合根"或"开发期假实现"装配成 <see cref="IAppServices"/>。
/// </summary>
/// <remarks>
/// <para>
/// 加载顺序：
/// </para>
/// <list type="number">
/// <item><description>命令行 <c>--services &lt;程序集路径&gt;</c>：从指定程序集里找 <see cref="IAppServicesProvider"/>（开发期 Mock，9.2）。</description></item>
/// <item><description>Core 组合根：反射读取 <c>SmartDesktop.Core.Composition.CoreServiceProvider</c>（ADR-11 建议类型名），
/// 按"公开属性 / 字段 / 无参方法返回的实例"匹配契约与端口类型。</description></item>
/// </list>
/// <para>
/// 之所以用反射而不是直接引用：组合根由 A 轨在 Wave 2 收口时产出，此刻尚不存在；
/// 直接引用会让 App 在组合根落地前无法编译。反射只按<strong>接口类型</strong>取值，
/// 不引用任何实现类，不违反 8.4。
/// </para>
/// </remarks>
public static class AppServicesLoader
{
    /// <summary>命令行参数名：指定依赖提供者所在程序集。</summary>
    public const string ServicesOption = "--services";

    /// <summary>Core 组合根的建议类型名（ADR-11）。</summary>
    public const string CoreProviderTypeName = "SmartDesktop.Core.Composition.CoreServiceProvider";

    /// <summary>按命令行参数加载依赖。</summary>
    /// <param name="args">进程启动参数。</param>
    /// <returns>装配完成的依赖。</returns>
    /// <exception cref="AppServicesUnavailableException">两条路径都没能装配成功。</exception>
    public static IAppServices Load(string[] args)
    {
        string? assemblyPath = ReadOption(args, ServicesOption);

        if (!string.IsNullOrWhiteSpace(assemblyPath))
        {
            return LoadFromAssembly(assemblyPath!);
        }

        if (TryLoadFromCore(out IAppServices? services, out string? error) && services is not null)
        {
            return services;
        }

        throw new AppServicesUnavailableException(
            "程序还没准备好：负责读写磁盘和桌面的部分还没装上。" + Environment.NewLine +
            "（开发期可用 --services 指定假实现；正式运行需要 Core 组合根。）" + Environment.NewLine +
            (error ?? string.Empty));
    }

    /// <summary>读取命令行中某个选项的值。</summary>
    /// <param name="args">启动参数。</param>
    /// <param name="option">选项名，例如 <c>--services</c>。</param>
    /// <returns>选项值；不存在时为 <see langword="null"/>。</returns>
    public static string? ReadOption(string[] args, string option)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], option, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    /// <summary>判断命令行是否含某个开关。</summary>
    /// <param name="args">启动参数。</param>
    /// <param name="flag">开关名，例如 <c>--tray</c>。</param>
    /// <returns>是否包含。</returns>
    public static bool HasFlag(string[] args, string flag)
    {
        foreach (string arg in args)
        {
            if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static IAppServices LoadFromAssembly(string assemblyPath)
    {
        Assembly assembly;
        try
        {
            assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
        }
        catch (Exception ex)
        {
            throw new AppServicesUnavailableException($"没能加载依赖程序集：{ex.Message}");
        }

        Type? providerType = assembly
            .GetTypes()
            .FirstOrDefault(t => typeof(IAppServicesProvider).IsAssignableFrom(t) && !t.IsAbstract && t.IsPublic);

        if (providerType is null)
        {
            throw new AppServicesUnavailableException("指定的程序集里没有找到依赖提供者。");
        }

        try
        {
            var provider = (IAppServicesProvider)Activator.CreateInstance(providerType)!;
            return provider.Create();
        }
        catch (Exception ex) when (ex is not AppServicesUnavailableException)
        {
            throw new AppServicesUnavailableException($"依赖提供者初始化失败：{ex.Message}");
        }
    }

    private static bool TryLoadFromCore(out IAppServices? services, out string? error)
    {
        services = null;
        error = null;

        Type? providerType = Type.GetType($"{CoreProviderTypeName}, SmartDesktop.Core", throwOnError: false);
        if (providerType is null)
        {
            error = "Core 组合根尚未就绪。";
            return false;
        }

        object? instance = CreateCoreProviderInstance(providerType);
        if (instance is null)
        {
            error = "Core 组合根没有可用的创建入口。";
            return false;
        }

        var slots = new Dictionary<Type, object>();
        CollectByType(instance, slots);

        var missing = new List<string>();
        IAppServices assembled = Assemble(slots, missing);
        if (missing.Count > 0)
        {
            error = "Core 组合根缺少以下能力：" + string.Join("、", missing);
            return false;
        }

        services = assembled;
        return true;
    }

    private static object? CreateCoreProviderInstance(Type providerType)
    {
        if (providerType.GetConstructor(Type.EmptyTypes) is { } ctor)
        {
            return ctor.Invoke([]);
        }

        foreach (string name in new[] { "Create", "CreateServices", "Instance" })
        {
            MethodInfo? method = providerType.GetMethod(name, BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
            if (method is not null && method.ReturnType != typeof(void))
            {
                return method.Invoke(null, null);
            }
        }

        return null;
    }

    private static void CollectByType(object instance, Dictionary<Type, object> slots)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        foreach (PropertyInfo property in instance.GetType().GetProperties(flags))
        {
            if (property.GetIndexParameters().Length > 0 || !property.CanRead)
            {
                continue;
            }

            TryAdd(slots, property.PropertyType, () => property.GetValue(instance));
        }

        foreach (FieldInfo field in instance.GetType().GetFields(flags))
        {
            TryAdd(slots, field.FieldType, () => field.GetValue(instance));
        }

        foreach (MethodInfo method in instance.GetType().GetMethods(flags))
        {
            if (method.GetParameters().Length > 0 || method.ReturnType == typeof(void) || method.IsSpecialName)
            {
                continue;
            }

            TryAdd(slots, method.ReturnType, () => method.Invoke(method.IsStatic ? null : instance, null));
        }
    }

    private static void TryAdd(Dictionary<Type, object> slots, Type type, Func<object?> getter)
    {
        if (!type.IsInterface || slots.ContainsKey(type))
        {
            return;
        }

        object? value;
        try
        {
            value = getter();
        }
        catch (Exception)
        {
            return;
        }

        if (value is not null)
        {
            slots[type] = value;
        }
    }

    private static IAppServices Assemble(Dictionary<Type, object> slots, List<string> missing)
    {
        T Take<T>(string displayName)
            where T : class
        {
            if (slots.TryGetValue(typeof(T), out object? value) && value is T typed)
            {
                return typed;
            }

            missing.Add(displayName);
            return null!;
        }

        return new AppServices(
            Take<IKnownFolderService>("已知文件夹读写"),
            Take<IShellRefreshService>("桌面刷新"),
            Take<IShortcutParser>("快捷方式解析"),
            Take<IShortcutScanner>("快捷方式扫描"),
            Take<ILibraryService>("快捷方式仓库"),
            Take<IDesktopService>("桌面管理"),
            Take<IFileMigrationService>("文件搬迁"),
            Take<IStartupService>("开机自启"),
            Take<IHealthService>("健康检查"),
            Take<IElevationService>("管理员授权"),
            Take<ISettingsStore>("设置读写"),
            Take<IWindowStyleService>("悬浮球窗口样式"),
            Take<IDesktopLinkEditor>("桌面图标清单编辑"),
            Take<ILibraryItemEditor>("图标仓库治理"),
            Take<IRepositoryInitializer>("仓库初始化"),
            Take<IFileSystemProbe>("磁盘探测"),
            Take<IShellLauncher>("打开文件夹"),
            Take<IFolderPicker>("文件夹选择"),
            Take<IDialogService>("对话框"),
            Take<IElevationPayloadWriter>("授权任务写盘"),
            Take<IWindowHost>("窗口控制"));
    }
}
