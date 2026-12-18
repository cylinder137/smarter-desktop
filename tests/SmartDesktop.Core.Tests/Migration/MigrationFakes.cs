using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Migration;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Tests.Migration;

/// <summary>
/// D 轨测试共用的假实现（DESIGN.md 9.2 / 9.5：不引入 Mock 框架，跨轨依赖用 fake 替代）。
/// </summary>
/// <remarks>
/// 这些假实现只落在 D 轨拥有的 <c>tests/SmartDesktop.Core.Tests/Migration/</c> 目录内，
/// 不修改 A 轨的 <c>TempDirectory.cs</c>，也不进入 Core。
/// </remarks>
internal sealed class FakeKnownFolderService : IKnownFolderService
{
    private readonly string _desktopPath;
    private readonly string _publicDesktopPath;

    internal FakeKnownFolderService(string desktopPath, string publicDesktopPath)
    {
        _desktopPath = desktopPath;
        _publicDesktopPath = publicDesktopPath;
    }

    /// <summary>最近一次成功设置的桌面路径。</summary>
    internal string? LastSetPath { get; private set; }

    /// <summary>设置桌面路径的调用次数。</summary>
    internal int SetCallCount { get; private set; }

    /// <summary>为真时，下一次 <see cref="TrySetDesktopPath"/> 失败（用于测试回滚）。</summary>
    internal bool FailNextSet { get; set; }

    /// <summary>为真时，<see cref="GetPublicDesktopPath"/> 抛异常（模拟读取公共桌面路径失败）。</summary>
    internal bool ThrowOnGetPublicDesktop { get; set; }

    /// <summary>为真时，<see cref="GetDesktopPath"/> 抛异常（模拟读取用户桌面路径失败）。</summary>
    internal bool ThrowOnGetDesktop { get; set; }

    /// <summary>每次成功设置桌面路径**之前**触发的钩子（用于断言执行顺序）。</summary>
    internal Action<string>? BeforeSetDesktopPath { get; set; }

    /// <inheritdoc/>
    public string GetDesktopPath() =>
        ThrowOnGetDesktop ? throw new IOException("模拟：读取用户桌面路径失败。") : _desktopPath;

    /// <inheritdoc/>
    public string GetPublicDesktopPath() =>
        ThrowOnGetPublicDesktop ? throw new IOException("模拟：读取公共桌面路径失败。") : _publicDesktopPath;

    /// <inheritdoc/>
    public bool TrySetDesktopPath(string path, out string? error)
    {
        SetCallCount++;

        if (FailNextSet)
        {
            FailNextSet = false;
            error = "模拟：系统拒绝修改桌面路径。";
            return false;
        }

        BeforeSetDesktopPath?.Invoke(path);
        LastSetPath = path;
        error = null;
        return true;
    }
}

/// <summary>
/// 记录调用顺序的 Shell 刷新假实现。
/// </summary>
internal sealed class FakeShellRefreshService : IShellRefreshService
{
    /// <summary>调用轨迹（用于断言 SwitchTo 的执行顺序）。</summary>
    internal List<string> Calls { get; } = [];

    /// <summary>为真时，<see cref="NotifyAssociationsChanged"/> 抛异常（用于测试回滚）。</summary>
    internal bool ThrowOnNotify { get; set; }

    /// <inheritdoc/>
    public void NotifyPathChanged(string path) => Calls.Add($"NotifyPathChanged:{path}");

    /// <inheritdoc/>
    public void NotifyAssociationsChanged()
    {
        Calls.Add("NotifyAssociationsChanged");
        if (ThrowOnNotify)
        {
            ThrowOnNotify = false;
            throw new IOException("模拟：刷新 Shell 失败。");
        }
    }

    /// <inheritdoc/>
    public bool ForceRefresh()
    {
        Calls.Add("ForceRefresh");
        return true;
    }
}

/// <summary>
/// 内存版设置存储。
/// </summary>
internal sealed class FakeSettingsStore : ISettingsStore
{
    private AppSettings _current;

    internal FakeSettingsStore(AppSettings initial) => _current = initial;

    /// <summary>保存调用次数。</summary>
    internal int SaveCount { get; private set; }

    /// <inheritdoc/>
    public AppSettings Current => _current;

    /// <inheritdoc/>
    public void Save(AppSettings settings)
    {
        SaveCount++;
        _current = settings;
    }
}

/// <summary>
/// 记录调用的提权服务假实现；<strong>不会真的发起 UAC</strong>。
/// </summary>
internal sealed class FakeElevationService : IElevationService
{
    private readonly Func<string, ElevationResult> _handler;

    internal FakeElevationService(Func<string, ElevationResult> handler) => _handler = handler;

    /// <summary>收到的 payload 路径。</summary>
    internal string? LastPayloadPath { get; private set; }

    /// <inheritdoc/>
    public Task<ElevationResult> RunElevatedAsync(string payloadPath, CancellationToken ct)
    {
        LastPayloadPath = payloadPath;
        return Task.FromResult(_handler(payloadPath));
    }
}

/// <summary>
/// 模拟跨卷移动的后端：把 <see cref="IsCrossVolume"/> 固定为真，
/// 并可让跨卷移动在"复制到一半"时抛异常（7.6 的铁律验证）。
/// </summary>
internal sealed class FakeCrossVolumeBackend : IFileMoveBackend
{
    private readonly PhysicalFileMoveBackend _inner = PhysicalFileMoveBackend.Instance;

    /// <summary>为真时，跨卷移动先写出一个残缺目标再抛异常（模拟大文件搬到一半失败）。</summary>
    internal bool FailMidway { get; set; }

    /// <summary>只对这个文件名模拟失败；为空时对所有文件生效。</summary>
    internal string? FailOnlyForFileName { get; set; }

    /// <summary>跨卷移动的调用次数。</summary>
    internal int CrossVolumeCalls { get; private set; }

    /// <inheritdoc/>
    public bool IsCrossVolume(string sourcePath, string targetPath) => true;

    /// <inheritdoc/>
    public void MoveSameVolume(string longSource, string longTarget, bool isDirectory) =>
        _inner.MoveSameVolume(longSource, longTarget, isDirectory);

    /// <inheritdoc/>
    public void MoveCrossVolume(string longSource, string longTarget, bool isDirectory, bool useRecycleBin)
    {
        CrossVolumeCalls++;

        bool shouldFail = FailMidway
            && (FailOnlyForFileName is null
                || string.Equals(Path.GetFileName(longSource), FailOnlyForFileName, StringComparison.OrdinalIgnoreCase));

        if (!shouldFail)
        {
            _inner.MoveSameVolume(longSource, longTarget, isDirectory);
            return;
        }

        // 模拟"复制到一半"：目标留下残缺文件，源文件不动，然后抛异常。
        if (!isDirectory)
        {
            File.WriteAllText(longTarget, "partial");
        }

        throw new IOException("模拟：跨卷复制中途失败。");
    }
}
