using System.Windows;

namespace SmartDesktop.App;

/// <summary>
/// 主程序窗口空壳，E 轨道将替换为左侧导航 + 三页签的实际界面（DESIGN.md 6.1）。
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>初始化窗口组件。</summary>
    public MainWindow()
    {
        InitializeComponent();
    }
}
