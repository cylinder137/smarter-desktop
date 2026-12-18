namespace SmartDesktop.App.Ports.Models;

/// <summary>
/// 二次确认请求。
/// </summary>
/// <param name="Title">标题。</param>
/// <param name="Message">正文（面向用户的文案）。</param>
/// <param name="AcceptText">确认按钮文案，动词短语（6.5）。</param>
/// <param name="CancelText">取消按钮文案。</param>
/// <param name="IsDangerous">是否为危险操作；为 <see langword="true"/> 时确认按钮用警示色。</param>
public sealed record ConfirmRequest(
    string Title,
    string Message,
    string AcceptText = "确定",
    string CancelText = "取消",
    bool IsDangerous = false);
