using SmartDesktop.App.Ports.Models;

namespace SmartDesktop.App.Ports;

/// <summary>
/// 文件系统探测端口：向导步骤 1 的根目录推荐与校验（DESIGN.md 4.2）。
/// </summary>
/// <remarks>
/// ViewModel 不做 IO（8.8），因此目录可写性、盘符枚举都走本端口；
/// 真实现位于 <c>App/Services/FileSystemProbe.cs</c>，测试用假实现。
/// </remarks>
public interface IFileSystemProbe
{
    /// <summary>枚举推荐的仓库根目录候选（非系统盘的大容量可写卷优先）。</summary>
    /// <returns>候选列表；按推荐度排序。</returns>
    IReadOnlyList<RootCandidate> GetRootCandidates();

    /// <summary>校验某个目录能否作为仓库根目录。</summary>
    /// <param name="path">待校验目录。</param>
    /// <returns>校验通过返回 <see langword="null"/>；否则返回面向用户的中文原因。</returns>
    string? ValidateRoot(string path);
}
