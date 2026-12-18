using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// .lnk 解析、目标规范化与可达性判定契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 7.3。实现方（C 轨道）统一封装 <c>IShellLinkW</c> 或
/// <c>WScript.Shell</c>，App 层不得直接接触 COM / P/Invoke。
/// 可达性判定<strong>只做存在性判断，绝不启动目标程序</strong>（7.3.2）。
/// </remarks>
public interface IShortcutParser
{
    /// <summary>解析 .lnk 文件。</summary>
    /// <param name="lnkPath">.lnk 文件绝对路径。</param>
    /// <returns>解析结果；目标为空时 <see cref="ShortcutInfo.TargetPath"/> 为 <see langword="null"/>。</returns>
    ShortcutInfo Parse(string lnkPath);

    /// <summary>计算去重键（规范化目标路径）。</summary>
    /// <param name="info">已解析的快捷方式信息。</param>
    /// <param name="lnkPath">.lnk 文件绝对路径，用于解析相对路径。</param>
    /// <returns>规范化后的目标路径；无目标时返回 <see langword="null"/>。</returns>
    string? NormalizeTarget(ShortcutInfo info, string lnkPath);

    /// <summary>判定目标是否可达。</summary>
    /// <param name="info">已解析的快捷方式信息。</param>
    /// <param name="lnkPath">.lnk 文件绝对路径，用于解析相对路径。</param>
    /// <returns>可达性判定结果；UNC 网络路径不做判定。</returns>
    Reachability Check(ShortcutInfo info, string lnkPath);
}
