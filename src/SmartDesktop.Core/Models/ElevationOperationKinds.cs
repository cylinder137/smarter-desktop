namespace SmartDesktop.Core.Models;

/// <summary>
/// 提权 payload 中 <c>op</c> 字段的已知取值（DESIGN.md 7.5）。
/// </summary>
/// <remarks>
/// 7.5 只给出了 <c>moveToLibrary</c> 一个取值；新增取值必须走 ADR，
/// 因为子进程会据此决定能对公共桌面做哪些动作（防任意文件提权）。
/// </remarks>
public static class ElevationOperationKinds
{
    /// <summary>把公共桌面中的 .lnk 移出（副本已在 links 中）。</summary>
    public const string MoveToLibrary = "moveToLibrary";

    /// <summary>把公共桌面中的普通文件移到目标目录（ADR-15）。</summary>
    public const string MoveToFile = "moveToFile";

    /// <summary>把仓库内的 .lnk 复制回公共桌面，使其成为通用项（ADR-19）。</summary>
    public const string RestoreToPublicDesktop = "restoreToPublicDesktop";

    /// <summary>把仓库 links 内的 .lnk 复制到指定用户桌面（ADR-025）。</summary>
    public const string WriteToUserDesktop = "writeToUserDesktop";

    /// <summary>删除指定用户桌面内的指定 .lnk（ADR-25；必须过备份闸门）。</summary>
    public const string DeleteFromUserDesktop = "deleteFromUserDesktop";

    /// <summary>枚举全部用户桌面并把 .lnk 副本备份进 links（ADR-026）。</summary>
    public const string BackupUserDesktops = "backupUserDesktops";
}
