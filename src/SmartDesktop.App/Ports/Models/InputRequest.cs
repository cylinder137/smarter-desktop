namespace SmartDesktop.App.Ports.Models;

/// <summary>
/// 单行文本输入请求。
/// </summary>
/// <param name="Title">标题。</param>
/// <param name="Prompt">提示语。</param>
/// <param name="DefaultValue">默认值。</param>
/// <param name="AcceptText">确认按钮文案。</param>
/// <param name="Validate">校验函数；返回 <see langword="null"/> 表示通过，否则返回面向用户的中文原因。</param>
public sealed record InputRequest(
    string Title,
    string Prompt,
    string DefaultValue = "",
    string AcceptText = "确定",
    Func<string, string?>? Validate = null);
