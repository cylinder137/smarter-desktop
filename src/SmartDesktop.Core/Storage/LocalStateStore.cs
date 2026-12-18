using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// 本地状态指针（DESIGN.md 3.4、ADR-14）。
/// </summary>
/// <remarks>
/// <para>
/// 指针文件位于 <c>%LOCALAPPDATA%\SmartDesktop\state.json</c>，与仓库盘解耦：
/// 仓库盘掉线时仍能读到 <c>rootPath</c> / <c>originalDesktopPath</c> /
/// <c>systemDefaultDesktopPath</c>，健康检查据此回退（R-01）。
/// </para>
/// <para>
/// <c>settings.json</c> 仍是权威源，指针只是只读兜底副本：
/// 指针被删除时主流程照常工作，只是不再有离线回退依据。
/// </para>
/// </remarks>
public sealed class LocalStateStore
{
    /// <summary>应用在本地应用数据目录下的文件夹名。</summary>
    public const string ApplicationFolderName = "SmartDesktop";

    /// <summary>指针文件名。</summary>
    public const string StateFileName = "state.json";

    /// <summary>默认指针文件绝对路径。</summary>
    public static string DefaultStateFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ApplicationFolderName,
        StateFileName);

    private readonly IJsonStore _store;
    private readonly string _statePath;

    /// <summary>构造本地状态指针存储。</summary>
    /// <param name="stateFilePath">指针文件路径；为 <see langword="null"/> 时用 <see cref="DefaultStateFilePath"/>。</param>
    /// <param name="store">JSON 存储；为 <see langword="null"/> 时新建默认实现。</param>
    public LocalStateStore(string? stateFilePath = null, IJsonStore? store = null)
    {
        _statePath = string.IsNullOrWhiteSpace(stateFilePath)
            ? DefaultStateFilePath
            : Path.GetFullPath(stateFilePath);
        _store = store ?? new JsonStore();
    }

    /// <summary>指针文件路径。</summary>
    public string StateFilePath => _statePath;

    /// <summary>
    /// 读取指针内容。
    /// </summary>
    /// <returns>
    /// 指针内容；文件缺失或损坏时返回空内容（不抛异常），
    /// 损坏原因只写日志。
    /// </returns>
    public LocalStateSnapshot Read()
    {
        JsonLoadResult<LocalStateSnapshot> result = _store.Load<LocalStateSnapshot>(_statePath);
        if (result.Status is not JsonLoadStatus.Loaded and not JsonLoadStatus.RecoveredFromBackup)
        {
            AppLog.Warn(AppLogCategories.Storage, $"本地状态指针不可用（{result.Status}），按空指针处理：{_statePath}");
            return new LocalStateSnapshot();
        }

        return result.Value;
    }

    /// <summary>写入指针内容。</summary>
    /// <param name="snapshot">要写入的内容；<c>updatedAt</c> 由本方法补齐。</param>
    public void Write(LocalStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        _store.Save(_statePath, snapshot with { UpdatedAt = DateTime.UtcNow });
    }

    /// <summary>用设置镜像刷新指针（ADR-14：每次设置变更后刷新）。</summary>
    /// <param name="settings">当前设置。</param>
    public void UpdateFrom(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Write(FromSettings(settings));
    }

    /// <summary>把设置镜像成指针内容。</summary>
    /// <param name="settings">当前设置。</param>
    /// <returns>指针内容。</returns>
    public static LocalStateSnapshot FromSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new LocalStateSnapshot
        {
            RootPath = settings.RootPath,
            OriginalDesktopPath = settings.OriginalDesktopPath,
            SystemDefaultDesktopPath = settings.SystemDefaultDesktopPath,
            FallbackToOriginalDesktop = settings.FallbackToOriginalDesktop,
            CurrentDesktopId = settings.CurrentDesktopId,
        };
    }
}
