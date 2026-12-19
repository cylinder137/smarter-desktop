# C 轨任务书(第 3 版):备份清单存储 + 备份闸门 + 同步器删除兜底

| 项 | 内容 |
| --- | --- |
| 基线 | `main` = `1dceee1`(含 ADR-022 ~ ADR-027 裁决与契约面 v3) |
| 依据 | ADR-026(备份清单与判据)、ADR-027(备份闸门与巡检提示) |
| 写入边界 | `src/SmartDesktop.Core/Sync/**`、`Core/Shortcuts/**`、`tests/SmartDesktop.Core.Tests/Sync/`(`/Shortcuts/`)、以及 `Core/Composition/CoreServiceProvider.cs` 中**属于 C 轨的成员与工厂** |

> 本任务书由验收方(DOC 轨)依据已入库的 ADR-026 / ADR-027 撰写,派发前请以仓库 `docs/adr/` 中的正式 ADR 为准。

## 必交付

### 1. `IBackupManifestStore` 实现(ADR-026)

- 清单文件固定为 `<root>\.smartsd\backup-manifest.json`,用 `IJsonStore` **原子写**(与 `links.json` 同机制)。
- 成员语义(签名已冻结):
  - `BackupManifest? TryRead()` —— 文件不存在时返回 `null`(= 尚未备份),**不抛异常**;
  - `BackupManifestValidation Validate()` —— 可解析 + 每个条目的 `links` 副本存在且哈希匹配;失败项给出面向用户的中文原因;
  - `void Write(BackupManifest manifest)` —— 原子写;
  - `bool TryGetCoveredEntry(string sourcePath, out BackupManifestEntry? entry)` —— 判断某源路径是否已被备份覆盖且副本完好。
- 条目字段**以 DESIGN.md 3.2.1 为准**(不是以任何轨道的代码为准):`sourcePath` / `linkFileName` / `size` / `writtenAt` / `sha256`,其中 `size` / `writtenAt` / `sha256` 是**副本**的指纹。**不得**使用草案里的 `backupEntryId` —— id 证明不了副本未损坏,哈希才是证据。
- **备份本体就是链接库**:副本在 `<root>\links`,本契约只管索引与判据,**不新建备份目录、不复制备份文件**(ADR-026 决策 1)。

### 2. `IBackupGate` 实现(ADR-027)

- `bool CanMaintain(out string? reason)` —— 清单存在且校验通过才允许进入维护;
- `bool CanDelete(string sourcePath, out string? reason)` —— 该 `.lnk` 在清单中有条目且 `links` 副本存在且哈希匹配才允许删除。
- 两个成员**都不抛异常**,只返回 `false` + 中文原因,让调用方降级为「禁止删除」。

### 3. 同步器删除兜底(ADR-027 决策 2,双层保护的第二层)

- `DesktopLinkSynchronizer` 执行「清单外删除」前,**逐项**调用 `IBackupGate.CanDelete`;未覆盖的项**拒绝删除**,并在报告中列为「未备份,已跳过删除」。
- 清单缺失 / 校验失败 / 备份进行中 → **禁止一切删除**,只允许只读扫描与「补齐」类写入。
- 既有语义「清单内覆盖、清单外删除」保持不变,只是删除多了一道闸门。

### 4. 维护入口(ADR-027 决策 1)

- `ILibraryService.UpdateLibrary(scanRoots, ct)` 的调用侧扫描根需并入 `GetAllUserDesktopPaths()`(由 B 轨交付);C 轨负责在**同步侧**消费,不得自行枚举用户目录。
- `ILibraryService` 的**成员签名不得改动**(v1 ~ v3 已冻结);「维护前需过备份闸门」只体现在实现与注释上。

### 5. 巡检与删除提示语义(ADR-027 决策 3 / 4)

- 维护流程固定为 `扫描 → 同步 → 可达性巡检 → 提示`;
- **只有 `Broken` 才进入「是否删除」提示**;`NoTarget` 与 `UncheckedNetwork` **不得**提示删除(前者可能是解析失败,后者是网络盘未挂载,删了会误伤);
- 提示必须区分两种动作、**不得混用**:**「从链接库移除(可恢复)」**(默认)与**「彻底删除桌面上的快捷方式文件(需备份才允许)」**(显式二次确认);
- 彻底删除走 B 轨的 `deleteFromUserDesktop` 提权 op + 本轨的备份闸门。

### 6. 组合根接线

- 在 `Core/Composition/CoreServiceProvider.cs` 中接入 `IBackupManifestStore` 与 `IBackupGate` 成员与工厂(**只改 C 轨自己的成员与工厂**;B 轨同期也在改这个文件,按成员分块提交)。
- 这两个工厂**要仓库根**(读写 `<root>\.smartsd\backup-manifest.json`);仓库根未知时抛**可捕获**的 `AppServicesUnavailableException`,调用方降级为「禁止删除」,**绝不导致进程退出**。

### 7. 测试(归 `tests/SmartDesktop.Core.Tests/Sync/`,**不要新建目录**)

- 备份闸门:清单缺失 / 校验失败 / 条目未覆盖 → 拒绝删除;
- 同步器兜底:未覆盖项被跳过并计入报告,其余项照常删除;
- 四态判定:只有 `Broken` 进入删除提示,`NoTarget` / `UncheckedNetwork` 不提示;
- 清单读写往返、哈希不匹配即判定为备份损坏。

## 需要你确认的一项(ADR-026 影响项)

- 备份副本存放在 `<root>\links`,会让 `ILibraryItemEditor.Reconcile()` 的孤儿 / 缺失统计变大。**请确认:备份副本不得产生 `OrphanFileNames`**(即备份写入的副本要在 `links.json` 里有对应条目)。若实现上做不到,请提出来由验收方裁决,不要自行改对账语义。

## 约束

1. **先读 ADR-026 / ADR-027**,签名与语义逐字照抄;要改先走 ADR(9.2)。
2. 写入边界只限上表所列目录;**不要碰** `Core/Shell/**`、`Core/Native/**`、`Core/Migration/**`、`Core/Desktops/**`、`Core/Models/**`、`Core/Contracts/**`、`App/**`、`Core/Storage/**`。
3. 共享目录 `E:\personalProjects\smarter desktop project file` 的 HEAD 停在 `feature/C-sync` 且有他人在途改动:**禁止**在那里切分支 / reset / `restore --worktree` / `checkout --`。用独立 worktree:`git worktree add -b feature/C-backup-gate <独立目录> main`。
4. 提交带路径限定:**禁止** `git add -A` / `git add .` / 不带路径的 `git commit`;提交前查 `git diff --cached --name-status`。
5. **不要 push origin**;合入 main 由验收方推进。
6. 每次改动在 `DEVLOG.md` 追加记录(改了什么 + 文件路径 + 行号 + 回滚方式),DEVLOG 只增不删。
7. 提交前 `dotnet build` 0 错 0 警告、`dotnet test` 全绿;测试用独立 `--artifacts-path`。
8. 备份闸门是**删除他人桌面快捷方式的唯一前置**,必须与 B 轨的提权复核形成两层,不得只做一层。
