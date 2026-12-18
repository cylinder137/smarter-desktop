namespace SmartDesktop.Core.Migration;

/// <summary>
/// 状态快照中的一条记录：某个项从 <see cref="OriginalPath"/> 被移动到了 <see cref="CurrentPath"/>。
/// </summary>
internal sealed record MigrationSnapshotEntry
{
    /// <summary>移动前的原路径。</summary>
    internal string OriginalPath { get; init; } = string.Empty;

    /// <summary>移动后的当前路径。</summary>
    internal string CurrentPath { get; init; } = string.Empty;

    /// <summary>是否为目录。</summary>
    internal bool IsDirectory { get; init; }
}

/// <summary>
/// 迁移步骤的状态快照（DESIGN.md 4.7）。
/// </summary>
/// <remarks>
/// <para>
/// 4.7 要求"每步开始前做状态快照（记录已移动的文件原路径、已复制的 .lnk）"，
/// 回退时把文件移回原处；<strong>原路径若已被占用则提示，不覆盖</strong>。
/// </para>
/// <para>
/// 本类只记录"已发生的移动"，不做任何 IO；回退由 <see cref="Rollback"/> 触发，
/// 且只在用户明确要求时调用（4.7：所有回退动作都在用户明确点击时发生）。
/// </para>
/// </remarks>
internal sealed class MigrationSnapshot
{
    private readonly List<MigrationSnapshotEntry> _entries = [];

    /// <summary>快照创建时间（UTC）。</summary>
    internal DateTime CreatedAt { get; } = DateTime.UtcNow;

    /// <summary>已记录的移动条目，按发生顺序排列。</summary>
    internal IReadOnlyList<MigrationSnapshotEntry> Entries => _entries;

    /// <summary>记录一次已完成的移动。</summary>
    /// <param name="originalPath">移动前的原路径。</param>
    /// <param name="currentPath">移动后的当前路径。</param>
    /// <param name="isDirectory">是否为目录。</param>
    internal void Record(string originalPath, string currentPath, bool isDirectory) =>
        _entries.Add(new MigrationSnapshotEntry
        {
            OriginalPath = originalPath,
            CurrentPath = currentPath,
            IsDirectory = isDirectory
        });

    /// <summary>
    /// 把快照中的移动全部反向执行（后进先出），把文件移回原处。
    /// </summary>
    /// <returns>回退结果；原路径被占用时该项失败并给出提示，<strong>不覆盖</strong>。</returns>
    internal MigrationRollbackReport Rollback()
    {
        var report = new MigrationRollbackReport();

        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            MigrationSnapshotEntry entry = _entries[i];

            if (!File.Exists(entry.CurrentPath) && !Directory.Exists(entry.CurrentPath))
            {
                report.Skipped.Add($"{entry.CurrentPath} 已不在原迁入位置，未回退。");
                continue;
            }

            if (File.Exists(entry.OriginalPath) || Directory.Exists(entry.OriginalPath))
            {
                // 4.7：原路径若已被占用则提示，不覆盖。
                report.Failed.Add($"原路径已被占用，未覆盖：{entry.OriginalPath}");
                continue;
            }

            if (FileMover.TryMoveBack(entry.CurrentPath, entry.OriginalPath, entry.IsDirectory, out string? error))
            {
                report.Restored.Add(entry.OriginalPath);
            }
            else
            {
                report.Failed.Add($"{entry.OriginalPath}：{error}");
            }
        }

        return report;
    }
}

/// <summary>
/// 快照回退结果（4.7）。
/// </summary>
internal sealed class MigrationRollbackReport
{
    /// <summary>已成功移回原处的路径。</summary>
    internal List<string> Restored { get; } = [];

    /// <summary>回退失败的项（面向用户的中文文案）。</summary>
    internal List<string> Failed { get; } = [];

    /// <summary>因当前路径已不存在而跳过的项。</summary>
    internal List<string> Skipped { get; } = [];

    /// <summary>回退是否全部成功。</summary>
    internal bool IsComplete => Failed.Count == 0;
}
