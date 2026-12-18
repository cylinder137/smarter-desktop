using System.IO;
using System.Reflection;
using SmartDesktop.App.Ports;
using SmartDesktop.App.Services;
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

    /// <summary>命令行开关：提权子进程入口（B 轨交付，DESIGN.md 2.2 / 7.5）。</summary>
    public const string ElevatedApplySwitch = "--elevated-apply";

    /// <summary>命令行开关：卸载还原入口（F 轨「卸载还原逻辑」，DESIGN.md 8.7）。</summary>
    public const string UninstallRestoreSwitch = "--uninstall-restore";

    /// <summary>命令行开关：打印数据路径（F 轨卸载界面提示数据位置，DESIGN.md 8.7）。</summary>
    public const string PrintDataPathsSwitch = "--print-data-paths";

    /// <summary>命令行开关：请求常驻实例退出（F 轨卸载前置，避免强杀打断切换）。</summary>
    public const string ExitSwitch = "--exit";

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

    /// <summary>
    /// 启动期加载依赖：Core 路径改为<strong>延迟解析</strong>，未初始化或未交付都不再让进程退出。
    /// </summary>
    /// <param name="args">进程启动参数。</param>
    /// <param name="windows">窗口显示控制端口（由 App 启动流程创建后传入）。</param>
    /// <returns>装配完成的依赖；Core 路径下为 <see cref="LazyAppServices"/>。</returns>
    /// <exception cref="AppServicesUnavailableException">
    /// Core 组合根类型不存在或没有创建入口 —— 这两种情况连向导都跑不起来，必须报错。
    /// </exception>
    /// <remarks>
    /// <para>
    /// 与 <see cref="Load"/> 的区别：<see cref="Load"/> 在启动期一次性装配全部契约，
    /// 任一契约取不到就抛异常；而初始化向导的第 1 步正是<strong>要建仓库</strong>，
    /// 仓库不存在时需要仓库根目录的契约必然取不到，于是"没初始化 → 装不出依赖 → 进程退出 → 永远初始化不了"。
    /// </para>
    /// <para>
    /// 本方法把失败点推迟到<strong>使用时</strong>：向导第 1 步建好仓库后，
    /// 后续步骤再访问同一契约会自动重新解析并成功（解析失败不缓存）。
    /// 取不到时仍抛面向用户的异常，不做静默降级（ADR-17）。
    /// </para>
    /// </remarks>
    public static IAppServices LoadForStartup(string[] args, IWindowHost windows)
    {
        ArgumentNullException.ThrowIfNull(windows);

        string? assemblyPath = ReadOption(args, ServicesOption);

        if (!string.IsNullOrWhiteSpace(assemblyPath))
        {
            // 开发期假实现（9.2）：本身已是完整集合，只需替换窗口端口。
            return WithWindowHost(LoadFromAssembly(assemblyPath!), windows);
        }

        Type? providerType = Type.GetType($"{CoreProviderTypeName}, SmartDesktop.Core", throwOnError: false);
        if (providerType is null)
        {
            throw new AppServicesUnavailableException("程序还没准备好：负责读写磁盘和桌面的部分还没装上。");
        }

        object instance = CreateCoreProviderInstance(providerType)
            ?? throw new AppServicesUnavailableException("程序还没准备好：负责读写磁盘和桌面的部分没有可用的创建入口。");

        return new LazyAppServices(
            contractType => ResolveFromCore(instance, contractType),
            new FileSystemProbe(),
            new ShellLauncherService(),
            new FolderPickerService(),
            new DialogService(),
            new ElevationPayloadWriter(),
            windows);
    }

    /// <summary>
    /// 以提权子进程身份执行 payload（B 轨交付的 <c>CoreServiceProvider.RunElevatedApply</c>）。
    /// </summary>
    /// <param name="args">进程启动参数。</param>
    /// <param name="exitCode">子进程退出码。</param>
    /// <returns>是否成功进入子进程执行路径。</returns>
    public static bool TryRunElevatedApply(string[] args, out int exitCode)
        => TryRunCoreEntryPoint(args, "RunElevatedApply", out exitCode);

    /// <summary>
    /// 以卸载还原身份执行（<c>CoreServiceProvider.RunUninstallRestore</c>，DESIGN.md 8.7）。
    /// </summary>
    /// <param name="args">进程启动参数。</param>
    /// <param name="exitCode">进程退出码。</param>
    /// <returns>是否成功进入卸载还原路径。</returns>
    public static bool TryRunUninstallRestore(string[] args, out int exitCode)
        => TryRunCoreEntryPoint(args, "RunUninstallRestore", out exitCode);

    /// <summary>
    /// 以数据路径打印身份执行（<c>CoreServiceProvider.PrintDataPaths</c>，DESIGN.md 8.7）。
    /// </summary>
    /// <param name="args">进程启动参数。</param>
    /// <param name="exitCode">进程退出码。</param>
    /// <returns>是否成功进入数据路径打印路径。</returns>
    public static bool TryPrintDataPaths(string[] args, out int exitCode)
        => TryRunCoreEntryPoint(args, "PrintDataPaths", out exitCode);

    /// <summary>
    /// 按方法名反射调用组合根上的进程入口方法（签名为 <c>int Method(string[] args)</c>）。
    /// </summary>
    /// <param name="args">进程启动参数。</param>
    /// <param name="methodName">组合根上的入口方法名。</param>
    /// <param name="exitCode">入口方法返回的退出码；未进入执行路径时为 <c>1</c>。</param>
    /// <returns>是否成功进入执行路径。</returns>
    /// <remarks>
    /// App 层不得直接引用 <c>ElevatedApplyRunner</c> / <c>UninstallRestoreRunner</c> / <c>DataPathPrinter</c>（8.4），
    /// 因此三个进程入口统一走这里。组合根自己注入本地状态指针，保证子进程读到的仓库白名单根与父进程一致（ADR-14 / ADR-15）。
    /// </remarks>
    private static bool TryRunCoreEntryPoint(string[] args, string methodName, out int exitCode)
    {
        ArgumentNullException.ThrowIfNull(args);

        exitCode = 1;

        Type? providerType = Type.GetType($"{CoreProviderTypeName}, SmartDesktop.Core", throwOnError: false);
        if (providerType is null)
        {
            return false;
        }

        object? instance = CreateCoreProviderInstance(providerType);
        if (instance is null)
        {
            return false;
        }

        MethodInfo? method = providerType.GetMethod(
            methodName,
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            types: [typeof(string[])],
            modifiers: null);

        if (method is null || method.ReturnType != typeof(int))
        {
            return false;
        }

        try
        {
            exitCode = (int)method.Invoke(instance, [args])!;
            return true;
        }
        catch (TargetInvocationException)
        {
            return false;
        }
    }

    /// <summary>把依赖集合里的窗口端口替换为指定实现。</summary>
    /// <param name="source">原依赖集合。</param>
    /// <param name="windows">窗口显示控制端口。</param>
    /// <returns>替换后的依赖集合。</returns>
    public static IAppServices WithWindowHost(IAppServices source, IWindowHost windows)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(windows);

        return new AppServices(
            source.KnownFolders,
            source.ShellRefresh,
            source.ShortcutParser,
            source.ShortcutScanner,
            source.Library,
            source.Desktops,
            source.FileMigration,
            source.Startup,
            source.Health,
            source.Elevation,
            source.Settings,
            source.WindowStyles,
            source.DesktopLinks,
            source.LibraryItems,
            source.Repository,
            source.FileSystem,
            source.Shell,
            source.FolderPicker,
            source.Dialogs,
            source.ElevationPayloads,
            windows);
    }

    /// <summary>
    /// 按契约接口类型向组合根取一个实现；取不到时抛面向用户的异常。
    /// </summary>
    /// <param name="instance">组合根实例。</param>
    /// <param name="contractType">契约接口类型。</param>
    /// <returns>契约实现。</returns>
    /// <exception cref="AppServicesUnavailableException">组合根没有该契约，或该契约当前取不到。</exception>
    /// <remarks>
    /// 沿用 ADR-17 加载器契约：按<strong>接口类型</strong>匹配公开属性 / 字段 / 无参方法，
    /// 不依赖成员名、不引用实现类。组合根抛出的异常已含面向用户的中文文案，这里只做解包与转译。
    /// </remarks>
    private static object ResolveFromCore(object instance, Type contractType)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        Exception? lastError = null;

        foreach (PropertyInfo property in instance.GetType().GetProperties(flags))
        {
            if (property.PropertyType != contractType
                || property.GetIndexParameters().Length > 0
                || !property.CanRead)
            {
                continue;
            }

            if (TryInvoke(() => property.GetValue(instance), out object? value, out lastError) && value is not null)
            {
                return value;
            }
        }

        foreach (FieldInfo field in instance.GetType().GetFields(flags))
        {
            if (field.FieldType != contractType)
            {
                continue;
            }

            if (TryInvoke(() => field.GetValue(instance), out object? value, out lastError) && value is not null)
            {
                return value;
            }
        }

        foreach (MethodInfo method in instance.GetType().GetMethods(flags))
        {
            if (method.ReturnType != contractType
                || method.GetParameters().Length > 0
                || method.IsSpecialName)
            {
                continue;
            }

            if (TryInvoke(() => method.Invoke(method.IsStatic ? null : instance, null), out object? value, out lastError)
                && value is not null)
            {
                return value;
            }
        }

        throw new AppServicesUnavailableException(
            lastError?.Message ?? $"「{contractType.Name}」这项能力还没装上。");
    }

    private static bool TryInvoke(Func<object?> getter, out object? value, out Exception? error)
    {
        try
        {
            value = getter();
            error = null;
            return true;
        }
        catch (TargetInvocationException ex)
        {
            // 组合根抛出的异常已含面向用户的中文文案（ADR-17），解包后原样上抛。
            value = null;
            error = ex.InnerException ?? ex;
            return false;
        }
        catch (Exception ex)
        {
            value = null;
            error = ex;
            return false;
        }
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
        IAppServices? assembled = Assemble(slots, missing);
        if (assembled is null || missing.Count > 0)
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

    /// <summary>
    /// 把组合根取到的 Core 契约与 App 侧端口装配成 <see cref="IAppServices"/>。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 两类依赖来源不同：
    /// </para>
    /// <list type="bullet">
    /// <item><description><strong>Core 契约</strong>（<c>SmartDesktop.Core.Contracts</c>）——必须来自组合根
    /// （ADR-11：App 获取 Core 实现的唯一合法路径）。缺失即记入 <paramref name="missing"/>，不静默降级。</description></item>
    /// <item><description><strong>App 侧端口</strong>（<c>SmartDesktop.App.Ports</c>）——实现本就在 App 层
    /// （<c>App/Services/**</c>），组合根不提供也不该提供；由本方法直接构造。
    /// 8.4 禁止的是 App 引用 <em>Core 内部实现类</em>，不禁止 App 构造自己的端口实现。</description></item>
    /// </list>
    /// <para>
    /// <c>IDesktopLinkEditor</c> 的职责已由 ADR-18 §3 并入 <see cref="IDesktopService"/>，
    /// 这里用 <see cref="DesktopLinkEditorAdapter"/> 转发，避免改动引用它的视图模型。
    /// </para>
    /// </remarks>
    private static IAppServices? Assemble(Dictionary<Type, object> slots, List<string> missing)
    {
        T? Take<T>(string displayName)
            where T : class
        {
            if (slots.TryGetValue(typeof(T), out object? value) && value is T typed)
            {
                return typed;
            }

            missing.Add(displayName);
            return null;
        }

        // 先全部取出再构造：AppServices 构造函数对每个参数做 ThrowIfNull，
        // 若边取边构造，缺能力时会抛 ArgumentNullException，missing 列表永远走不到，
        // 用户看到的是崩溃而不是"缺少以下能力"的提示。
        IKnownFolderService? knownFolders = Take<IKnownFolderService>("已知文件夹读写");
        IShellRefreshService? shellRefresh = Take<IShellRefreshService>("桌面刷新");
        IShortcutParser? shortcutParser = Take<IShortcutParser>("快捷方式解析");
        IShortcutScanner? shortcutScanner = Take<IShortcutScanner>("快捷方式扫描");
        ILibraryService? library = Take<ILibraryService>("快捷方式仓库");
        IDesktopService? desktops = Take<IDesktopService>("桌面管理");
        IFileMigrationService? fileMigration = Take<IFileMigrationService>("文件搬迁");
        IStartupService? startup = Take<IStartupService>("开机自启");
        IHealthService? health = Take<IHealthService>("健康检查");
        IElevationService? elevation = Take<IElevationService>("管理员授权");
        ISettingsStore? settings = Take<ISettingsStore>("设置读写");
        IWindowStyleService? windowStyles = Take<IWindowStyleService>("悬浮球窗口样式");
        ILibraryItemEditor? libraryItems = Take<ILibraryItemEditor>("图标仓库治理");
        IRepositoryInitializer? repository = Take<IRepositoryInitializer>("仓库初始化");

        if (missing.Count > 0 || desktops is null)
        {
            return null;
        }

        return new AppServices(
            knownFolders!,
            shellRefresh!,
            shortcutParser!,
            shortcutScanner!,
            library!,
            desktops,
            fileMigration!,
            startup!,
            health!,
            elevation!,
            settings!,
            windowStyles!,
            new DesktopLinkEditorAdapter(desktops),
            libraryItems!,
            repository!,
            new FileSystemProbe(),
            new ShellLauncherService(),
            new FolderPickerService(),
            new DialogService(),
            new ElevationPayloadWriter(),
            new WindowHost());
    }
}
