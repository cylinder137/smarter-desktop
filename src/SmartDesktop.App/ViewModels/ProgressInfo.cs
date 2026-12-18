namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 后台操作的进度信息（DESIGN.md 8.6：进度条 + 日志流）。
/// </summary>
/// <param name="Message">面向用户的阶段说明。</param>
/// <param name="Percent">完成百分比（0-100）；未知时为 <see langword="null"/>，UI 显示不确定进度条。</param>
public sealed record ProgressInfo(string Message, double? Percent = null);
