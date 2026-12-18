using System.Runtime.InteropServices;

namespace SmartDesktop.Core.Shell.Native;

/// <summary>
/// HRESULT 检查与错误描述的公共helper（DESIGN.md 8.5：所有 HRESULT 必须检查）。
/// </summary>
/// <remarks>
/// 约定：<c>HRESULT</c> 的最高位为 1 表示失败，因此统一用 <c>hr &lt; 0</c> 判失败，
/// 而不是判 <c>hr != 0</c>——<c>S_FALSE</c>（0x1）在 COM 语义里是"成功但返回假"。
/// </remarks>
internal static class ShellHResult
{
    /// <summary>判断 HRESULT 是否表示失败。</summary>
    /// <param name="hr">HRESULT 原始值。</param>
    /// <returns>失败返回 <see langword="true"/>。</returns>
    internal static bool Failed(int hr) => hr < 0;

    /// <summary>把 HRESULT 转成"十六进制码 + 系统消息"的技术描述，仅用于日志。</summary>
    /// <param name="hr">HRESULT 原始值。</param>
    /// <returns>技术描述字符串。</returns>
    internal static string Describe(int hr)
    {
        string message;
        try
        {
            message = Marshal.GetExceptionForHR(hr)?.Message ?? "无系统消息";
        }
        catch (Exception ex)
        {
            message = $"读取系统消息失败（{ex.GetType().Name}）";
        }

        return $"HRESULT 0x{hr:X8}（{message}）";
    }
}
