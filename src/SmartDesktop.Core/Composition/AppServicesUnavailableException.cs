namespace SmartDesktop.Core.Composition;

/// <summary>
/// 依赖不可用（DESIGN.md 8.4、ADR-11、ADR-17 组合根加载器契约）。
/// </summary>
/// <remarks>
/// 消息面向用户：只说"哪个能力还没装上"，技术细节写日志（7.7）。
/// App 层有同名的面向用户异常，E 轨收口时负责转换（App 不引用 Core 实现类，8.4）。
/// </remarks>
public sealed class AppServicesUnavailableException : Exception
{
    /// <summary>构造异常。</summary>
    /// <param name="message">面向用户的中文说明。</param>
    public AppServicesUnavailableException(string message)
        : base(message)
    {
    }
}
