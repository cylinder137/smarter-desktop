# ADR-021:引入 WPF-UI 作为 App 层外观依赖(第三方 UI 库白名单)

| 项 | 内容 |
| --- | --- |
| 状态 | **已接受**(项目所有者裁决于 2026-12-18) |
| 日期 | 2026-12-18 |
| 提出方 | E 轨(UI) |
| 相关章节 | DESIGN.md 6.4、8.1、8.2、8.6、8.7、9.1、9.6 |
| 编号说明 | 起草时 `main` 台账最新为 ADR-20,故取 **ADR-021**;若 DOC 轨先行占用则顺延 |

---

## 背景

8.2 的依赖表原本写死:

> 第三方依赖:**仅**允许 `Microsoft.VisualBasic.Core`(回收站 API)。其余能力用 BCL 实现,不引入第三方 NuGet

该条款的**原始动机是简化用户安装流程**——避免用户装完本程序后还要再装第三方依赖(项目所有者裁决时明确重申了这一点)。

E 轨希望用 [WPF-UI](https://github.com/lepoco/wpfui) 获得 Windows 11 Fluent 观感(统一控件外观、标题栏、导航、对话框、图标),而不是继续手写样式模板。

核验结论:**原始顾虑不成立**。8.7 规定发布形态为 `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`,依赖会随单文件 exe 一起打包,用户无需预装任何第三方运行时或依赖。

## 事实核验(2026-12-18,NuGet 官方页面)

| 项 | 值 |
| --- | --- |
| 包 ID / 版本 | `WPF-UI` **4.3.0**(最新,约 7 个月前发布,48.8 万次下载) |
| 许可 | **MIT**(可商用,须在仓库保留许可副本) |
| 目标框架 | 包内含 `net8.0-windows7.0`;NuGet 判定 `net10.0-windows` **兼容** |
| 依赖链 | net8+ 仅 `WPF-UI.Abstractions >= 4.3.0`,无其他第三方传递依赖 |
| 版本风险 | 4.2.0 / 4.1.0 / 4.0.x / 3.x 多数被标记 **deprecated(critical bugs)** → 必须钉死 4.3.0 |
| 图标字体 | `ui:SymbolIcon` 用 Fluent System Icons;**Segoe Fluent Icons 字体不随包分发**(Win11 自带,Win10 需自行加字体资源) |
| 用法 | `App.xaml` 合并 `ui:ThemesDictionary` + `ui:ControlsDictionary`;窗口基类 `ui:FluentWindow`;无 `App.xaml` 时用 `ApplicationThemeManager.Apply(frameworkElement)` |

## 决策

1. **8.2 第三方依赖改为白名单**:允许 `Microsoft.VisualBasic.Core`(回收站 API)与 `WPF-UI`(App 层外观用途,**钉 4.3.0**,MIT)。其余能力仍用 BCL 实现。
2. **8.2「不引入第三方 Shell / 快捷方式库」约束不变**:WPF-UI 不涉及 Shell 互操作;该条约束的理由(第三方库常以重启 explorer 作为刷新手段)仍然成立。
3. **引入范围仅限 `src/SmartDesktop.App/**`**:Core 不得引用 WPF-UI;8.4 契约层与 Core 的零 WPF 约束不受影响。
4. **必须随仓库保留 WPF-UI 的 MIT 许可副本**(第三方声明文件),满足 MIT 的署名要求。
5. **依赖必须随 8.7 单文件自包含发布一起打包**,不得要求用户另行安装依赖或运行时;若将来改用自托管框架发布(8.1 备选形态),必须重新评估「用户零额外安装」是否仍成立。
6. **悬浮球窗口保持原生 `Window`**:它依赖 `WindowStyle=None` + `AllowsTransparency=true` + `Topmost` + 由端口追加 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`(2.2 / 8.6),与 `FluentWindow` 的标题栏与背景(Mica / Acrylic)机制冲突;最多只在它的 `Popup` 内使用 WPF-UI 控件。
7. **主题体系改用 WPF-UI**:以 `ThemesDictionary` + `ApplicationThemeManager` 为准;自有 `Resources/Theme.Light.xaml` / `Theme.Dark.xaml` 与 `Services/ThemeManager.cs` 的去留在实施提交中记录。6.4 主题开关的**落盘字段**仍按 ADR-013 由 A / A2 提供,本 ADR 不改变数据模型。
8. **版本升级须留痕**:4.x 存在多个 deprecated 版本,升级 WPF-UI 必须重新核验兼容性与依赖链,并在 DEVLOG 记录(涉及条款变更则走新 ADR)。

## 备选方案与理由

- **手写 Fluent 观感(保持零第三方依赖)**:8.2 条款字面最安全,但需自行实现并长期维护整套控件模板、主题色板与图标体系,成本与后续维护负担都高于引入一个成熟 MIT 库。
- **维持现状原生样式**:成本最低,但控件外观不统一,与 Windows 11 观感差距明显,用户可感知的质量损失。
- **改用 WinUI 3**:8.1 已评估排除(包更大、沙箱化影响注册表与 Shell 调用)。

## 影响

- 依赖随单文件发布打包,包体约增加 1–2 MB(两个 dll),用户侧零额外安装动作。
- 需在仓库保留 MIT 许可副本;第三方声明需随发布产物一并考虑。
- Mica / Acrylic 背景需要 Windows 11,Windows 10 会降级为纯色背景;控件外观不受影响。
- 现有 56 项 App 测试都在 ViewModel 层,不依赖控件外观;`SmartDesktop.App.Tests` 已 `UseWPF=true`,可解析 WPF-UI 资源。
- App 层仍是「只依赖 Contracts + 端口」,WPF-UI 只影响视图与主题,不进入契约面。

## 回滚

移除 `SmartDesktop.App.csproj` 中的 `PackageReference`、删除第三方许可副本、还原 `App.xaml` / 三个窗口 / 主题相关文件到引入前状态;本 ADR 文件保留(文档只增不删)。
