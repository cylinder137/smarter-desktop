using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 已知文件夹（Known Folder）读写契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 7.1：<c>FOLDERID_Desktop</c> 可由用户权限重定向，
/// <c>FOLDERID_PublicDesktop</c> 只有管理员能改动。
/// 实现方（B 轨道）负责 <c>SHGetKnownFolderPath</c> / <c>SHSetKnownFolderPath</c>、
/// 注册表兜底（7.1.4）与全部 HRESULT 检查。
/// </remarks>
public interface IKnownFolderService
{
    /// <summary>读取当前用户桌面文件夹（<c>FOLDERID_Desktop</c>）的绝对路径。</summary>
    /// <returns>桌面文件夹绝对路径。</returns>
    string GetDesktopPath();

    /// <summary>读取公共桌面（<c>C:\Users\Public\Desktop</c>）的绝对路径。</summary>
    /// <returns>公共桌面绝对路径。</returns>
    string GetPublicDesktopPath();

    /// <summary>把当前用户桌面文件夹重定向到指定路径。</summary>
    /// <param name="path">目标目录绝对路径，必须真实存在且可访问（7.1.2）。</param>
    /// <param name="error">失败时给出面向用户的中文错误文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否切换成功。</returns>
    bool TrySetDesktopPath(string path, out string? error);

    /// <summary>枚举本机所有用户的桌面目录（ADR-022）。</summary>
    /// <returns>
    /// 用户桌面列表；无权限或缺失 Desktop 的用户如实返回 DesktopPath = null。
    /// 永不抛异常：单个用户枚举失败只跳过。
    /// </returns>
    /// <remarks>
    /// 必须跳过重解析点（Default / Default User / All Users）；Public 不混入本列表
    /// （公共桌面仍走 GetPublicDesktopPath）。
    /// <para>
    /// <strong>本轮为默认实现占位</strong>：B 轨按 ADR-022 在 KnownFolderService 上覆盖为真实实现；
    /// 在此之前调用本成员会抛 <see cref="NotSupportedException"/> ——
    /// 刻意做成响亮失败，避免"枚举到空列表"被误读成"本机没有别的用户"。
    /// </para>
    /// </remarks>
    IReadOnlyList<UserDesktopPath> GetAllUserDesktopPaths()
        => throw new NotSupportedException("GetAllUserDesktopPaths 尚未实现（ADR-022，待 B 轨交付）。");
}
