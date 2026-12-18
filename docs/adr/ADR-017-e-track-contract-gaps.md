# ADR-017:E 轨开工暴露的契约缺口与临时端口方案(验收方已裁决)

| 项 | 内容 |
| --- | --- |
| 状态 | **已接受**(验收方裁决于 2026-12-18) |
| 日期 | 2026-12-18 |
| 提出方 | E 轨(UI) |
| 相关章节 | DESIGN.md 2.2、4.2、4.3、4.5、5.2、6.2、6.3、6.4、7.2.5、7.5、8.4、8.5、8.8、9.1、9.2、9.6 |
| 编号说明 | 起草时编号为 ADR-014,与 0.3 台账已登记的 ADR-14(本地状态指针)/ ADR-15(提权 payload 目标目录与白名单)冲突,改号为 ADR-016;随后 DOC 轨登记 ADR-16(原生互操作层收敛),故**最终编号 ADR-017**。内容未变,仅同步 ADR-15 / ADR-16 与 A2 波次的最新结论 |
| 待办 | 已由 DOC(验收方)补齐:0.3 台账已登记 ADR-17;契约面 v2 的**签名冻结见 ADR-18**,新增提权 op 见 **ADR-19**;逐条落点见文末「验收方裁决」 |

---

## 背景

E 轨按 9.2「Mock 掉 B / D 先行起步」开工后,逐条对照 6.2 / 6.3 / 6.4 / 4.x 的界面要求,发现 **8.4 冻结的 11 个契约覆盖不到 8 处必需能力**。按铁律「代码与文档冲突时以文档为准、认为文档有误先走 ADR」,E 轨**没有**擅自改 `Core/Contracts`、`Core/Models`,也没有在 App 层写 P/Invoke 或 IO 绕过契约,而是:

1. 在 `src/SmartDesktop.App/Ports/**` 定义 **端口接口**(App 侧抽象),真实现留空;
2. 在 `tests/SmartDesktop.App.Tests/**` 放假实现(9.1 授权目录),不进入 Core;
3. 组合根未就绪前,用 `SmartDesktop.App.exe --services <测试程序集>` 注入(见 `App/Composition/AppServicesLoader.cs`)。

本 ADR 记录这些缺口与建议的契约形态,供 A / B / C / D 各轨评审后决定归属与冻结新版本。

## 缺口清单

| # | 缺口 | 界面依据 | E 轨临时端口 | 建议归属 |
| --- | --- | --- | --- | --- |
| G1 | 悬浮球追加 `WS_EX_NOACTIVATE \| WS_EX_TOOLWINDOW` 无契约;8.5 要求 P/Invoke 集中(ADR-16 已把位置统一为 `Core/Native/**`,由 B 轨维护),8.8 禁止 App 层裸 P/Invoke | 2.2 / 8.6 | `IWindowStyleService` | **B 轨**,新增 `Core/Contracts/IWindowStyleService.cs`,P/Invoke 声明置于 `Core/Native/**` |
| G2 | 桌面链接清单(`shortcutIds`)只读不可写:`IDesktopService` 无 Set / Add | 6.2 编辑链接、6.2 拖拽、4.5 加入清单 | `IDesktopLinkEditor` | **D 轨**,实现置于 `Core/Desktops/**` |
| G3 | 链接库条目治理缺口:重命名、通用项标记与查询、新建快捷方式、轻量对账;且 `LibraryItem` 无「是否通用」字段 | 6.3 行操作与工具栏、7.2.5 | `ILibraryItemEditor` | **C 轨**,实现置于 `Core/Sync/**`;`LibraryItem` 增 `isCommon` 字段需 A 轨同步 3.2 schema |
| G4 | 仓库初始化(建 `links` / `files` / `.smartsd` 与初始 JSON)无契约;`IJsonStore` 属 `Core/Storage`,不是对外契约面 | 4.2 | `IRepositoryInitializer` | **A 轨或 D 轨**(需能写三份 JSON) |
| G5 | `AppSettings` 缺字段:ADR-013 已定的 `theme` / `uiLanguage` / `startupDelaySeconds` **尚未落到模型**(已排入 9.1 的 A2 追加波次);另有 6.4 的「启动时自动切换到上次桌面」、5.2 的「悬浮球按显示器百分比记录位置」同样无字段 | 6.4、5.2、ADR-013 | 设置页对应项只展示并说明原因,不做假开关;主题仅本次运行内生效 | **A / A2 轨**,按 ADR-013 补齐并追加两项 |
| G6 | 公共桌面「放回」动作无授权 op:`ElevationOperationKinds` 只有 `moveToLibrary`(ADR-15 追加了 `moveToFile` 与 `targetDirectory`,仍不含放回),7.5 明确新增取值必须走 ADR | 4.5 回退、6.3 设为通用 | 步骤 4 回退只给说明,不自动放回 | **B 轨**,新增 op(如 `restoreToPublicDesktop`)需单独 ADR |
| G7 | 清理旧桌面文件夹残留快捷方式只有统计、没有删除入口 | 6.4 桌面仓库组 | 设置页按钮只提示,不删文件 | **C / D 轨** |
| G8 | 公共桌面里的**普通文件**迁移需要提权,7.5 当时只登记了 `moveToLibrary`(面向 .lnk)。**决策部分已由 ADR-15 关闭**(新增 `moveToFile` op + 可选 `targetDirectory`,目标白名单取自本地状态指针 ADR-14 的仓库根,只允许落在 `<root>\files` 或 `<root>\links` 下) | 4.3 / 7.6 / 7.5 | 步骤 2 对需提权项只列出、不移动(等契约面补齐) | **B + D 轨**,ADR-15 已定语义,剩「迁移契约是否暴露目标目录」与实现归属待确认 |

## 决策(建议)

1. 上述 G1 ~ G4 建议以**新增契约接口**的方式补齐,签名沿用 E 轨端口(见 `src/SmartDesktop.App/Ports/*.cs`),由对应轨道实现;冻结后 App 侧端口可整体删除,`AppServicesLoader` 改为直接从组合根取。
2. G5 由 A / A2 轨按 ADR-013 补齐 `AppSettings`,并追加 `restoreLastDesktopOnStartup` 与悬浮球位置字段(建议记录 `monitorId` + 百分比,见 5.2 / T-03)。
3. G6 涉及提权子进程能做什么,必须单独走 ADR(7.5),不与本 ADR 合并;G8 的语义已由 ADR-15 决定,只需确认契约面与实现归属。
4. **在契约补齐前**,E 轨端口 + 测试假实现是唯一合法装配路径;假实现不得进入 Core(9.1)。
5. 组合根(`Core/Composition/**`,ADR-11)就绪后,`AppServicesLoader` 按接口类型反射装配;E 轨不引用任何实现类(8.4)。

## 组合根须满足的加载器契约(A2 波次已引用)

9.1 的 A2 波次要求「组合根须按 E 轨加载器契约以公开成员暴露 11 个契约接口」。`AppServicesLoader` 的具体约定如下,实现方按此即可被自动装配:

| 项 | 约定 |
| --- | --- |
| 类型全名 | `SmartDesktop.Core.Composition.CoreServiceProvider`,所在程序集 `SmartDesktop.Core` |
| 暴露方式 | **public 属性 / public 字段 / public 无参方法**,返回类型为 8.4 的契约接口之一(11 个接口各一个成员即可,允许多个同类型成员,取第一个可解析的) |
| 解析方式 | 反射按**接口类型**匹配,遍历 `GetProperties()` → `GetFields()` → `GetMethods()`(仅无参且非 void),不依赖成员名、不引用实现类 |
| 缺项行为 | 任一契约接口解析失败即抛 `AppServicesUnavailableException`(面向用户文案),不静默降级 |
| 覆盖入口 | 命令行 `--services <程序集路径或名称>` 优先于默认组合根,供测试假实现注入(9.2 Mock 先行) |

## E 轨对既有契约的两处实现假设(需实现方确认)

| 假设 | 影响 | 依据 |
| --- | --- | --- |
| `IFileMigrationService.Execute` 按**每项的 `PlannedTargetPath`** 落盘,而不是统一落到 `TargetDirectory` | 向导步骤 2 的「回退到上一步」靠构造反向计划实现(4.7) | 4.3 / 7.6 |
| `IDesktopService.SwitchTo` 成功后由实现方更新 `settings.currentDesktopId` 与 `desktops.json`(5.3 第 5 步) | 桌面页刷新后「当前桌面」指示条依赖它 | 5.3 |

## 备选方案与理由

- **E 轨直接在 App 层写 P/Invoke / 文件 IO**:违反 8.4 / 8.5 / 8.8,且把系统级操作塞进 UI 层,后续换壳即失效。
- **E 轨直接改 `Core/Contracts` / `Core/Models`**:违反 9.1 文件所有权与 9.2「接口变更走提出 → 通知 → 冻结新版本」。
- **在 App 层私存设置(不落盘)**:违反 3.5「每次变更后立即落盘」,重启即丢。

## 影响

- 依赖方向保持单向,无循环依赖;App 只依赖 Contracts + 端口。
- 本 ADR **不修改任何已冻结接口签名**,无需重新冻结 Contracts;G1 ~ G4 若被采纳,按 9.2 走「提出 → 通知 → 冻结新版本」。
- 契约补齐后,E 轨需要一次收口提交:删除 `App/Ports/**` 中被替代的端口、改 `AppServicesLoader` 的装配来源。

## 验收方裁决(2026-12-18 补记)

> 本节为验收方受理本 ADR 后的逐条落点。**正文的「决策(建议)」一节经本节转为「决策」**,正文其余内容保留原稿不改写。

| 缺口 | 裁决 | 落点 |
| --- | --- | --- |
| G1 | 契约签名按 E 轨端口**原样冻结**:`bool TryApplyFloatingBallStyles(nint windowHandle, out string? error)`;契约文件归 A2 轨,实现归 B 轨,P/Invoke 声明置于 `Core/Native/**` | ADR-18 §1 |
| G2 | `IDesktopService` 增 `SetShortcutIds` / `AddShortcuts`;**订正**:台账原写的 `AddShortcut`(单数)以 E 轨端口的 `AddShortcuts`(复数)为准 | ADR-18 §3 |
| G3 | `ILibraryItemEditor` 五方法按 E 轨端口原样冻结;`LibraryItem` 增 `isCommon`;实现归 C 轨 | ADR-18 §2 / §4 |
| G4 | `IRepositoryInitializer` 按 E 轨端口原样冻结;实现归 A2 轨(`Core/Storage/**`) | ADR-18 §5 |
| G5 | `AppSettings` 补 6 个字段(ADR-13 三项 + ADR-14 一项 + 6.4 一项 + 5.2 一项) | ADR-18 §6 |
| G6 | 新增 op `restoreToPublicDesktop`,**单独走 ADR**(7.5);已出 ADR-019,B 轨可实现 | ADR-19 |
| G7 | **不新增接口**:清理旧桌面残留快捷方式复用 `IFileMigrationService` 的逐项 `PlannedTargetPath`,由 C / D 轨在既有能力上补入口 | 无需新 ADR |
| G8 | 语义已由 ADR-15 决定;契约面暴露可选 `targetDirectory`(Models 扩展,非契约面) | ADR-15 / ADR-18 §8 |

裁决后仍未做的两件事:

1. **A2 轨产出真实契约文件**:本 ADR 与 ADR-018 只冻结签名,`Core/Contracts/**` 的四个文件由 A2 轨按 ADR-018 产出,产出即冻结为 Contracts v2(9.2 第三步完成)。
2. **E 轨收口**:组合根就绪后删除 `App/Ports/**` 中被替代的端口,`AppServicesLoader` 改为从组合根反射装配。

> 补记说明:本文件此前出现「文末『验收方裁决』」与实际内容不一致的缺陷(文件头引用了不存在的章节)。本次以本节补齐。
