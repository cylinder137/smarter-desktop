using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// <see cref="ISettingsStore"/> 的默认实现：<c>settings.json</c> 的读取、快照与立即落盘。
/// </summary>
/// <remarks>
/// 构造时读一次并缓存；<see cref="Current"/> 返回副本，调用方用 <c>with</c> 生成新实例后
/// 调用 <see cref="Save"/>，避免"改了没存"或"存了又被人改回去"。
/// 落盘统一走 <see cref="IJsonStore"/>，保证写入串行化（DESIGN.md 3.5）。
/// </remarks>
public sealed class SettingsStore : ISettingsStore
{
    private readonly IJsonStore _store;
    private readonly string _settingsPath;
    private readonly LocalStateStore? _localState;
    private readonly object _sync = new();
    private AppSettings _current;

    /// <summary>构造设置存储并加载一次。</summary>
    /// <param name="store">JSON 存储。</param>
    /// <param name="settingsPath"><c>settings.json</c> 绝对路径。</param>
    /// <param name="localState">本地状态指针；保存后用它刷新指针（ADR-14），可为 <see langword="null"/>。</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentException"><paramref name="settingsPath"/> 为空。</exception>
    public SettingsStore(IJsonStore store, string settingsPath, LocalStateStore? localState = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);

        _store = store;
        _settingsPath = settingsPath;
        _localState = localState;

        JsonLoadResult<AppSettings> result = store.Load<AppSettings>(settingsPath);
        LoadStatus = result.Status;
        _current = result.Value;
    }

    /// <summary>构造时的加载状态；文件损坏 / 版本不受支持时 UI 应提示用户。</summary>
    public JsonLoadStatus LoadStatus { get; }

    /// <inheritdoc/>
    public AppSettings Current
    {
        get
        {
            lock (_sync)
            {
                return _current with { FloatingBall = _current.FloatingBall with { } };
            }
        }
    }

    /// <inheritdoc/>
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_sync)
        {
            _store.Save(_settingsPath, settings);
            _current = settings;
        }

        if (_localState is null)
        {
            return;
        }

        try
        {
            _localState.UpdateFrom(settings);
        }
        catch (Exception ex)
        {
            // 指针只是兜底副本，写不进去不影响主流程，只记日志（7.7）。
            AppLog.Error(AppLogCategories.Storage, "刷新本地状态指针失败。", ex);
        }
    }
}
