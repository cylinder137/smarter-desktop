# ADR-010:IDesktopService 实现归属

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-18 |
| 相关章节 | DESIGN.md 0.3 决策台账、8.4 接口契约、9.1 轨道划分、12 章待定项 |

---

## 背景

DESIGN.md 8.4 冻结了 11 个接口,但 9.1 轨道表只覆盖了其中 9 个:`IKnownFolderService` / `IShellRefreshService` / `IStartupService` / `IElevationService` / `IHealthService`(B 轨)、`IShortcutParser` / `IShortcutScanner` / `ILibraryService`(C 轨)、`IFileMigrationService`(D 轨)、`ISettingsStore`(A 轨)。**`IDesktopService` 在全文只出现在 8.4 的接口清单中,没有任何轨道负责实现**。

后果:D 轨负责"删除桌面备份与归档"(5.6)、E 轨负责桌面页与悬浮球下拉,二者都依赖 `IDesktopService`;归属不清会导致重复实现或互相等待。

## 决策

`IDesktopService` 由 **D 轨**实现,代码置于新目录 `src/SmartDesktop.Core/Desktops/**`(授权给 D 轨写入),实现类名建议 `DesktopService`。

实现内部编排关系:

| 成员 | 依赖 | 依据 |
| --- | --- | --- |
| `GetDesktops` | IJsonStore(读 desktops.json) | 3.3 |
| `Create` | IJsonStore + C 轨同步引擎 | 4.6、6.2、ADR-12 |
| `Rename` | IJsonStore | 3.1(显示名与目录名解耦) |
| `Delete` | C 轨 ILibraryService(备份 .lnk)+ D 轨迁移能力(归档)+ IJsonStore | 5.6 |
| `SwitchTo` | B 轨 IKnownFolderService + IShellRefreshService + C 轨同步引擎 | 5.3、5.4 |

## 备选方案与理由

- **C 轨承接**:C 已实现 ILibraryService,看似就近。但删除归档(5.6)的文件搬运语义本就属 D,放 C 会造成 D 与 C 双向依赖。
- **E 轨承接**:违反"App 不得引用 Core 实现类",且把系统级操作放进 UI 层。
- **新建 G 轨**:当前规模下增加轨道会放大协作成本;若 Wave 2 结束时 D 轨负载明显超载,可再拆分。

## 影响

- 依赖方向保持单向,无循环依赖。
- 本 ADR 不修改任何已冻结的接口签名,无需重新冻结 Contracts。
