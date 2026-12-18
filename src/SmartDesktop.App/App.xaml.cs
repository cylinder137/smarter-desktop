using System.Windows;

namespace SmartDesktop.App;

/// <summary>
/// 应用入口空壳。
/// </summary>
/// <remarks>
/// A 轨道只负责把 WPF 宿主搭起来（DESIGN.md 8.3）。
/// 悬浮球、主程序窗口、初始化向导、MVVM 视图模型均由 E 轨道在 <c>App/**</c> 内实现。
/// 约束（DESIGN.md 8.4）：App 层只能依赖 Contracts 接口，禁止在 Code-Behind 中调用 P/Invoke。
/// </remarks>
public partial class App : Application
{
}
