# A2 轨任务书:契约面 v2 落地 + A2 追加波次

| 项 | 内容 |
| --- | --- |
| 基线 | `main`(由验收方在派发时指定具体 commit) |
| 依据 | DESIGN.md 9.1「A2 追加波次」行;ADR-011、ADR-013、ADR-014、ADR-015、ADR-017、ADR-018、ADR-019 |
| 写入边界 | `src/SmartDesktop.Core/Contracts/**`、`src/SmartDesktop.Core/Models/**`、`src/SmartDesktop.Core/Storage/**`、`src/SmartDesktop.Core/Composition/**`、`tests/SmartDesktop.Core.Tests/Storage/**`、`tests/SmartDesktop.Core.Tests/Models/**` |

## 为什么是现在

A2 是当前关键路径:它同时卡住 B 轨 4 项、C 轨 1 项、D 轨 1 项、E 轨收口。ADR-018 已把契约面 v2 的签名冻结(9.2 第三步完成),A2 不再需要等待任何裁决,可以立刻开工。

## 必交付清单

### 1. 契约面 v2 文件(逐字符合 ADR-018)

| 文件 | 内容 |
| --- | --- |
| `src/SmartDesktop.Core/Contracts/IWindowStyleService.cs` | ADR-018 §1 |
| `src/SmartDesktop.Core/Contracts/ILibraryItemEditor.cs` | ADR-018 §2 |
| `src/SmartDesktop.Core/Contracts/IRepositoryInitializer.cs` | ADR-018 §5 |
| `src/SmartDesktop.Core/Contracts/IDesktopService.cs` | 末尾追加 `SetShortcutIds` / `AddShortcuts`(ADR-018 §3),其余成员一字不改 |

### 2. 模型

| 改动 | 依据 |
| --- | --- |
| `LibraryItem` 增 `isCommon` | ADR-018 §4 |
| `AppSettings` 增 6 个字段(theme / uiLanguage / startupDelaySeconds / systemDefaultDesktopPath / restoreLastDesktopOnStartup / floatingBall.placement) | ADR-018 §6、ADR-013、ADR-014 |
| 新增 `FloatingBallPlacement` | ADR-018 §7 |
| 新增 `LibraryReconcileReport` | ADR-018 §7 |
| `ElevationOperation` 增可选 `targetDirectory`;`ElevationOperationKinds` 增 `MoveToFile` 与 `RestoreToPublicDesktop` | ADR-015、ADR-019 |

### 3. 存储

| 交付 | 说明 |
| --- | --- |
| `Core/Storage/LocalStateStore.cs` | 写 / 读 `%LOCALAPPDATA%\SmartDesktop\state.json`,镜像 rootPath / originalDesktopPath / systemDefaultDesktopPath / fallbackToOriginalDesktop / currentDesktopId(ADR-014) |
| `Core/Storage/RepositoryInitializer.cs` | 实现 `IRepositoryInitializer`:建 `links` / `files` / `.smartsd` 与三份初始 JSON,失败不留半成品(ADR-018 §5) |
| `JsonStore` 防降级覆盖开关 | 磁盘上的 schemaVersion 高于程序支持版本时拒绝写入,不得用旧代码覆盖新数据 |

### 4. 组合根

`Core/Composition/CoreServiceProvider.cs`(ADR-011),必须满足 ADR-017 记录的「组合根须满足的加载器契约」:类型全名 `SmartDesktop.Core.Composition.CoreServiceProvider`、以公开成员暴露契约接口、缺项抛 `AppServicesUnavailableException`、不依赖成员名。

### 5. 测试

- 归 `tests/SmartDesktop.Core.Tests/Storage/` 与 `tests/SmartDesktop.Core.Tests/Models/`(9.5)。
- 覆盖:新字段往返序列化与默认值;本地指针读写 + 仓库盘不可读时的降级;仓库初始化的成功与「失败不留半成品」;组合根可被 E 轨加载器反射装配。

## 约束

1. **先读 ADR-018 / ADR-019**,签名逐字照抄;要改先走 ADR,不要「顺手调整」。
2. **不要碰** `Core/Shell/**`、`Core/Shortcuts/**`、`Core/Sync/**`、`Core/Migration/**`、`Core/Desktops/**`、`App/**` —— 这些是 B / C / D / E 轨的写入边界(9.1)。
3. **不要 push** origin;提交到 `feature/A2-contract-v2`,合入 main 由验收方推进。
4. 每条改动在 DEVLOG.md 追加记录(改了什么 + 文件路径 + 行号 + 回滚方式)。
5. 提交前 `dotnet build` 0 错 0 警告、`dotnet test` 全绿。
6. 共享目录 HEAD 停在 `feature/C-sync`,**不要在共享目录切分支或 reset**;用独立 worktree(9.6)。
7. `LibraryItem` 是 `sealed record` 且属性为 `init`,新增字段同样用 `init` + `JsonPropertyName`,与既有风格一致。
