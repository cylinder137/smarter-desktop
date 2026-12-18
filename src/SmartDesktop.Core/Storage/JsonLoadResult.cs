namespace SmartDesktop.Core.Storage;

/// <summary>
/// <c>IJsonStore.Load</c> 的结果。
/// </summary>
/// <typeparam name="T">文档类型。</typeparam>
/// <remarks>
/// <see cref="Value"/> 永远非 <see langword="null"/>：读取失败时给出 <c>new T()</c>，
/// 调用方据 <see cref="Status"/> 判断是否可信、是否需要提示用户。
/// </remarks>
public sealed record JsonLoadResult<T>
    where T : class
{
    /// <summary>读取到的文档；失败时为默认实例。</summary>
    public T Value { get; init; }

    /// <summary>读取状态。</summary>
    public JsonLoadStatus Status { get; init; }

    /// <summary>损坏文件被隔离后的路径；未发生隔离时为 <see langword="null"/>。</summary>
    public string? QuarantinePath { get; init; }

    /// <summary>失败原因（技术细节，用于日志与提示）；成功时为 <see langword="null"/>。</summary>
    public string? Error { get; init; }

    /// <summary>值是否来自磁盘上的可信数据（正常读取或从备份恢复）。</summary>
    public bool HasData => Status is JsonLoadStatus.Loaded or JsonLoadStatus.RecoveredFromBackup;

    /// <summary>构造读取结果。</summary>
    /// <param name="value">读取到的文档或默认实例。</param>
    /// <param name="status">读取状态。</param>
    /// <param name="quarantinePath">隔离路径。</param>
    /// <param name="error">失败原因。</param>
    public JsonLoadResult(T value, JsonLoadStatus status, string? quarantinePath = null, string? error = null)
    {
        Value = value;
        Status = status;
        QuarantinePath = quarantinePath;
        Error = error;
    }
}
