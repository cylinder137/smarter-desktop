namespace SmartDesktop.App.Ports.Models;

/// <summary>
/// 多行报告展示请求（5.7 更新报告、4.3 迁移结果等）。
/// </summary>
/// <param name="Title">标题。</param>
/// <param name="Summary">摘要（面向用户的文案）。</param>
/// <param name="Lines">明细行。</param>
/// <param name="AcceptText">关闭按钮文案。</param>
public sealed record ReportRequest(
    string Title,
    string Summary,
    IReadOnlyList<string> Lines,
    string AcceptText = "知道了");
