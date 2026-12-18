namespace SmartDesktop.Core.Models;

/// <summary>
/// 单项迁移结果。
/// </summary>
public sealed record MigrationResultItem
{
    /// <summary>源路径。</summary>
    public string SourcePath { get; init; } = string.Empty;

    /// <summary>实际迁入的目标路径；未迁移时为 <see langword="null"/>。</summary>
    public string? TargetPath { get; init; }

    /// <summary>结果状态。</summary>
    public MigrationStatus Status { get; init; } = MigrationStatus.Skipped;

    /// <summary>失败原因（面向用户的中文文案）；成功时为 <see langword="null"/>。</summary>
    public string? Error { get; init; }

    /// <summary>实际移动的字节数。</summary>
    public long MovedBytes { get; init; }
}
