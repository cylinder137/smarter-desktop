# 第三方组件声明

本项目遵循 DESIGN.md 8.2 的第三方依赖白名单（ADR-21）。

| 组件 | 版本 | 许可 | 用途 | 许可副本 |
| --- | --- | --- | --- | --- |
| WPF-UI | 4.3.0 | MIT | App 层外观（主题、窗口、控件），仅 `src/SmartDesktop.App/**` 使用 | [`licenses/WPF-UI-LICENSE.md`](licenses/WPF-UI-LICENSE.md) |
| WPF-UI 传递依赖 | 随 4.3.0 | 见声明文件 | 由 WPF-UI 引入 | [`licenses/WPF-UI-ThirdPartyNotices.txt`](licenses/WPF-UI-ThirdPartyNotices.txt) |

说明：

- 依赖随 8.7 的单文件自包含发布一起打包，用户无需另行安装。
- `Microsoft.VisualBasic.Core`（回收站 API）仍是允许的另一项第三方依赖，由 Core 侧使用。
- WPF-UI 版本升级须重新核验兼容性与依赖链，并在 DEVLOG 记录（ADR-21 决策 8）。
