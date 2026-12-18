namespace SmartDesktop.Core.Models;

/// <summary>清理旧桌面文件夹残留快捷方式的结果。</summary>
public sealed record LegacyCleanupReport
{
    /// <summary>成功删除的快捷方式数量。</summary>
    public int DeletedCount { get; init; }

    /// <summary>删除失败的快捷方式数量。</summary>
    public int FailedCount { get; init; }

    /// <summary>失败信息（面向日志/排障，非面向用户）。</summary>
    public IReadOnlyList<string> Errors { get; init; } = [];

    /// <summary>开始时间（UTC）。</summary>
    public DateTime StartedAt { get; init; }

    /// <summary>结束时间（UTC）。</summary>
    public DateTime CompletedAt { get; init; }
}
