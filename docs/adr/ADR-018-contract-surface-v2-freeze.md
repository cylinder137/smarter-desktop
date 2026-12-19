# ADR-018:契约面 v2 冻结(G1 ~ G5 逐条定稿)

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-18 |
| 提出方 | 验收方(DOC 轨) |
| 前置 | ADR-017(受理 E 轨暴露的 8 处契约缺口) |
| 相关章节 | DESIGN.md 3.2、3.4、4.2、5.2、6.2、6.3、6.4、8.4、9.1、9.2、9.5 |

---

## 背景

ADR-017 受理了 E 轨暴露的 8 处缺口,但那份 ADR 只完成「受理」,**没有完成 9.2 的第三步「冻结新版本」**:它的「决策(建议)」一节措辞仍是建议,「影响」一节写的是"G1 ~ G4 若被采纳,按 9.2 走「提出 → 通知 → 冻结新版本」"。

结果是契约面仍然缺一份权威的逐条定稿:

- B 轨无法落地 `IWindowStyleService` 实现(不知道最终签名以哪份为准);
- A2 轨无法产出真实契约文件(9.1 的 A2 波次明确要求产出契约面 v2 文件);
- E 轨无法在收口提交里安全删除 `App/Ports/**` 端口(怕与冻结签名不一致)。

本 ADR 即 9.2 的第三步:把 ADR-017 的 G1 ~ G5 落成**可直接照抄的签名**,并给出归属与依赖顺序。

## 冻结原则

1. **v1 的 11 个接口签名一字不改**(只增不减不改),兑现 ADR-017 的承诺。
2. 新增接口的签名**沿用 E 轨端口原样**(E 轨按 8.4 只定义了接口,没有夹带实现);仅在与 ADR-017 台账措辞不一致处做一处订正(见 §3)。
3. **契约文件**归 A2 轨(Contracts 目录所有权),**实现**归各能力轨;App 层只依赖 Contracts(8.4)。
4. 新增成员只描述业务语义,不规定 IO、注册表、进程细节。
5. 本 ADR 冻结的是**签名**;实现类名与文件内部分工由实现轨自定,但不得改签名。

## §1 G1 新增 `IWindowStyleService`(B 轨实现)

契约文件:`src/SmartDesktop.Core/Contracts/IWindowStyleService.cs`(A2 产出);实现:`Core/Shell/WindowStyleService.cs`(B 轨),P/Invoke 声明置于 `Core/Native/**`(ADR-16)。

```csharp
namespace SmartDesktop.Core.Contracts;

public interface IWindowStyleService
{
    bool TryApplyFloatingBallStyles(nint windowHandle, out string? error);
}
```

- 依据:2.2(悬浮球不抢焦点、不进 Alt-Tab)、8.5(P/Invoke 集中)、8.8(禁止 App 层裸 P/Invoke)。
- E 轨端口原签名即上式,**按此冻结**,B 轨不得改写。
- 失败时 `error` 给面向用户的中文文案,成功为 `null`。

## §2 G3 新增 `ILibraryItemEditor`(C 轨实现)

契约文件:`src/SmartDesktop.Core/Contracts/ILibraryItemEditor.cs`(A2 产出);实现:`Core/Sync/LibraryItemEditor.cs`(C 轨)。

```csharp
namespace SmartDesktop.Core.Contracts;

public interface ILibraryItemEditor
{
    void Rename(string itemId, string newDisplayName);
    IReadOnlySet<string> GetCommonItemIds();
    bool TrySetCommon(string itemId, bool isCommon, out string? error);
    bool TryCreateShortcut(string targetPath, string displayName, out string? error);
    LibraryReconcileReport Reconcile();
}
```

- 依据:6.3 行操作(重命名 / 设为通用)、6.3 工具栏【新建快捷方式】、7.2.5 轻量对账。
- `TrySetCommon(itemId, true)` 的实现走 ADR-019 的 `restoreToPublicDesktop` 提权通道;`false` 只改标记不动文件。
- `LibraryReconcileReport` 为新增模型,字段见 §7。

## §3 G2 `IDesktopService` 增加清单写入成员(D 轨实现)

在 v1 的 `IDesktopService` 末尾追加两个成员(其余成员一字不改):

```csharp
    void SetShortcutIds(string desktopId, IReadOnlyCollection<string> shortcutIds);
    void AddShortcuts(string desktopId, IReadOnlyCollection<string> shortcutIds);
```

- **订正说明**:ADR-017 台账与 DESIGN 8.4 原写 `AddShortcut`(单数),E 轨端口实为 `AddShortcuts`(复数、批量)。本 ADR **以 E 轨端口为准**,冻结为 `AddShortcuts`。
- 依据:6.2 编辑链接、6.2 拖拽、4.5 加入清单。
- 实现归 D 轨(`Core/Desktops/**`),与 ADR-10 一致。

## §4 G3b `LibraryItem` 增 `isCommon`

- 模型:`Core/Models/LibraryItem.cs` 追加 `[JsonPropertyName("isCommon")] public bool IsCommon { get; init; }`。
- 默认 `false`;旧数据缺该字段时按 `false` 读取,**不得报错**。
- 语义:通用 = 仍留在公共桌面、所有桌面都能看到(ADR-03、6.3 的「设为通用」与筛选「通用」)。
- 3.2 的 schema 示例与字段语义表已在本批文档修订中同步。

## §5 G4 新增 `IRepositoryInitializer`(A2 轨实现)

契约文件:`src/SmartDesktop.Core/Contracts/IRepositoryInitializer.cs`(A2 产出);实现:`Core/Storage/RepositoryInitializer.cs`(A2 轨)。

```csharp
namespace SmartDesktop.Core.Contracts;

public interface IRepositoryInitializer
{
    bool TryInitialize(string rootPath, out string? error);
}
```

- 依据:4.2「通过后创建 `links`、`files`、`.smartsd` 及初始 JSON 文件」。
- 失败时**不留半成品目录结构**;`error` 给面向用户的中文文案。

## §6 G5 `AppSettings` 字段补齐(A2 轨实现)

| 字段 | 类型 | 默认值 | 依据 |
| --- | --- | --- | --- |
| `theme` | 枚举 `System` / `Light` / `Dark` | `System` | ADR-13、6.4 外观组 |
| `uiLanguage` | 字符串 | `"zh-CN"` | ADR-13、6.4 外观组 |
| `startupDelaySeconds` | 整数 | `0` | ADR-13、6.4 悬浮球组(开机后悬浮球延迟出现的秒数) |
| `systemDefaultDesktopPath` | 字符串(可空) | `null` | ADR-14 |
| `restoreLastDesktopOnStartup` | 布尔 | `false` | 6.4 通用组「启动时自动切换到上次桌面」 |
| `floatingBall.placement` | `FloatingBallPlacement?` | `null` | 5.2 多显示器相对偏移 |

- `floatingBall.placement` 为**新增模型**,字段:`monitorId`(字符串)、`xPercent` / `yPercent`(0 ~ 1 的相对偏移);为 `null` 时使用默认停靠位置。
- `theme` 用**枚举**(不是裸字符串),序列化时写 `"System"` / `"Light"` / `"Dark"`。
- 3.4 的 schema 示例已在本批文档修订中同步。

## §7 新增模型清单

| 模型 | 字段 | 归属 |
| --- | --- | --- |
| `FloatingBallPlacement` | `monitorId`、`xPercent`、`yPercent` | A2 建类型 |
| `LibraryReconcileReport` | `missingItemIds`(JSON 有、links 无)、`orphanFileNames`(links 有、JSON 无)、`checkedCount` | A2 建类型,C 轨填行为 |

- 两个模型都放在 `Core/Models/**`(Models 归 A 轨)。
- 7.2.5 轻量对账只**标记不删除**,因此报告里不提供删除动作。

## §8 归属与解锁关系

| 契约面变更 | 契约文件 | 实现 | 解锁了谁 |
| --- | --- | --- | --- |
| `IWindowStyleService` | A2 | B 轨(`Core/Shell/**`) | B 轨 4 项待办之一 |
| `ILibraryItemEditor` | A2 | C 轨(`Core/Sync/**`) | C 轨链接库行操作 |
| `IRepositoryInitializer` | A2 | A2 轨(`Core/Storage/**`) | 初始化向导第 1 步 |
| `IDesktopService` 增 2 成员 | A2 | D 轨(`Core/Desktops/**`) | D 轨桌面清单写入 |
| `LibraryItem.isCommon` | A2 | A2 轨 | C 轨通用项标记 |
| `AppSettings` 补 6 字段 | A2 | A2 轨 | B 轨健康检查(ADR-14)、E 轨设置页 |
| `ElevationOperation.targetDirectory` + `moveToFile` | A2(Models,非契约面) | B 轨实现 | B 轨目标白名单(ADR-15) |
| `restoreToPublicDesktop` op | A2(Models,非契约面) | B 轨实现 | B 轨 6.3「设为通用」(ADR-19) |

## 影响

- v1 的 11 个接口签名不变,本次是**新增**,不构成对已冻结接口的修改。
- E 轨在组合根就绪后可收口:删除 `App/Ports/**` 中被替代的端口,`AppServicesLoader` 改为从组合根反射取实现。
- A2 轨产出契约文件后,本 ADR 的签名即 **Contracts v2**;此后任何改动重新走 9.2 三步。

## 补充(2026-12-19):契约面 v3 的增补

本 ADR 冻结的是**契约面 v2**。后续由 ADR-022 ~ ADR-027 增补为 **契约面 v3**,仍遵守「只增不改」原则:v1 / v2 的既有签名全部保持不变,本批只新增 4 个契约成员 / 接口与相关模型。

- `IKnownFolderService.GetAllUserDesktopPaths()`(ADR-022)
- `IIconService`(ADR-024)
- `IBackupManifestStore`(ADR-026)
- `IBackupGate`(ADR-027)

**最终签名以 ADR-022 ~ ADR-027 为准**;各实现的归属与接线方式见 DESIGN 8.4「契约面 v3」段。
