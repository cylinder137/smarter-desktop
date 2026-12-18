namespace SmartDesktop.Core.Storage;

/// <summary>
/// <see cref="JsonStore"/> 的行为选项。
/// </summary>
public sealed record JsonStoreOptions
{
    /// <summary>默认选项。</summary>
    public static JsonStoreOptions Default { get; } = new();

    /// <summary>是否缩进输出（默认开启，便于人工排查）。</summary>
    public bool WriteIndented { get; init; } = true;

    /// <summary>等待文件锁的最长时间，超时抛 <see cref="TimeoutException"/>。</summary>
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>抢锁失败后的重试间隔。</summary>
    public TimeSpan LockRetryDelay { get; init; } = TimeSpan.FromMilliseconds(20);

    /// <summary>临时文件后缀（<c>&lt;path&gt;.tmp</c>）。</summary>
    public string TempFileSuffix { get; init; } = ".tmp";

    /// <summary>备份文件后缀（<c>&lt;path&gt;.bak</c>），由原子替换产生。</summary>
    public string BackupFileSuffix { get; init; } = ".bak";

    /// <summary>跨进程锁文件后缀（<c>&lt;path&gt;.lock</c>）。</summary>
    public string LockFileSuffix { get; init; } = ".lock";

    /// <summary>损坏文件隔离前缀（<c>&lt;path&gt;.corrupt-&lt;UTC 时间戳&gt;</c>）。</summary>
    public string QuarantineFileSuffix { get; init; } = ".corrupt";

    /// <summary>
    /// 是否拒绝用旧版本程序覆盖更高 schema 版本的数据（默认开启）。
    /// </summary>
    /// <remarks>
    /// 磁盘上的 <c>schemaVersion</c> 高于程序支持版本时，说明数据由更新的程序写入，
    /// 此时写入会丢字段，因此直接拒绝并抛 <see cref="InvalidOperationException"/>，
    /// 不做静默降级（3.5）。
    /// </remarks>
    public bool PreventSchemaDowngrade { get; init; } = true;
}
