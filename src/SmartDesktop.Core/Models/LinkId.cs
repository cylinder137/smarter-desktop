using System.Security.Cryptography;
using System.Text;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 链接库条目 id 的计算（DESIGN.md 3.2）。
/// </summary>
/// <remarks>
/// id = 规范化目标路径 → UTF-8 → MD5 → 32 位小写十六进制。
/// 同一目标在不同机器 / 时间入库时 id 保持一致，因此 MD5 只用于<strong>稳定标识</strong>，
/// 不承担任何安全用途。
/// </remarks>
public static class LinkId
{
    /// <summary>id 的字符长度（32 位十六进制）。</summary>
    public const int Length = 32;

    /// <summary>由规范化目标路径计算条目 id。</summary>
    /// <param name="normalizedTarget">
    /// 去重键：必须已按 7.3.1 规范化（小写、去尾部反斜杠、已展开环境变量与相对路径）。
    /// 本方法<strong>不做规范化</strong>，否则不同轨道会算出不同 id。
    /// </param>
    /// <returns>32 位小写十六进制 id。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="normalizedTarget"/> 为 <see langword="null"/>。</exception>
    public static string FromNormalizedTarget(string normalizedTarget)
    {
        ArgumentNullException.ThrowIfNull(normalizedTarget);

        byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(normalizedTarget));
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>判断字符串是否为合法 id（32 位小写十六进制）。</summary>
    /// <param name="id">待判断的字符串。</param>
    /// <returns>是否为合法 id。</returns>
    public static bool IsValid(string? id)
    {
        if (id is null || id.Length != Length)
        {
            return false;
        }

        foreach (char c in id)
        {
            bool isHex = c is >= '0' and <= '9' or >= 'a' and <= 'f';
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }
}
