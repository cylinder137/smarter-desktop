using System.Reflection;
using SmartDesktop.Core.Contracts;

namespace SmartDesktop.Core.Tests.Models;

/// <summary>
/// 契约面 v2 的签名核对（ADR-18）：四个契约文件的成员必须与 ADR-18 逐字一致。
/// </summary>
/// <remarks>
/// 这是"契约冻结"的可执行版本：任何签名漂移都会让本测试失败。
/// </remarks>
public sealed class ContractSignatureTests
{
    [Fact]
    public void IWindowStyleService_签名与ADR18一致()
    {
        AssertMembers(typeof(IWindowStyleService), "TryApplyFloatingBallStyles");
        AssertMethod(typeof(IWindowStyleService), "TryApplyFloatingBallStyles", typeof(bool), typeof(nint), typeof(string));
        AssertParameterNames(typeof(IWindowStyleService), "TryApplyFloatingBallStyles", "windowHandle", "error");
        Assert.True(typeof(IWindowStyleService).GetMethod("TryApplyFloatingBallStyles")!.GetParameters()[1].IsOut);
    }

    [Fact]
    public void ILibraryItemEditor_签名与ADR18一致()
    {
        AssertMembers(
            typeof(ILibraryItemEditor),
            "GetCommonItemIds",
            "Reconcile",
            "Rename",
            "TryCreateShortcut",
            "TrySetCommon");

        AssertMethod(typeof(ILibraryItemEditor), "Rename", typeof(void), typeof(string), typeof(string));
        AssertMethod(typeof(ILibraryItemEditor), "GetCommonItemIds", typeof(IReadOnlySet<string>));
        AssertMethod(typeof(ILibraryItemEditor), "TrySetCommon", typeof(bool), typeof(string), typeof(bool), typeof(string));
        AssertMethod(typeof(ILibraryItemEditor), "TryCreateShortcut", typeof(bool), typeof(string), typeof(string), typeof(string));
        AssertMethod(typeof(ILibraryItemEditor), "Reconcile", typeof(Core.Models.LibraryReconcileReport));
    }

    [Fact]
    public void IRepositoryInitializer_签名与ADR18一致()
    {
        AssertMembers(typeof(IRepositoryInitializer), "TryInitialize");
        AssertMethod(typeof(IRepositoryInitializer), "TryInitialize", typeof(bool), typeof(string), typeof(string));
        AssertParameterNames(typeof(IRepositoryInitializer), "TryInitialize", "rootPath", "error");
    }

    [Fact]
    public void IDesktopService_新增两个成员且原有成员未变()
    {
        AssertMembers(
            typeof(IDesktopService),
            "AddShortcuts",
            "Create",
            "Delete",
            "GetDesktops",
            "Rename",
            "SetShortcutIds",
            "SwitchTo");

        AssertMethod(typeof(IDesktopService), "SetShortcutIds", typeof(void), typeof(string), typeof(IReadOnlyCollection<string>));
        AssertMethod(typeof(IDesktopService), "AddShortcuts", typeof(void), typeof(string), typeof(IReadOnlyCollection<string>));
        AssertParameterNames(typeof(IDesktopService), "SetShortcutIds", "desktopId", "shortcutIds");
        AssertParameterNames(typeof(IDesktopService), "AddShortcuts", "desktopId", "shortcutIds");

        // v1 的 5 个成员签名不变（ADR-18 冻结原则 1）。
        AssertMethod(typeof(IDesktopService), "GetDesktops", typeof(IReadOnlyList<Core.Models.DesktopDefinition>));
        AssertMethod(typeof(IDesktopService), "Create", typeof(Core.Models.DesktopDefinition), typeof(string), typeof(IEnumerable<string>));
        AssertMethod(typeof(IDesktopService), "Rename", typeof(void), typeof(string), typeof(string));
        AssertMethod(typeof(IDesktopService), "Delete", typeof(void), typeof(string), typeof(bool));
        AssertMethod(typeof(IDesktopService), "SwitchTo", typeof(bool), typeof(string), typeof(string));
    }

    [Fact]
    public void IKnownFolderService_新增枚举成员且原有成员未变()
    {
        AssertMembers(
            typeof(IKnownFolderService),
            "GetAllUserDesktopPaths",
            "GetDesktopPath",
            "GetPublicDesktopPath",
            "TrySetDesktopPath");

        // ADR-022 原有三个成员签名不变。
        AssertMethod(typeof(IKnownFolderService), "GetDesktopPath", typeof(string));
        AssertMethod(typeof(IKnownFolderService), "GetPublicDesktopPath", typeof(string));
        AssertMethod(typeof(IKnownFolderService), "TrySetDesktopPath", typeof(bool), typeof(string), typeof(string));

        AssertMethod(typeof(IKnownFolderService), "GetAllUserDesktopPaths", typeof(IReadOnlyList<Core.Models.UserDesktopPath>));
        AssertParameterNames(typeof(IKnownFolderService), "GetAllUserDesktopPaths");
    }

    [Fact]
    public void IIconService_签名与任务书一致()
    {
        AssertMembers(typeof(IIconService), "TryGetIconPng");
        AssertMethod(typeof(IIconService), "TryGetIconPng", typeof(bool), typeof(string), typeof(string), typeof(int), typeof(int), typeof(byte[]));
        AssertParameterNames(typeof(IIconService), "TryGetIconPng", "path", "iconPath", "iconIndex", "size", "png");
        Assert.True(typeof(IIconService).GetMethod("TryGetIconPng")!.GetParameters()[4].IsOut);
    }

    [Fact]
    public void IBackupManifestStore_签名与任务书一致()
    {
        AssertMembers(typeof(IBackupManifestStore), "TryGetCoveredEntry", "TryRead", "Validate", "Write");
        AssertMethod(typeof(IBackupManifestStore), "TryRead", typeof(Core.Models.BackupManifest));
        AssertMethod(typeof(IBackupManifestStore), "Validate", typeof(Core.Models.BackupManifestValidation));
        AssertMethod(typeof(IBackupManifestStore), "Write", typeof(void), typeof(Core.Models.BackupManifest));
        AssertMethod(typeof(IBackupManifestStore), "TryGetCoveredEntry", typeof(bool), typeof(string), typeof(Core.Models.BackupManifestEntry));
        AssertParameterNames(typeof(IBackupManifestStore), "TryGetCoveredEntry", "sourcePath", "entry");
    }

    [Fact]
    public void IBackupGate_签名与任务书一致()
    {
        AssertMembers(typeof(IBackupGate), "CanDelete", "CanMaintain");
        AssertMethod(typeof(IBackupGate), "CanMaintain", typeof(bool), typeof(string));
        AssertMethod(typeof(IBackupGate), "CanDelete", typeof(bool), typeof(string), typeof(string));
        AssertParameterNames(typeof(IBackupGate), "CanMaintain", "reason");
        AssertParameterNames(typeof(IBackupGate), "CanDelete", "sourcePath", "reason");
    }

    private static void AssertMethod(Type contract, string name, Type returnType, params Type[] parameterTypes)
    {
        MethodInfo? method = contract.GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);

        Type[] actual = method!.GetParameters()
            .Select(p => p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType)
            .ToArray();

        Assert.Equal(parameterTypes, actual);
        Assert.Equal(returnType, method.ReturnType);
    }

    private static void AssertMembers(Type contract, params string[] expected)
    {
        string[] actual = contract
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m is MethodInfo method && !method.IsSpecialName)
            .Select(m => m.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(expected.OrderBy(n => n, StringComparer.Ordinal).ToArray(), actual);
    }

    private static void AssertParameterNames(Type contract, string methodName, params string[] expected)
    {
        MethodInfo? method = contract.GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);

        Assert.Equal(expected, method!.GetParameters().Select(p => p.Name!).ToArray());
    }
}
