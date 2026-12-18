# ADR-017:E 轨开工暴露的契约缺口与临时端口方案(验收方已裁决)

| 项 | 内容 |
| --- | --- |
| 状态 | **已接受**(验收方裁决于 2026-12-18) |
| 日期 | 2026-12-18 |
| 提出方 | E 轨(UI) |
| 相关章节 | DESIGN.md 2.2、4.2、4.3、4.5、5.2、6.2、6.3、6.4、7.2.5、7.5、8.4、8.5、8.8、9.1、9.2、9.6 |
| 编号说明 | 起草时编号 ADR-014,与台账 ADR-14 / ADR-15 冲突,先改号 ADR-016;因验收方同日已提交并合入 main 的 **ADR-016(原生互操作层收敛)** 再次撞号,现由验收方统一裁决为 **ADR-017**。内容与 E 轨原稿一致,仅补入裁决章节 |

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
| G1 | 悬浮球追加 `WS_EX_NOACTIVATE \| WS_EX_TOOLWINDOW` 无契约;8.5 要求 P/Invoke 集中在 `Core/Native/`,8.8 禁止 App 层裸 P/Invoke | 2.2 / 8.6 | `IWindowStyleService` | **B 轨**,新增 `Core/Contracts/IWindowStyleService.cs` |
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

---

## 验收方裁决(2026-12-18)

本 ADR 由 E 轨起草,由验收方裁决并登记台账。**结论:缺口清单全部受理,契约面从 v1 冻结到 v2。**

### 逐条决定

| # | 缺口 | 裁决 | 归属 |
| --- | --- | --- | --- |
| G1 | 悬浮球窗口样式无契约 | **新增契约** `IWindowStyleService`,实现放 `Core/Shell/` | B 轨 |
| G2 | 桌面链接清单只读 | **不新增接口**,改为**扩充** `IDesktopService` 增加清单写入成员 | D 轨 |
| G3 | 链接库条目治理 + 缺"通用"字段 | **新增契约** `ILibraryItemEditor`;`LibraryItem` 增 `isCommon` 字段并同步 3.2 schema | C 轨 / A2 轨(字段) |
| G4 | 仓库初始化无契约 | **新增契约** `IRepositoryInitializer` | A2 轨 |
| G5 | AppSettings 字段 | 按 ADR-13 补齐三项,**追加** `restoreLastDesktopOnStartup`、悬浮球位置(`monitorId` + 百分比偏移)两项 | A2 轨 |
| G6 | 公共桌面"放回"无授权 op | **批准新增 op** `restoreToPublicDesktop`,与 `moveToLibrary` / `moveToFile` 并列;子进程仍受 ADR-15 源侧白名单约束 | B 轨 |
| G7 | 旧桌面残留只有统计没有删除入口 | **不新增接口**:清理即"把旧桌面 .lnk 迁进 links(移动)",复用 `IFileMigrationService` 的逐项 `PlannedTargetPath` 语义,普通文件不动 | C / D 轨 |
| G8 | 公共桌面普通文件迁移需提权 | 语义已由 ADR-15 关闭;契约面复用 `IFileMigrationService`,提权部分走 `IElevationService` | B + D 轨 |

### 契约面 v2 新增/变更签名草案(由 A2 轨落地为真实文件)

```csharp
// B 轨实现:窗口样式(解决 G1;Core 不得引用 WPF,因此只暴露 Win32 语义)
public interface IWindowStyleService
{
    void ApplyNoActivateToolWindow(IntPtr windowHandle);
}

// D 轨实现:桌面清单写入(解决 G2;扩充已冻结的 IDesktopService)
public interface IDesktopService
{
    // …v1 既有 5 个成员不变…
    void SetShortcutIds(string desktopId, IEnumerable<string> shortcutIds);
    void AddShortcut(string desktopId, string shortcutId);
}

// C 轨实现:链接库条目治理(解决 G3)
public interface ILibraryItemEditor
{
    LibraryItem Rename(string id, string displayName);
    LibraryItem SetCommon(string id, bool isCommon);
    LibraryItem CreateShortcut(string targetPath, string displayName);
    IReadOnlyList<LibraryItem> Reconcile();
}

// A2 轨实现:仓库初始化(解决 G4)
public interface IRepositoryInitializer
{
    RepositoryInitResult Initialize(string rootPath, CancellationToken ct);
}
```

### E 轨两处实现假设:确认

1. `IFileMigrationService.Execute` 按**每项的 `PlannedTargetPath`** 落盘,而不是统一落到 `TargetDirectory` —— **确认**,并写入 D 轨验收要求。
2. `IDesktopService.SwitchTo` 成功后由实现方更新 `settings.currentDesktopId` 与 `desktops.json`(5.3 第 5 步)—— **确认**,并写入 D 轨验收要求。

### 冻结与收口

- Contracts **v2** 于本裁决起冻结;v1 的 11 个接口签名**保持不变**(只增不减不改),新增内容一律走新增接口或新增成员。
- A2 轨按上述签名草案产出 `Core/Contracts/` 下的真实文件(9.1 归属),并同步 3.2 / 3.4 schema。
- 契约补齐后,E 轨做一次收口提交:删除 `App/Ports/**` 中被替代的端口,改由 `AppServicesLoader` 从组合根反射装配(组合根加载契约见本 ADR 前一节)。
- 组合根加载契约(类型全名、public 成员暴露方式、按接口类型匹配、缺项即报错、`--services` 覆盖入口)**确认有效**,A2 轨必须满足。

### 影响

- 依赖方向仍单向,无循环依赖;App 只依赖 Contracts + 组合根。
- 本裁决**不修改** v1 的任何既有签名;新增接口与新增成员按 9.2 走"提出 → 通知 → 冻结新版本",本次即完成该流程。


## 备选方案与理由

- **E 轨直接在 App 层写 P/Invoke / 文件 IO**:违反 8.4 / 8.5 / 8.8,且把系统级操作塞进 UI 层,后续换壳即失效。
- **E 轨直接改 `Core/Contracts` / `Core/Models`**:违反 9.1 文件所有权与 9.2「接口变更走提出 → 通知 → 冻结新版本」。
- **在 App 层私存设置(不落盘)**:违反 3.5「每次变更后立即落盘」,重启即丢。

## 影响

- 依赖方向保持单向,无循环依赖;App 只依赖 Contracts + 端口。
- 本 ADR **不修改任何已冻结接口签名**,无需重新冻结 Contracts;G1 ~ G4 若被采纳,按 9.2 走「提出 → 通知 → 冻结新版本」。
- 契约补齐后,E 轨需要一次收口提交:删除 `App/Ports/**` 中被替代的端口、改 `AppServicesLoader` 的装配来源。
