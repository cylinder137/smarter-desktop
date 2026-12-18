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
}
