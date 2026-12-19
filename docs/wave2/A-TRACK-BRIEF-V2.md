# A 轨任务书(契约与模型)第 2 版 —— 补记归档

| 项 | 内容 |
| --- | --- |
| 状态 | **已执行完毕**(补记归档,用于追溯) |
| 归档日期 | 2026-12-19 |
| 执行分支 | `feature/A-contract-model` |
| 执行提交 | `7d15a73` |
| 依据 | ADR-022 ~ ADR-027(本批裁决入库) |
| 写入边界 | `src/SmartDesktop.Core/Contracts/**`、`Models/**`、`Composition/**`、`tests/SmartDesktop.Core.Tests/Models/**`、`/Storage/**` |

> **补记说明**:本任务书在 2026-12-19 以会话消息形式下发(未入库),执行完成后由 DOC 轨(验收方)补记归档到 `docs/wave2/`,内容以 ADR-022 ~ ADR-027 的裁决结果为准。**执行时依据的是未裁决草案的「推荐决策」;裁决后草案与正式 ADR 的差异以 `docs/adr/` 中的正式文件为准。**

## 必交付(已交付)

| # | 交付物 | 落点 | ADR |
| --- | --- | --- | --- |
| 1 | `IKnownFolderService.GetAllUserDesktopPaths()` + `UserDesktopPath` 五字段模型 | Contracts / Models | ADR-022 |
| 2 | `IIconService` | Contracts | ADR-024 |
| 3 | `IBackupManifestStore` | Contracts | ADR-026 |
| 4 | `IBackupGate` | Contracts | ADR-027 |
| 5 | `DesktopKind.External` + `DesktopDefinition.Owner` | Models | ADR-023 |
| 6 | `BackupManifest` / `BackupManifestEntry` / `BackupManifestValidation` | Models | ADR-026 |
| 7 | 提权 op 3 常量 + `ElevationOperation` 三新字段(`owner` / `backupEntrySha256` / `backupSourcePath`) | Models | ADR-025 / ADR-026 |
| 8 | `AppSettings.crossUserConsentShown` / `autoMaintainOnStartup` | Models | ADR-022 / ADR-027 |
| 9 | `ILibraryService` 注释补「维护前需过备份闸门」(**不改成员**) | Contracts | ADR-027 |
| 10 | 组合根新增 3 个成员与工厂 | Composition | ADR-024 / ADR-026 / ADR-027 |

## 验收标准(实际达成)

1. 契约签名逐字符合 ADR-022 ~ ADR-027(`ContractSignatureTests` 用反射核对方法名、参数类型、参数名、返回类型)。
2. `dotnet build` 0 错 0 警告;`dotnet test` Core 314 / App 78 全绿(基线 Core 299 / App 78,本轮 +15 例)。
3. 写入边界核对:`git status` 只含 A 轨目录,未触碰 B / C / D / E 轨任何文件。
4. 组合根在 B / C 轨实现交付前按 ADR-017 的「缺项」抛 `AppServicesUnavailableException`(**可捕获**,调用方降级为禁止删除,绝不导致进程退出),并有测试锁定。

## 验收方对任务书点名问题的裁决

1. **新契约的实现归属**:选 **(a) 由 B / C 轨交付实现后自己把工厂接上**(沿用既有做法:C 轨「ILibraryItemEditor 交付」、D 轨「组合根接入桌面与迁移服务」都改过同一文件)。不再开 A2 波次 —— 契约与实现耦合在同一条轨会破坏 9.1 的所有权边界。
2. **`GetAllUserDesktopPaths()` 的默认接口实现占位**:**批准**。刻意做成响亮失败(`NotSupportedException`),避免「枚举到空列表」被误读成「本机没有别的用户」,同时不打断 B/C/D/E 轨已有的 6 个实现者与测试假件。B 轨在 `KnownFolderService` 上覆盖为真实实现后,默认实现不再被触发。
3. **命名统一**:草案 ADR-025 决策 4 的 `backupEntryId` **不采纳**,统一为 `backupEntrySha256` + `backupSourcePath`(见 ADR-025 决策 4 / ADR-026 决策 8)。
