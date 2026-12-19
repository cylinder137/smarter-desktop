# DEVLOG

SmartDesktop 开发日志。**追加式，只增不删。**

> 规则全文见 [`README.md`](./README.md) 的「DEVLOG 规则」一节。
> 核心：**每次改动都要写明改了什么、哪个文件、哪几行、怎么回滚。**

---

## 条目格式

每条记录使用以下模板。日期倒序排列（最新在最上）。

```markdown
## YYYY-MM-DD

### [轨道] 标题

- **提交**：`<commit hash 或 "未提交">`
- **分支**：`feature/X-xxx`
- **改动原因**：为什么改（对应 DESIGN.md 哪一节 / 哪个 ADR / 哪个缺陷）
- **改动内容**：具体改了什么
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `path/to/file.cs` | L42-L78 | 新增方法 `Foo()` |
  | `path/to/other.cs` | L10 | 修改常量 |
- **回滚方式**：如何撤销
- **验证**：怎么确认没坏
```

### 轨道编号

| 编号 | 轨道 | 负责文件 |
| --- | --- | --- |
| A | 基础层 | `Core/Models`、`Core/Storage`、`Core/Contracts` |
| B | Shell 互操作 | `Core/Shell/**` |
| C | 扫描同步 | `Core/Shortcuts/**`、`Core/Sync/**` |
| D | 迁移归档 | `Core/Migration/**` |
| E | UI | `App/**` |
| F | 打包安装 | `installer/**`、`build/**` |
| DOC | 文档 | `*.md`、`docs/**` |

### 行号约定

- **新增文件**：写「新增，共 N 行」，不给行号区间。
- **修改已有文件**：写 `L起-L止`，指改动**之后**的行号区间。
- **删除**：写「删除 L起-L止」。
- **单行改动**：写 `L42`。
- 行号以改动提交后的文件状态为准，便于按图索骥。

### 回滚方式写法

| 场景 | 写法 |
| --- | --- |
| 单次提交整体撤销 | `git revert <hash>` |
| 新增文件 | 删除该文件 |
| 修改局部代码 | 还原 L起-L止 为改动前内容（必要时贴出原内容） |
| 改动已合入 main | `git revert` 后补一条 DEVLOG 记录说明 |

---

## 2026-12-19

### [DOC] 修复合并提交 ae51e95 中 DEVLOG.md 遗留的冲突标记

- **提交**:与本条记录同一提交
- **分支**:`main`(验收方推进)
- **改动原因**:验收方在合入 A 轨 `c4232fd` 时,冲突检测的匹配式写错(未命中 `<<<<<<<` 字面量),导致合并提交 `ae51e95` **把带冲突标记的 DEVLOG.md 一并提交**。这是验收方的操作失误,不是任何轨道的改动。
- **改动内容**:重写 DEVLOG.md 的冲突区,按惯例**保留双方全部条目、按时间倒序**(本条与 `[DOC] 补 DESIGN 3.3 / 3.4 两处 schema 缺口…` 在前,A 轨的 `[A] 契约面 v3 对齐已裁决文档…` 在后),**删除全部 `<<<<<<<` / `=======` / `>>>>>>>` 标记**。DEVLOG 只增不删的约定不受影响 —— 原双方条目一条未少。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | L65-L76 | 清除冲突标记,保留双方条目 |
  | `DEVLOG.md` | L65-L76 | 本条修复记录 |
- **回滚方式**:`git revert <本条提交 hash>`。
- **验证**:全文**行首**检索 `<<<<<<<` / `=======` / `>>>>>>>` 均为 0 处(本条正文内出现的标记字面量仅为说明,不在行首);冲突两侧条目条数与合并前一致(无条目丢失);`dotnet build` 0 错 0 警告、`dotnet test` Core 314 + App 78 全绿。
### [DOC] 补 DESIGN 3.3 / 3.4 两处 schema 缺口 + 记录契约面 v3 对齐与已知偶发项

- **提交**:与本条记录同一提交
- **分支**:`main`(验收方推进)
- **改动原因**:A 轨收尾核对发现两处**代码与已裁决文档的漂移**(已由 A 轨改码对齐)与两处 **DOC 车道的文档缺口**(归验收方)。另有一处 A 轨未提的缺口由验收方在核对时发现,一并补齐。
- **改动内容**:
  1. **DESIGN 3.3 desktops.json**:两个示例条目补 `"owner": null`;字段说明补 `owner` 一行(仓库内桌面恒为 `null`,`External` 桌面带用户名,旧数据缺字段按 `null` 读);`kind` 取值补 **`External`** —— 该取值由 ADR-023 决策 1 引入,原文只列了 `Normal` / `Files`,属漏更新。
  2. **DESIGN 3.4 settings.json**:示例在 `floatingBall` 之后补 `"crossUserConsentShown": false` 与 `"autoMaintainOnStartup": false`(位置与模型字段顺序一致);字段说明补两行(ADR-22 决策 4 的隐私告知记录;ADR-27 决策 5 的启动自动维护,仍受备份闸门约束)。
  3. **C 轨任务书**:`backup-manifest.json` 条目字段的依据由「以 A 轨落地的 `BackupManifestEntry` 为准」改为「**以 DESIGN.md 3.2.1 为准**」—— 铁律是文档为准,不能以另一轨的代码为准。
  4. **B 轨任务书**:新增第 6 项「顺带修一个已知偶发项」—— 全量测试偶发 `AppLogTests.并发写入_不丢行且每行完整` 失败(读日志时 `IOException`;单跑 8/8、全量复跑通过),归属 B 轨 `Core/Diagnostics/**`,要求在 **F 轨出实机测试包之前**收口。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L286 | 3.3 补 `owner` 与 `kind` 的 `External` 取值 |
  | `DESIGN.md` | L332 | 3.4 补 `crossUserConsentShown` / `autoMaintainOnStartup` |
  | `docs/wave2/B-TRACK-BRIEF-V3.md` | L58 | 新增第 6 项:已知偶发项(AppLog 并发读写) |
  | `docs/wave2/C-TRACK-BRIEF-V3.md` | L21 | 条目字段依据改为「以 DESIGN 3.2.1 为准」 |
  | `DEVLOG.md` | L65-L88 | 本条记录 |
- **回滚方式**:`git revert <本条提交 hash>`;或按上表行号还原四处改动。
- **验证**:
  - DESIGN 3.3 / 3.4 的示例与字段说明现在与 `DesktopDefinition` / `AppSettings` 的实际字段顺序逐项一致(逐条比对 `JsonPropertyName` 序列:`kind` → `owner` → `shortcutIds`;`floatingBall` → `crossUserConsentShown` → `autoMaintainOnStartup` → `legacyCleanupPrompted`)。
  - `UserDesktopPath` 已回到 ADR-022 决策 5 的五字段(`userName` / `desktopPath` / `exists` / `hasShortcut` / `accessible`),「跳过原因」不进数据(ADR-022 决策 3:只记日志,7.7)。
  - `BackupManifestEntry` 已回到 DESIGN 3.2.1 的五字段(`sourcePath` / `linkFileName` / `size` / `writtenAt` / `sha256`)。
  - 已知偶发项:`AppLogTests.并发写入_不丢行且每行完整` 在全量 `dotnet test` 下偶发 `IOException`(单跑该类 8/8 通过、全量复跑通过),已登记为待 B 轨收口项,**非本轮回归**。

### [DOC] 下发 B / C 两轨任务书(第 3 版):跨用户桌面枚举与图标提取 / 备份清单与备份闸门

- **提交**:与本条记录同一提交
- **分支**:`main`(验收方推进)
- **改动原因**:ADR-022 ~ ADR-027 裁决入库后,4 个新契约的实现落到 B / C 两轨(ADR-022 决策 5 与 ADR-024 归 B 轨;ADR-026 / ADR-027 归 C 轨)。用户决定由自己安排两轨开工,验收方把两本任务书落库,便于直接派发并留痕。
- **改动内容**:
  1. 新增 `docs/wave2/B-TRACK-BRIEF-V3.md`:`GetAllUserDesktopPaths()` 真实实现(跳重解析点 / 无权限跳过不抛异常 / `Public` 不混入)、`IIconService`(Core 不依赖 WPF 与 System.Drawing.Common、原生声明收敛 `Core/Native/**`、句柄必释放、失败返回 false)、`UserDesktopPathGuard`(用户根由子进程枚举、只放行 `.lnk` / `.url`)、三个新提权 op 的子进程实现(删除类须独立复核 `backupEntrySha256` + `backupSourcePath`)、组合根接线、四类拒绝场景单测。
  2. 新增 `docs/wave2/C-TRACK-BRIEF-V3.md`:`IBackupManifestStore`(原子写 `<root>\.smartsd\backup-manifest.json`,备份本体即 `links`)、`IBackupGate`、同步器「清单外删除」逐项过闸门且未覆盖项计入报告、维护入口并入所有用户桌面、巡检四态与两种删除动作的区分、组合根接线(要仓库根)、闸门与四态单测。
  3. 两本任务书统一写明:契约面 v1 ~ v3 已冻结,改签名必须走 ADR(9.2);`Core/Composition/CoreServiceProvider.cs` 由 B / C 两轨**按成员分块**提交,不得改他人成员;测试归 9.5 既有子目录、**不新建目录**;独立 worktree + 路径限定提交 + 不 push。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `docs/wave2/B-TRACK-BRIEF-V3.md` | 新增,共 74 行 | B 轨第 3 版任务书 |
  | `docs/wave2/C-TRACK-BRIEF-V3.md` | 新增,共 73 行 | C 轨第 3 版任务书 |
  | `DEVLOG.md` | L65-L84 | 本条记录 |
- **回滚方式**:`git revert <本条提交 hash>`;或直接删除两份任务书文件。
- **验证**:
  - 两本任务书的条目逐条对应已入库的 ADR-022 / ADR-024 / ADR-025 / ADR-026 / ADR-027,无孤立需求、无草案残留(草案的 `backupEntryId` 已按裁决改为哈希 + 源路径)。
  - 写入边界与 9.1 的轨道划分一致;测试目录沿用 9.5 既有子目录。
  - 两轨的组合根接线职责按成员切分,避免同文件争用。
### [A] 契约面 v3 对齐已裁决文档:UserDesktopPath 五字段 + 备份清单条目五字段

- **提交**:与本条记录同一提交
- **分支**:`feature/A-contract-v3-align`(基线 `main` = `1dceee1`,含 ADR-022~027 裁决入库)
- **改动原因**:上一提交 `7d15a73` 依据的是**任务书**(会话下发,未入库)里的字段表;而 2026-12-19 裁决入库后的权威文档对这两处给了不同形状。按铁律「代码与文档冲突以文档为准」,本提交把代码对齐到已裁决文档:
  1. **ADR-022 决策 5**:`UserDesktopPath` 模型五字段 = 用户名 / `DesktopPath` / `Exists` / `HasShortcut` / `Accessible`。原实现按任务书落的 `ProfilePath` / `IsCurrentUser` / `SkipReason` 三字段不在裁决文本内,予以移除;无权限的目录按决策 3 一律跳过并只记日志(7.7),因此不再有面向用户的「跳过原因」字段。
  2. **DESIGN.md 3.2.1**(`backup-manifest.json` 示例 + 字段表):清单条目五字段 = `sourcePath` / `linkFileName` / `size` / `writtenAt` / `sha256`,其中 `size` / `writtenAt` / `sha256` 均为**副本**的指纹(删除闸门凭据)。原实现按任务书落的 `linksFileName` / `sizeBytes` / `lastWriteTimeUtc` 键名与 `owner` / `backedUpAt` 两字段,改为与文档一致。
  - `BackupManifest` 根(`schemaVersion` / `completedAt` / `scanRoots` / `entries`)与文档一致,未改;`BackupManifestValidation` 文档未规定形状,维持任务书版本。
- **改动内容**:重写 `UserDesktopPath.cs` 与 `BackupManifestEntry.cs`;同步 `ContractSurfaceV3ModelTests` 的三个用例(往返、无权限用户、清单条目)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Models/UserDesktopPath.cs` | 全文件,共 28 行 | 对齐 ADR-022 决策 5 的五字段 |
  | `src/SmartDesktop.Core/Models/BackupManifestEntry.cs` | 全文件,共 24 行 | 对齐 DESIGN 3.2.1 的五字段(键名 `linkFileName` / `size` / `writtenAt`,语义为副本) |
  | `tests/SmartDesktop.Core.Tests/Models/ContractSurfaceV3ModelTests.cs` | L26-L47、L53-L69、L84-L110 | 三个用例同步新字段与键名 |
- **回滚方式**:`git revert <本条提交 hash>` 整体撤销;本提交只改 A 轨自有文件,回滚不影响其他轨道。
- **验证**:
  - `dotnet build` 0 错 0 警告;`dotnet test` **Core 314 / App 78 全绿**。
  - 首次全量跑出现 1 例 `AppLogTests.并发写入_不丢行且每行完整` 失败(读日志文件时 IOException),属并行执行偶发:单跑该类 **8/8 通过**,全量复跑 314/314 通过;本提交只改模型,与该用例无因果关系。
  - 逐字段核对:ADR-022 决策 5 五字段 ✓;DESIGN 3.2.1 条目五键名 ✓ 且 `size` / `writtenAt` / `sha256` 已按文档改为副本语义;提权 payload 侧 `backupEntrySha256` + `backupSourcePath` 与 3.2.1 末行一致,未改。
  - 写入边界核对:只含 `Core/Models/**` 与 `tests/.../Models/**`,未触碰 B / C / D / E 轨文件。
  - 未 push origin;合入 main 由验收方推进。

### [DOC] 裁决并入库 ADR-022~027 + 补建 ADR-020 + 契约面 v3 冻结

- **提交**:与本条记录同一提交
- **分支**:`main`(验收方推进)
- **改动原因**:
  1. 用户 2026-12-19 裁决「跨用户写入和删除都做上……安装后第一次运行时即进行全量扫描对所有用户目录下的快捷方式录入备份……有这个备份在且后续自动刷新查询每个用户的桌面路径以及 smartdesktop 路径下每个桌面路径里的快捷方式进行维护……同步结束后再遍历检查已有的快捷方式库是否可达并提示用户是否删除不可达的快捷方式」。由此产生 ADR-022 ~ ADR-027 六个决策;此前只有会话侧的**未裁决草案**(`.workbuddy/ADR草案-022至027.md`),A 轨已在草案「推荐决策」下开工并交付 `7d15a73`。
  2. ADR-020 的决策已在 `c414ba5` 写入 DESIGN 0.3 台账与 5.6 步骤重排,但当时**漏建** `docs/adr/ADR-020-*.md`,造成编号有决策无文件。
  3. A 轨交付时提出两处需主轨拍板的问题(新增契约的实现归属、`GetAllUserDesktopPaths()` 的占位方式),以及一处命名差异(草案 `backupEntryId` vs 代码 `BackupEntrySha256`)。
- **改动内容**:
  1. **裁决并入库 6 份 ADR**:`ADR-022`(扫描范围扩展到所有用户桌面)、`ADR-023`(外部桌面语义与维护边界)、`ADR-024`(图标提取契约 `IIconService`)、`ADR-025`(跨用户提权 op 与 `UserDesktopPathGuard`)、`ADR-026`(首次运行全量备份)、`ADR-027`(维护的备份闸门 + 同步后可达性巡检)。均标记「已接受」,并按裁决落到 DESIGN。
  2. **补建 `ADR-020`**:不改写既有编号、不改写已落地的 DESIGN 内容,只把决策原文固化归档,并注明漏建原因。
  3. **DESIGN.md 同步**:0.3 台账登记 ADR-22~27;3.2 新增 `backup-manifest.json` 覆盖清单(含 `sha256` 凭据);4.4 扫描源增加 `C:\Users` 下每个用户的 `Desktop`,并写明权限 / 隐私 / 首次备份提权约束;5.3 增外部桌面边界(运行时枚举、不落 `desktops.json`、删除受备份闸门约束、普通文件永不触碰、切换需二次确认);7.3.3 增巡检四态与「可恢复移除 / 彻底删除」两种动作的区分;7.5 增 `writeToUserDesktop` / `deleteFromUserDesktop` / `backupUserDesktops` 三个 op 与三类守卫分工;8.4 增「契约面 v3」段。
  4. **ADR-018 补一节**:说明 v3 由 ADR-022 ~ ADR-027 增补,v1 / v2 签名不变。
  5. **任务书补记归档** `docs/wave2/A-TRACK-BRIEF-V2.md`:A 轨「契约与模型 第 2 版」的必交付、验收标准,以及本次对两个拍板问题的裁决结论(此前以会话消息下发,未入库)。
  6. **命名统一**:草案 ADR-025 决策 4 的 `backupEntryId` **不采纳**,统一为 `backupEntrySha256` + `backupSourcePath` —— id 无法证明副本未损坏,哈希才是证据。
- **对 A 轨两个拍板问题的裁决**:
  1. 新增契约的**实现归属**:选 **(a) 由 B / C 轨**交付实现后各自把组合根工厂接上(沿用 C 轨「ILibraryItemEditor 交付」、D 轨「组合根接入桌面与迁移服务」的既有做法)。不再开 A2 波次 —— 契约与实现耦合在同一条轨会破坏 9.1 的所有权边界。
  2. `GetAllUserDesktopPaths()` 的**默认接口实现占位**:**批准**。刻意响亮失败(`NotSupportedException`),避免空列表被误读为「本机没有别的用户」,同时不打断 B / C / D / E 轨已有的 6 个实现者与测试假件;B 轨在 `KnownFolderService` 上覆盖后,默认实现不再触发。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L62 | 0.3 台账登记 ADR-22 ~ ADR-27 |
  | `DESIGN.md` | L237 | 3.2 增 `backup-manifest.json` 覆盖清单 |
  | `DESIGN.md` | L383 | 4.4 扫描源扩展 + 权限 / 隐私 / 提权约束 |
  | `DESIGN.md` | L459 | 5.3 增外部桌面边界 |
  | `DESIGN.md` | L695 | 7.3.3 增巡检四态与删除提示语义 |
  | `DESIGN.md` | L717 | 7.5 增三个新 op 与三类守卫分工 |
  | `DESIGN.md` | L0 | 8.4 增「契约面 v3」段 |
  | `docs/adr/ADR-020-desktop-delete-switch-precondition.md` | 新增,共 27 行 | 补建漏落的 ADR-020 |
  | `docs/adr/ADR-022-scan-all-user-desktops.md` | 新增,共 34 行 | 扫描范围扩展到所有用户桌面 |
  | `docs/adr/ADR-023-external-desktop-semantics.md` | 新增,共 41 行 | 外部桌面语义与维护边界 |
  | `docs/adr/ADR-024-icon-extraction-contract.md` | 新增,共 27 行 | 图标提取契约 |
  | `docs/adr/ADR-025-cross-user-elevation-ops.md` | 新增,共 34 行 | 跨用户提权 op 与守卫 |
  | `docs/adr/ADR-026-first-run-full-backup.md` | 新增,共 35 行 | 首次运行全量备份 |
  | `docs/adr/ADR-027-backup-gate-and-reachability-sweep.md` | 新增,共 38 行 | 备份闸门 + 同步后巡检 |
  | `docs/adr/ADR-018-contract-surface-v2-freeze.md` | L151 | 补「契约面 v3 的增补」一节 |
  | `docs/wave2/A-TRACK-BRIEF-V2.md` | 新增,共 40 行 | A 轨任务书第 2 版补记归档 |
  | `DEVLOG.md` | L65-L109 | 本条记录 |
- **回滚方式**:`git revert <本条提交 hash>` 整体撤销;新增 ADR 与任务书文件删除即可;DESIGN.md 的七处改动按上表行号还原。
- **验证**:
  - 六份 ADR 的决策与用户裁决原文逐条对齐(跨用户写删、首次全量备份、备份为维护前置、同步后巡检并提示删除不可达项)。
  - `docs/adr/` 现有 ADR-010 ~ ADR-021、ADR-022 ~ ADR-027,**编号连续无空缺**(ADR-020 此前空缺已补建)。
  - DESIGN.md 的台账、3.2、4.4、5.3、7.3.3、7.5、8.4 七处与六份 ADR 交叉引用一致,无孤立引用、无反向引用。
  - 契约面 v3 只增不改:v1 / v2 既有签名未出现在任何一份新 ADR 的改动清单中。
  - A 轨 `7d15a73` 的实际代码与裁决结论逐条核对一致(已在合入前单独复核)。
### [A] 契约与模型第 2 版:跨用户枚举 / 外部桌面 / 图标提取 / 备份清单与闸门

- **提交**:与本条记录同一提交
- **分支**:`feature/A-contract-model`(基线 `feature/F-packaging` @ `0439119` = `main` `d5c180b` + 4 提交;**未合 main、未推 origin**)
- **改动原因**:验收方 2026-12-19 裁决「跨用户写入和删除都做上,安装后第一次运行即全量扫描所有用户桌面做备份,有这个备份在且后续自动刷新维护」;主轨据此起草 ADR-022 ~ ADR-027 草案(尚未裁决,按推荐决策执行)并下发本轨任务书。契约面由 ADR-018 冻结,本轮**只增不改**既有成员签名。
- **改动内容**:
  1. **契约新增**:`IKnownFolderService.GetAllUserDesktopPaths()`(ADR-022,默认实现占位);新契约 `IIconService`(ADR-024)、`IBackupManifestStore`(ADR-026)、`IBackupGate`(ADR-027)。
  2. **模型新增**:`UserDesktopPath`、`BackupManifest`、`BackupManifestEntry`、`BackupManifestValidation`。
  3. **模型修改**:`DesktopKind` 增 `External`(ADR-023,运行时枚举、不写入 `desktops.json`);`DesktopDefinition` 增 `Owner`;`ElevationOperation` 增 `Owner` / `BackupEntrySha256` / `BackupSourcePath`;`ElevationOperationKinds` 增 `writeToUserDesktop` / `deleteFromUserDesktop` / `backupUserDesktops`;`AppSettings` 增 `crossUserConsentShown` / `autoMaintainOnStartup`(**不加「是否已备份」布尔标记**,以 `backup-manifest.json` 是否存在为准,ADR-026 决策 3)。
  4. **组合根**:新增 `Icons` / `BackupManifestStore` / `BackupGate` 三个契约成员与工厂。**明确结论**:`IIconService` **不要**仓库根(未初始化 / 卸载场景也要能取图标);`IBackupManifestStore` 与 `IBackupGate` **要**仓库根(读写 `<root>\.smartsd\backup-manifest.json`),缺能力时抛可捕获的 `AppServicesUnavailableException` 并降级为「禁止删除」,**绝不导致进程退出**。
  5. **`ILibraryService`**:不改成员,仅在 XML 注释补「维护前需过备份闸门」。
- **设计取舍**:新增 `GetAllUserDesktopPaths()` 会打断 6 个已有实现者(B 轨生产实现 + B / C / D / E 轨 5 个测试假件)。本轨不越界改别轨文件,改用**默认接口实现**占位:调用抛 `NotSupportedException`(响亮失败,避免「枚举到空列表」被误读成「本机没有别的用户」),B 轨按 ADR-022 在 `KnownFolderService` 上覆盖为真实实现即可。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Contracts/IKnownFolderService.cs` | L1-L2、L29-L45 | 增 `GetAllUserDesktopPaths()`(默认实现占位) |
  | `src/SmartDesktop.Core/Contracts/IIconService.cs` | 新增,共 19 行 | 图标提取契约 |
  | `src/SmartDesktop.Core/Contracts/IBackupManifestStore.cs` | 新增,共 22 行 | 备份清单契约 |
  | `src/SmartDesktop.Core/Contracts/IBackupGate.cs` | 新增,共 15 行 | 备份闸门契约 |
  | `src/SmartDesktop.Core/Contracts/ILibraryService.cs` | L12-L15 | 注释补「维护前需过备份闸门」 |
  | `src/SmartDesktop.Core/Models/UserDesktopPath.cs` | 新增,共 24 行 | 跨用户枚举结果模型 |
  | `src/SmartDesktop.Core/Models/BackupManifest.cs` | 新增,共 21 行 | 备份清单索引 |
  | `src/SmartDesktop.Core/Models/BackupManifestEntry.cs` | 新增,共 30 行 | 备份清单条目 |
  | `src/SmartDesktop.Core/Models/BackupManifestValidation.cs` | 新增,共 24 行 | 备份清单校验结果 |
  | `src/SmartDesktop.Core/Models/DesktopKind.cs` | L12-L15 | 增 `External` |
  | `src/SmartDesktop.Core/Models/DesktopDefinition.cs` | L33-L42 | 增 `Owner` |
  | `src/SmartDesktop.Core/Models/ElevationOperation.cs` | L28-L50 | 增 `Owner` / `BackupEntrySha256` / `BackupSourcePath` |
  | `src/SmartDesktop.Core/Models/ElevationOperationKinds.cs` | L20-L28 | 增 3 个提权 op 常量 |
  | `src/SmartDesktop.Core/Models/AppSettings.cs` | L69-L84 | 增 `crossUserConsentShown` / `autoMaintainOnStartup` |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | L3、L117-L138、L262-L268、L272-L309、L359-L361 | 3 个契约成员 + 工厂 + 可降级缺项处理 |
  | `tests/SmartDesktop.Core.Tests/Models/ContractSurfaceV3ModelTests.cs` | 新增,共 204 行 | 新模型往返与向后兼容(10 例) |
  | `tests/SmartDesktop.Core.Tests/Models/ContractSignatureTests.cs` | L75-L123 | 4 个新契约 + `IKnownFolderService` 新成员签名核对(4 例) |
  | `tests/SmartDesktop.Core.Tests/Storage/CoreServiceProviderTests.cs` | L34-L36、L106-L126、L189-L193 | 契约面补 3 项 + 缺项降级用例(1 例) |
- **回滚方式**:`git revert <本条提交 hash>` 整体撤销;新增契约与模型文件删除即可;既有文件的局部改动按上表行号还原。
- **验证**:
  - `dotnet build` 0 错 0 警告;`dotnet test` **Core 314 / App 78 全绿**(基线 Core 299 / App 78,本轮新增 15 例)。
  - 新增模型均有 JSON 往返单测,含旧数据缺字段的向后兼容(`owner` / `crossUserConsentShown` / 提权三新字段缺失时按默认值读取)。
  - `ContractSignatureTests` 用反射核对 4 个新契约与 `IKnownFolderService` 新成员的**方法名、参数类型、参数名、返回类型**。
  - 组合根三个新成员在实现未交付时按「缺项」抛可降级异常;`IIconService` 的失败信息不含「仓库位置」,证明其工厂未调用 `RequireRepositoryRoot()`。
  - `DesktopKind.External` 不触发 CS8509:全仓无 `switch` 覆盖该枚举,均为等值比较。
  - 写入边界核对:`git status` 只含 `Core/Contracts` / `Core/Models` / `Core/Composition` 与 `tests/.../Models` / `tests/.../Storage`,未触碰 B / C / D / E 轨文件。
  - 未 push origin;合入 main 由验收方推进。

### [F] 最终打包基线(含 B 轨自启修复)+ 实机测试 / Debug 指南

- **提交**：与本条记录同一提交
- **分支**：`feature/F-packaging`（rebase 到 `feature/B-startup-fix` @ `6629aa2`；**未合 main、未推 origin**）
- **改动原因**：用户要求「完成代码打包后写一份测试 debug 使用文档，发到另一台电脑上做实机测试」。B 轨 `6629aa2` 已完成自启修复但尚未合 main，实机测试包必须包含该修复，否则新机器会复现旧缺陷、结论失真。
- **改动内容**：
  1. **打包基线纳入 B 轨修复**：`git rebase feature/B-startup-fix`，F 轨两提交变基为 `a10f769` / `51d652c`，线性历史 `d5c180b → 6629aa2 → a10f769 → 51d652c`；`DEVLOG.md` 单处冲突（`## 2026-12-19` 顶部 B/F 两侧条目）手工解决，**B / F / E 三侧条目零丢失**。
  2. 旧 `[F] 同步 C 轨新基线` 条「交接与建议 1」中已被 B 轨隔离复现否掉的修法（先 Save 临时 .lnk 再 `File.Copy`）加删除线状态标注，指向 `[B]` 条真因（目标位置只读 / 被目录占用）；归属判定与「不阻塞 8.7 安装器路径」结论不变。
  3. **重新完整打包**：build / test / publish / ISCC 全跑，产出最终安装包。
  4. **新增 `installer/REAL-MACHINE-TEST-GUIDE.md`（305 行）**：自包含的实机测试 / Debug 指南，供拷到另一台电脑独立使用（不依赖仓库源码或 DESIGN.md）。
- **文档结构**（`installer/REAL-MACHINE-TEST-GUIDE.md`）：
  | 行号 | 内容 |
  | --- | --- |
  | L6-L24 | §0 交付物与版本（安装包 SHA256、基线、测试数、适用系统、哈希校验命令） |
  | L26-L33 | §1 安全边界：只在干净虚拟机 / 专用测试机、卸载**必须交互**（自定义窗口静默会卡住） |
  | L35-L64 | §2 测试前备份：桌面清单 / `User Shell Folders` 注册表导出 / 启动文件夹清单（PowerShell） |
  | L66-L112 | §3 安装阶段验收（8.7）：9 项检查点 + 静默安装命令 |
  | L114-L138 | §4 首次启动向导 5 步 + 本轮重点待测项（B 轨自启修复） |
  | L140-L174 | §5 卸载阶段验收（8.7 + AC-06）：卸载窗口行为、5 项验收表、AC-06 判据 |
  | L176-L198 | §6.1 日志与数据位置；`state.json` 字段表 |
  | L199-L223 | §6.2 三个进程命令 + 退出码表（0/1/2/3/4/5 与 `--print-data-paths` 0/2/3） |
  | L224-L237 | §6.3 故障定位速查（含 B 轨新错误分类：只读自动清除 / 目录占用中文原因 / `0x80070020` / `0x80070003` / `SHGetKnownFolderPath` 回退噪音） |
  | L238-L259 | §6.4 手动还原 / 回滚（注册表还原、删固定名自启、结束进程、重启 explorer） |
  | L260-L271 | §6.5 回传信息清单（7 项，便于 F 轨定位） |
  | L272-L283 | §7 建议测试顺序（含卸载后重装幂等性） |
  | L284-L305 | 附录 A 命令速查、附录 B 安装器行为与 DESIGN 8.7 逐条对照 |
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `installer/REAL-MACHINE-TEST-GUIDE.md` | 新增，共 305 行 | 实机测试 / Debug 指南 |
  | `DEVLOG.md` | 本条 | 追加本条记录 |
  | `DEVLOG.md` | `[F] 同步 C 轨新基线` 条交接建议 1 | 加删除线状态标注（原文保留） |
- **回滚方式**：删除 `installer/REAL-MACHINE-TEST-GUIDE.md`；`git revert <本提交>` 撤销本条与状态标注；若要把 F 轨退回不含 B 轨修复的基线，`git reset --hard 34cc58e`（分支未推送，安全）。
- **验证（最终打包基线）**：
  - `dotnet build SmartDesktop.sln` 0 错误 0 警告；`dotnet test` 退出码 0，**App 78 / Core 299**（B 轨 +7 例）全通过。
  - 8.7 发布参数重跑：`artifacts\publish\win-x64\SmartDesktop.App.exe` 67,532,646 字节。
  - ISCC 重编译 Successful compile，产出 `artifacts\installer\SmartDesktop-Setup-0.1.0-win-x64.exe` **62,405,278 字节**，SHA256 `736e951b70aa6c349e1b3810a763b0dcd1e57a36bdf5d68eb28750f6912c06a5`（已写入文档供对方校验传输完整性）。
  - 文档内命令逐条核对：`--out` 绝对路径约束、`--tray` 自启参数、退出码语义、日志目录 `yyyy-MM-dd.log`、`state.json` 字段、卸载顺序均与现行代码一致；`.lnk` 目标读取改用 COM `WScript.Shell`（`FileInfo` 无 `Target` 属性）。
- **注意事项**：
  1. **本机仍未做真机安装 / 卸载**（E 轨刚复原现场），AC-06 最终签收仍待另一台电脑的实机结果；文档 §2 / §6.4 已给出备份与手动还原手段。
  2. B 轨 `6629aa2` 仍在 `feature/B-startup-fix`、未合 main；本 F 轨分支已把它作为打包基线，B 轨合 main 后 F 轨可直接 rebase，无需重复改动。
  3. E 轨现场那次 `0x80070005` 的直接成因仍待确认；文档 §4 / §6.3 已把它列为本轮重点待测项，并给出「只读 / 被目录占用」两种成因的排查口径。
  4. 仍未覆盖：100% / 150% DPI、Mica 观感、`ILibraryItemEditor` / `ILegacyShortcutCleaner` 真机读写与清理。

---

### [B] 修复自启 Enable() 的 E_ACCESSDENIED:真因是目标位置不可写,与进程是否运行无关

- **提交**:与本条记录同一提交
- **分支**:`feature/B-startup-fix`(基线 `main` @ `d5c180b`)
- **改动原因**:E 轨真机验收(`d5c180b`)记录「向导第 5 步 `IPersistFile.Save` 失败 `0x80070005`」,并归因为**目标 exe 正在运行(自身进程锁)**;F 轨据此判定缺陷归 B 轨、建议「先 Save 到临时 .lnk 再 `File.Copy`」。B 轨接手后先做隔离复现,**结论是原归因不成立**:`Save` 过程中根本不打开目标文件,「存临时再复制」对真因无效。
- **隔离复现结论**(三轮探针,全部落临时目录,未碰真实启动文件夹):
  | 变量 | 实测 HRESULT | 结论 |
  | --- | --- | --- |
  | 目标 = 自身 exe(进程运行中,映像被映射) | `S_OK` | ❌ 不是原因 |
  | 目标 = 自身 exe + 本进程持有 `FileShare.None` | `S_OK` | ❌ Save 不打开目标文件 |
  | 目标 = 正在运行的 `notepad.exe` | `S_OK` | ❌ 不是原因 |
  | 目标位置被 `FileShare.Read` 占住(禁写) | `0x80070020` 共享冲突 | ❌ 错误码与现场不符 |
  | `Load()` 的 COM 句柄未释放后再覆盖 | `S_OK` | ❌ 不是原因 |
  | **目标位置已存在 + ReadOnly 属性** | **`0x80070005`** | ✅ **真因之一** |
  | **目标位置是已存在的目录** | **`0x80070005`** | ✅ **真因之二** |
  | 目标位置 Hidden\|System | `S_OK` | — |
  | 父目录不存在 | `0x80070003` | — |
  - 「只读 + 目标 exe 运行中」叠加仍是 `0x80070005`,与只读单独一致 → **运行中这个变量不改变结果**。
  - 因此 `File.Copy` 覆盖只读文件同样抛 `UnauthorizedAccessException`,**F 轨建议的变通解决不了真因**。
- **改动内容**:
  1. `Enable()` 在 Save 之前新增 `PrepareDestination(path)`:**路径被目录占用 → 不做任何改动、直接抛可诊断异常**;**已存在且只读 → 先 `AppLog.Intent`(7.7)再清除只读属性**,并把原属性返回给调用方。
  2. Save 的 HRESULT 不再走通用 `CheckHr`(只有裸 HRESULT),改为按码分类的 `DescribeSaveFailure`:`0x80070005` 目标位置不可写 / `0x80070020` 被其他程序占用 / `0x80070003` 目标目录不存在 / 其他。
  3. Save 失败或 COM 抛异常时 `RestoreAttributes` **原样恢复**被本方法改过的文件属性,不留副作用。
  4. 新增内部构造 `StartupService(string? executablePath, string? startupFolderOverride)`,供单测注入临时「启动」目录(与 `ElevatedApplyRunner` 的 `publicDesktopOverride` 同构);公开构造与 `IStartupService` 契约**未改**。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Shell/StartupService.cs` | L29 / L50-L57 | 新增 `_startupFolderOverride` 字段与内部构造,`ShortcutPath` 支持覆盖 |
  | 同上 | L112 / L128-L140 | `Enable()` 接入 `PrepareDestination`、捕获 Save HRESULT、失败恢复属性并抛分类诊断 |
  | 同上 | L276-L300 | 新增 `PrepareDestination`(目录占用即拒、只读则清属性并记 Intent) |
  | 同上 | L307-L323 | 新增 `RestoreAttributes`(失败时恢复原属性) |
  | 同上 | L329-L343 | 新增 `DescribeSaveFailure`(HRESULT → 面向用户的原因) |
  | `src/SmartDesktop.Core/Native/ShellConstants.cs` | L126-L136 | 新增 `HrAccessDenied` / `HrSharingViolation` / `HrPathNotFound`(8.5 禁止魔法数字) |
  | `tests/SmartDesktop.Core.Tests/Shell/StartupServiceTests.cs` | 新增,共 141 行 | 7 用例(见下) |
- **验证**:`dotnet build` **0 错 0 警告**;`dotnet test` **Core 299 / App 78 全绿**(基线 Core 292 + 新增 7)。新增用例全部用真实 COM + 临时目录,**不触碰真实启动文件夹**:启用后存在且 `IsEnabled` 为真 / **只读目标位置自动清除并保存成功** / **目标位置被目录占用时抛可诊断异常且目录内容未被改动** / 覆盖指向别处的已有 .lnk / 可执行文件不存在时不创建 .lnk / 关闭后删除且重复关闭不抛 / 目标指向别处时 `IsEnabled` 为假。
- **回滚方式**:`git revert <hash>`。改动仅限 `Core/Shell/StartupService.cs`、`Core/Native/ShellConstants.cs` 与新增测试,不影响其他轨道文件;`IStartupService` 契约未动。
- **注意事项**:
  1. **E 轨现场那次失败的直接成因仍需他们确认**:本轮只证明了「运行中」不是原因、且真因是目标位置不可写(只读 / 被目录占用)。E 轨当时的启动文件夹现已复原(无 `SmartDesktop.lnk`),若再复现,请先看该路径是否带只读属性或被目录占用。
  2. 修复后「只读」这一成因会被自动清除并成功;「被目录占用」会给出明确中文原因而非裸 HRESULT,便于向导展示。
  3. 未新增 op、未改契约、未改 DESIGN 语义,故**不需要 ADR**。
  4. 本轮**未触碰真实「启动」文件夹**(E 轨刚复原现场),也未做任何真机自启写入验收。

---

### [F] 同步 C 轨新基线 + 复核 E 轨真机验收结论(自启缺陷归属判定)

- **提交**：与本条记录同一提交
- **分支**：`feature/F-packaging`（从 `main` @ `5115cd4` rebase 到 `main` @ `d5c180b`，F 轨仍为单提交 `0d57988`）
- **改动原因**：C 轨已按 F 轨上条汇报合入 `main`（`f1b24f9` / `a851b5b`），F 轨交付需同步到新基线；E 轨真机验收把「阻塞缺陷：F 轨必须先修」抛给 F 轨，按 9.1 文件所有权需先判定归属与影响，再决定是否动手。
- **改动内容**：
  1. `git rebase main`：F 轨唯一提交变基到 `d5c180b`；`DEVLOG.md` 单处冲突（两侧都在 `## 2026-12-18` 下插条目）手工解决，**C / E / F 三侧条目零丢失**。
  2. F 轨旧条目两条已过时的「注意事项」加删除线状态标注（保留原文，符合只增不删）：`ILibraryItemEditor` 已合入 main；6.4 Core 侧 `ILegacyShortcutCleaner` 已交付但 App 侧仍无入口。
  3. 本条记录。**本轮无 F 轨代码改动**（判定见下）。
- **结论（自启缺陷不属 F 轨，且不构成 F 轨阻塞）**：
  | 项 | 判定 |
  | --- | --- |
  | 缺陷位置 | `src/SmartDesktop.Core/Shell/StartupService.cs` L82-L120 `Enable()` 的 `IPersistFile.Save`，属 **B 轨** `Core/Shell/**`，F 轨无权修改（9.1） |
  | 触发条件 | 单文件 exe 被**自身运行中的 SmartDesktop 进程**独占映射时，Save 解析目标元数据被拒（E 轨 7 组对照实验已定位） |
  | F 轨安装器路径 | `[Icons]` L87 `Name: "{userstartup}\SmartDesktop"; ...; Tasks: autostart` 在**安装阶段由 Inno Setup 进程**创建，此时目标 exe 未被 SmartDesktop 占用，且**完全不经过 `StartupService`** → 不受该锁影响 |
  | E 轨验收场景 | 直接跑单文件 exe、**未运行安装包**，Startup 目录原本无 `SmartDesktop.lnk`，向导第 5 步才去 `Enable()` 并失败；安装器路径下该 .lnk 已由 `[Icons]` 预先建好 |
  | F 轨卸载侧 | `startupShortcut` 固定文件名、`[UninstallDelete]` L94 兜底、`RestoreApplicationState` 对 exit=0/2/3 放行；与 E 轨实测「自启精准删除、`Ollama.lnk` / `test.exe - 快捷方式.lnk` 未误删、仓库按 8.7 保留」一致 |
  | 结论 | `installer/SmartDesktop.iss` 与 `build/**` **无需代码改动**；「F 轨必须先修」是归属误判，且「F 轨的安装器若在程序运行中调用自启相关逻辑会同样失败」不成立（iss 不调用自启逻辑，只调三命令 + 删固定文件名） |
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | 本条 | 追加本条记录 |
  | `DEVLOG.md` | `[F]` 旧条目「注意事项」3 / 4 | 加删除线状态标注（原文保留） |
- **回滚方式**：`git revert <本提交>` 撤销本条记录与状态标注；若要把 F 轨整体退回旧基线，`git reset --hard e3d078c`（分支未推送，安全）。
- **验证（新基线 = 含 C 轨交付的 `main`）**：
  - `dotnet build SmartDesktop.sln` 0 错误 0 警告；`dotnet test` 退出码 0，**App 78 / Core 292**（C 轨新增 22 例）全通过。
  - 8.7 发布参数重跑：`artifacts\publish\win-x64\SmartDesktop.App.exe` 67,532,044 字节。
  - ISCC 重编译：Successful compile，产出 `artifacts\installer\SmartDesktop-Setup-0.1.0-win-x64.exe` 62,405,098 字节。
  - **中文路径实测**：此时本机 `state.json` 有真实指针（`rootPath=E:\SmartDesktop`、`originalDesktopPath=E:\personalProjects\便捷桌面实验目录\Agent`），`--print-data-paths --out` 返回 exit=0、UTF-8 BOM、中文路径无乱码 → 证实 iss 的 `Utf8Decode` + `ReadPathValue` 修复在真实中文路径下有效（上轮只能验 ASCII 路径）。
  - 现场只读核查：自启仅原有 3 项、桌面 11 文件完好、无残留进程、备份目录齐全；**本轮未做任何真机安装 / 卸载或桌面 / 自启改动**。
- **交接与建议**：
  1. ~~自启缺陷建议移交 B 轨修：`Enable()` 捕获 `E_ACCESSDENIED` 后先 `Save` 到临时 .lnk 再 `File.Copy`~~ **状态更新**：B 轨 `6629aa2` 用隔离复现**推翻了「自身进程锁」根因与本修法**（Save 根本不打开目标文件；真因是目标位置带只读属性或被目录占用），已改为 `PrepareDestination` + 按码分类中文原因 + 失败时恢复属性，详见本分组 `[B]` 条。归属判定（属 B 轨、不阻塞 8.7 安装器路径）仍成立。
  2. E 轨其余观察（`SHGetKnownFolderPath` 回退日志噪音、`ILegacyShortcutCleaner` 无 UI 入口、向导第 1 步状态文案）均不属 F 轨。
  3. **仍未验**：卸载后重装、**干净虚拟机安装 / 卸载**（AC-06 最终签收）、100% / 150% DPI、Mica 观感。真机安装会动桌面与自启项，本轮在 E 轨刚复原的现场上不做，待授权。

---

### [E] 真机验收:单文件形态三入口 + 向导全流程(发现 1 个阻塞缺陷)

- **提交**:与本条记录同一提交
- **分支**:`main`
- **改动原因**:F 轨打包前需要真机验收结论。本轮用 DESIGN 8.7 的单文件发布产物(65 MB self-contained win-x64)在真实机器上跑完整链路,此前该部分只有单测覆盖。
- **改动内容**:本提交**不含代码改动**,仅记录验收结论与缺陷定位。
- **验收环境**:`dotnet publish` 单文件产物 `artifacts/verify-publish/win-x64/SmartDesktop.App.exe`(65 MB),本机 Windows,非管理员用户 `X6X820230731KUL\Administrator`。
- **通过项**:
  1. `--print-data-paths --out <file>`:**exit=0**。输出 7 行 key=value,UTF-8 with BOM + CRLF,Inno Setup `LoadStringFromFile` 可直接读。
  2. `--exit`:**无进程时 exit=0(幂等)**;**有进程运行时 exit=0 且进程真实退出**(验证 PID 2440 被结束)。
  3. `--uninstall-restore`:指针缺失时 **exit=2**(`ExitNoOriginalDesktop`,未动桌面);`state.json` 存在时 **exit=0**,桌面精确还原到 `originalDesktopPath`、自启 `SmartDesktop.lnk` 删除、**同目录 `Ollama.lnk` / `test.exe - 快捷方式.lnk` 未被误删**、仓库数据按 8.7 保留。
  4. **向导全流程 5 步全部可达**:第 1 步(推荐盘 E:// 可用 397.2 GB)→ 第 2 步(扫描到公共桌面 `desktop.ini`)→ 第 3 步(识别当前桌面 + 公共桌面)→ 第 4 步(公共桌面无图标可跳过)→ 第 5 步(建默认桌面 + 切换)。**向导死锁修复(`2c1193d`)真机确认生效**,未初始化时正确进入向导而非挂住。
  5. **仓库与指针**:`E://SmartDesktop` 建成(`.smartsd` / `files` / `links` / `默认桌面`);`state.json` 正确写入 `rootPath` / `originalDesktopPath` / `systemDefaultDesktopPath` / `currentDesktopId`。
- **阻塞缺陷(F 轨必须先修)**:
  - **现象**:向导第 5 步报「快捷方式操作 IPersistFile.Save 失败:HRESULT 0x80070005(拒绝访问)」,开机自启 `.lnk` 未建成。仓库、桌面切换、`state.json` 均已成功,**只有自启这一步失败**。
  - **根因(已用对照实验定位)**:**单文件发布的 exe 被自身运行中的进程独占锁定**。`IncludeNativeLibrariesForSelfExtract=true` 下 exe 保持映射,`IPersistFile.Save` 解析快捷方式目标需访问目标文件元数据被拒。
  - **对照实验**(全部在同一台机器、同一个 Startup 目录):
    | 实验 | 结果 |
    | --- | --- |
    | 独立进程 + 相同 COM 序列 + 真实 exe | **成功**(2010 字节) |
    | STA 线程 | **成功** |
    | MTA 线程 | **成功**(排除套间假设) |
    | 进程写自身 exe(STA) | **成功**(排除"写自己"假设) |
    | 直接调用 `StartupService.Enable()`,目标=ProductProbe.exe | **成功**(1337 字节) |
    | 直接调用 `StartupService.Enable()`,目标=单文件 exe,**进程未运行** | **成功**(2223 字节) |
    | 向导第 5 步内 `Enable()`,目标=单文件 exe,**进程运行中** | **失败 E_ACCESSDENIED** |
  - **影响**:安装器勾选「开机自启」后,首次向导完成时自启会静默失败(向导已报错误但桌面已切换,属**半完成状态**)。F 轨的安装器若在**程序运行中**调用自启相关逻辑会同样失败。
  - **建议修法**(未实施,待授权):`StartupService.Enable()` 捕获 `E_ACCESSDENIED` 后,改用 `IShellLinkW` + 先 `Save` 到临时路径再 `File.Copy` 的方式绕开目标文件锁;或改为延迟到进程退出前 / 下次启动时补建自启。
- **其他观察(非阻塞)**:
  1. 每次运行都报 `SHGetKnownFolderPath(FOLDERID_Startup) 失败 0x80070002`,回退 `Environment.SpecialFolder.Startup`。**两条路径实际完全一致**,功能无损,但日志噪音持续存在,建议后续统一。
  2. `ILegacyShortcutCleaner` **只注册在组合根,App 侧无任何调用点** —— 是无入口的孤儿能力,不会误删用户桌面快捷方式(已确认其删除范围为"目标目录下所有顶层 .lnk/.url",若接入 UI 需格外小心)。
  3. 向导第 1 步在推荐盘已算出后,底部仍显示「正在看看哪些盘空间大…」(状态文案未随完成更新)。
- **现场复原**:验收全程已备份并完整复原 —— 桌面注册表值回到 `E://personalProjects//便捷桌面实验目录//Agent`、原始桌面 11 个文件完好、自启文件夹仅剩用户原有的 `desktop.ini` / `Ollama.lnk` / `test.exe - 快捷方式.lnk`、无残留 SmartDesktop 进程、所有探针 `.lnk` 已清理。备份位于 `E://personalProjects//_sd-verify-backup//20261219-123544//`。
- **未验证**:100% / 150% DPI、Mica 真机观感、`ILibraryItemEditor` / `ILegacyShortcutCleaner` 真机读写与清理、卸载后重装、干净虚拟机安装。

---

### [E] 合入 C 轨:ILibraryItemEditor 交付,main 最后一个契约缺口补齐

- **提交**:与本条记录同一提交
- **分支**:`main`(main worktree 内 `git merge --no-ff origin/main` @ `a851b5b`)
- **改动原因**:推送 `203d896`(ADR-17 收口)时被拒 —— `origin/main` 已被 C 轨推进到 `a851b5b`(23:39 之后由 C 轨合入并推送)。两侧需合并,不能强推。
- **改动内容**:
  1. 合并 `origin/main` @ `a851b5b`,带上 C 轨两个提交:`a5f9cdb`(`ILibraryItemEditor` 实现 + `links.json` 读写门面 + 组合根接线)与 `a851b5b`(`ILegacyShortcutCleaner` 残留清理)。`merge-tree` 预演零冲突,唯一重叠文件 `DEVLOG.md` 自动合并成功。
  2. **C 轨交付的 `ILibraryItemEditor` 正是此前 E 轨反复标注的硬阻塞** —— 真实组合根不再抛「图标仓库治理这项能力还没装上」,链接库页 / 桌面页 / 向导第 4 步在真实组合根下可用。
  3. 合并结果同时包含 E 轨 ADR-17 收口(删除 `IDesktopLinkEditor` 端口)与 C 轨契约实现,两侧无文件级语义冲突(E 轨只删 App/Ports 与装配层成员,C 轨只加 Core/Sync 与组合根接线)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Sync/LibraryItemEditor.cs` | 新增,共 476 行 | `ILibraryItemEditor` 实现(C 轨) |
  | `src/SmartDesktop.Core/Sync/LibraryLinksStore.cs` | 新增,共 71 行 | `links.json` 读写门面(C 轨) |
  | `src/SmartDesktop.Core/Sync/LegacyShortcutCleaner.cs` | 新增,共 96 行 | 旧桌面 `.lnk` / `.url` 清理(C 轨) |
  | `src/SmartDesktop.Core/Contracts/ILegacyShortcutCleaner.cs` | 新增,共 15 行 | 清理契约(C 轨) |
  | `src/SmartDesktop.Core/Models/LegacyCleanupReport.cs` | 新增,共 20 行 | 清理报告(C 轨) |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | 组合根 | 两个新契约接线(C 轨) |
  | `src/SmartDesktop.Core/Sync/LibraryService.cs` | 调整 92 行 | 改走新门面(C 轨) |
  | `tests/SmartDesktop.Core.Tests/Sync/LibraryItemEditorTests.cs` | 新增,共 445 行 | C 轨测试 |
  | `tests/SmartDesktop.Core.Tests/Sync/LegacyShortcutCleanerTests.cs` | 新增,共 81 行 | C 轨测试 |
  | `DEVLOG.md` | 本条 | 记录本次合并 |
- **回滚方式**:`git revert -m 1 <本次合并提交>`(撤销 C 轨并入,保留 E 轨收口)。
- **验证**:`dotnet build` **0 错误 0 警告**;`dotnet test` **App 78 通过 / Core 292 通过**(270 + C 轨新增 22),均 0 失败;`DEVLOG.md` 条目零丢失校验通过。
- **未验证**:`ILibraryItemEditor` / `ILegacyShortcutCleaner` 的真机验收(真实链接库读写、真实旧快捷方式清理)C 轨未做,本轮同样未做。
- **注意事项**:
  1. **合并后 main 首次成为完整契约基线**,但仍缺真机验收:端到端(初始化 + 切换 + 删除)、卸载还原 / 路径打印 / `--exit`、100% / 150% DPI、Mica 观感。
  2. 共享工作区仍停在过期的 `feature/C-sync`(`816d557`),C 轨真实交付已全部进 main,该分支可退役。

---

### [E] ADR-17 收口:删除被替代端口 IDesktopLinkEditor

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(独立 worktree)
- **改动原因**:ADR-017 文末「验收方裁决」第 2 项要求:组合根就绪后删除 `App/Ports/**` 中被替代的端口、`AppServicesLoader` 改为从组合根反射装配。G1 / G3 / G4(`IWindowStyleService` / `ILibraryItemEditor` / `IRepositoryInitializer`)已在 `52ac29d` 删除;**G2 的 `IDesktopLinkEditor` 一直留着**,仅靠 `DesktopLinkEditorAdapter` 转发(当时的理由是"5 处视图模型引用,本轮只做端口接线不扩散")。组合根早已就绪,收口条件满足。
- **改动内容**:
  1. 删除 `App/Ports/IDesktopLinkEditor.cs`(27 行)与 `App/Services/DesktopLinkEditorAdapter.cs`(44 行)。两个成员 `SetShortcutIds` / `AddShortcuts` 与 ADR-18 §3 并入 `IDesktopService` 的签名**逐字相同**,转发层无独立职责。
  2. `IAppServices` / `AppServices` / `LazyAppServices` / `AppServicesLoader.WithWindowHost` 与 `Assemble` 去掉 `DesktopLinks` 成员与构造参数;`LazyAppServices` 同时去掉因此不再需要的 `using SmartDesktop.App.Services;`。
  3. 5 处视图模型调用点改用 `IDesktopService`(`Desktops`)。
  4. 测试:删除 `FakeDesktopLinkEditor`(`FakeDesktopService` 已有等价实现,且去重改用 `StringComparer.Ordinal`,语义不弱于原假实现);`LazyAppServicesTests` 的 `DesktopLinks_ForwardsToDesktopService` 改为 `Desktops_AddShortcuts_ResolvesLazilyFromCompositionRoot`,断言不变。
  5. **复核其余 6 个端口**(`IDialogService` / `IElevationPayloadWriter` / `IFileSystemProbe` / `IFolderPicker` / `IShellLauncher` / `IWindowHost`):逐个比对 `Core/Contracts/**` 全部成员,Core 契约面**无对应能力**,属 App 侧 UI / IO 关注点,按 ADR-17 决策 4 保留,不在本次收口范围。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/Ports/IDesktopLinkEditor.cs` | 删除 27 行 | 端口被 `IDesktopService` 替代 |
  | `src/SmartDesktop.App/Services/DesktopLinkEditorAdapter.cs` | 删除 44 行 | 转发层随之删除 |
  | `src/SmartDesktop.App/Composition/IAppServices.cs` | L54-L56 | 删除 `DesktopLinks` 成员 |
  | `src/SmartDesktop.App/Composition/AppServices.cs` | 构造参数 / 空值校验 / 赋值 / 属性 | 删除 `desktopLinks` 四处 |
  | `src/SmartDesktop.App/Composition/LazyAppServices.cs` | L118-L138 | 删除延迟转发的 `DesktopLinks` 属性与 `using` |
  | `src/SmartDesktop.App/Composition/AppServicesLoader.cs` | `WithWindowHost` / `Assemble` / L525 注释 | 去掉装配参数,注释改为「已收口删除」 |
  | `src/SmartDesktop.App/ViewModels/DesktopsPageViewModel.cs` | L155、L402 | 改用 `Desktops.AddShortcuts` / `SetShortcutIds` |
  | `src/SmartDesktop.App/ViewModels/LibraryPageViewModel.cs` | L492 | 改用 `Desktops.AddShortcuts` |
  | `src/SmartDesktop.App/ViewModels/Wizard/CreateDefaultDesktopStepViewModel.cs` | L105 | 改用 `Desktops.AddShortcuts` |
  | `src/SmartDesktop.App/ViewModels/Wizard/PublicDesktopStepViewModel.cs` | L228 | 改用 `Desktops.AddShortcuts` |
  | `tests/SmartDesktop.App.Tests/Fakes/FakeServices.cs` | 删除 39 行 | 删 `FakeDesktopLinkEditor` 及其装配 |
  | `tests/SmartDesktop.App.Tests/LazyAppServicesTests.cs` | L118-L138 | 用例改名并改走 `Desktops` |
- **回滚方式**:`git revert <本次提交>`;或恢复两个被删文件并把 5 处调用点改回 `DesktopLinks`。
- **验证**:`dotnet build` **0 错误 0 警告**;`dotnet test` **App 78 通过 / 0 失败、Core 270 通过 / 0 失败**(用例数不变,仅一条用例改走 `IDesktopService`);全仓库检索 `IDesktopLinkEditor` / `DesktopLinkEditorAdapter` / `DesktopLinks` 仅剩 2 处说明性注释。
- **注意事项**:
  1. ADR-017 的 E 轨收口至此完成(G1 ~ G4 全部落地);`App/Ports/**` 剩余 6 个端口 + `Ports/Models/**` 属 App 侧自有抽象,再删需先有 Core 契约或新 ADR。
  2. 真实组合根下 `IDesktopService` 的 `SetShortcutIds` / `AddShortcuts` 由 D 轨实现(`Core/Desktops/**`),本次未做真机验证,仅由单测与假实现覆盖。

---

## 2026-12-18

### [C] 6.4 残留清理:新增 ILegacyShortcutCleaner(删除旧桌面 .lnk/.url)+ 组合根接线

- **提交**:与本条记录同一提交
- **分支**:`feature/C-sync-editor`
- **改动原因**:6.4 设置页「清理旧桌面文件夹残留快捷方式」此前只有统计(`SettingsPageViewModel.RefreshLegacyCount`),`CleanupLegacy` 只弹「暂时还不能清理」,没有删除入口(ADR-017 G7,归属 C/D 轨)。补上 Core 侧删除能力,App 按钮留待 E 轨收口。
- **改动内容**:
  1. 新增契约 `ILegacyShortcutCleaner`:删除 `originalDesktopPath` 下残留的 .lnk / .url,返回 `LegacyCleanupReport`(DeletedCount / FailedCount / Errors / 起止时间)。
  2. 新增模型 `LegacyCleanupReport`。
  3. 新增实现 `LegacyShortcutCleaner`(Core/Sync):只删顶层 .lnk / .url,不动普通文件与子目录;路径为空/无效 → 0 删除 + 错误;文件夹不存在 → 0 删除不报错(与统计口径一致);单文件删除失败不中断,计入 FailedCount。
  4. 组合根接线:`ILegacyShortcutCleaner` 工厂 + public 属性 + DisplayName。
  5. 组合根测试:`ContractSurface` 增列 + 「能取到」断言;新增 `LegacyShortcutCleanerTests` 四例。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Contracts/ILegacyShortcutCleaner.cs` | 新增,共 15 行 | 契约 |
  | `src/SmartDesktop.Core/Models/LegacyCleanupReport.cs` | 新增,共 20 行 | 报告模型 |
  | `src/SmartDesktop.Core/Sync/LegacyShortcutCleaner.cs` | 新增,共 96 行 | 实现 |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | L114、L238、L290 | 属性 + 工厂 + DisplayName |
  | `tests/SmartDesktop.Core.Tests/Sync/LegacyShortcutCleanerTests.cs` | 新增,共 81 行 | 单测 |
  | `tests/SmartDesktop.Core.Tests/Storage/CoreServiceProviderTests.cs` | L33、L84、L164 | 契约面 + 能取到 |
- **回滚方式**:`git revert <hash>`。单独回滚:删除 `ILegacyShortcutCleaner.cs` / `LegacyCleanupReport.cs` / `LegacyShortcutCleaner.cs` / `LegacyShortcutCleanerTests.cs` 四个新增文件;`CoreServiceProvider.cs` 去掉 L114 属性、L238 工厂、L290 分支;`CoreServiceProviderTests.cs` 还原 `ContractSurface` 与两处断言。
- **验证**:`dotnet build` 0 警告 0 错误;`dotnet test` 全绿,Core 测试 292 通过(基线 288 + 新增 4),无回退。

---

### [F] F 轨打包/安装/卸载还原：单文件发布 + Inno Setup + 数据安全删除

- **提交**：与本条记录同一提交
- **分支**：`feature/F-packaging`（独立 worktree `E:\personalProjects\sd-f-packaging-wt`，从 `main` 开出；共享工作区仍停在过期的 `feature/C-sync`，未触碰）
- **改动原因**：DESIGN.md 8.7（安装目录 / 安装选项 / 卸载不自动删数据 + 提示数据位置 + 可选删数据复选框、单文件发布命令）、5.1（开机自启）、AC-06（卸载还原不残留脏状态）、7.7（并发与一致性）、9.1（F 轨仅拥有 `installer/**`、`build/**`）。前置的 `--print-data-paths` / `--exit` / `--uninstall-restore` 三命令已在 `main`（E 轨交付），F 轨只按进程契约调用，不重写 Core / App。
- **改动内容**：
  1. `build/publish-single-file.cmd`：按 8.7 原文参数发布 win-x64 自包含压缩单文件，`--output` 仅指定产物位置、不改发布语义，并校验 exe 产出。
  2. `build/build-installer.cmd`：串起发布 → 用 `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe` 全路径编译 → 校验安装包文件名。
  3. `installer/SmartDesktop.iss`：`{localappdata}\Programs\SmartDesktop` + `PrivilegesRequired=lowest` 免管理员安装；`autostart` / `desktopicon` 两项 `checkedonce` 默认勾选；`[UninstallDelete]` 兜底删自启快捷方式；`[Code]` 实现 F 轨调用顺序与数据安全闸门。
  4. 卸载流程（`InitializeUninstall` → `CurUninstallStepChanged(usPostUninstall)`）：`--print-data-paths --out <tmp>` 取路径 → `--exit` 等 0（未退出则重试 / 取消）→ `--uninstall-restore`（0/2/3 视为桌面无需处理，1 中止并提示，5 提示后由安装器直接删自启快捷方式，其余非 0 中止）→ Inno Setup 删程序文件 → 仅当用户在自定义卸载窗口勾选「同时删除数据目录」才删 `repositoryRoot` 与 `localDataDirectory`（`IsSafeDeletionTarget` 拒绝盘根、`{userprofile}`、`{localappdata}`、`{appdata}`）。
  5. 环境适配（本机 ISCC 6.7.3）：该版本未附带 `ChineseSimplified.isl`，按 8.2 不引入第三方语言文件，改用内置 `Default.isl` + `[Messages]` 覆盖向导中文文案；`.iss` 存为 UTF-8 with BOM 避免 GBK 乱码；`LoadStringFromFile` 返回 `AnsiString`，用 `Utf8Decode` 解码 `--print-data-paths` 的 UTF-8 BOM 报告；`CreateCustomForm` 按 6.6.0+ 新签名 upfront 指定宽高。
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `build/publish-single-file.cmd` | 新增，共 24 行 | 8.7 单文件发布脚本 + 产物校验 |
  | `build/build-installer.cmd` | 新增，共 24 行 | 发布 + ISCC 全路径编译 + 安装包校验 |
  | `installer/SmartDesktop.iss` | 新增，共 486 行 | 完整安装 / 卸载脚本（分段见下） |
  | `installer/SmartDesktop.iss` | L7-L32 | `[Setup]` 免管理员目录、输出、压缩、版本信息 |
  | `installer/SmartDesktop.iss` | L34-L73 | `[Languages]` 内置 `Default.isl` + `[Messages]` 中文覆盖 |
  | `installer/SmartDesktop.iss` | L75-L93 | `[Tasks]` 两选项默认勾选、`[Files]`、`[Icons]`、`[Run]`、`[UninstallDelete]` |
  | `installer/SmartDesktop.iss` | L96-L134 | `[Code]` 全局变量与 `ReadPathValue`（含 BOM 剥离） |
  | `installer/SmartDesktop.iss` | L136-L191 | `LoadDataPaths`：`Utf8Decode` 解码报告 |
  | `installer/SmartDesktop.iss` | L193-L294 | `ConfirmDataChoice` 自定义卸载窗口（数据位置 + 复选框，默认不勾） |
  | `installer/SmartDesktop.iss` | L345-L404 | `RestoreApplicationState` 退出码分支与自启兜底 |
  | `installer/SmartDesktop.iss` | L406-L444 | `IsSafeDeletionTarget` / `DeleteDirectoryTree` 安全闸门 |
  | `installer/SmartDesktop.iss` | L445-L486 | `DeleteSelectedData` + `InitializeUninstall` + `CurUninstallStepChanged` |
  | `DEVLOG.md` | 本条 | 追加本条记录 |
- **回滚方式**：三个文件均为新增，`git revert <本提交>` 或删除 `build/publish-single-file.cmd`、`build/build-installer.cmd`、`installer/SmartDesktop.iss` 即可；`artifacts/**` 已被 `.gitignore` 忽略，删产物不影响仓库。若只回滚环境适配：把 L34-L73 改回 `Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"`、去掉文件 BOM、L187 改回 `LoadStringFromFile(OutputPath, Report)`、L214 改回 `CreateCustomForm()` + `Form.ClientWidth/ClientHeight` 赋值（后两处仅适用于 6.6.0 之前的 ISCC）。
- **验证**：
  - `dotnet build SmartDesktop.sln` 0 错误 0 警告；`dotnet test SmartDesktop.sln` 退出码 0，App 78 / Core 270 全通过 0 失败。
  - 8.7 发布参数实跑成功：`artifacts\publish\win-x64\SmartDesktop.App.exe` 67,527,578 字节。
  - ISCC 编译 `SmartDesktop.iss` → Successful compile (47.172 s)，产出 `artifacts\installer\SmartDesktop-Setup-0.1.0-win-x64.exe`（62,399,781 字节）。
  - 在单文件产物上实跑 `--print-data-paths --out <tmp>`：退出码 0，输出 UTF-8 BOM 的 7 个 key，与 `ReadPathValue` 解析键名一致。
  - 核对 `UninstallRestoreRunner` 退出码 0/1/2/3/4/5 与 `RestoreApplicationState` 分支逐一对齐。
  - 临时 `.iss` 用 `#pragma message` 验证 UTF-8 BOM 中文输出无乱码（临时文件已删除）。
- **注意事项 / 未完成验收**：
  1. **干净虚拟机安装 / 卸载未做**：本机会改桌面路径与自启项，不能在开发机上跑；AC-06「桌面路径与自启项还原不残留脏状态」需虚拟机实测后才能签收。
  2. `build/build-installer.cmd` 端到端执行被沙箱策略拦下（`cmd.exe` 从 Bash 调用被拒），未重试；其两个环节（publish 与 ISCC）已分别实跑通过，脚本内路径与 errorlevel 检查逐行核对。
  3. ~~main 仍不是可打包基线：`ILibraryItemEditor` 未交付~~ **已解决**：C 轨 `f1b24f9` 合入 main，真实组合根不再抛「图标仓库治理这项能力还没装上」（见 `[E] 合入 C 轨` 条）。本条记录保留原样以符合「只增不删」，此处仅标注状态。
  4. ~~6.4 清理仍是只统计不删~~ **Core 侧已解决**：C 轨 `a851b5b` 交付 `ILegacyShortcutCleaner` 契约 / `LegacyShortcutCleaner` 实现 / 组合根接线；但 E 轨真机验收确认 **App 侧仍无调用点**，是无 UI 入口的孤儿能力，归 E 轨收口，F 轨不越界修改。
  5. 本机 ISCC 6.7.3 无 `ChineseSimplified.isl`；若换到自带中文语言包的发行版，可改回 `chinesesimp` 并移除 `[Messages]` 覆盖（见回滚方式）。

---

### [E] 合入 main 并推送 origin(main 首次拥有 App UI 与 App.Tests)

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent` → `main`(main worktree 内 `git merge --ff-only`,无合并提交)
- **改动原因**:E 轨两条分支收敛完成(`d67c5f8` + `43984d9`)后,`main` 此前只有 App 骨架、**没有 `tests/SmartDesktop.App.Tests`**,不是可打包基线;经授权合入并推送。
- **改动内容**:
  1. `main` 由 `66b643a` **fast-forward** 到本提交,一次性带上 WPF-UI 外观、对话框校验修复、向导死锁修复、提权入口接线、卸载还原三件套。
  2. 删除已完全包含的 `feature/E-ui`(尖端 `afbc8a5`)及其 worktree `Temp\sd-eui-wt`;E 轨自此只有 `feature/E-ui-fluent` 一条分支。
  3. 推送 `origin/main`:`e3e3d3c` → 本提交(此前 `main` 已领先 `origin/main` 15 个提交,本次一并推送)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | 本条 | 记录合入 main、删分支、推送 |
- **回滚方式**:`git revert <本提交>`(仅撤销本条记录);若要把 `main` 整体退回合并前需 `git reset --hard 66b643a` + force push,**慎用,会影响已推送的远端历史**。
- **验证**:main worktree 内 `dotnet build` **0 错误 0 警告**;`dotnet test` **App 78 通过 / Core 270 通过,均 0 失败**;`git push origin main` 成功,远端 `origin/main` 与本地 `main` 同为尖端。
- **注意事项**:
  1. **main 仍不是可打包基线**:C 轨 `ILibraryItemEditor` 未交付,main 的组合根仍会抛「图标仓库治理这项能力还没装上」。
  2. 真机验收仍缺:端到端(初始化 + 切换 + 删除)、卸载还原 / 路径打印 / `--exit` 真机、100% / 150% DPI、Mica 观感。
  3. 共享工作区仍停在过期的 `feature/C-sync` 且有未跟踪文件,**不要从它开 F 轨**;C 轨真实交付在 `feature/C-sync-editor`。

---


### [E] 二次收敛:并入 E-ui 的卸载还原三件套(afbc8a5)

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(独立 worktree 内 `git merge --no-ff feature/E-ui` @ `afbc8a5`)
- **改动原因**:首次收敛(`d67c5f8`,并入 `2c1193d`)之后,`feature/E-ui` **又新增了 `afbc8a5`**(23:39:35)—— F 轨硬前置的卸载还原三件套。该分支因此不是「旧版」,fluent 缺 1317 行交付,打包对象再次不确定,必须二次收敛。
- **改动内容**:
  1. 合并 `feature/E-ui` @ `afbc8a5`。代码文件零冲突自动合并(该提交基于 `2c1193d`,而 fluent 的 `App.xaml.cs` / `AppServicesLoader.cs` 正是 `2c1193d` 版本);仅 `DEVLOG.md` 冲突,按「只增不删 + 最新在上」重建。
  2. 并入内容:`Core/Shell/UninstallRestoreRunner.cs`(245 行,不依赖仓库根的卸载还原)、`Core/Shell/DataPathPrinter.cs`(216 行,key=value + CRLF + UTF-8 BOM)、`CoreServiceProvider` 新增 `RunUninstallRestore` / `PrintDataPaths` 两个进程入口、`AppServicesLoader` 抽出通用反射入口 `TryRunCoreEntryPoint`、`App.xaml.cs` 三个入口前置到单实例互斥体之前、`SingleInstance` 新增 `IsRunning` / `WaitForRelease`(`--exit` 确认进程退出才返回 0)、以及 3 个测试文件。
  3. `DEVLOG.md`:fluent 49 条 + E-ui 独有 1 条 + 本条 1 条 = **51 条**,冲突标记 0,两侧条目零删改。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Shell/UninstallRestoreRunner.cs` | 新增,共 245 行 | 卸载还原(只依赖本地状态指针 + 已知文件夹 + 刷新 + 自启) |
  | `src/SmartDesktop.Core/Shell/DataPathPrinter.cs` | 新增,共 216 行 | `--print-data-paths` 输出 |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | 新增两个进程入口 | `RunUninstallRestore` / `PrintDataPaths` |
  | `src/SmartDesktop.App/App.xaml.cs` | 三个入口前置 | `--uninstall-restore` / `--print-data-paths` / `--exit` |
  | `src/SmartDesktop.App/Composition/AppServicesLoader.cs` | 抽出 `TryRunCoreEntryPoint` | 三个入口统一反射调用 |
  | `src/SmartDesktop.App/Services/SingleInstance.cs` | 新增 73 行 | `IsRunning` / `WaitForRelease` |
  | `tests/SmartDesktop.Core.Tests/Shell/UninstallRestoreRunnerTests.cs` | 新增,共 336 行 | 卸载还原测试 |
  | `tests/SmartDesktop.Core.Tests/Shell/DataPathPrinterTests.cs` | 新增,共 170 行 | 路径打印测试 |
  | `tests/SmartDesktop.App.Tests/CoreEntryPointTests.cs` | 新增,共 95 行 | 进程入口测试 |
  | `DEVLOG.md` | 本条 + 冲突解决 | 追加本条;两侧条目并存 |
- **回滚方式**:`git revert <本次合并提交>`;或把分支重置回合并前:`git reset --hard d67c5f8`(仅限本分支,不动 `main`)。
- **验证**:`dotnet build` **0 错误 0 警告**;`dotnet test` **App 78 通过 / 0 失败**(74 + 4)、**Core 270 通过 / 0 失败**(251 + 19),与 E-ui 侧自报数字一致。
- **未验证**:卸载还原 / 路径打印 / `--exit` 的**真机验收**(改真实桌面、结束真实进程)E-ui 侧自述未做,本轮同样未做。
- **注意事项**:`feature/E-ui` 合并本提交后已完全包含于本分支,可退役(待授权);`main` 仍未合入、未推送。

---

### [E] 卸载还原三件套：`--uninstall-restore` / `--print-data-paths` / `--exit`

- **提交**：与本条记录同一提交
- **分支**：`feature/E-ui`（基线含 B-shell 本地合入 `413d33d`，**未推送**）
- **改动原因**：F 轨（DESIGN.md 8.7 打包与分发 / 9.1 轨道划分）的硬前置，三项都卡住卸载流程。
  1. **卸载还原没有入口，而且现有还原路径依赖仓库根**：`IHealthService` 的工厂要 `ISettingsStore` → 要 `RequireRepositoryRoot()`（`CoreServiceProvider.cs` L177-L180）。卸载时仓库盘可能已掉线、仓库目录可能已被用户删除，届时连 `IHealthService` 都解析不出来，桌面会一直指向一个即将消失的目录 —— 用户卸载后看到空白桌面。9.1 的 F 轨验收明确要验这条。
  2. **8.7 的「提示数据位置 / 同时删除数据目录」拿不到仓库路径**：仓库根只记录在 `%LOCALAPPDATA%\SmartDesktop\state.json`（ADR-14），Inno Setup 是静态脚本，静态拿不到。
  3. **进程常驻没有退出入口**：卸载只能强杀，可能打断正在进行的切换 / 迁移；且进程占着文件句柄时删文件会留下半删除状态。
- **跨轨所有权说明（需知悉）**：8.7 的「卸载还原逻辑」按 9.1 属 **F 轨**交付物，本次按验收方安排由 **E 轨代做**。新增文件落在 `Core/Shell/**`（9.1 归 B 轨）与 `tests/SmartDesktop.Core.Tests/Shell/**`（9.5 归 B 轨）—— B 轨已收官（`main` @ `66b643a`），当前无并行写入；**F 轨开工时该部分已完成，不要重复实现**。
- **改动内容**：
  1. **`UninstallRestoreRunner`（新增，245 行）**：卸载还原入口。**只依赖本地状态指针（ADR-14）+ 已知文件夹读写 + Shell 刷新 + 自启**，三者都不需要仓库根目录，卸载场景始终可用。行为：把桌面重定向回 `originalDesktopPath`（该目录不存在时回退 `systemDefaultDesktopPath`）→ `NotifyAssociationsChanged()`；**始终**删除自启快捷方式（还原失败也删，否则会留下指向已删除程序的启动项）。**绝不做**：移动 / 复制 / 删除任何用户文件、不碰公共桌面、不读 `settings.json`、不要求管理员权限。幂等：桌面已指向原始位置时不再调用 `TrySetDesktopPath`。退出码：`0` 成功 / `1` 重定向失败 / `2` 指针未记录原始桌面（不动桌面）/ `3` 记录的目录都不存在（不动桌面）/ `4` 参数不含开关 / `5` 桌面已还原但自启清理失败（还原失败码优先）。
  2. **`DataPathPrinter`（新增，216 行）**：数据路径打印入口，输出 `key=value`（CRLF、UTF-8 带 BOM，便于 Inno `LoadStringFromFile`）：`repositoryRoot` / `localDataDirectory` / `localStateFile` / `logDirectory` / `startupShortcut` / `originalDesktopPath` / `systemDefaultDesktopPath`。同时写标准输出；`--out <绝对路径>` 额外写文件（**相对路径一律拒绝**，与提权 payload 同一原则）。只读本地状态指针，仓库不可用时 `repositoryRoot` 输出空串。退出码：`0` / `2` 参数非法 / `3` 写文件失败。
  3. **`CoreServiceProvider`**：L122-L153 新增 `RunUninstallRestore(string[])` 与 `PrintDataPaths(string[])` 两个进程入口（与 B 轨 `RunElevatedApply` 同构，App 靠方法名反射调用，8.4）。`RunUninstallRestore` 只解析 `IKnownFolderService` / `IShellRefreshService` / `IStartupService` —— 这三项工厂都不调用 `RequireRepositoryRoot()`。
  4. **`AppServicesLoader`**：L49-L58 新增四个开关常量（`ElevatedApplySwitch` / `UninstallRestoreSwitch` / `PrintDataPathsSwitch` / `ExitSwitch`）；L145-L164 三个公开包装统一委托给新增的私有 `TryRunCoreEntryPoint(args, methodName, out exitCode)`（L177），反射调用组合根上签名为 `int Method(string[])` 的入口；原 `TryRunElevatedApply` 行为不变。
  5. **`App.xaml.cs`**：L59-L79 在**单实例互斥体之前**处理三个新入口（卸载时程序可能正在运行、也可能已不在，不该抢互斥体、更不该弹界面）：`--uninstall-restore` / `--print-data-paths` 直接 `Shutdown(退出码)`；`--exit` 走 `RequestRunningInstanceExit`。L109 `StartListening` 回调由「一律唤起主窗口」改为 `OnActivationReceived`（L128），收到 `--exit` 时 `Dispatcher.Invoke(Shutdown)` 优雅退出。L147 新增 `RequestRunningInstanceExit`：无存活实例 → 幂等返回 `0`；否则转发参数并 `WaitForRelease(15s)`，确认进程退出才返回 `0`，否则 `1`（安装器应提示用户手动退出）。L42 提权分支改用常量。
  6. **`SingleInstance`**：L105 新增 `IsRunning()`（`Mutex.TryOpenExisting` + 零等待 `WaitOne`；被遗弃的互斥体视为无存活实例；`UnauthorizedAccessException` 保守当作有实例）；L152 新增 `WaitForRelease(TimeSpan)`（100ms 轮询）。原有 `TryAcquire` / `TryForward` / 监听循环不变。
  7. **测试**：Core 新增 `UninstallRestoreRunnerTests`（10 例：正常还原、已是原始位置、指针缺失、原始目录不存在回退系统默认、两者都不存在、重定向失败仍删自启、自启清理抛异常、还原失败优先、参数不含开关零副作用、重复执行幂等）与 `DataPathPrinterTests`（9 例：键齐全、空指针输出空值、`--out` 写文件、不带 `--out`、不含开关、相对路径拒绝、缺值拒绝、父路径是文件返回写入失败、指针文件缺失仍可输出）—— 全部走假实现，**不改真实桌面、不碰真实「启动」文件夹**。App 新增 `CoreEntryPointTests`（4 例）：验证三个入口的**反射接线**仍然成立（组合根改方法名会立刻失败），其中还原 / 提权入口只传**不含开关**的参数，Core 在参数校验阶段直接返回，零副作用。
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Shell/UninstallRestoreRunner.cs` | 新增，共 245 行 | 卸载还原入口 |
  | `src/SmartDesktop.Core/Shell/DataPathPrinter.cs` | 新增，共 216 行 | 数据路径打印入口 |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | L122-L153 | 新增 `RunUninstallRestore` / `PrintDataPaths` |
  | `src/SmartDesktop.App/Composition/AppServicesLoader.cs` | L49-L58、L145-L164、L177 | 开关常量 + 三个包装 + 通用反射入口 |
  | `src/SmartDesktop.App/App.xaml.cs` | L42、L59-L79、L109、L128-L166 | 三个新入口 + 激活回调识别 `--exit` |
  | `src/SmartDesktop.App/Services/SingleInstance.cs` | L105-L180 | 新增 `IsRunning` / `WaitForRelease` |
  | `tests/SmartDesktop.Core.Tests/Shell/UninstallRestoreRunnerTests.cs` | 新增，共 336 行 | 10 例 |
  | `tests/SmartDesktop.Core.Tests/Shell/DataPathPrinterTests.cs` | 新增，共 170 行 | 9 例 |
  | `tests/SmartDesktop.App.Tests/CoreEntryPointTests.cs` | 新增，共 95 行 | 4 例 |
- **回滚方式**：`git revert <本提交>`；或删除两个 Core 新文件与三个测试文件，并还原 `CoreServiceProvider.cs` L122-L153、`AppServicesLoader.cs` L49-L58 / L145-L164 / L177、`App.xaml.cs` L42 / L59-L79 / L109 / L128-L166、`SingleInstance.cs` L105-L180 为改动前内容。
- **验证**：`dotnet build SmartDesktop.sln` 0 错 0 警告；`dotnet test` **Core 270 通过**（基线 251 + 新增 19）、**App 67 通过**（基线 63 + 新增 4），无回退。
- **注意事项**：
  1. **未推送**（未获授权）。
  2. **`--exit` 不等待进行中的切换 / 迁移**：当前没有「操作进行中」的全局状态可查，`Shutdown()` 不会等后台任务收尾。安装器应提示用户在无操作时卸载；后续如需严格保证，要先在 App 层加操作互斥标记。
  3. **`SingleInstance` 的 `IsRunning` / `WaitForRelease` 没有单测**：依赖真实命名互斥体与命名管道，测试环境里可能出现「本机恰好有实例在跑」导致的偶发失败，故只做人工验证（见下条）。
  4. **真机验收未做**：`--uninstall-restore` 会改真实桌面路径、`--exit` 会结束真实进程，两者都需要用户在场确认；本轮只做了不触碰系统状态的自动化验证。
  5. **F 轨调用顺序建议**：先 `--print-data-paths --out <tmp>` 取路径 → `--exit`（等退出码 0）→ `--uninstall-restore`（退出码 0/2/3 视为桌面无需处理，1 与 5 需提示用户）→ 删程序文件 → 用户勾选才删 `repositoryRoot` 与 `localDataDirectory`。

---


### [E] 收敛两条 E 分支:并入向导死锁修复与提权接线(打包对象确定)

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(独立 worktree 内 `git merge --no-ff feature/E-ui` @ `2c1193d`,未触碰共享工作区与 `main`)
- **改动原因**:E 轨出现两条并行分支 —— `feature/E-ui-fluent`(WPF-UI 外观)与 `feature/E-ui`(启动链路修复),打包对象不确定;且 fluent 侧的 `--elevated-apply` 仍是旧 `MessageBox`「当前版本还没有接上」,实测会挂住,与 E-ui 的修复互斥,必须先收敛。
- **改动内容**:
  1. 合并 `feature/E-ui`(`2c1193d`)。**外观侧保留 fluent 版本**:`App.xaml`、`Services/ThemeManager.cs`、`Resources/Styles.xaml` / `Overrides.xaml` / `ThemeBridge.xaml`、`SmartDesktop.App.csproj`(WPF-UI 4.3.0)、三个窗口 XAML、`BoolToAppearanceConverter` / `StringToVisibilityConverter` 与对话框校验修复及其 11 项回归测试。**启动与组合根侧采用 E-ui 版本**:`App.xaml.cs`、`Composition/AppServicesLoader.cs`、新增 `Composition/LazyAppServices.cs`、新增 `Services/DesktopLinkEditorAdapter.cs`、`ViewModels/Wizard/ChooseRootStepViewModel.cs`、`Fakes/FakeServices.cs`、新增 `LazyAppServicesTests.cs`。
  2. E-ui 侧的旧主题字典 `Resources/Theme.Dark.xaml` / `Theme.Light.xaml` **未进入合并结果**(fluent 已改用 WPF-UI 主题 + `ThemeBridge` 桥接),全仓库检索无引用,不留死文件。
  3. `DEVLOG.md` 冲突按「只增不删 + 最新在上」重建:fluent 47 条 + E-ui 独有 1 条 = **48 条**,冲突标记 0,两侧条目零删改。
  4. `--elevated-apply` 由弹窗改为 `AppServicesLoader.TryRunElevatedApply` → 反射调用 `CoreServiceProvider.RunElevatedApply(string[])` → `ElevatedApplyRunner.Run(args, _localState)`(App 层不直接引用 `ElevatedApplyRunner`,8.4)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/App.xaml.cs` | L42-L54、L63-L74、L87-L88、L98-L175 | 提权入口接线、`LoadForStartup`、悬浮球延后创建、`TryCheckHealthAsync` |
  | `src/SmartDesktop.App/Composition/AppServicesLoader.cs` | L96-L300 | `LoadForStartup` / `TryRunElevatedApply` / `WithWindowHost` / `ResolveFromCore` / `TryInvoke` |
  | `src/SmartDesktop.App/Composition/LazyAppServices.cs` | 新增,共 202 行 | 延迟解析的 `IAppServices`(失败不缓存) |
  | `src/SmartDesktop.App/Services/DesktopLinkEditorAdapter.cs` | 新增,共 44 行 | 端口接线遗留文件入库 |
  | `src/SmartDesktop.App/ViewModels/Wizard/ChooseRootStepViewModel.cs` | 第 1 步解耦 | 先建仓库再读设置落盘 |
  | `tests/SmartDesktop.App.Tests/LazyAppServicesTests.cs` | 新增,共 249 行 | 7 例延迟解析不变量 |
  | `tests/SmartDesktop.App.Tests/Fakes/FakeServices.cs` | `FakeRepositoryInitializer.Initialized` 事件 | 模拟仓库建好后才有 rootPath |
  | `DEVLOG.md` | 本条 + 冲突解决 | 追加本条;两侧条目并存 |
- **回滚方式**:`git revert <本次合并提交>`(会同时撤销 E-ui 的启动链路修复,慎用);或把分支重置回合并前:`git reset --hard 7871518`(仅限本分支,不动 `main`)。
- **验证**:
  - `dotnet build SmartDesktop.sln`:**0 错误 0 警告**。
  - `dotnet test SmartDesktop.sln`:**App 74 通过 / 0 失败**(fluent 67 + E-ui 新增 7)、**Core 251 通过 / 0 失败**。
  - **真实进程冒烟**:`SmartDesktop.App.exe --elevated-apply`(不带 payload)**立即以 `exit=2` 返回**,不再弹 `MessageBox`、不再挂住 —— 即此前实测挂住的入口已修复。
  - 全仓库检索 `Theme.Dark.xaml` / `Theme.Light.xaml` 引用为 0。
- **未验证**:
  1. **首次启动全流程真机走查**(未初始化 → 向导第 1 步建仓库 → 落盘设置 → 悬浮球 / 主窗口)本轮未做,目前只有 7 项单测覆盖。
  2. 100% / 150% DPI、Mica 在 Win11 / Win10 的实际观感、对话框真实鼠标 / 键盘交互观感仍未复核。
  3. `ILibraryItemEditor` 仍无实现(C 轨未交付),链接库页 / 桌面页 / 向导第 4 步在真实组合根下会抛「图标仓库治理这项能力还没装上」。
- **注意事项**:
  1. `feature/E-ui` 已被本分支完全包含,可退役(待授权后再删)。
  2. 本分支**仍未推送、未合入 `main`**;`main` = `66b643a` 已完全包含于本分支。
  3. 延迟解析**不得**改回「启动期一次性解析」:失败不缓存是向导能走通的前提。

---


### [E] 同步 main(66b643a):并入 B 轨 Core 交付 + 保留本轨 WPF-UI 与校验修复

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(独立 worktree 内 `git merge main`,未 rebase、未触碰共享工作区与 `main`)
- **改动原因**:B 轨已按授权把 `feature/B-shell` fast-forward 合入 `main`(现 `main` = `66b643a`,与 `feature/B-shell` 同一 SHA),E 轨无需再跨轨合并 B 分支 —— 按 9.6 第 7 条同步最新 `main` 即可拿到 `IWindowStyleService` 等 Core 交付。
- **改动内容**:
  1. 合并 `main`:并入 B 轨 `Core/Shell/WindowStyleService.cs`、`RepositoryPathGuard.cs`、`PublicDesktopPathGuard.cs`、`ElevatedApplyRunner.cs`、`ElevationResultDocument.cs` 与对应测试;`DESIGN.md` / `README.md` / `SmartDesktop.sln` 采用 `main` 侧改动并与本轨改动自动合并。
  2. `DEVLOG.md` 冲突按「只增不删 + 最新在上」解决:**本条记录在上,两侧原有条目均未删改**。
  3. **本合并未改任何 App 代码**:WPF-UI 接入、ADR-021、`StringToVisibilityConverter` 与对话框校验修复全部原样保留。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | 本条 + 冲突解决 | 追加本条;`main` 侧与本轨条目并存 |
  | `DESIGN.md` | 合并 `main` | 自动合并,无 E 轨新增改动 |
  | `README.md` | 合并 `main` | 自动合并 |
  | `SmartDesktop.sln` | 合并 `main` | 自动合并 |
  | `src/SmartDesktop.Core/**` | 合并 `main` | B 轨交付(非 E 轨改动) |
- **回滚方式**:`git revert <本次合并提交>`(会同时撤销本条记录以外的全部合并内容,慎用);或把分支重置回合并前:`git reset --hard d802022`(仅限本分支,不动 `main`)。
- **验证**:合并后 worktree 内 `dotnet build` 0 错误 0 警告;`dotnet test` 全绿(App 67 + Core 251);`DEVLOG.md` 冲突标记为 0;`docs/adr/` 下 WPF-UI 相关仅 ADR-021 一份。

---

### [E] 修复对话框校验错误文案永远不显示(运行期验证发现)

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(独立 worktree)
- **改动原因**:按验收方要求「启动验证对话框交互效果后再合并」,写了一个临时自检程序(STA 线程 + 真实 `DialogService` → `DialogWindow` + UIA Invoke 真实点击,不走 Mock)跑 7 类对话框。**发现两处真实缺陷**,均导致校验失败原因对用户不可见 —— 用户填错时对话框既不关闭、又不说明原因:
  1. `DialogWindow.xaml` 把内置 `BooleanToVisibilityConverter` 绑到了 `string?` 类型的 `ValidationError`,而该转换器对**非 `bool` 值一律返回 `Collapsed`**(实测:`null`/`true`/`false`/`"名字不能为空"`/`""` 五个样本中,三个非 bool 值全部返回 `Collapsed`)。因此「名字不能为空」这条错误**永远不会显示**。
  2. 错误文本块嵌在 `IsInput` 面板内,而「先选一套桌面。」这条错误属于**选桌面**场景(`IsInput=false`),该面板恒为折叠 —— 即使修好转换器,这条错误**仍然永远看不到**。
- **改动内容**:
  1. 新增 `StringToVisibilityConverter`:非空(且非全空白)字符串 → `Visible`,空串 / `null` → `Collapsed`,`ConvertBack` 抛 `NotSupportedException`。
  2. `Styles.xaml` 注册资源键 `StringToVisibility`。
  3. `DialogWindow.xaml` 把校验错误文本块从输入面板**移出为独立一行**(新增第 7 个 `RowDefinition`),改用 `StringToVisibility`;按钮行相应从 `Grid.Row="5"` 改为 `Grid.Row="6"`。输入 / 选桌面两种场景的错误都能显示。
  4. 新增回归测试 `DialogValidationVisibilityTests`:锁死内置转换器对 string 返回 `Collapsed` 的行为(防止回退)、`StringToVisibilityConverter` 四种输入、`Accept` 校验失败不关闭 / 通过则关闭、选桌面未选的错误、输入后错误自动清除。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/Converters/StringToVisibilityConverter.cs` | 新增,共 31 行 | 字符串 → 可见性转换器 |
  | `src/SmartDesktop.App/Resources/Styles.xaml` | L14 | 注册 `StringToVisibility` 资源键 |
  | `src/SmartDesktop.App/Views/DialogWindow.xaml` | L20-L28 | `Grid.RowDefinitions` 由 6 行增至 7 行 |
  | `src/SmartDesktop.App/Views/DialogWindow.xaml` | L39-L44 | 输入面板移除内嵌的错误文本块 |
  | `src/SmartDesktop.App/Views/DialogWindow.xaml` | L126-L133 | 新增独立校验错误行(用 `StringToVisibility`) |
  | `src/SmartDesktop.App/Views/DialogWindow.xaml` | L136 | 按钮行 `Grid.Row` 5 → 6 |
  | `tests/SmartDesktop.App.Tests/DialogValidationVisibilityTests.cs` | 新增,共 145 行 | 回归测试(11 项) |
- **回滚方式**:`git revert <本次提交>`;或删除 `StringToVisibilityConverter.cs` 与 `DialogValidationVisibilityTests.cs` 后把 `DialogWindow.xaml` 的 `Grid.RowDefinitions` 改回 6 行、错误文本块塞回输入面板、按钮行改回 `Grid.Row="5"`、`Styles.xaml` 删掉 L14。
- **验证**:
  - `dotnet build` 0 错误 0 警告;`dotnet test` 全绿(**App 56 → 67** + Core 230)。
  - 运行期自检(临时工程,不进仓库)8 类交互用例全部 PASS:普通确认 / 危险确认(Appearance=Danger)/ 输入 + 校验 / 选桌面 / 勾选图标 / 报告明细 40 行 / 单按钮提示 / **选桌面未选的校验错误**;125% 缩放下 7 类窗口均无未换行截断、40 行报告无溢出。
  - 探针过程中另确认两项**非缺陷**事实,记录备查:(a) UIA `Invoke` 是**异步投递**,同步读状态会误判为「命令没执行」,必须排空 dispatcher 队列后再断言;(b) WPF-UI `ui:TextBox` 模板自带一个 `Collapsed` 的清除按钮(`Wpf.Ui.Input.RelayCommand<string>`),遍历视觉树时需排除,否则会误判按钮数量。
- **未验证**:100% / 150% 缩放仍只有本机 125%;对话框**在真机有鼠标/键盘交互下**的观感未人工复核(本轮为 UIA 驱动)。

### [E] 修复向导死锁：延迟解析 + 向导第 1 步解耦 + 提权子进程入口接线

- **提交**：与本条记录同一提交
- **分支**：`feature/E-ui`（基线 `main` @ `0ca5ccf`；已本地合入 `feature/B-shell` @ `0682114`，merge `413d33d`，**未推送**）
- **改动原因**：
  1. **死锁（首次启动进不了向导）**：未初始化 → 需要仓库根的契约取不到（`CoreServiceProvider.RequireRepositoryRoot()` 抛 `AppServicesUnavailableException("还没找到仓库位置，请先完成一次初始化。")`）→ 加载器 `TryAdd` 的 `catch (Exception) { return; }` 把异常吞成「组合根缺少以下能力」→ `App.OnStartup` 捕获后 `Shutdown()` → 向导永不可达 → 永远初始化不了。违反 4.1「首次启动进入向导」。
  2. **即使加载器放行，第 1 步也会失败**：`ChooseRootStepViewModel` 无条件读 `Services.Settings`，而 `ISettingsStore` 工厂要 `RequireRepositoryRoot()`（`CoreServiceProvider.cs` L177-L180）。第 1 步本身就是「要建仓库」，设置却存放在仓库里。
  3. **提权链路在真实进程里跑不通**：B 轨已交付 `CoreServiceProvider.RunElevatedApply(string[])`（B 轨报告明确「E 轨接线时用它」），但 App 侧 `--elevated-apply` 分支仍只弹窗说没接上。
  4. **缺能力不做降级假实现**：契约面唯一未交付项 `ILibraryItemEditor`（组合根 L195 仍是 `throw NotYetDelivered("图标仓库治理", "C 轨")`）按验收方裁决**不在 E 侧做假实现**，改为产出 C 轨任务书（`.workbuddy/C轨任务书-ILibraryItemEditor.md`，不入库）。
- **改动内容**：
  1. **`LazyAppServices`（新增，共 202 行）**：实现 `IAppServices`。Core 契约属性在首次访问时经 `Func<Type, object>` 解析，**成功缓存、失败不缓存** —— 这是「向导第 1 步建好仓库后同一契约能重新解析成功」的关键；App 侧端口（`FileSystem` / `Shell` / `FolderPicker` / `Dialogs` / `ElevationPayloads` / `Windows`）构造期直接赋值；`DesktopLinks` 按需构造 `DesktopLinkEditorAdapter(Desktops)`；`CanResolve<T>()`（L164）供探测，不缓存失败、不抛异常。
  2. **`AppServicesLoader`**：
     - L96-L135：新增 `LoadForStartup(string[] args, IWindowHost windows)`，取代启动期 `Load` + `WithWindowHost`；Core 路径返回 `LazyAppServices`，`--services` 路径走 `WithWindowHost`；**仅**在组合根类型不存在或无创建入口时抛异常（未初始化不再是故障）。
     - L137-L180：新增 `TryRunElevatedApply(string[] args, out int exitCode)`，按方法名反射调用 `CoreServiceProvider.RunElevatedApply(string[])`（App 不得引用 `ElevatedApplyRunner`，8.4）。
     - L182-L220：`WithWindowHost` 由 `App.xaml.cs` 私有方法迁入。
     - L222-L274：新增 `ResolveFromCore`，按**接口类型**遍历属性 / 字段 / 无参方法取值（ADR-17：不依赖成员名）。
     - L276-L300：新增 `TryInvoke`，解包 `TargetInvocationException`，保留组合根面向用户的中文文案。
     - 原 `Load(string[])`（L55）保留，供测试兼容。
  3. **`App.xaml.cs`**：
     - L44-L50：`--elevated-apply` 分支由「弹窗说没接上」改为 `TryRunElevatedApply` + `Shutdown(exitCode)`。
     - L63-L70：`_windowHost` 提前创建，改用 `LoadForStartup(args, _windowHost)` 装配。
     - L87-L88：**移除 `OnStartup` 中的 `ShowFloatingBall()`**（悬浮球与主窗口都依赖仓库根），改由启动流程后段创建。
     - L123-L172：`RunStartupFlowAsync` 重构为「健康检查 → 未初始化则**先走向导**（此时不建悬浮球/主窗口）→ 重新检查 → 仍未初始化则提示并 `Shutdown()` → 已初始化才回退 / 建悬浮球 / 显示主窗口」。
     - L177-L194：新增 `TryCheckHealthAsync`，`catch (AppServicesUnavailableException)` 返回 `null`（未初始化不是故障）。
     - `ShowFloatingBall()` 增加 `_ballWindow is not null` 幂等守卫。
  4. **`ChooseRootStepViewModel`**：
     - L161-L173 / L175：新增 `TryReadSettings()` 与 `TryReadCurrentRootPath()`，`catch (AppServicesUnavailableException)` 返回 `null`，显式区分「还没有」与「读到了」。
     - L83：`ApplyLoaded` 改用 `TryReadCurrentRootPath() ?? string.Empty`。
     - L93-L155：`CommitAsync` 顺序调整为 校验路径 → `TryReadSettings()`（可空）→ 冲突判定仅在 `existing is not null` 时进行（否则交给 `RepositoryInitializer` 读本地状态指针判定）→ `Services.Repository.TryInitialize(...)` → **仓库建好后**才读 `Services.Settings.Current` 落盘 `RootPath` / `OriginalDesktopPath`。
  5. **测试**：`LazyAppServicesTests`（新增，共 249 行，7 例）—— 取不到时仅在访问时抛、App 侧端口不依赖仓库、**失败不缓存故后续可成功**、成功会缓存、`DesktopLinks` 转发、`CanResolve` 不缓存失败，以及「未初始化下第 1 步仍能建仓库并落盘设置」。`FakeRepositoryInitializer` 新增 `Initialized` 事件（L754-L768），模拟「仓库建好后本地状态指针才有 rootPath」（ADR-14）。
  6. **`DesktopLinkEditorAdapter`（新增，共 44 行）**：此前端口接线遗留的未提交文件，本次一并入库（`LazyAppServices.DesktopLinks` 依赖它）。
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/Composition/LazyAppServices.cs` | 新增，共 202 行 | 延迟解析的 `IAppServices` |
  | `src/SmartDesktop.App/Services/DesktopLinkEditorAdapter.cs` | 新增，共 44 行 | 端口接线遗留文件入库 |
  | `src/SmartDesktop.App/Composition/AppServicesLoader.cs` | L96-L300 | 新增 `LoadForStartup` / `TryRunElevatedApply` / `WithWindowHost` / `ResolveFromCore` / `TryInvoke` |
  | `src/SmartDesktop.App/App.xaml.cs` | L44-L50、L63-L70、L87-L88、L123-L194 | 提权入口接线、延迟加载、悬浮球延后创建、`TryCheckHealthAsync` |
  | `src/SmartDesktop.App/ViewModels/Wizard/ChooseRootStepViewModel.cs` | L83、L93-L155、L161-L175 | 第 1 步与「仓库是否存在」解耦 |
  | `tests/SmartDesktop.App.Tests/LazyAppServicesTests.cs` | 新增，共 249 行 | 7 例延迟解析不变量 |
  | `tests/SmartDesktop.App.Tests/Fakes/FakeServices.cs` | L754-L768 | `FakeRepositoryInitializer.Initialized` 事件 |
- **回滚方式**：`git revert <hash>`。若需单独回滚：删除 `LazyAppServices.cs` / `DesktopLinkEditorAdapter.cs` / `LazyAppServicesTests.cs` 三个新增文件；`AppServicesLoader.cs` 删除 L96-L300 的五个新成员并还原 L388-L548 的装配分支；`App.xaml.cs` 还原 L44-L50 为原弹窗分支、恢复 `OnStartup` 中的 `ShowFloatingBall()`、还原 L123-L194 为原 `RunStartupFlowAsync`；`ChooseRootStepViewModel.cs` 还原 L83 / L93-L175 为无条件读 `Services.Settings` 的原实现；`FakeServices.cs` 删除 L754-L768。
- **验证**：
  - `dotnet build SmartDesktop.sln`：**0 错误 0 警告**。
  - `dotnet test SmartDesktop.sln`：App **63 通过 / 0 失败**（基线 56 + 新增 7）；Core **251 通过 / 0 失败**（B 轨基线，未回退）。
- **注意事项**：
  1. **未推送**（未获授权）。本分支基于 `main` @ `0ca5ccf` + B-shell `0682114`（本地 merge `413d33d`）；B 轨此后已把 `0682114` 与三条真机验收提交推进进 `main`（现 `66b643a`，领先 `origin/main` 15 个提交、同样未推送），本分支尚未合入这三条（它们只改 DEVLOG）。
  2. **UAC 真机验收已由 B 轨在 `main` 上完成**：`dd4704a`（提权子进程删公共桌面项 15/15 通过）→ `bde86ab`（UAC 弹窗交互确认）→ `66b643a`（R-03 取消路径通过，9.1 与 R-03 全部签收）。本条记录撰写时该结论尚未进入本分支，故正文按当时状态描述。
  3. `ILibraryItemEditor` 仍无实现：链接库页 6 处、桌面页 2 处、向导第 4 步 1 处调用在真实组合根下会抛「图标仓库治理这项能力还没装上」。任务书已产出，待 C 轨交付。
  4. 延迟解析**不得**改为「启动期一次性解析」：失败不缓存是向导能走通的前提。
  5. F 轨（打包安装）按验收方要求继续暂缓。

---

### [E] 文档同步:把 WPF-UI 落地结果写入 8.6 / 8.3 / README

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(独立 worktree)
- **改动原因**:前两条记录只覆盖了 ADR-021、8.2 依赖表、0.3 台账与代码本身,**8.6「WPF 实现约束」、8.3 目录树、README 仍停留在引入 WPF-UI 之前的状态**,与实现不一致。按铁律「代码与文档冲突时以文档为准」,文档缺口必须补齐,否则后续验收会把现状判为缺陷(例如「窗口基类应为 `Window`」「主题应由自建字典提供」)。
- **改动内容**:
  1. **8.6 补 5 条实现约束**:悬浮球保持原生 `Window` 不套 `ui:FluentWindow`(ADR-21 决策 6);主窗口 / 向导 / 对话框用 `ui:FluentWindow`,控件外观由 `ui:ControlsDictionary` 接管、自有样式只作覆盖层;窗口背景效果(Mica / Acrylic)**必须**配合 `ExtendsContentIntoTitleBar=True` + `ui:TitleBar`,否则 WPF-UI 抛 `InvalidOperationException`,模态小窗默认不启用背景效果;主题统一走 `ApplicationThemeManager`,旧画刷键经 `Resources/ThemeBridge.xaml` 以 `DynamicResource` 映射;不引入 MVVM 框架与 DI 容器,且**不因 WPF-UI 放宽**「App 层不得 P/Invoke、不得引用 Core 实现类」约束。
  2. **8.3 目录树**:App 子树补 `Ports/`、`Services/`、`Composition/`、`Converters/`,`Resources/` 说明改为 `Styles / ThemeBridge / Overrides`,`Views/` 标注悬浮球为原生 `Window`、其余三窗口为 `ui:FluentWindow`;`tests/` 补 `SmartDesktop.App.Tests`(9.5);新增 `licenses/`。
  3. **README**:技术栈行补 `WPF-UI 4.3.0(MIT,ADR-21)`;仓库结构补 `tests/SmartDesktop.App.Tests`、`licenses/`、`THIRD-PARTY-NOTICES.md`;「许可」段由「待定」改为「本项目许可:待定 + 第三方组件声明」——**不替项目决定自身许可**。
  4. 本提交**未改任何代码**,`src/` 与 `tests/` 零改动。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L740-L753 | 8.3 目录树:App 子树、tests、licenses 同步实际结构 |
  | `DESIGN.md` | L859-L865 | 8.6 补 5 条 WPF-UI 实现约束(原 5 条保留,未删改) |
  | `README.md` | L6 | 技术栈行补 WPF-UI 4.3.0 |
  | `README.md` | L124-L141 | 仓库结构补 App.Tests / licenses / THIRD-PARTY-NOTICES.md |
  | `README.md` | L164-L168 | 许可段补第三方组件声明 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或按上表行号还原 `DESIGN.md` 与 `README.md`。本条只改文档,回滚不影响编译与测试。
- **验证**:全文检索确认 `WPF-UI` / `ADR-21` 在 0.3 台账、8.2、8.3、8.6、`docs/adr/ADR-021-*.md`、`README.md`、`THIRD-PARTY-NOTICES.md` 七处表述一致;8.6 原有 5 条与 8.2 的 Shell 约束原文未删改;复跑 `dotnet build` 0 错误 0 警告、`dotnet test` 全绿(确认文档改动未影响构建)。

---

### [E] 窗口与控件迁移到 WPF-UI:三窗口换 FluentWindow,按钮 / 输入框换 ui 控件(悬浮球不动)

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(独立 worktree)
- **改动原因**:ADR-21 落地第二步。上一步只切了主题体系,本步把窗口外壳与高频控件换成 WPF-UI,让界面真正获得 Fluent 观感;**悬浮球按 ADR-21 决策 6 保持原生 `Window` 不动**。
- **改动内容**:
  1. 三个窗口根元素 `<Window>` → `<ui:FluentWindow>`,对应 code-behind 基类 `Window` → `FluentWindow`(`using Wpf.Ui.Controls;`)。
  2. **主窗口**启用 Mica + 自绘标题栏:`WindowBackdropType="Mica"` + `ExtendsContentIntoTitleBar="True"`,根 `Grid` 新增第 0 行放 `<ui:TitleBar Grid.Row="0" Title="SmartDesktop" />`,原三行整体下移(健康提示条 0→1、主体 1→2、底部状态条 2→3)。
  3. **向导与对话框不启用 Mica**:WPF-UI 要求背景效果必须配合 `ExtendsContentIntoTitleBar`,模态小窗保留系统标题栏更简单,故只换窗口基类与控件。
  4. 34 个 `<Button>` → `<ui:Button>`(主窗口 25 / 向导 6 / 对话框 2 / 状态条 1),样式映射 `PrimaryButtonStyle`→`Appearance="Primary"`、`SecondaryButtonStyle`→`"Secondary"`、`DangerButtonStyle`→`"Danger"`;6 个 `<TextBox>` → `<ui:TextBox`。`ComboBox` / `CheckBox` / `ProgressBar` 保持 WPF 原生类型(外观由 WPF-UI 控件字典统一改写)。
  5. 对话框「确认」按钮的危险态:由内联 `Style` + `DataTrigger` 改为 `Appearance="{Binding IsDangerous, Converter={StaticResource BoolToAppearance}}"`,新增 `Converters/BoolToAppearanceConverter.cs`(避免依赖 WPF-UI 默认样式键的 `StaticResource` 解析时机)。
  6. 新增 `Resources/Overrides.xaml`(合并在 WPF-UI 字典之后):给 `ui:Button` 补回 `Margin="0,0,8,0"`——原间距由自建按钮样式提供,不补回同一行按钮会贴在一起。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/Views/MainWindow.xaml` | L1-L521 | 根换 `ui:FluentWindow`;Mica + 自绘标题栏;25 个按钮 / 4 个输入框换 ui 控件 |
  | `src/SmartDesktop.App/Views/MainWindow.xaml.cs` | L4、L15 | 新增 `using Wpf.Ui.Controls;`,基类改 `FluentWindow` |
  | `src/SmartDesktop.App/Views/WizardWindow.xaml` | L1-L206 | 根换 `ui:FluentWindow`(无 Mica);6 按钮 / 1 输入框 |
  | `src/SmartDesktop.App/Views/WizardWindow.xaml.cs` | L4、L14 | 同上 |
  | `src/SmartDesktop.App/Views/DialogWindow.xaml` | L1-L146 | 根换 `ui:FluentWindow`(无 Mica);2 按钮 / 1 输入框;确认按钮改转换器绑定 |
  | `src/SmartDesktop.App/Views/DialogWindow.xaml.cs` | L3、L14 | 同上 |
  | `src/SmartDesktop.App/Controls/OperationStatusBar.xaml` | L1-L39 | 1 个按钮换 `ui:Button` |
  | `src/SmartDesktop.App/Converters/BoolToAppearanceConverter.cs` | 新增,共 28 行 | 布尔 → `ControlAppearance`(危险态用 Danger) |
  | `src/SmartDesktop.App/Resources/Overrides.xaml` | 新增,共 16 行 | `ui:Button` 间距覆盖层 |
  | `src/SmartDesktop.App/Resources/Styles.xaml` | L12 | 注册 `BoolToAppearance` 转换器资源 |
  | `src/SmartDesktop.App/App.xaml` | L19-L20 | 末尾合并 `Resources/Overrides.xaml` |
- **回滚方式**:`git revert <本次提交>`;或按上表逐文件还原(三个窗口根元素与 code-behind 基类、按钮 / 输入框标签与 `Appearance`、删除 `Overrides.xaml` 与 `BoolToAppearanceConverter.cs`、去掉 `App.xaml` 末尾字典与 `Styles.xaml` L12)。悬浮球文件本提交未触碰,回滚无影响。
- **验证**:
  - `dotnet build` 0 错误 0 警告;`dotnet test` **App 56 + Core 230 全绿**(测试都在 ViewModel 层,未受控件替换影响)。
  - 运行期冒烟(`--services` 注入内存假实现,不碰真实桌面):主窗口路径进程存活、窗口标题 `SmartDesktop`、stderr 为空;向导路径(`SMARTDESKTOP_FAKE_NOT_INITIALIZED=1`)进程存活、stderr 为空。
  - **踩坑**:首次冒烟直接崩溃——`InvalidOperationException: Cannot apply backdrop effect if ExtendsContentIntoTitleBar is false`(`FluentWindow.OnBackdropTypeChanged`)。即 WPF-UI 用背景效果必须自绘标题栏,主窗口已按此补 `ExtendsContentIntoTitleBar` + `TitleBar`,向导 / 对话框改为不启用 Mica。
  - **未验证**:对话框实际弹出效果(需人工交互触发)、Mica 在 Windows 11 上的实际观感与 Windows 10 降级效果、100% / 150% 缩放布局;9 处 `CardBorderStyle` 的 `Border` 尚未迁到 `ui:Card`(`Card` 是 `ContentControl`,需逐处去掉 `BorderBrush` / `BorderThickness` / `CornerRadius`),留作后续。

---

### [E] 接入 WPF-UI 基础:主题体系切换 + 许可副本(ADR-21 落地第一步)

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(自 `52ac29d` 切出,独立 worktree)
- **改动原因**:按 ADR-21 引入 `WPF-UI` 4.3.0,并按所有者裁决把主题体系改为 WPF-UI 的 `ThemesDictionary` + `ApplicationThemeManager`,替换原先自建的 `Theme.Light.xaml` / `Theme.Dark.xaml` 与字典替换式 `ThemeManager`。本提交只做基础设施与主题,**不改窗口基类与控件**(悬浮球与三窗口的控件迁移另起一条),以便分步验证。
- **改动内容**:
  1. `SmartDesktop.App.csproj` 新增 `<PackageReference Include="WPF-UI" Version="4.3.0" />`(钉死版本:4.2.0 / 4.1.0 / 4.0.x / 3.x 多数被标 deprecated)。
  2. `App.xaml` 合并顺序为 `Resources/Styles.xaml` → `Resources/ThemeBridge.xaml` → `ui:ThemesDictionary` → `ui:ControlsDictionary`;WPF-UI 字典放最后,使其隐式控件样式优先生效,自有带键样式与转换器仍可用。
  3. 新增 `Resources/ThemeBridge.xaml`:把既有 14 个自定义画刷键名映射到 WPF-UI 主题 **Color** 资源,全部 `DynamicResource`,因此主题切换不需要改任何视图;强调色与悬浮球底色保留为应用固定值(WPF-UI 未提供可别名的强调色 Color 资源)。键名已用探针程序对 4.3.0 的 `ThemesDictionary`(443 个键)逐个核验。
  4. 删除 `Resources/Theme.Light.xaml` / `Theme.Dark.xaml`;`Services/ThemeManager.cs` 改为调用 `ApplicationThemeManager.Apply(theme, WindowBackdropType.None, true)`,系统主题仍走注册表读取;主题枚举继续用 `SmartDesktop.Core.Models.AppTheme`(A2 已落地)。
  5. 新增 `THIRD-PARTY-NOTICES.md` 与 `licenses/WPF-UI-LICENSE.md`、`licenses/WPF-UI-ThirdPartyNotices.txt`(直接取自 NuGet 包内文件),满足 MIT 署名要求。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/SmartDesktop.App.csproj` | L18 | 新增 `PackageReference` WPF-UI 4.3.0 |
  | `src/SmartDesktop.App/App.xaml` | L1-L21 | 新增 `xmlns:ui` 与四个合并字典 |
  | `src/SmartDesktop.App/Resources/ThemeBridge.xaml` | 新增,共 35 行 | 旧画刷键名 → WPF-UI 主题资源 |
  | `src/SmartDesktop.App/Resources/Theme.Light.xaml` | 删除(共 20 行) | 由 WPF-UI 主题字典取代 |
  | `src/SmartDesktop.App/Resources/Theme.Dark.xaml` | 删除(共 20 行) | 同上 |
  | `src/SmartDesktop.App/Services/ThemeManager.cs` | L1-L58 | 重写:改用 `ApplicationThemeManager`(原 73 行) |
  | `THIRD-PARTY-NOTICES.md` | 新增,共 14 行 | 第三方组件声明 |
  | `licenses/WPF-UI-LICENSE.md` | 新增,共 21 行 | MIT 许可副本(取自 NuGet 包) |
  | `licenses/WPF-UI-ThirdPartyNotices.txt` | 新增,共 124 行 | WPF-UI 传递依赖声明(取自 NuGet 包) |
- **回滚方式**:`git revert <本次提交>`;或删除 `licenses/`、`THIRD-PARTY-NOTICES.md`、`Resources/ThemeBridge.xaml`,还原 `App.xaml`(去掉 `xmlns:ui` 与两个 WPF-UI 字典)、还原 `ThemeManager.cs` 与两个 `Theme.*.xaml`,并从 csproj 移除 L18 的 `PackageReference`。
- **验证**:
  - `dotnet build` 0 错误 0 警告;`dotnet test` **App 56 + Core 230 全绿**。
  - 运行期冒烟(资源字典只在运行时暴露问题):以 `--services <SmartDesktop.App.Tests.dll>` 注入内存假实现启动,进程存活 12 秒未崩溃,主窗口标题 `SmartDesktop`,随后主动结束进程。
  - **未验证**:浅色 / 深色实际配色观感与 100% / 150% 缩放布局(需人工看图);本提交未改窗口基类与控件,`FluentWindow` / `TitleBar` / `ui:*` 控件的迁移在下一条记录。

---

### [E] 引入 WPF-UI:ADR-021 + DESIGN 8.2 第三方依赖改白名单

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui-fluent`(自 `52ac29d` 切出,独立 worktree;另一路 E 轨工作正在 `sd-eui-wt` 进行,故另开分支避免互相踩踏)
- **改动原因**:项目所有者决定用 [WPF-UI](https://github.com/lepoco/wpfui) 优化现有 UI 观感。8.2 原条款「第三方依赖**仅**允许 `Microsoft.VisualBasic.Core`」与引入第三方 NuGet 冲突,按铁律先改文档再改代码。所有者裁决:8.2 该条款的原始动机是「避免用户装完本程序还要再装第三方依赖」,而 8.7 的单文件自包含发布会把依赖一起打包,**该顾虑不成立**,故改为白名单。
- **改动内容**:
  1. 新增 `docs/adr/ADR-021-wpf-ui-appearance-dependency.md`:核验事实(WPF-UI 4.3.0 / MIT / 包内 `net8.0-windows7.0`,NuGet 判定 `net10.0-windows` 兼容 / net8+ 依赖仅 `WPF-UI.Abstractions >= 4.3.0` / 4.2.0、4.1.0、4.0.x、3.x 多数标 deprecated)、八条决策(白名单、Shell 约束不变、仅限 App 层、保留 MIT 许可副本、依赖必须随单文件发布打包、**悬浮球保持原生 Window**、主题改用 WPF-UI 体系、版本升级须留痕)、备选方案与回滚方式。
  2. `DESIGN.md` 8.2 依赖表「第三方依赖」行改为白名单表述,并在 8.2 补充说明后追加「UI 外观库例外(ADR-21)」段(适用范围、打包前提、悬浮球例外)。
  3. `DESIGN.md` 0.3 台账新增 ADR-21 行。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `docs/adr/ADR-021-wpf-ui-appearance-dependency.md` | 新增,共 64 行 | 第三方 UI 库白名单决策 |
  | `DESIGN.md` | L61 | 0.3 台账新增 ADR-21 行 |
  | `DESIGN.md` | L719 | 8.2「第三方依赖」行改为白名单 |
  | `DESIGN.md` | L724 | 8.2 补充说明后追加「UI 外观库例外(ADR-21)」段 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或按上表行号还原 `DESIGN.md` 三处并删除 ADR-021 文件。本条**只改文档,未改任何代码**,回滚不影响编译与测试。
- **验证**:全文检索确认 `ADR-21` / `ADR-021` 在 0.3 台账、8.2 正文与 `docs/adr/` 三处编号一致;8.2 的 Shell 约束原文保持不变;未触碰 `src/` 与 `tests/` 任何代码(工作区 `git status` 仅含本条涉及文件)。

---

### [E] 同步 main:端口与模型去重,改用 A2 冻结的正式契约

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui`
- **改动原因**:`feature/E-ui` 落后 main 19 个提交。A2 已按 ADR-17 / ADR-18 把 E 轨提出的缺口冻结为 Core 正式契约(`IWindowStyleService` / `ILibraryItemEditor` / `IRepositoryInitializer` 三个接口 + `AppTheme` / `LibraryReconcileReport` 两个模型),E 轨在 `App/Ports` 与 `App/Services` 内的临时定义与正式契约重名,同步后产生歧义引用(CS0104)。
- **改动内容**:
  1. 同步 main(19 个提交);DEVLOG 冲突按提交时间精确归并 —— E 侧条目(18:50:42)插入 main 侧 `df08fdc`(18:58)与 `76dda36`(18:45)之间,两侧条目零丢失,共 33 条。
  2. 删除 3 个已被 Core 契约取代的端口(`App/Ports/IWindowStyleService.cs` / `ILibraryItemEditor.cs` / `IRepositoryInitializer.cs`);删除前逐条比对成员签名,与 Core 版**完全一致**,直接改用 `SmartDesktop.Core.Contracts`。
  3. 删除 `App/Ports/Models/LibraryReconcileReport.cs`,改用 Core 正式模型 —— 字段名不同,适配为 `MissingItems` → `MissingItemIds`、`UnregisteredFiles` → `OrphanFileNames`;Core 版无 `IsClean` 属性,改为在 ViewModel 内显式判空计数。
  4. 删除 `App/Services/ThemeManager.cs` 内的 `AppTheme` 枚举(取值与 Core 版完全一致),统一用 `SmartDesktop.Core.Models.AppTheme`。
  5. `FloatingBallWindow.xaml.cs` 补 `using SmartDesktop.Core.Contracts`。
  6. 假实现补齐 A2 扩展的 `IDesktopService.SetShortcutIds` / `AddShortcuts`(测试侧跟齐契约面 v2)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/Ports/IWindowStyleService.cs` | 删除 27 行 | 改用 Core 契约 |
  | `src/SmartDesktop.App/Ports/ILibraryItemEditor.cs` | 删除 | 改用 Core 契约 |
  | `src/SmartDesktop.App/Ports/IRepositoryInitializer.cs` | 删除 | 改用 Core 契约 |
  | `src/SmartDesktop.App/Ports/Models/LibraryReconcileReport.cs` | 删除 12 行 | 改用 Core 正式模型 |
  | `src/SmartDesktop.App/Services/ThemeManager.cs` | L4、L7-L21 | 删 `AppTheme` 枚举,补 `using SmartDesktop.Core.Models` |
  | `src/SmartDesktop.App/ViewModels/LibraryPageViewModel.cs` | L198-L210 | 字段名适配,`IsClean` 改为显式计数判断 |
  | `src/SmartDesktop.App/Views/FloatingBallWindow.xaml.cs` | L9 | 补 `using SmartDesktop.Core.Contracts` |
  | `tests/SmartDesktop.App.Tests/Fakes/FakeServices.cs` | L245-L271 | `FakeDesktopService` 补 `SetShortcutIds` / `AddShortcuts` |
  | `tests/SmartDesktop.App.Tests/Fakes/FakeServices.cs` | L473 | `NextReconcileReport` 改用无参构造 |
  | `tests/SmartDesktop.App.Tests/LibraryPageViewModelTests.cs` | L177-L181 | 改用对象初始化器 |
- **回滚方式**:`git revert <本次提交>`;或恢复 4 个被删文件,并把 ViewModel / 测试改回旧字段名与 `IsClean` 判断。
- **验证**:`dotnet build` 0 错误 0 警告;`dotnet test` **App 56 通过 + Core 230 通过,均 0 失败**。
- **遗留(端口接线,未完成)**:
  - 剩余 7 个 App 端口仍无真实实现:`IDesktopLinkEditor`、`IElevationPayloadWriter`、`IFileSystemProbe`、`IFolderPicker`、`IShellLauncher`、`IWindowHost`、`IDialogService`(仅此一个已有实现)。
  - `IDesktopLinkEditor` 的职责已被 A2 的 `IDesktopService.SetShortcutIds` / `AddShortcuts` 覆盖(假实现里两者成员已重名),待去重。
  - `IWindowStyleService` / `ILibraryItemEditor` 虽已是 Core 契约,但组合根仍为 `NotYetDelivered`(B 轨 / C 轨未交付),E 轨无法自行补齐。

---
### [C] 实现 ILibraryItemEditor(链接库条目治理)+ links.json 读写门面 + 组合根接线

- **提交**:与本条记录同一提交
- **分支**:`feature/C-sync-editor`
- **改动原因**:`ILibraryItemEditor` 是全仓库唯一未实现的冻结契约(ADR-18 §2),组合根仍是 `throw NotYetDelivered`,E 轨链接库页 / 桌面页 / 向导第 4 步共 9 处调用拿不到实现。按任务书交付五个成员:`Rename` / `GetCommonItemIds` / `TrySetCommon` / `TryCreateShortcut` / `Reconcile`。
- **改动内容**:
  1. 新增内部门面 `LibraryLinksStore`:把 links.json 的进程内锁 + `IJsonStore` 原子写收拢到一处,`LibraryService` 与 `LibraryItemEditor` 共用同一实例,解决两个实例并发「读-改-写」互相丢更新(任务书 §5)。
  2. `LibraryService` 改为走门面:保留公开构造,新增 internal 构造接受门面;各公开方法的 `lock(_sync)` 改为门面 `Update` / `LoadDocument`;`EnsureUniqueFileName` 由 `private static` 改 `internal static` 供 Editor 重命名复用。
  3. 新增 `LibraryItemEditor`(internal,实现 `ILibraryItemEditor`):`Rename` 只改显示名与 links 内文件名(不改 id/target),先 `File.Move` 成功再写 JSON、写失败回滚文件,占用/权限不足不动 JSON,冲突唯一化,条目不存在不抛;`GetCommonItemIds` 返回 `IsCommon` id 集合(含 removed,缺字段按 false);`TrySetCommon(true)` 公共桌面已有同名文件 → 零权限置标记,否则组 `restoreToPublicDesktop` payload(不写 targetDirectory)写到 `%TEMP%` 走提权,成功才写 `isCommon`、失败/取消不写 JSON,`false` 只改标记不动文件;`TryCreateShortcut` 用 `ShellLinkInterop` 生成临时 .lnk → 解析规范化算 id → 重复返回 false → `ILibraryService.Upsert` 落库(默认 `isCommon=false`);`Reconcile` 只标记不删除(missing 写 `isBroken` + orphan 只报告 + `CheckedCount`)。
  4. 组合根接线:`ILibraryItemEditor` 工厂由 `throw` 改为真实装配,与 `ILibraryService` 共用 `ResolveLibraryLinksStore()`;删除已无调用的 `NotYetDelivered`。
  5. 组合根测试更新:`ILibraryItemEditor` 由「未交付抛异常」改为「能取到」;新增 `LibraryItemEditorTests` 覆盖任务书 §7.4 必测清单,提权一律用假 `IElevationService`。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Sync/LibraryLinksStore.cs` | 新增,共 71 行 | links.json 读写门面 |
  | `src/SmartDesktop.Core/Sync/LibraryItemEditor.cs` | 新增,共 476 行 | 契约实现 |
  | `src/SmartDesktop.Core/Sync/LibraryService.cs` | L33-L41 | 新增 internal 构造;各方法改走门面 |
  | `src/SmartDesktop.Core/Sync/LibraryService.cs` | L352 | `EnsureUniqueFileName` 改 `internal static` |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | L167-L171、L196-L203、L221-L236 | 接线 + 共享门面缓存 |
  | `tests/SmartDesktop.Core.Tests/Sync/LibraryItemEditorTests.cs` | 新增,共 445 行 | 治理动作单测 |
  | `tests/SmartDesktop.Core.Tests/Storage/CoreServiceProviderTests.cs` | L81、L85-L98、L159 | 由「未交付」改「已交付」 |
- **回滚方式**:`git revert <hash>`。若需单独回滚:删除 `LibraryLinksStore.cs` / `LibraryItemEditor.cs` / `LibraryItemEditorTests.cs` 三个新增文件;`LibraryService.cs` 还原为改动前(恢复 `_store`/`_linksDirectory`/`_linksFilePath`/`_sync` 与私有 `LoadDocument`/`SaveDocument`,`EnsureUniqueFileName` 还原为 `private static`);`CoreServiceProvider.cs` L196 改回 `throw NotYetDelivered("图标仓库治理", "C 轨")`、L165-L169 还原为 `new LibraryService(_store, RequireRepositoryRoot(), ...)`;`CoreServiceProviderTests.cs` 还原两处断言为「未交付」。
- **验证**:`dotnet build` 0 警告 0 错误;`dotnet test` 全绿,Core 测试 269 通过(基线 251 + 新增 18),无回退。

### [B] 真机验收收官:R-03 取消路径通过(9.1 与 R-03 全部签收)

- **提交**:与本条记录同一提交
- **分支**:`feature/B-shell`
- **改动原因**:上一条(`bde86ab`)已确认 UAC 弹窗正常路径,但 R-03「用户在 UAC 点「否」」的降级路径仍挂起。本轮由用户手动重跑同一探针,第 2 次 UAC 点「否」补齐。
- **改动内容**:**本轮无代码改动**,仅补记真机验收结论。探针仍在 `%TEMP%\sd-b-uac-probe`(仓库外、不提交),链路不变:`ElevationService.RunElevatedAsync` → `runas` → `--elevated-apply` → `CoreServiceProvider.RunElevatedApply`。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | 本条 | 追加本条验收记录 |
- **验证**(2026-12-18 22:33,用户手动运行,UAC 点法 **是 / 否 / 是**):
  - **探针输出与事前按代码推导的预期逐条一致**,断言结果 **4 PASS / 6 FAIL**。此处的 6 条 FAIL **正是 R-03 的验收证据**,不是缺陷:
    | 断言 | 结果 | 解读 |
    | --- | --- | --- |
    | `UAC 未被取消` | FAIL | ✅ 目标项:`IsCancelled=True` |
    | `result 文件已回写` | FAIL | ✅ 子进程从未启动,`ResultFile=(null)` |
    | `逐项结果数量 = 5` | FAIL | ✅ `Operations` 为空,0 项被执行 |
    | `A 已从公共桌面移除` | FAIL | ✅ **A 仍在** —— 取消后无半执行状态 |
    | `B 已从公共桌面移除` | FAIL | ✅ **B 仍在** |
    | `退出码 = 1` | FAIL | ✅ 实为 `1223`(`ERROR_CANCELLED`) |
    | `LOCKED 仍保留` / `OUTSIDE 仍保留` / `整体 IsSuccess = false` / `每个失败项都带原因` | PASS | 正常(后两条对空集合平凡为真) |
  - **返回值**:`IsCancelled=True`、`ExitCode=1223`、`IsSuccess=False`、`ErrorMessage="已取消提权，相关项将保留在公共桌面。"`、`ResultFile=(null)`、`成功 0 / 失败 0`。
  - **日志证据**(`%LOCALAPPDATA%\SmartDesktop\logs\2026-12-18.log`):`14:33:53.531 [INTENT] RunElevated` → `14:33:55.460 [WARN] 用户拒绝了 UAC 提权。`(1.93 s 空档 = 对话框等待用户点「否」),**其后无任何「提权子进程启动」日志** —— 子进程从未被创建,证明取消路径下没有任何操作被偷偷执行。
  - 取消分支由 `ElevationService` 捕获 `Win32Exception`(NativeErrorCode `1223` = `ShellConstants.ErrorCancelled`)返回,**不抛异常**,调用方可直接读 `IsCancelled` 降级(7.5 / R-03);返回对象的 `Operations` 为默认空列表,不会空引用。
  - 清理阶段(第 3 次 UAC 点「是」)正常完成,结束后公共桌面仅剩 `desktop.ini`,无 `SD-UAC-*` 残留。
- **9.1 B 轨验收现状**:
  | 项 | 状态 | 依据 |
  | --- | --- | --- |
  | 切桌面后图标立即刷新 | ✅ 通过 | `e3e3d3c`,19:26 用户肉眼确认 |
  | 提权子进程能删公共桌面项 | ✅ 通过 | `dd4704a` 15/15 |
  | UAC 弹窗交互(正常路径) | ✅ 通过 | `bde86ab`,5.35 s 间隔 + 用户确认 |
  | R-03 取消路径(点「否」) | ✅ **本轮通过** | 本条:`IsCancelled=True` + `1223` + A/B 未被删 + 无子进程启动日志 |
- **回滚方式**:`git revert <hash>`。本条只追加 DEVLOG 记录,不影响任何代码与运行时行为。
- **注意事项**:
  1. 本轮探针断言写的是「正常路径」预期,故取消场景必然 FAIL 6 条;验收判据是 **`IsCancelled=True` + `ExitCode=1223` + `ResultFile=(null)` + A/B 仍在公共桌面** 四条同时成立,而非「全绿」。
  2. 本机 UAC 现处于提示级别(`ConsentPromptBehaviorAdmin=5`、`PromptOnSecureDesktop=0`),**用户已决定保留现状**,本轮无需回滚。

### [B] 真机验收补完:UAC 弹窗交互确认(9.1 全部签收,R-03 仍挂起)

- **提交**:与本条记录同一提交
- **分支**:`feature/B-shell`
- **改动原因**:上一条(`dd4704a`)验收中「提权子进程删除公共桌面项」15/15 全 PASS,但**「UAC 是否真的弹出」未能确认**——本机策略 `ConsentPromptBehaviorAdmin=0` 使管理员提权不弹窗直接授予令牌,用户只看到「窗口一闪即关」。本轮由用户自行调整本机 UAC 策略后重跑同一探针,补齐该项证据。
- **改动内容**:**本轮无代码改动**,仅补记真机验收结论。探针仍在 `%TEMP%\sd-b-uac-probe`(仓库外、不提交),链路与上一条完全一致:`ElevationService.RunElevatedAsync` → `runas` → `--elevated-apply` → `CoreServiceProvider.RunElevatedApply` → `PublicDesktopPathGuard`。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | 本条 | 追加本条验收记录 |
- **验证**(2026-12-18 22:27,用户手动运行,**15/15 断言全 PASS**,与上一条逐项一致):
  - 5 个操作的预期/实际与上一条完全相同:A 成功、LOCKED 失败(`文件被占用或无法移除`)、B 成功、MISSING 失败(`文件不存在`)、OUTSIDE 失败(`路径不在公共桌面目录内`);A/B 确实从公共桌面移除,LOCKED 与 OUTSIDE 确实保留。
  - **UAC 弹窗本次真实出现**(用户肉眼确认),决定性证据是**父进程发起 `runas` 到子进程启动的间隔**:
    | 运行 | `INTENT RunElevated` | `提权子进程启动` | 间隔 | 解读 |
    | --- | --- | --- | --- | --- |
    | 14:17(策略 `ConsentPromptBehaviorAdmin=0`) | `14:17:10.151` | `14:17:11.724` | **1.57 s** | 直接给令牌,无人机交互 |
    | 14:27(本轮,策略 `=5`) | `14:27:05.121` | `14:27:10.474` | **5.35 s** | 空档即 UAC 对话框等待用户点「是」 |
  - 7.7「先写日志再执行」再次得到实证:每个删除动作均为 `INTENT ElevatedRemovePublicDesktopItem` 紧接 `INFO 已从公共桌面移除` 或 `ERROR 文件被占用`;LOCKED 失败带完整堆栈(`IOException: being used by another process`,指向 `ElevatedApplyRunner.cs:line 284`);收尾 `提权子进程结束:exit=1 成功=2 失败=3`。
  - 测试项由探针自行创建并清理,结束后公共桌面仅剩 `desktop.ini`,无 `SD-UAC-*` 残留。
- **本机 UAC 策略变更(用户手动执行,非仓库改动)**:
  | 键(`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System`) | 原值 | 现值 |
  | --- | --- | --- |
  | `ConsentPromptBehaviorAdmin` | `0` | `5` |
  | `PromptOnSecureDesktop` | `0` | `0`(未变) |
  | `EnableLUA` / `FilterAdministratorToken` | `1` / `1` | 未变 |
  - 生效前提已核实:当前账户为内置 `Administrator`(RID 500),但 `FilterAdministratorToken=1` 表示管理员批准模式开启,故调整提示级别有效;会话为本地 `console`(非 RDP),弹窗可正常显示。
  - **回滚方式**(管理员 PowerShell):`reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" /v ConsentPromptBehaviorAdmin /t REG_DWORD /d 0 /f`,`PromptOnSecureDesktop` 本轮未改动无需回滚。回滚后应用 `Get-ItemProperty` 复核为 `0` 即恢复原状。
  - 注:实际落点是 `5` + `PromptOnSecureDesktop=0`(滑块「默认但不调暗桌面」),与建议的 `5` + `1` 略有差异;弹窗行为无差别,安全桌面仅影响是否调暗屏幕。
- **9.1 B 轨验收现状**:
  | 项 | 状态 | 依据 |
  | --- | --- | --- |
  | 切桌面后图标立即刷新 | ✅ 通过 | `e3e3d3c`,19:26 用户肉眼确认 |
  | 提权子进程能删公共桌面项 | ✅ 通过 | `dd4704a` 15/15 + 本条 UAC 弹窗确认 |
  | UAC 弹窗交互(正常路径) | ✅ **本轮通过** | 用户肉眼确认弹窗;5.35 s 间隔佐证 |
  | R-03 取消路径(点「否」) | ⚠️ **仍挂起** | 需再跑一次探针并在第 2 次 UAC 点「否」,预期 `IsCancelled=true` |
- **回滚方式**:`git revert <hash>`。本条只追加 DEVLOG 记录,不影响任何代码与运行时行为。
- **注意事项**:
  1. 「UAC 未弹窗」已确认是本机策略所致,**不是 `ElevationService` 缺陷**;`runas` + `UseShellExecute` 的调用方式与 7.5 一致。
  2. 本机 UAC 现处于提示级别,后续任何软件提权都会弹窗,属正常现象;是否调回 `0` 由用户决定。
  3. 探针的 `--setup` / `--cleanup` 辅助模式用 `runas` 自行提权造测试数据,**不属于产品代码**。

### [B] 真机验收:提权子进程删除公共桌面项(9.1 最后一项)

- **提交**:与本条记录同一提交
- **分支**:`feature/B-shell`
- **改动原因**:B 轨 9.1 真机验收挂起两项,「切桌面后图标立即刷新」已由 `e3e3d3c` 记录通过;「提权子进程能删公共桌面项」长期因需 UAC 交互而未执行。本轮由用户在场手动运行验收探针完成。
- **改动内容**:**本轮无代码改动**,仅补记真机验收结论。验收探针位于 `%TEMP%\sd-b-uac-probe`(仓库外、不提交),跑**真实**提权链路:`ElevationService.RunElevatedAsync` → `runas` → 同一 exe 以 `--elevated-apply` 重启 → `CoreServiceProvider.RunElevatedApply` → `PublicDesktopPathGuard`,不模拟、不绕过任何校验。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | 本条 | 追加本条验收记录 |
- **验证**(2026-12-18 22:17,用户手动运行,**15/15 断言全 PASS**):
  - **payload 含 5 个操作,逐项结果与预期完全一致**:
    | # | 操作 | 预期 | 实际 | 验证点 |
    | --- | --- | --- | --- | --- |
    | 0 | `SD-UAC-A.txt`(公共桌面) | 成功 | 成功 | 基本删除能力 |
    | 1 | `SD-UAC-LOCKED.txt`(父进程 `FileShare.None` 锁住) | 失败 | 失败:`文件被占用或无法移除,已保留在公共桌面` | **单项失败不阻断其余项** |
    | 2 | `SD-UAC-B.txt`(排在失败项之后) | 成功 | 成功 | 失败项未阻断后续项 |
    | 3 | `SD-UAC-MISSING.txt`(不存在) | 失败 | 失败:`文件不存在(可能已被移动或删除)` | 路径守卫拒绝 |
    | 4 | `SD-UAC-OUTSIDE.txt`(临时目录,公共桌面外) | 失败 | 失败:`路径不在公共桌面目录内` | 白名单拒绝,文件未被删 |
  - **提权确实发生**(三条独立证据):① 此前实测非提权写公共桌面 `Permission denied`,本轮 A/B 成功删除;② LOCKED 项报的是 `IOException: being used by another process` 而**非** `UnauthorizedAccessException` —— 提权令牌仍被共享模式拦住,符合预期(提权不能绕过文件占用);③ 失败堆栈指向 `ElevatedApplyRunner.cs:line 284`,确认执行的是 B 轨子进程代码。
  - **7.7「先写日志再执行」得到实证**(`%LOCALAPPDATA%\SmartDesktop\logs\2026-12-18.log`):`14:17:10.151 [INTENT] RunElevated` → `14:17:11.724 提权子进程启动` → 每个删除动作均为 `INTENT ElevatedRemovePublicDesktopItem` 紧接 `INFO 已从公共桌面移除` 或 `ERROR 文件被占用`;失败项带完整堆栈;收尾 `提权子进程结束:exit=1 成功=2 失败=3`。
  - result 文件(`payload.json.result`)五项明细完整回写;退出码 `1`(`ExitPartialFailure`)、整体 `IsSuccess=false`、`IsCancelled=false`,每个失败项均带面向用户的中文原因。
  - 测试项由探针自行创建并清理,结束后公共桌面无 `SD-UAC-*` 残留。
- **未验证**:**UAC 弹窗交互与 R-03 取消路径**。本机 UAC 策略为 `ConsentPromptBehaviorAdmin=0`(**管理员「不提示直接提升」**)、`PromptOnSecureDesktop=0`,`runas` 不弹窗即直接授予管理员令牌,用户观察到的「窗口一闪即关」是提权后的控制台窗口而非 UAC 对话框。该项需把 `ConsentPromptBehaviorAdmin` 调回 `2` 或 `5` 后重跑才能观察,属本机安全策略配置,本轮未擅自更改。
- **回滚方式**:`git revert <hash>`。本条只追加 DEVLOG 记录,不影响任何代码与运行时行为。
- **注意事项**:
  1. 探针的 `--setup` / `--cleanup` 两个辅助模式用 `runas` 自行提权创建 / 清理公共桌面测试项,**不属于产品代码**,仅为验收造数据。
  2. 「UAC 未弹窗」是本机策略所致,**不是 `ElevationService` 缺陷**;`runas` + `UseShellExecute` 的调用方式与 7.5 一致。

### [B] 补齐子进程 moveToFile / restoreToPublicDesktop + 交付 IWindowStyleService

- **提交**:与本条记录同一提交
- **分支**:`feature/B-shell`(基线 `main` @ `0ca5ccf`)
- **改动原因**:
  1. **阻塞 D 轨**:`ElevatedApplyRunner` 此前只有一条判定 —— 非 `moveToLibrary` 一律拒绝,而 D 轨 `FileMigrationService.WritePayload` 已按 ADR-15 生成 `moveToFile` + `targetDirectory`,公共桌面普通文件迁移在真实提权链路里 100% 跑不通。
  2. **ADR-19 已定但无实现**:`restoreToPublicDesktop` 常量已由 A2 落地,全仓库无生产代码调用,C 轨 `ILibraryItemEditor.TrySetCommon` 拿不到提权通道。
  3. **阻塞 E 轨**:ADR-18 §1 已冻结 `IWindowStyleService` 契约,但 `src/` 下无实现类,组合根仍是 `throw NotYetDelivered("悬浮球窗口样式", "B 轨")`。
  4. 组合根需把 `_localState` 注入提权子进程入口,保证子进程读到的仓库白名单根与父进程一致(ADR-14 / ADR-15 第 3 条)。
- **改动内容**:
  1. **`src/SmartDesktop.Core/Shell/RepositoryPathGuard.cs`**(新增,共 334 行):仓库白名单根校验。`TryValidateFileWithinWhitelist` / `TryValidateDirectoryWithinWhitelist` / `TryValidateFileName` 三个入口;白名单固定为 `<root>\links` 与 `<root>\files`,**根来自本地状态指针而非 payload**。与 `PublicDesktopPathGuard` 同构的 4 条防线:绝对路径、禁通配符、禁备用数据流、路径链禁重解析点。目录版允许等于白名单目录本身(D 轨正是往 `<root>\files` 根下搬),文件版不允许。
  2. **`src/SmartDesktop.Core/Shell/ElevatedApplyRunner.cs`**:
     - L242-L262:`ExecuteOperation` 由「单条判定」改为**按 op 三路分派**(`moveToLibrary` / `moveToFile` / `restoreToPublicDesktop`),未知 op 仍一律拒绝。
     - L271-L310:`ExecuteMoveToLibrary` —— **语义与实现逐字保留**(删除语义、`targetName` 只作日志),未随本次改动。
     - L313-L360:`ExecuteMoveToFile` 新增。源侧走 `PublicDesktopPathGuard`(5 条防线不变);目标侧走 `RepositoryPathGuard`;`targetDirectory` 缺失 / 白名单根读不到 / 目标在白名单外 / `targetName` 非纯文件名各自独立拒绝。真实目标 = `targetDirectory` + `targetName`。
     - L370-L443:`ExecuteRestoreToPublicDesktop` 新增,严格按 ADR-19 决策 3~7:不接受 `targetDirectory`(指定即拒绝)、`targetName` 必须纯文件名、**校验方向相反**(源在仓库白名单根内而非公共桌面内)、同名已存在不覆盖且视为成功(幂等)、只复制不写任何 JSON。
     - L448-L497:`MoveFileSafely` —— 同卷 `File.Move`,跨卷 `Microsoft.VisualBasic.FileIO.FileSystem.MoveFile`(7.6);异常后**回查源与目标的实际状态**再判定:源在 → 清残缺目标 + 判失败;源消失且目标完整 → 判成功;两者皆无 → 最高级别告警。绝不"搬一半丢一半"。
     - L501-L520:`ResolveNonConflictingPath` —— 同名冲突加 ` (2)` / ` (3)` 后缀,与 D 轨 `TargetPathResolver` 约定一致。
     - L570-L613:`ExecutionContext` —— 仓库根**惰性读取**,因此 `moveToLibrary` 在指针缺失时仍照常工作。
     - L105 / L114:新增 `RunCore(payloadPath, localState, publicDesktopOverride)`,供测试注入临时公共桌面根,避免碰真实 `C:\Users\Public\Desktop`;`Run(string[])` / `Run(string)` 增加 `LocalStateStore?` 重载。
  3. **`src/SmartDesktop.Core/Shell/WindowStyleService.cs`**(新增,共 160 行):`IWindowStyleService` 实现(ADR-18 §1,签名未改)。`IsWindow` 先验句柄 → 读 `GWL_EXSTYLE` → **按位或只追加不覆盖** → 写回 → **回读校验**目标位(因 `SetWindowLongPtr` 返回 0 既可能是失败也可能是原值为 0)→ `SetWindowPos(SWP_FRAMECHANGED | SWP_NOACTIVATE | ...)` 让样式立即生效(此步失败不推翻已成功的样式写入,只记日志)。32 位进程自动改用 `GetWindowLongW` / `SetWindowLongW`。class 顶部注明 MSDN 链接。
  4. **`src/SmartDesktop.Core/Native/ShellConstants.cs`** L176-L208:新增 `GwlExStyle` / `WsExNoActivate` / `WsExToolWindow` / `SwpNoSize` / `SwpNoMove` / `SwpNoZOrder` / `SwpNoActivate` / `SwpFrameChanged` / `ErrorInvalidWindowHandle`,无魔法数字(8.5)。
  5. **`src/SmartDesktop.Core/Native/ShellNativeMethods.cs`** L22-L25(MSDN 链接)与 L136-L192:新增 `IsWindow` / `GetWindowLongPtrW` / `SetWindowLongPtrW` / `GetWindowLongW` / `SetWindowLongW` / `SetWindowPos`,一律 `LibraryImport`(8.5)。
  6. **`src/SmartDesktop.Core/Composition/CoreServiceProvider.cs`** L194:`IWindowStyleService` 由 `throw NotYetDelivered` 换成 `new WindowStyleService()`;L111-L120:新增 `RunElevatedApply(string[] args)`,把 `_localState` 注入提权子进程入口(App 层不得直接引用 `ElevatedApplyRunner`,8.4)。
  7. **`tests/SmartDesktop.Core.Tests/Shell/ElevatedApplyRunnerTargetTests.cs`**(新增,共 522 行,21 用例):全部用**临时目录冒充公共桌面**,不碰真实公共桌面、不发起提权。覆盖 `moveToFile` 正常移动 / 同名冲突加后缀 / 目标在白名单外 / 目标为仓库根本身 / `targetDirectory` 缺失 / 白名单根读不到 / `targetName` 含目录分隔符 / 源不在公共桌面内;`restoreToPublicDesktop` 正常复制且原文件保留 / 同名幂等不覆盖 / 源在白名单外 / 源在公共桌面内 / 带 `targetDirectory` 被拒 / 5 种非法 `targetName`(`..\`、`..`、含分隔符、通配符、ADS)/ 白名单根读不到;外加未知 op 仍被拒、单项失败不阻断其余项。
  8. **`tests/SmartDesktop.Core.Tests/Storage/CoreServiceProviderTests.cs`** L89-L96 / L150-L158:因 `IWindowStyleService` 已交付,同步把两条"未交付"断言改为"已交付"(该文件归 A 轨,本次为**必要的连带修正**,已在此注明)。
- **验证**:
  - `dotnet build` 0 错误 0 警告;`dotnet test` **251 全绿**(基线 230 + 新增 21)。
  - **真机探针**(`%TEMP%\sd-b-style`,仓库外、不提交):10/10 PASS。建真实 Win32 窗口验证扩展样式确实写入(`0x100` → `0x8000180`),`WS_EX_NOACTIVATE` 与 `WS_EX_TOOLWINDOW` 均置位;重复调用幂等且样式不丢;带 `WS_EX_APPWINDOW` 的窗口原有样式未被覆盖;空句柄与无效句柄均被拒并给出中文文案。
  - **未做**:提权子进程删公共桌面项的真机 UAC 验收 —— 公共桌面当前非提权不可写(`touch` 探测 Permission denied),必须用户在场点 UAC,本轮未执行。
- **回滚方式**:`git revert <hash>`。若需单独回滚某项:删除 `RepositoryPathGuard.cs` / `WindowStyleService.cs` / `ElevatedApplyRunnerTargetTests.cs` 三个新增文件;还原 `ElevatedApplyRunner.cs` L242-L613 为改动前的单条判定版本;`ShellConstants.cs` 删除 L176-L208;`ShellNativeMethods.cs` 删除 L136-L192;`CoreServiceProvider.cs` L194 改回 `throw NotYetDelivered("悬浮球窗口样式", "B 轨")` 并删除 L111-L120。
- **注意事项**:
  1. `moveToFile` 的目标目录必须**已存在**,子进程不创建目录 —— 凭空造目录会让"目标落在哪"变得不可预期。
  2. `restoreToPublicDesktop` 的**校验方向与另两个 op 相反**,后续实现者不要误读成"所有 op 的源都得在公共桌面里"(ADR-19 决策 5)。
  3. `isCommon = true` 由父进程收到成功结果后更新,属 C 轨职责,子进程只做文件复制、不写任何 JSON(ADR-19 决策 6)。
  4. 未新增任何 op 取值;未改任何 Contracts 接口签名。

### [D] 同步 main:切换 A2 正式提权 payload 模型 + 组合根接入桌面与迁移服务

- **提交**:与本条记录同一提交
- **分支**:`feature/D-migration`
- **改动原因**:
  1. A2 已落地 `ElevationPayload` / `ElevationOperation` / `ElevationOperationKinds`,D 轨此前在 `Core/Migration` 内自建临时 DTO(`MigrationElevation*`)以规避「不修改 Core/Models」的约束,现可移除。
  2. 组合根仍把 `IDesktopService` / `IFileMigrationService` 设为 `NotYetDelivered`,D 轨实现已交付但未接线。
  3. ADR-20 重排了 5.6 步骤号,实现侧注释需同步。
- **改动内容**:
  1. `WritePayload` 改用 A2 正式模型;删除 `MigrationElevationOperationKinds` / `MigrationElevationOperation` / `MigrationElevationPayload` 三个临时类型(-50 行)。JSON 形状与原临时 DTO 完全一致(`op` / `sourcePath` / `targetName` / `targetDirectory` / `operations`),子进程反序列化行为不变。
  2. 组合根接入 D 轨实现:`IDesktopService` → `DesktopService`(7 参)、`IFileMigrationService` → `FileMigrationService`(3 参,注入 `IElevationService`);补 `using SmartDesktop.Core.Desktops` / `SmartDesktop.Core.Migration`。
  3. 同步 ADR-20 的 5.6 步骤号:`DesktopService.cs` 6 处、`DesktopServiceTests.cs` 2 处注释 —— 备份 1→3、切换 4→2、归档 2~3→4、删目录 3/4→4、链接库条目保留「3 条」→5。
  4. 更新组合根测试断言:D 轨两契约由「未交付抛异常」改为「能取到」;`IWindowStyleService` / `ILibraryItemEditor` 仍验证未交付不静默降级。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Migration/FileMigrationService.cs` | L358-L372 | `WritePayload` 改用 `ElevationPayload` / `ElevationOperation` / `ElevationOperationKinds.MoveToFile` |
  | `src/SmartDesktop.Core/Migration/FileMigrationService.cs` | 删除原 L578-L627 | 移除三个临时 DTO 类型 |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | L2、L4 | 补 `using SmartDesktop.Core.Desktops` / `Migration` |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | L171-L182 | 两契约由 `NotYetDelivered` 改为真实装配 |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | L72、L220、L259、L268、L277、L524 | 5.6 步骤号注释同步 |
  | `tests/SmartDesktop.Core.Tests/Desktops/DesktopServiceTests.cs` | L159、L223 | 5.6 步骤号注释同步 |
  | `tests/SmartDesktop.Core.Tests/Storage/CoreServiceProviderTests.cs` | L84-L96、L145-L152 | D 轨契约断言改为「能取到」 |
- **回滚方式**:`git revert <本次提交>`;或还原 `WritePayload` 用临时 DTO 并恢复三个类型定义,组合根两契约改回 `NotYetDelivered`,注释步骤号改回旧编号。
- **验证**:`dotnet build` 0 错误 0 警告;`dotnet test` **230 通过 / 0 失败**(main 基线 190 + D 轨 40)。
- **遗留(跨轨缺口,需 B 轨补齐)**:D 生成的 payload 用 ADR-15 的 `moveToFile` op,但子进程 `ElevatedApplyRunner.ExecuteOperation` 当前**只接受 `MoveToLibrary`**,未知 op 一律拒绝;且不处理 `targetDirectory`(ADR-15 要求按本地状态指针校验白名单)。ADR-19 的 `restoreToPublicDesktop` 同样未实现。因此**公共桌面普通文件迁移在真实提权链路中仍跑不通** —— D 侧 payload 已按规范生成,缺的是子进程侧实现。本次未跨轨修改 `Core/Shell/**`。

---

### [B] 健康检查接入本地状态指针:闭合 R-01 与 AC-03 回退链路

- **提交**:与本条记录同一提交
- **分支**:`main`
- **改动原因**:R-01 —— 仓库盘掉线时 `settings.json` 读不到,`HealthService` 只依赖 `ISettingsStore.Current`,回退依据全丢。更严重的是 `RepositoryLayout.IsInitialized(rootPath)` 在卷不可达时必然为 false,`Check()` 会报 `NotInitialized`;而 `HealthReport.RequiresFallback` 定义为 `IsInitialized && (...)`,于是恒为 false,AC-03 的「5 秒内自动恢复系统默认桌面」永远不会触发。ADR-14 已提供本地状态指针 `%LOCALAPPDATA%\SmartDesktop\state.json` 作为离线兜底,此前未接入健康检查。
- **改动内容**:
  1. `HealthService` 构造函数新增可选参数 `LocalStateStore? localState = null`(向后兼容,既有三参调用不受影响);组合根改为注入 `_localState`。
  2. 读取链按 ADR-14 落地:`settings.json` 为权威源、本地指针为只读兜底 —— `rootPath` / `originalDesktopPath` / `currentDesktopId` 均取 `settings ?? 指针`,新增 `NullIfWhiteSpace` 归一辅助。
  3. 修正初始化判定:`isInitialized = layoutReady || (settingsRoot is null && pointerRoot is not null)` —— 仓库盘掉线时布局检查必然失败,但指针仍记录着 rootPath,此时属「已初始化但仓库不可用」,不再误报 `NotInitialized`,`RequiresFallback` 得以置真。
  4. `TryRestoreOriginalDesktop` 的回退目标同样按 `settings ?? 指针` 读取,仓库盘掉线时仍能拿到 `originalDesktopPath`。
  5. `ReadPointer()` 吞掉指针读取异常(按空指针处理并写日志),健康检查不因指针损坏而抛异常。
  6. 检查日志补 `rootSource=settings|pointer|none`,便于排查回退依据来源。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Shell/HealthService.cs` | L36、L42-L59 | 新增 `_localState` 字段与可选构造参数 |
  | `src/SmartDesktop.Core/Shell/HealthService.cs` | L64-L162 | `Check()` 接入指针兜底,修正 `isInitialized` 判定,日志补 `rootSource` |
  | `src/SmartDesktop.Core/Shell/HealthService.cs` | L167-L199 | `TryRestoreOriginalDesktop` 回退目标按 `settings ?? 指针` |
  | `src/SmartDesktop.Core/Shell/HealthService.cs` | L206-L226 | 新增 `ReadPointer()` 与 `NullIfWhiteSpace()` |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | L158-L162 | `IHealthService` 装配注入 `_localState` |
  | `tests/SmartDesktop.Core.Tests/Shell/HealthServiceTests.cs` | L1-L5 | 补 `using SmartDesktop.Core.Storage` |
  | `tests/SmartDesktop.Core.Tests/Shell/HealthServiceTests.cs` | L201-L299 | 新增 3 个用例 |
- **回滚方式**:`git revert <本次提交>`;或移除构造函数的 `localState` 参数与 `_localState` 字段,`Check()` / `TryRestoreOriginalDesktop` 还原为只读 `_settings.Current`,组合根去掉注入。
- **验证**:
  - `dotnet build` 0 错误 0 警告;`dotnet test` **190 通过 / 0 失败**(基线 187 + 新增 3)。
  - 新增用例:仓库盘掉线(UNC 不可达)靠指针判定已初始化并要求回退、掉线时回退依据来自指针、settings 有值时优先于指针。
  - 既有 10 个用例未改动且全部仍通过 —— 不注入指针时行为与改动前完全一致。
- **遗留(需 ADR 澄清,本次未擅自改语义)**:5.5 第 3 步写「恢复 `originalDesktopPath`」,但同一步的通知文案是「已恢复系统默认桌面」;而 3.4 + ADR-14 明确 `originalDesktopPath` 的语义是「回退到上次可用位置」、**不是**系统默认桌面,「恢复系统默认桌面」与卸载还原(AC-06)只用 `systemDefaultDesktopPath`。本次按 5.5 明文实现(用 `originalDesktopPath`)。两者在用户未重定向过桌面时等价;若用户装本程序前已重定向过桌面,则 AC-03 会恢复到其重定向目录而非系统默认。建议走 ADR-21 澄清回退目标字段。

---

### [DOC] 落地 ADR-20:删除桌面时切换前置,修订 5.6 步骤顺序

- **提交**:与本条记录同一提交
- **分支**:`main`
- **改动原因**:D 轨 `fccb53e` 返工把「切换当前桌面」前置到所有变更动作之前,与 5.6 原顺序(切换排在备份与归档之后的第 4 步)冲突。按 SSOT 铁律,代码与文档冲突时以文档为准,故先改文档再收口 D 的实现引用。
- **改动内容**:
  1. 0.3 ADR 台账新增 ADR-20:删除桌面时切换当前桌面**前置**到所有变更动作之前。理由:备份会往 links 写副本、归档会把普通文件移出待删桌面,两者都是变更动作;若它们先执行而切换失败,待删桌面已被改动,「中止删除」名不副实;前置后切换失败时待删桌面零改动,无需回滚。
  2. 5.6 由 5 步重排为 8 步:新增「只读校验」(第 1 步)、「失败中止」(第 6 步)、「重新读取后删条目」(第 7 步);原第 4 步「切换」前置为第 2 步;原备份 / 询问 / 清单项 / 不触碰 files 顺延为第 3 / 4 / 5 / 8 步。
  3. 第 6 步明确归档有失败项时绝不删除桌面文件夹(否则丢数据);第 7 步明确删除 JSON 条目前必须重新读取,因切换动作已改写 `currentDesktopId`,用旧快照覆盖会把刚切换成功的当前桌面改回被删桌面。
  4. 节末加注:步骤编号按 ADR-20 重排,实现侧引用旧步骤号的注释须同步更新(D 轨 `DesktopService.cs` 4 处、`DesktopServiceTests.cs` 2 处,待 D 轨同步 main 时一并处理)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L60 | ADR 台账新增 ADR-20 |
  | `DESIGN.md` | L436-L449 | 5.6 由 5 步重排为 8 步,切换前置为第 2 步 |
- **回滚方式**:`git revert <本次提交>`;或删除 L60 的 ADR-20 行,并将 L436-L449 还原为原 5 步顺序(备份 / 询问 / 清单项 / 切换 / 不触碰 files)。
- **验证**:
  - 与 D 轨实现逐条对照:`DesktopService.Delete` 实际顺序为「只读校验 → 切换(仅当删的是当前桌面)→ 备份 .lnk → 归档 → 删目录 → 重新读取后删条目」,与新 5.6 的第 1 / 2 / 3 / 4 / 5 / 7 步一致。
  - 新增的「备份不全中止」「归档失败中止」对应实现中的两处中止分支。
  - 全文检索确认 DESIGN.md 内无其他位置引用 5.6 步骤号,重排不影响其他章节。
  - 本改动不含代码,不涉及 `dotnet build` / `dotnet test`。

---

### [C] 修正测试断言:目标路径比较改为大小写不敏感(OrdinalIgnoreCase)

- **提交**:与本条记录同一提交
- **分支**:`feature/C-sync`
- **改动原因**:Shell Link API 返回的目标路径可能与测试构造路径大小写不一致(Windows 路径语义不区分大小写),三处对原始 `ShortcutInfo.TargetPath` 的 `Assert.Equal` 用大小写敏感比较,在部分环境误报失败。
- **改动内容**:三处断言改用 xUnit 的 `ignoreCase: true`(内部即 `StringComparer.OrdinalIgnoreCase`);不改生产代码,`ShortcutInfo.TargetPath` 保留原始路径行为。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `tests/SmartDesktop.Core.Tests/Shortcuts/ShortcutParserTests.cs` | L172 | `Parse_ValidLnk_ExtractsFields` 目标路径比较加 `ignoreCase: true` |
  | `tests/SmartDesktop.Core.Tests/Shortcuts/ShortcutParserTests.cs` | L191 | `Parse_FolderTarget_SetsIsFolder` 同上 |
  | `tests/SmartDesktop.Core.Tests/Sync/DesktopLinkSynchronizerTests.cs` | L89 | `Synchronize_OverwritesManifestItemWithDifferentContent` 同上 |
- **回滚方式**:`git revert <本次提交>`;或将三处 `ignoreCase: true` 参数删除还原为大小写敏感比较。
- **验证**:`dotnet build` 0 错误 0 警告;`dotnet test` 141 通过 / 0 失败。
### [D] 返工:切换前置到所有变更动作之前(keepFiles=true 归档不得早于切换)

- **提交**:与本条记录同一提交
- **分支**:`feature/D-migration`
- **改动原因**:验收方第二轮审查指出:`keepFiles=true` 时**归档早于切换**。上一版顺序是
  "备份 → 归档 → 切换 → 删目录",若切换失败,待删桌面目录与清单虽保留,普通文件却已被移入 `files`,
  与"中止删除、原状保持"的承诺不符;且新增的切换失败用例只覆盖了 `keepFiles:false`。
- **改动内容**:`Delete` 改为 **只读校验 → 切换(仅当删的是当前桌面) → 备份 .lnk → 归档 → 删目录 → 重新读取后删条目**。
  切换之前**不做任何变更动作**(不备份、不归档、不删),因此切换失败时待删桌面零改动:
  目录、其中的文件、links、JSON 条目、两个 `currentDesktopId` 全部原样,**无需回滚**。
  切换成功之后的各步若失败仍中止删除:待删桌面目录与 JSON 条目保留,当前桌面已切到备用桌面
  (有效且安全的状态),异常消息里明确写出。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | L21-L44 | 类注释改为完整的新顺序说明 + 理由 |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | L202-L286 | `Delete` 把切换块前移到备份/归档之前;备份/归档的异常消息补"当前桌面已切换"提示 |
  | `tests/SmartDesktop.Core.Tests/Desktops/DesktopServiceTests.cs` | L326-L367 | 新增:`keepFiles=true` + 切换失败 → 文件仍在原桌面、files 无归档子目录、links 无新副本 |
  | `tests/SmartDesktop.Core.Tests/Desktops/DesktopServiceTests.cs` | L368-L394 | 新增:`keepFiles=true` + 当前桌面 → 切换成功后归档并删除的完整路径 |
  | `tests/SmartDesktop.Core.Tests/Desktops/DesktopServiceTests.cs` | L395-L425 | 新增:切换成功后归档失败 → 中止删除、待删桌面保留、当前桌面已切到备用桌面 |
- **回滚方式**:`git revert <本提交>`;会退回"备份 → 归档 → 切换"的顺序(审查已判定不安全),回滚前请确认。
- **验证**:`dotnet build` 0 错 0 警告;Desktops 定向测试 26 通过。
- **遗留**:本轮顺序与 DESIGN 5.6 的步骤文字仍不一致(5.6 写作"备份 → 询问 → 归档/删除 → 切当前桌面"),
  按项目规则须由 DOC 轨先出 ADR-20 更新设计,再由 D 轨做代码收口。D 轨不写 `docs/**`,草稿已提交给验收方。

### [D] 集成:切换到 B2 统一日志入口 AppLog(7.7),删除 D 轨临时 MigrationLog

- **提交**:与本条记录同一提交
- **分支**:`feature/D-migration`(已 rebase 到 `main` = `de20c91`)
- **改动原因**:B2 的 `Core/Diagnostics/AppLog`(7.7 统一日志入口)已随 `2ec4585` 进入 main。
  D 轨任务书约定"B2 未落地时先用自己目录内的最小抽象,B2 进 main 后统一切换"——现在兑现,
  避免全程序集出现两套日志入口。
- **改动内容**:33 处日志调用改为 `AppLog.*` + `AppLogCategories.Migration` / `AppLogCategories.Desktops`;
  删除 D 轨临时实现 `Core/Migration/MigrationLog.cs`。语义不变:破坏性操作仍**先写意图日志再执行**,
  日志失败不阻断业务;`AppLog.Error` 现在记录完整堆栈(7.7 要求),比临时实现只记类型与消息更完整。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Migration/FileMigrationService.cs` | 全文 8 处 | `MigrationLog.*` → `AppLog.*(AppLogCategories.Migration, …)`,补 `using SmartDesktop.Core.Diagnostics` |
  | `src/SmartDesktop.Core/Migration/FileMover.cs` | 全文 7 处 | 同上 |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | 全文 18 处 | `MigrationLog.*` → `AppLog.*(AppLogCategories.Desktops, …)` |
  | `src/SmartDesktop.Core/Migration/MigrationLog.cs` | 全文 84 行 | **删除**(职责由 `Core/Diagnostics/AppLog` 承担) |
- **回滚方式**:`git revert <本提交>`(会恢复临时 `MigrationLog` 与 33 处调用)。
- **验证**:`dotnet build` 0 错 0 警告;`dotnet test` **191 通过**(rebase 后含 main 的 B2 Diagnostics 用例),失败 0。
- **说明**:本次改动只落在 D 轨拥有的 `Core/Migration/**` 与 `Core/Desktops/**` 内,
  **未新建也未修改** `Core/Diagnostics/**`(归 B 轨)。

### [D] 审查修复:删除当前桌面改为"先切换后删除";公共桌面路径读不到时中止计划;清单写入成员对齐 ADR-18

- **提交**:与本条记录同一提交
- **分支**:`feature/D-migration`(基线 `main` = `bbf2be1`)
- **改动原因**:验收方审查 `27aff9f` 提出两项数据安全阻塞问题,另有一项与新冻结的 ADR-18 签名不一致:
  1. **删除当前桌面的顺序**:`Delete` 先删目录、后切备用桌面,切换失败只记日志。系统桌面路径与两个
     `currentDesktopId` 会指向一个已删除的目录,且调用方收不到失败(`Delete` 无返回值)。不满足 5.6
     "删除当前桌面后切到默认/剩余桌面"的预期。
  2. **公共桌面路径读取失败静默降级**:`TryGetPublicDesktopPath()` 返回 `null` 后,`RequiresElevation`
     一律为 `false`,公共桌面项在 `Execute` 期按普通文件移动,绕过提权与目标白名单校验(7.5 / ADR-15)。
  3. **ADR-18 §3 冻结签名**:清单写入成员应为 `SetShortcutIds(string, IReadOnlyCollection<string>)` 与
     `AddShortcuts(string, IReadOnlyCollection<string>)`(复数、批量,以 E 轨端口为准);原实现是 ADR-17 的
     `IEnumerable<string>` + 单数 `AddShortcut(string, string)`。
- **改动内容**:
  - `Delete`:切换前置。备份 .lnk → 归档 → **删的是当前桌面则先切备用桌面并确认成功** → 才删目录 → 重新读取
    `desktops.json` 再移除条目(避免用删除前的旧快照覆盖 `SwitchTo` 刚写入的 `currentDesktopId`)。
    切换失败 / 无可切换桌面 → 抛异常中止,**旧目录、JSON 条目与设置全部保持原样**。
  - `FileMigrationService`:`IKnownFolderService` 改为**必填**依赖;读不到公共桌面路径时不再静默降级,
    只放行"能证明在用户桌面之下"的源根,其余一律抛 `InvalidOperationException` 中止计划(计划期只读,不动文件)。
  - `DesktopService`:清单写入成员改为 ADR-18 冻结签名。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | L21-L34 | 类注释补"先切换、后删除"的理由 |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | L192-L265 | `Delete` 改为切换前置 + 失败中止 + 重新读取后删条目 |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | L356-L419 | `SetShortcutIds` / `AddShortcuts` 改为 ADR-18 冻结签名 |
  | `src/SmartDesktop.Core/Migration/FileMigrationService.cs` | L34-L80 | `knownFolders` 改为必填(两个构造都校验) |
  | `src/SmartDesktop.Core/Migration/FileMigrationService.cs` | L87-L102 | `Plan` 读不到公共桌面路径时走 `EnsureRootsProvablyNotPublic` |
  | `src/SmartDesktop.Core/Migration/FileMigrationService.cs` | L497-L575 | 新增 `TryGetUserDesktopPath` / `EnsureRootsProvablyNotPublic`;`IsUnderPublicDesktop` 泛化为 `IsUnderDirectory` |
  | `tests/SmartDesktop.Core.Tests/Migration/MigrationFakes.cs` | L34-L70 | fake 增 `ThrowOnGetPublicDesktop` / `ThrowOnGetDesktop` / `BeforeSetDesktopPath` |
  | `tests/SmartDesktop.Core.Tests/Migration/FileMigrationServiceTests.cs` | L34-L41 | 新增 `CreateService` 统一注入 fake 已知文件夹 |
  | `tests/SmartDesktop.Core.Tests/Migration/FileMigrationServiceTests.cs` | L102-L160 | 新增 3 个用例:公共桌面路径读失败中止 / 只扫用户桌面照常 / 两个路径都读不到中止 |
  | `tests/SmartDesktop.Core.Tests/Desktops/DesktopServiceTests.cs` | L264-L341 | 新增 3 个用例:先切换成功再删目录 / 切换失败中止且原状保留 / 最后一个桌面中止 |
  | `tests/SmartDesktop.Core.Tests/Desktops/DesktopServiceTests.cs` | L451-L471 | `AddShortcut` 用例改为批量 `AddShortcuts` |
- **回滚方式**:`git revert <本提交>`;或按上表逐文件 `git checkout <上一提交> -- <路径>`。
  `Delete` 回滚会恢复"先删后切"的旧行为(审查已判定不安全),回滚前请确认。
- **验证**:`dotnet build` 0 错 0 警告;`dotnet test` **183 通过**(上一版 177 + 本次新增 6),失败 0。
- **遗留**:5.6 的步骤文字仍把"切到默认/剩余桌面"列在删除之后,本次按"结果要求"实现为切换前置;
  是否需要 ADR 订正 5.6 的步骤顺序,由 DOC 轨裁决(D 轨不写 `docs/**`)。

### [D] 实现 IFileMigrationService 与 IDesktopService(迁移归档 + 桌面增删改查切换)

- **提交**:与本条记录同一提交
- **分支**:`feature/D-migration`(基线 `main` = `bbf2be1`)
- **改动原因**:D 轨任务书(`docs/wave2/D-TRACK-BRIEF.md`)。`IFileMigrationService`(4.3 / 7.6)此前无实现;
  `IDesktopService` 按 ADR-10 归 D 轨实现(5.3 切换、5.6 删除归档);ADR-17 追加的清单写入成员
  `SetShortcutIds` / `AddShortcut` 由 D 轨实现。
- **改动内容**:
  1. **迁移基础设施**:
     - `LongPath`:7.8 统一 `\\?\` 前缀(含 UNC → `\\?\UNC\`),以及等价判断与去前缀。
     - `TargetPathResolver`:4.3 同名冲突加 ` (2)` / ` (3)` 序号;冲突判定同时覆盖磁盘已有项与
       **本次计划内已分配的目标名**(两个源目录各有同名文件时不会互相覆盖)。
     - `FileMover`:7.6 同卷 `File.Move` / `Directory.Move`,跨卷 `Microsoft.VisualBasic.FileIO.FileSystem`;
       **失败后回查源是否仍在** —— 源在则判失败且保留原文件、清理本次产生的残缺目标;
       源已消失而目标完整则判成功;两者皆无则给最高级别告警。移动原语抽成
       `IFileMoveBackend` / `PhysicalFileMoveBackend`,使"跨卷搬到一半失败"可在单卷测试机上验证。
     - `MigrationSnapshot`:4.7 状态快照 + 反向回退;**原路径被占用时提示且不覆盖**。
     - `MigrationLog`:7.7 破坏性操作先写意图日志;按任务书约定只在 D 轨自己目录内提供最小实现,
       **未新建 `Core/Diagnostics/**`**(归 B2 轨)。
  2. **`FileMigrationService`**:
     - `Plan`:只读扫描非 `.lnk` 项,`.url` 单列为 `NetworkShortcut`,默认全选可逐项取消;
       公共桌面项标 `RequiresElevation`;计划阶段即分配好不冲突的 `PlannedTargetPath`。
     - `Execute`:按**每项的 `PlannedTargetPath`** 落盘(ADR-17 记载的 E 轨实现假设);
       单项失败不中断整批;公共桌面项合并为一次提权 payload(ADR-15 的 `moveToFile` + `targetDirectory`);
       UAC 被拒 → `IsCancelled` → 该项降级为"留在公共桌面"(R-03);无提权能力时同样降级,绝不绕过权限。
  3. **`DesktopService`**:
     - `Create` 按 ADR-12 定名(显示名可重名、目录名唯一加序号、`新建桌面n` 取最小可用 n、
       保留名 `links` / `files` / `.smartsd` 避开);默认清单取当前桌面(以 settings 为准,3.3)。
     - `Rename` 只改显示名不动目录名(3.1)。
     - `Delete` 严格按 5.6 顺序:备份全部 `.lnk` 进 links(`ILibraryService.Upsert` 并记录来源路径)
       → `keepFiles` 为真则归档非快捷方式文件到 `files\<同名>`(已存在加时间戳后缀)
       → 删桌面文件夹与 JSON 条目 → 删的是当前桌面则切默认桌面。
       **备份或归档有失败项时抛 `IOException` 中止删除**,避免丢数据。文件仓库桌面不可删除。
     - `SwitchTo` 严格按 5.3 六步:校验(存在且可写,用即建即删探针)→ C 轨 `DesktopLinkSynchronizer`
       同步 → B 轨 `TrySetDesktopPath` → B 轨刷新(**不重启 explorer**)→ 更新**两个** `currentDesktopId`
       → 第 3 / 4 步失败时把桌面路径改回切换前的值。
     - `SetShortcutIds` / `AddShortcut`:写清单落盘;当前桌面受影响时立即同步一次(2.3 治理流)。
     - `desktops.json` 状态为 `Corrupted` / `UnsupportedVersion` 时拒绝写入,不覆盖原文件(3.5)。
- **涉及文件**(全部为新增):
  | 文件 | 行数 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Migration/MigrationLog.cs` | 新增,共 84 行 | 7.7 最小日志入口(不新建 `Core/Diagnostics`) |
  | `src/SmartDesktop.Core/Migration/LongPath.cs` | 新增,共 109 行 | 7.8 `\\?\` 长路径前缀 |
  | `src/SmartDesktop.Core/Migration/TargetPathResolver.cs` | 新增,共 68 行 | 4.3 同名冲突序号 |
  | `src/SmartDesktop.Core/Migration/FileMover.cs` | 新增,共 332 行 | 7.6 同卷 / 跨卷移动 + 失败保留原文件 |
  | `src/SmartDesktop.Core/Migration/MigrationSnapshot.cs` | 新增,共 108 行 | 4.7 状态快照与回退 |
  | `src/SmartDesktop.Core/Migration/FileMigrationService.cs` | 新增,共 566 行 | `IFileMigrationService` 实现 + ADR-15 payload 形状 |
  | `src/SmartDesktop.Core/Desktops/DesktopService.cs` | 新增,共 750 行 | `IDesktopService` 实现 + ADR-17 两成员 |
  | `tests/SmartDesktop.Core.Tests/Migration/MigrationFakes.cs` | 新增,共 181 行 | D 轨自用假实现(不引入 Mock 框架) |
  | `tests/SmartDesktop.Core.Tests/Migration/FileMigrationServiceTests.cs` | 新增,共 328 行 | 迁移 12 个用例 |
  | `tests/SmartDesktop.Core.Tests/Desktops/DesktopServiceTests.cs` | 新增,共 438 行 | 桌面 19 个用例 |
- **未改动**:`Core/Contracts/**`、`Core/Models/**`、`Core/Native/**`、`Core/Diagnostics/**`(未新建)、
  `App/**`、`SmartDesktop.Core.csproj`(见下方说明)。
- **`Microsoft.VisualBasic.Core` 依赖说明**:任务书允许在 `Core.csproj` 加一条 `PackageReference`。
  实测 **NuGet 上不存在 `Microsoft.VisualBasic.Core` 这个包 ID**(404),而
  `Microsoft.VisualBasic.Core.dll` 已随 .NET 10 共享框架(`Microsoft.NETCore.App.Ref`)提供,
  `Microsoft.VisualBasic.FileIO.FileSystem` 在 `net10.0-windows` 下可直接引用且编译通过。
  因此**未修改 csproj**,A2 轨无需再处理这一条。
- **回滚方式**:全部为新增文件,`git revert <hash>` 或直接删除上表 10 个文件即可;
  未修改任何既有文件,回滚不会影响 A / B / C 三轨的交付。
- **验证**:
  - `dotnet build`:**0 错误 0 警告**。
  - `dotnet test`:**177 通过 / 0 失败**(基线 146 + D 轨 31)。
  - 破坏性场景(同名冲突、跨卷失败保留原文件、文件被占用、Delete 备份与归档、SwitchTo 回滚)
    **全部在临时目录构造,未触碰真实桌面**;系统桌面路径与 Shell 刷新走假实现,未改动真实系统状态。
- **四项自检**:
  - 未越界写入他轨目录:仅写 `Core/Migration/**`、`Core/Desktops/**` 与对应测试子目录。
  - 未引入第三方依赖:`csproj` 未改动。
  - App 层无 P/Invoke:未触碰 `App/**`;D 轨目录内无任何 P/Invoke / COM 声明。
  - Core 未引用 WPF 命名空间。

### [A2] 契约面 v2 落地:四个契约文件 + 模型扩展 + 本地状态指针 + 仓库初始化 + 组合根

- **提交**:与本条记录同一提交
- **分支**:`feature/A2-contract-v2`(基线 `main` = `de20c91`)
- **改动原因**:ADR-18 已冻结契约面 v2 的签名(9.2 第三步完成),A2 追加波次要把它落成真实文件,并补齐其他轨等待的模型与存储能力:ADR-14 的本地状态指针、ADR-15 的提权目标目录、ADR-19 的新 op、ADR-11 的组合根。
- **改动内容**:
  1. **契约面 v2 四个文件**:新增 `IWindowStyleService`(B 轨实现)、`ILibraryItemEditor`(C 轨实现)、`IRepositoryInitializer`(A2 实现);`IDesktopService` 末尾追加 `SetShortcutIds` / `AddShortcuts`(D 轨实现)。签名与 ADR-18 逐字一致,v1 的 11 个接口一字未改。
  2. **模型**:`LibraryItem` 增 `isCommon`;`AppSettings` 补 6 个字段(theme / uiLanguage / startupDelaySeconds / systemDefaultDesktopPath / restoreLastDesktopOnStartup / `floatingBall.placement`)并按 3.4 示例重排字段顺序;新增 `AppTheme`、`FloatingBallPlacement`、`LibraryReconcileReport`、`LocalStateSnapshot`;`ElevationOperation` 增可选 `targetDirectory`;`ElevationOperationKinds` 增 `moveToFile` 与 `restoreToPublicDesktop`。
  3. **存储**:新增 `LocalStateStore`(ADR-14 本地状态指针,读写 `%LOCALAPPDATA%\SmartDesktop\state.json`)与 `RepositoryInitializer`(4.2 建 `links` / `files` / `.smartsd` 与三份初始 JSON,失败回滚不留半成品,重复执行不覆盖已有文件);`JsonStore` 新增 `PreventSchemaDowngrade` 开关,磁盘版本更高时拒绝覆盖;`SettingsStore` 保存后刷新指针。
  4. **组合根**:新增 `Core/Composition/CoreServiceProvider`(ADR-11),按 ADR-17 的加载器契约以无参构造 + public 契约接口成员暴露能力;B / C / D 轨尚未交付的四个契约取值时抛面向用户的 `AppServicesUnavailableException`,不静默降级。
  5. **测试**:新增 6 个测试文件 / 33 个用例(契约签名逐字核对、模型默认值与往返、指针读写、仓库初始化、防降级、组合根反射装配),归 `tests/SmartDesktop.Core.Tests/Models/` 与 `/Storage/`(9.5)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Contracts/IWindowStyleService.cs` | 新增,共 14 行 | 悬浮球窗口样式契约 |
  | `src/SmartDesktop.Core/Contracts/ILibraryItemEditor.cs` | 新增,共 31 行 | 链接库条目治理契约 |
  | `src/SmartDesktop.Core/Contracts/IRepositoryInitializer.cs` | 新增,共 14 行 | 仓库初始化契约 |
  | `src/SmartDesktop.Core/Contracts/IDesktopService.cs` | L40-L49 | 追加 `SetShortcutIds` / `AddShortcuts` |
  | `src/SmartDesktop.Core/Models/AppSettings.cs` | L9、L34-L64 | 补 6 个字段并按 3.4 示例重排顺序 |
  | `src/SmartDesktop.Core/Models/AppTheme.cs` | 新增,共 14 行 | 主题枚举 |
  | `src/SmartDesktop.Core/Models/FloatingBallPlacement.cs` | 新增,共 19 行 | 悬浮球摆放位置 |
  | `src/SmartDesktop.Core/Models/LibraryReconcileReport.cs` | 新增,共 18 行 | 轻量对账报告 |
  | `src/SmartDesktop.Core/Models/LocalStateSnapshot.cs` | 新增,共 28 行 | 本地状态指针内容 |
  | `src/SmartDesktop.Core/Models/LibraryItem.cs` | L62-L65 | 增 `isCommon` |
  | `src/SmartDesktop.Core/Models/FloatingBallSettings.cs` | L14-L17 | 增 `placement` |
  | `src/SmartDesktop.Core/Models/ElevationOperation.cs` | L21-L27 | 增可选 `targetDirectory` |
  | `src/SmartDesktop.Core/Models/ElevationOperationKinds.cs` | L14-L19 | 增 `moveToFile` / `restoreToPublicDesktop` |
  | `src/SmartDesktop.Core/Storage/LocalStateStore.cs` | 新增,共 82 行 | ADR-14 本地状态指针 |
  | `src/SmartDesktop.Core/Storage/RepositoryInitializer.cs` | 新增,共 141 行 | 4.2 仓库初始化 |
  | `src/SmartDesktop.Core/Storage/JsonStore.cs` | L24-L25、L111-L115、L168-L204 | 防降级检查 |
  | `src/SmartDesktop.Core/Storage/JsonStoreOptions.cs` | L31-L40 | 增 `PreventSchemaDowngrade` 开关 |
  | `src/SmartDesktop.Core/Storage/SettingsStore.cs` | L2、L19、L26、L29、L36、L68-L82 | 保存后刷新指针 |
  | `src/SmartDesktop.Core/Composition/CoreServiceProvider.cs` | 新增,共 180 行 | 组合根 |
  | `src/SmartDesktop.Core/Composition/AppServicesUnavailableException.cs` | 新增,共 14 行 | 缺项异常 |
  | `tests/SmartDesktop.Core.Tests/Models/ContractSignatureTests.cs` | 新增,共 89 行 | 契约签名逐字核对 |
  | `tests/SmartDesktop.Core.Tests/Models/ContractSurfaceV2ModelTests.cs` | 新增,共 154 行 | 模型默认值与往返 |
  | `tests/SmartDesktop.Core.Tests/Storage/LocalStateStoreTests.cs` | 新增,共 75 行 | 指针读写 |
  | `tests/SmartDesktop.Core.Tests/Storage/RepositoryInitializerTests.cs` | 新增,共 74 行 | 仓库初始化 |
  | `tests/SmartDesktop.Core.Tests/Storage/JsonStoreDowngradeTests.cs` | 新增,共 38 行 | 防降级覆盖 |
  | `tests/SmartDesktop.Core.Tests/Storage/CoreServiceProviderTests.cs` | 新增,共 133 行 | 组合根加载器契约 |
- **回滚方式**:`git revert <本条提交 hash>` 整体撤销;契约文件、组合根与测试为新增,删除即可;模型与存储的局部改动按上表行号还原。
- **验证**:
  - `dotnet build` 0 错 0 警告;`dotnet test` **187 全绿**(基线 154 + 新增 33)。
  - `ContractSignatureTests` 用反射逐个核对四个契约的方法名、参数类型、参数名与返回类型,与 ADR-18 逐字一致。
  - `AppSettings` 字段顺序与 3.4 示例一致;旧数据缺新字段时按默认值读取(有专门用例)。
  - 组合根按 ADR-17 的加载器契约反射取值:已交付的契约可取到,未交付的 4 个按"缺项"处理而不静默降级。
  - 写入边界核对:`git status` 只含 `Core/Contracts` / `Core/Models` / `Core/Storage` / `Core/Composition` 与 `tests/.../Models` / `tests/.../Storage`,未触碰 B / C / D / E 轨文件。
  - 未 push origin;合入 main 由验收方推进。
### [DOC] B 轨真机验收第 1 项通过:切桌面后图标立即刷新(用户肉眼确认)

- **提交**:与本条记录同一提交
- **分支**:`main`(验收方推进)
- **改动原因**:上一条验收记录(`8f0e896`)中的「肉眼确认」一项待用户回答;用户于 2026-12-18 19:26 确认「立刻刷新了」,B 轨 9.1 真机验收第 1 项据此判定通过。
- **改动内容**:
  1. `DESIGN.md` 9.1 的 B 轨验收列标注真机验收进度:切桌面后图标立即刷新 **已通过(2026-12-18)**;提权子进程能删公共项 **待 UAC 交互**。
  2. 本条为 `8f0e896` 的结论补记,原记录不改写(DEVLOG 只增不删)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L898 | 9.1 B 轨验收列标注真机验收进度 |
  | `DEVLOG.md` | L65-L82 | 本条结论补记 |
- **回滚方式**:`git revert <本条提交 hash>`;本条只改文档标注,不影响代码与运行时行为。
- **验证**:
  - 机械证据已在 `8f0e896` 记录:`SetDesktopPath 成功` ×2、`Shell 刷新完成(SHCNE_ASSOCCHANGED + WM_SETTINGCHANGE 广播完成=True)` ×2、`ForceRefresh 投递 F5 完成 down=True up=True` ×2、注册表两处恢复为 `E:\personalProjects\便捷桌面实验目录\Agent`。
  - 肉眼证据:用户在切出的 20 秒窗口内确认桌面图标**立刻刷新**为探针目录中的两个文件。
  - 9.1 B 轨真机验收由 2 项待做变为 **1 项已过、1 项待 UAC 交互**。

### [DOC] B 轨真机验收:切桌面后图标立即刷新(验收方代跑)+ 推送 main 到 origin/main

- **提交**:与本条记录同一提交
- **分支**:`main`(验收方推进)
- **改动原因**:
  1. B 轨两项真机验收中的「切桌面后图标立即刷新」长期挂起,阻塞 B 轨验收闭环;用户于 2026-12-18 授权当场执行。
  2. main 积压 21 个提交未推送,各轨成果只存在于本地。
- **改动内容**:
  1. 用 main 基线编译一次性真机验收工具(**不入库**,位于 `%TEMP%\sd-realtest`),在真机上执行:读原桌面路径 → 建临时探针目录(2 个 txt)→ `SHSetKnownFolderPath` 切到探针目录 → 5.4 两级刷新(`SHCNE_ASSOCCHANGED` + `WM_SETTINGCHANGE` + 向 `SHELLDLL_DefView` 投递 F5)→ 停留 20 秒供肉眼观察 → 切回原路径 → 再次刷新 → 读回校验。恢复逻辑写在 `finally`,异常也会切回。
  2. 推送 `main` → `origin/main`(`e60eba9..de20c91`,21 个提交)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | L65-L86 | 本条验收与推送记录 |
- **回滚方式**:桌面路径已恢复为 `E:\personalProjects\便捷桌面实验目录\Agent`,无需回滚;若需撤销推送,在本地 `git revert` 后反向推送。
- **验证**:
  - `SetDesktopPath` 两次均成功(第一次切到探针目录,第二次切回原路径),读回值与目标一致(`IS_ORIGINAL=True`)。
  - 注册表 `User Shell Folders\Desktop` 与 `Shell Folders\Desktop` 两处均恢复为 `E:\personalProjects\便捷桌面实验目录\Agent`。
  - 日志(`%LOCALAPPDATA%\SmartDesktop\logs\2026-12-18.log`)记录 `SetDesktopPath 成功(SHSetKnownFolderPath)`、`Shell 刷新完成(SHCNE_ASSOCCHANGED + WM_SETTINGCHANGE 广播完成=True)`、`ForceRefresh 投递 F5 完成:down=True up=True` 各两次(切出、切回)。
  - **肉眼确认待用户补一句**:切出的 20 秒内桌面图标是否立刻变为探针目录里的两个文件。
  - 遗留:探针目录 `%TEMP%\sd-desktop-probe`(2 个 txt)因本机安全策略禁止 CLI 永久删除而保留,可自行删除;验收工具目录 `%TEMP%\sd-realtest` 保留以便复跑。
  - B 轨另一项真机验收(提权子进程真实删除公共桌面项)仍需 UAC 交互,**本轮未做**。

### [DOC] 契约面 v2 冻结(ADR-18)+ 新提权 op 授权(ADR-19)+ 9.5 补 Diagnostics 行

- **提交**:与本条记录同一提交
- **分支**:`main`(验收方推进;同批快进合入 B 轨 `2ec4585` 统一日志入口)
- **改动原因**:
  1. ADR-017 只**受理**了 E 轨暴露的 8 处契约缺口,**没有冻结签名** —— 正文「决策(建议)」措辞仍是建议,「影响」一节写的是"G1 ~ G4 若被采纳,按 9.2 走「提出 → 通知 → 冻结新版本」"。9.2 的第三步「冻结新版本」未完成,B 轨因此无法落地 `IWindowStyleService`,E 轨无法安全删除 `App/Ports/**`。
  2. B 轨的 `restoreToPublicDesktop` 缺**单独 ADR**(7.5 + ADR-017 决策 3),未获授权不能实现。
  3. B 轨已按 `SmartDesktop.Core.Tests.Diagnostics` 落地测试目录,9.5 表无对应行,下次验收会被判越界建目录。
  4. 另发现 ADR-017 **文档缺陷**:文件头引用了文末「验收方裁决」章节,但全文没有该章节。
- **改动内容**:
  1. 新增 `docs/adr/ADR-018-contract-surface-v2-freeze.md`:把 G1 ~ G5 落成可照抄的签名。新增接口签名**沿用 E 轨端口原样**;订正 `AddShortcut` → `AddShortcuts`(以 E 轨端口的复数批量形式为准);给出契约文件 / 实现归属与解锁关系;v1 的 11 个接口签名一字不改。
  2. 新增 `docs/adr/ADR-019-restore-to-public-desktop-op.md`:授权新 op `restoreToPublicDesktop`(复制回公共桌面、目标固定为公共桌面目录、不接受 `targetDirectory`、白名单根取自本地状态指针、已存在不覆盖);并明确"移出类"与"写入类"op 的校验方向不同。
  3. `docs/adr/ADR-017-e-track-contract-gaps.md` 补「验收方裁决」章节:G1 ~ G8 逐条落点 + 指向 ADR-18 / ADR-19,并同步文件头待办行(**修复引用了不存在章节的缺陷**);正文其余内容保留原稿不改写。
  4. `DESIGN.md` 同步:0.3 台账登记 ADR-18 / ADR-19;3.2 schema 与字段语义补 `isCommon`;3.4 schema 与字段说明补 6 个设置字段与 `floatingBall.placement`;7.5 补新 op 与两类 op 校验方向;8.4 契约面 v2 段改指 ADR-18;9.1 A2 行补 ADR-19 与「四个契约文件」;9.5 B 行补 `/Diagnostics/`。
  5. 新增 `docs/wave2/A2-TRACK-BRIEF.md`:A2 追加波次任务书 —— 契约面 v2 四个契约文件、模型扩展、存储(`LocalStateStore` / `RepositoryInitializer` / JsonStore 防降级)、组合根、测试归属与写入边界。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L58-L59 | 0.3 台账登记 ADR-18 / ADR-19 |
  | `DESIGN.md` | L205、L226 | 3.2 补 `isCommon` 示例与字段语义 |
  | `DESIGN.md` | L273-L276、L279、L294-L296 | 3.4 补 6 个设置字段、`floatingBall.placement` 与字段说明 |
  | `DESIGN.md` | L650、L652 | 7.5 补 `restoreToPublicDesktop` 与两类 op 校验方向 |
  | `DESIGN.md` | L830 | 8.4 契约面 v2 段改指 ADR-18,订正 `AddShortcuts` |
  | `DESIGN.md` | L897 | 9.1 A2 行补 ADR-19 与契约文件清单 |
  | `DESIGN.md` | L936 | 9.5 B 行补 `/Diagnostics/` 测试目录 |
  | `docs/adr/ADR-017-e-track-contract-gaps.md` | L12、L76-L96 | 补「验收方裁决」章节并同步待办行 |
  | `docs/adr/ADR-018-contract-surface-v2-freeze.md` | 新增,共 149 行 | 契约面 v2 冻结(G1 ~ G5 逐条定稿) |
  | `docs/adr/ADR-019-restore-to-public-desktop-op.md` | 新增,共 49 行 | 新提权 op `restoreToPublicDesktop` 授权 |
  | `docs/wave2/A2-TRACK-BRIEF.md` | 新增,共 59 行 | A2 追加波次任务书 |
- **回滚方式**:`git revert <本条提交 hash>` 整体撤销;若只撤销新增 ADR,删除对应文件并同时还原 `DESIGN.md` 的 L58-L59、L650、L652、L830、L897 与 ADR-017 的 L12 / L76-L96。
- **验证**:
  - `dotnet build` 0 错 0 警告;`dotnet test` **154 全绿**(基线为 B 轨 Diagnostics 合入后的 154)。
  - ADR-018 §1 / §2 / §5 的接口签名与 E 轨 `src/SmartDesktop.App/Ports/*.cs` 逐字比对一致;§3 按 E 轨端口订正为 `AddShortcuts`。
  - 全文检索 `AddShortcut(` 已无单数残留。
  - ADR-017 文件头引用的「验收方裁决」章节已实际存在(L76 起)。
  - 9.5 B 行与 B 轨实际目录 `tests/SmartDesktop.Core.Tests/Diagnostics/` 一致。
  - 本批只改文档,未触碰任何 `.cs` 文件;`git status` 仅含本条 5 个文件。

### [B] B2:Core/Diagnostics 统一日志入口(AppLog)

- **提交**:与本条记录同一提交
- **分支**:`feature/B-diagnostics`(基线 `main` = `df08fdc`)
- **改动原因**:9.1 已把 `Core/Diagnostics/**`(统一日志入口,7.7)划归 **B 轨**;B 轨首轮因当时 9.1 未认领该目录,把日志放在自己的 `Core/Shell/ShellLog.cs`。
  7.7 要求日志记录切换 / 迁移 / 提权结果与失败堆栈,属**跨轨公共能力**(C / D 轨记录同步与迁移结果同样需要),
  继续放在 Shell 目录会让其他轨道各自造轮子。
- **改动内容**:
  1. 新增 `Core/Diagnostics/AppLog.cs`(139 行):`public static class AppLog` + `AppLogCategories`。
     四个方法 `Intent` / `Info` / `Warn` / `Error` **首参强制 category**(编译期保证来源可追溯,
     不提供无 category 重载);`Error` 记录 `exception.ToString()`(含堆栈,7.7 明确要求记录失败堆栈,
     原 `ShellLog` 只记类型与消息);落点仍为 `%LOCALAPPDATA%\SmartDesktop\logs\yyyy-MM-dd.log`,
     UTF-8 无 BOM + LF、只追加、写入失败静默降级不阻断业务;新增 `internal LogDirectoryOverride` 供测试隔离。
  2. 删除 `Core/Shell/ShellLog.cs`(88 行)。
  3. B 轨 8 个实现文件共 **66 处**调用改为 `AppLog.X(AppLogCategories.Shell, ...)`,并补 `using`。
  4. 新增 `tests/SmartDesktop.Core.Tests/Diagnostics/AppLogTests.cs`(171 行,8 用例):
     默认目录落点、按本地日期分文件、级别与类别格式、意图日志格式、错误含堆栈、UTF-8 无 BOM + LF、
     200 路并发写不丢行、写入失败不抛异常、空类别回落为 `Core/Unspecified`。
     断言基于**本次写入的唯一标记**而非文件总行数,避免被并行测试类写进同一目录的日志干扰。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Diagnostics/AppLog.cs` | 全文 139 行 | 新增 |
  | `src/SmartDesktop.Core/Shell/ShellLog.cs` | 全文 88 行 | 删除 |
  | `src/SmartDesktop.Core/Shell/KnownFolderService.cs` | 20 处调用 + using 段 | `ShellLog.*` → `AppLog.*(AppLogCategories.Shell, ...)` |
  | `src/SmartDesktop.Core/Shell/ElevatedApplyRunner.cs` | 15 处调用 + using 段 | 同上 |
  | `src/SmartDesktop.Core/Shell/StartupService.cs` | 11 处调用 + using 段 | 同上 |
  | `src/SmartDesktop.Core/Shell/ElevationService.cs` | 7 处调用 + using 段 | 同上 |
  | `src/SmartDesktop.Core/Shell/HealthService.cs` | 6 处调用 + using 段 | 同上 |
  | `src/SmartDesktop.Core/Shell/ShellRefreshService.cs` | 5 处调用 + using 段 | 同上 |
  | `src/SmartDesktop.Core/Shell/PublicDesktopPathGuard.cs` | 1 处调用 + using 段 | 同上 |
  | `src/SmartDesktop.Core/Shell/ShellNotifier.cs` | 1 处调用 + using 段 | 同上 |
  | `tests/SmartDesktop.Core.Tests/Diagnostics/AppLogTests.cs` | 全文 171 行 | 新增 |
- **回滚方式**:`git revert <本提交>`(会恢复 `Core/Shell/ShellLog.cs` 并还原 66 处调用),或丢弃分支 `feature/B-diagnostics`。
  不涉及任何已冻结接口,`Core/Native/**` 与其他轨道文件均未改动。
- **验证**:`dotnet build` 0 错 0 警告;`dotnet test` **154 全绿**(基线 146 + 新增 8)。测试全程写临时目录,不触碰真实 `%LOCALAPPDATA%`。
- **需 DOC 轨补**:9.5 的测试子目录表尚无 `Diagnostics` 行,应补
  `| B | tests/SmartDesktop.Core.Tests/Diagnostics/ | SmartDesktop.Core.Tests.Diagnostics |`(B 轨已按该命名空间落地)。

### [DOC] C 轨 C3 决策:ADR-16 已收工,7.3.1 相对路径回退本轮补完

- **提交**:与本条记录同一提交
- **分支**:`main`
- **改动原因**:C 轨两项待办的实际状态核查后:ADR-16 收敛(b07bebb + 76dda36)已完成并合入 main(bbf2be1),**不重做**;"扫描忽略 *.lock / *.corrupt-*"已被 `ShortcutScanner` 的扩展名过滤天然满足(.lnk 与 .url 之外的扩展名一律不收),**无需动作**;**7.3.1 相对路径两级回退仍未做** —— 且该项零依赖、改动极小,但会让工作目录下的相对目标被算错路径、可用快捷方式被误判为"已失效",污染 5.7 核验报告并可能诱发 6.3 批量误删,因此决定**本轮补完**,不等集成波。
- **改动内容**:新建 `docs/wave2/C-TRACK-C3.md`,给出三件事(两级回退、`IsFolder` 判定基准修正、测试用例)与工程约束;并在同文件中记录另两项的"已完成/无需动作"结论。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `docs/wave2/C-TRACK-C3.md` | 新增 | C3 任务书与决策摘要 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或删除该文件。
- **验证**:任务书中的判据与 DESIGN.md 7.3.1 步骤 3(含本轮补明的"a 不成立才走 b,两级都要求真实存在")一致;未引入新设计决策。

---


### [E] 分支同步 main(09a7fbc)+ 清理重复的 ADR-017 草案

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui`(在独立 worktree 内 `git merge main`,未 rebase、未触碰共享工作区与 `main`)
- **改动原因**:验收方指出两点 —— (1) `feature/E-ui` 基于 `6ef7061`,落后于已前进到 `09a7fbc` 的 `main`,集成前需按 9.6 第 7 条同步;(2) `main` 已受理 ADR-017(契约面 v2),E 分支内的草案文件会造成**同号两份 ADR**,合并时必须保留 `main` 的最终版本。
- **改动内容**:
  1. 合并 `main`:`DESIGN.md` 全部采用 `main` 版本(8.4「契约面 v2(ADR-17)」段、8.5 互操作层改 `Core/Native/**`、9.1 轨道表增列、9.6 新增第 8 条禁令);新增 `docs/wave2/D-TRACK-BRIEF.md`。
  2. **删除** E 分支的 `docs/adr/ADR-017-e-track-missing-contracts.md`,保留 `main` 已受理的 `docs/adr/ADR-017-e-track-contract-gaps.md`(其正文即 E 轨现行稿 + 验收方裁决)。E 轨原条目中对该草案路径的引用以此条记录为准。
  3. `DEVLOG.md` 冲突按「只增不删 + 最新在上」解决:`main` 的三条 DOC 记录在上,E 轨原条目在下,**两侧内容均未删改**。
  4. 契约面 v2 尚未落到 `Core/Contracts`(A2 未交付),`App/Ports/**` 端口与测试假实现继续保留;**本提交未改任何 App 代码**。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `docs/adr/ADR-017-e-track-missing-contracts.md` | 删除(共 74 行) | E 轨草案,已被 `main` 的 `ADR-017-e-track-contract-gaps.md` 取代 |
  | `DESIGN.md` | 合并 `main` | 采用 `main` 版本,无 E 轨改动 |
  | `DEVLOG.md` | 本条 + 冲突解决 | 追加本条;`main` 三条与 E 轨原条目并存 |
  | `docs/wave2/D-TRACK-BRIEF.md` | 合并 `main` 新增 | D 轨任务书(非 E 轨改动) |
- **回滚方式**:`git revert <本次合并提交>`(会同时撤销本条记录以外的全部合并内容,慎用);或把分支重置回 `0116e08` 后重新合并 —— `git reset --hard 0116e08`(仅限本分支,不动 `main`)。仅需恢复草案文件时,从 `0116e08` 取出:`git show 0116e08:docs/adr/ADR-017-e-track-missing-contracts.md > docs/adr/ADR-017-e-track-missing-contracts.md`。
- **验证**:合并后 worktree 内 `dotnet build` 0 错误 0 警告;`dotnet test` 全绿(App 56 + Core 141);`docs/adr/` 下仅一份 ADR-017;`DEVLOG.md` 冲突标记为 0。

---

### [C] C2:删除 C 轨重复 COM 声明,改用 Core/Native 唯一声明(ADR-16)

> **本条由 B 轨代做,分支 `feature/C2-native` 为草案,未经 C 轨确认前不推进 `main`。**
> 文件归属仍是 C 轨(`Core/Shortcuts/**`),B 轨只做可行性验证与草案,最终由 C 轨/验收方决定是否采纳。

- **提交**:与本条记录同一提交
- **分支**:`feature/C2-native`(基线 `feature/B-native` = `b07bebb`)
- **改动原因**:ADR-16 决策 2 —— 删除 `Core/Shortcuts/Native/ShellLinkInterop.cs`,
  改用 `Core/Native` 中的唯一声明,消除同一程序集内两份漂移的 `IShellLinkW` / `IPersistFile`
  (C 轨那份方法返回 `void`,COM 失败以异常冒出,调用方无法显式判 HRESULT)。
  完成后 DESIGN.md 8.5「同一程序集内不得出现第二份同名 COM 接口声明」才真正满足。
- **改动内容**:
  1. 删除 `Core/Shortcuts/Native/ShellLinkInterop.cs`(含 `ShellLinkIds`、`ShellLinkConstants` 与两份接口声明)。
  2. `ShortcutParser` 改用 `ShellLinkInterop.CreateShellLink()` + `ComApartment`(不再自行
     `Type.GetTypeFromCLSID` + `Activator.CreateInstance`),常量改取 `ShellConstants.StgmRead` / `SlgpRawPath`。
  3. `IPersistFile.Load`、`GetPath` / `GetArguments` / `GetWorkingDirectory` / `GetDescription` /
     `GetIconLocation` **全部显式判 HRESULT**,失败抛面向用户的中文 `InvalidOperationException`
     (8.5:技术细节只写日志/异常内嵌 HRESULT 描述)。行为变化:损坏或非标准 .lnk 由「不可预期的
     `COMException`」变为「可判定的失败」,`ReadString` 签名由 `Action` 改为 `Func<..., int>`。
  4. `GetPath` 第三参数由 `IntPtr.Zero` 改为 `0`(对齐 `Core/Native` 的 `nint pfd` 签名)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Shortcuts/Native/ShellLinkInterop.cs` | 全文 104 行 | 删除 |
  | `src/SmartDesktop.Core/Shortcuts/ShortcutParser.cs` | L1-L4 | `using` 改 `SmartDesktop.Core.Native`,去掉不再需要的 `System.Runtime.InteropServices` |
  | 同上 | L60-L67 | 改用 `ComApartment` + `CreateShellLink()`,`Load` 显式判 HRESULT |
  | 同上 | L212-L221 | `ReadString` 改 `Func<StringBuilder,int,int>` 并判 HRESULT |
  | 同上 | L224-L233 | `ReadIconLocation` 判 HRESULT |
  | 同上 | 原 L206-L215 | 删除私有 `CreateShellLink()` |
- **回滚方式**:`git revert <本提交>`,或直接丢弃分支 `feature/C2-native`。不涉及任何已冻结接口。
- **验证**:`dotnet build` 0 错 0 警告;`dotnet test` **146 全绿**(C 轨 `ShortcutParserTests` /
  `ShortcutScannerTests` / `DesktopLinkSynchronizerTests` 均通过 —— 测试用 `LnkFixture`(WScript.Shell)
  造 .lnk,不依赖被删除的声明)。程序集内 `IShellLinkW` / `IPersistFile` 声明各只剩 1 处。

### [B] B2:原生互操作层收敛到 Core/Native(ADR-16)

- **提交**:与本条记录同一提交
- **分支**:`feature/B-native`(基线 `main` = `6ef7061`)
- **改动原因**:B 轨验收阻塞项 1 —— DESIGN.md 8.5 现要求所有 P/Invoke 与 COM 声明集中在
  `SmartDesktop.Core/Native/`,且**同一程序集内不得出现第二份同名 COM 接口声明**;
  B 轨原实现放在 `Core/Shell/Native/`,与 C 轨的 `Core/Shortcuts/Native/ShellLinkInterop.cs`
  构成两份漂移的 `IShellLinkW` / `IPersistFile`。按 ADR-16 的分工,本条只做 **B2**
  (迁移 + 收敛声明),**C2**(删除 C 轨那份、改用唯一声明)由 C 轨执行。
- **改动内容**:
  1. `Core/Shell/Native/*` 整体 `git mv` 到 `Core/Native/*`,命名空间
     `SmartDesktop.Core.Shell.Native` → `SmartDesktop.Core.Native`;B 轨 7 个实现文件同步改 `using`。
  2. `IShellLinkW.GetPath` 第三参数由 `out Win32FindDataW` 改为 `nint pfd`(调用方传 `0`)。
     原签名无法传 NULL,而 MSDN 允许 `pfd` 为 NULL,C 轨解析路径正需要传 NULL;
     随之删除无人使用的 `Win32FindDataW` 结构体(592 字节,误用风险大于保留价值)。
  3. `GetHotkey` / `SetHotkey` 的 `short` 改为 `ushort`(MSDN 签名是 `WORD`,原声明与 C 轨声明漂移)。
  4. `IPersistFile.GetClassID` 由 `void` 改为 `[PreserveSig] int`(ADR-16:COM 方法一律返回 HRESULT,
     由调用方显式判负,不依赖运行时隐式异常转换)。
  5. `ShellConstants` 补 `SlgpRawPath`(C 轨解析需要),供 C2 直接复用,不必再自带常量类。
  6. 新增 `tests/.../Shell/ShellLinkInteropTests.cs`:5 个用例,在**临时目录**内做 .lnk 往返,
     覆盖上面第 2/3/4 点的封送正确性(含 `pfd=0`、热键 `0xFFFF` 的 WORD 语义、`Load` 失败返回 HRESULT)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Native/KnownFolderIds.cs` | 全文 | 自 `Shell/Native/` 迁入,改命名空间 |
  | `src/SmartDesktop.Core/Native/ShellConstants.cs` | L146-L152 | 迁入 + 新增 `SlgpRawPath` |
  | `src/SmartDesktop.Core/Native/ShellHResult.cs` | L3 | 迁入,改命名空间 |
  | `src/SmartDesktop.Core/Native/ShellLinkInterop.cs` | L50 | `GetPath` 第三参数改 `nint pfd` |
  | 同上 | L111 / L117 | `GetHotkey` / `SetHotkey` 改 `ushort` |
  | 同上 | L180 | `GetClassID` 改 `[PreserveSig] int` |
  | 同上 | 原 L214-L255 | 删除 `Win32FindDataW` 结构体 |
  | `src/SmartDesktop.Core/Native/ShellNativeMethods.cs` | L6 | 迁入 + 注释路径改为 `Core/Native/` |
  | `src/SmartDesktop.Core/Shell/{ElevatedApplyRunner,ElevationService,KnownFolderService,ShellLog,ShellNotifier,ShellRefreshService}.cs` | 各 L2-L7 | `using` 改 `SmartDesktop.Core.Native` |
  | `src/SmartDesktop.Core/Shell/StartupService.cs` | L202 | `GetPath(..., out _, ...)` → `GetPath(..., 0, ...)` |
  | `tests/SmartDesktop.Core.Tests/Shell/ShellLinkInteropTests.cs` | 全文 161 行 | 新增 |
- **回滚方式**:`git revert <本提交>`(目录移动是 `git mv`,revert 会还原为 `Core/Shell/Native/`);
  或直接丢弃分支 `feature/B-native`。本提交不触碰任何已冻结接口与 C 轨文件。
- **验证**:`dotnet build` 0 错 0 警告;`dotnet test` **146 全绿**(迁移前基线 141 + 新增 5)。
  新增用例真机创建 `ShellLink` COM 对象,但只读写 `%TEMP%\smartdesktop-tests\<guid>` 下的 .lnk,
  不触碰真实桌面、启动文件夹与注册表。
- **未做(需 C 轨执行 C2)**:`Core/Shortcuts/Native/ShellLinkInterop.cs` 仍在,C 轨的 `ShortcutParser`
  仍用 `void` 版声明(失败以异常冒出)。删除该文件并改用 `Core/Native` 唯一声明后,
  8.5「同一程序集不得出现第二份同名 COM 接口」才真正满足。

### [DOC] D 轨任务书下发

- **提交**:与本条记录同一提交
- **分支**:`feature/DOC-wave3`
- **改动原因**:D 轨是唯一尚未开工的轨道,需把分散在多轮 ADR 与本轮验收结论中的约束收敛成一份可直接执行的任务书,避免 D 轨自行解读 DESIGN.md 时产生歧义。
- **改动内容**:新建 `docs/wave2/D-TRACK-BRIEF.md`,覆盖基线与 worktree 纪律、目录所有权、必读章节、要实现的契约(含 ADR-17 的 2 个追加成员)、逐条行为规格(迁移 / Delete / SwitchTo / files 双重身份 / 旧桌面清理 / 提权 payload / 日志)、跨轨依赖表、验收标准、汇报格式与禁止事项。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `docs/wave2/D-TRACK-BRIEF.md` | 新增 | D 轨任务书 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或直接删除该文件。
- **验证**:任务书中的契约签名与 `Core/Contracts/**` 逐字一致(已比对);行为规格逐条指向 DESIGN.md 章节号;未引入新的设计决策,仅做汇总与指派。

---


### [DOC] 合并 E 轨 ADR-017 最新修订 + 受理为已定

- **提交**:与本条记录同一提交
- **分支**:`feature/DOC-wave3`
- **改动原因**:E 轨在验收期间更新了自己的 ADR 草案(改号 ADR-017、补入 ADR-16 的 `Core/Native/**` 结论、要求 DOC 补台账行)。若直接沿用验收方还原的旧稿,会丢掉 E 轨这几处更新。故以 **E 轨现行稿为正文**,再叠加验收方裁决章节,合并为唯一一份 ADR-017。
- **改动内容**:以 E 轨现行稿替换正文;状态由「提议(待评审)」改为「已接受」;「待办」行改为已由 DOC 补齐;末尾追加验收方裁决章节(G1~G8 逐条决定、契约面 v2 签名草案、E 轨两处实现假设的确认、冻结与收口要求)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `docs/adr/ADR-017-e-track-contract-gaps.md` | 全文 | 以 E 轨现行稿为正文 + 验收方裁决章节 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;E 轨原稿仍保留在共享工作区的未跟踪文件中(内容与本文件正文一致)。
- **验证**:比对合并前后差异,E 轨的三处更新(编号说明、G1 行、待办行)均已保留;裁决章节完整;台账 L57 的 ADR-17 行与本文件编号一致。

---


### [DOC] C 轨验收 + 受理 E 轨契约缺口 ADR(ADR-17)、ADR-16 原生互操作层收敛

- **提交**:与本条记录同一提交
- **分支**:`feature/DOC-wave3`(独立 worktree 提交)
- **改动原因**:
  1. **C 轨验收**(提交 `1b743f8`,已合入 main 为 `6ef7061`):主体符合设计与契约,141 项测试全绿;但发现两处需下一波修正 —— (a) B 轨与 C 轨各写了一份 `IShellLinkW`/`IPersistFile` 声明,vtable 与 HRESULT 语义已漂移,违反 8.5 集中约定;(b) 7.3.1 步骤 3 规定相对路径"先工作目录、再 .lnk 目录"两级回退,C 实现成了二选一。
  2. **E 轨提交了契约缺口 ADR**(`ADR-016-e-track-missing-contracts.md`,G1~G8),其编号与验收方同日提交的 ADR-016 撞号,由验收方统一裁决为 **ADR-017** 并受理:契约面从 v1 冻结到 v2(v1 的 11 个接口签名保持不变,只增接口与成员)。
  3. **一次事故**:验收方在共享目录执行 `git restore --worktree docs/adr`,把 E 轨那份**未跟踪**的 ADR 文件一并删除。已按几分钟前完整读取的原文逐字还原(仅叠加改号与裁决章节),并把该操作写入 9.6 禁令。
- **改动内容**:
  - 新增 ADR-016(原生互操作层统一到 `Core/Native/**`,B 轨维护;COM 方法一律返回 int HRESULT)
  - 新增 ADR-017(受理 E 轨 G1~G8;新增 `IWindowStyleService` / `ILibraryItemEditor` / `IRepositoryInitializer`,扩充 `IDesktopService` 清单写入成员;确认 E 轨两处实现假设;明确组合根加载契约)
  - 0.3 台账登记 ADR-16 / ADR-17
  - 8.4 新增「契约面 v2」说明;8.5 互操作层位置改为 `Core/Native/**` 并补 COM HRESULT 约定
  - 9.1 轨道表:B 轨增 `Core/Native/**` 与 `IWindowStyleService`;C 轨增 `ILibraryItemEditor`;D 轨增清单写入能力;A2 增契约面 v2 文件与 `IRepositoryInitializer`
  - 7.3.1 步骤 3 补明相对路径两级回退的判定条件
  - 9.6 新增第 8 条(禁止 `git restore --worktree` 处理含他人在途文件的目录)
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L56-L57 | 0.3 台账新增 ADR-16 / ADR-17 两行 |
  | `DESIGN.md` | L815-L817 | 8.4 新增「契约面 v2(ADR-17)」段 |
  | `DESIGN.md` | 8.5 节 | P/Invoke 集中位置改为 `Core/Native/**`;补 COM HRESULT 约定 |
  | `DESIGN.md` | 7.3.1 步骤 3 | 补明相对路径两级回退判定条件 |
  | `DESIGN.md` | 9.1 轨道表 | B / C / D / A2 四行交付物增列 |
  | `DESIGN.md` | 9.6 | 新增第 8 条禁令 |
  | `docs/adr/ADR-016-native-interop-layer.md` | 新增 | 原生互操作层收敛决策 |
  | `docs/adr/ADR-017-e-track-contract-gaps.md` | 新增 | E 轨契约缺口(原文还原)+ 验收方裁决 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或按上表逐处还原;两份 ADR 文件可删除。ADR-017 的 E 轨原稿若需取回,见本条"改动原因"第 3 点。
- **验证**:
  - C 轨 `1b743f8` 在纯净 worktree 复跑:`dotnet build` 0 错 0 警告,`dotnet test` **141 通过 / 0 失败 / 0 跳过**
  - `git fsck --connectivity-only` 退出码 0,无锁文件残留、refs 完好;C 轨关于"回收站通知是误报"的结论属实
  - 合入 main 后 main 上复跑仍为 141 全绿;DEVLOG 冲突标记为 0
  - ADR-16 / ADR-17 在 0.3 台账、正文对应章节与 `docs/adr/` 三处编号一致,无重复

---


### [E] UI:悬浮球 + 主程序三页签 + 5 步初始化向导(Mock 先行,端口补契约缺口)

- **提交**:与本条记录同一提交
- **分支**:`feature/E-ui`(自 `6ef7061` 切出,按 9.6 在独立 worktree 提交,未触碰共享工作区与 `main`)
- **改动原因**:Wave 2 的 E 轨任务(9.1 / 9.3),交付 2.2 悬浮球、6.2 桌面页、6.3 快捷方式库页、6.4 设置页五组、4.x 五步初始化向导,并落实 6.5 文案规范、8.6(MVVM 手写 / `PerMonitorV2` / `Task.Run` + `IProgress` + 取消令牌)、2.2 单实例 Mutex。开工后逐条对照界面要求,发现 8.4 冻结的 11 个契约覆盖不到 8 处必需能力,按铁律未改 Core、未在 App 层写 P/Invoke / IO,改为 `App/Ports` 端口 + 测试假实现 + **ADR-017** 提案。
- **改动内容**:
  1. **启动编排(2.2 / 8.6)**:`App.xaml` 去掉 `StartupUri`,改由 `App.xaml.cs` 编排:单实例 Mutex(`Local\SmartDesktop.SingleInstance`,第二实例经命名管道 `SmartDesktop.SingleInstance.Activation` 转发参数后退出)→ 依赖装配(`AppServicesLoader`)→ 主题 → 悬浮球 → 健康检查(`RequiresFallback` 时 `TryRestoreOriginalDesktop`)→ 未初始化走向导 → 非 `--tray` 显示主窗口;`ShutdownMode = OnExplicitShutdown`;`--elevated-apply` 目前只提示未接入后退出。
  2. **依赖装配(8.4 / ADR-11)**:`Composition/**` 定义 `IAppServices`(11 契约 + 10 端口)与 `AppServicesLoader.Load(args)`:优先 `--services <程序集>`,否则反射 `SmartDesktop.Core.Composition.CoreServiceProvider, SmartDesktop.Core`,按**接口类型**匹配 public 属性 / 字段 / 无参方法装配,**不引用任何实现类**;缺项抛 `AppServicesUnavailableException`(面向用户文案)。加载器契约已写入 ADR-017,供 A2 波次组合根对齐。
  3. **契约缺口端口(ADR-017)**:`Ports/**` 10 个端口接口 + 7 个模型,覆盖 G1 窗口样式、G2 桌面清单写入、G3 链接库条目治理、G4 仓库初始化、G5 设置缺字段、G6 公共桌面放回、G7 清理残留、G8 公共桌面普通文件迁移;真实现留空,契约补齐后可整体删除。
  4. **MVVM 基础设施(8.6)**:手写 `ObservableObject` / `RelayCommand<T>` / `AsyncRelayCommand` / `ViewModelBase`,不引入 MVVM 框架;`RunLongOperationAsync` 统一 `Task.Run` + `IProgress<ProgressInfo>` + `CancellationTokenSource`;ViewModel 不做 IO,弹窗全部走 `IDialogService` 抽象。
  5. **悬浮球(2.2 / 5.2)**:48px 圆形窗口(`WindowStyle=None` / `AllowsTransparency=true` / `ShowInTaskbar=false` / `Topmost=true`),HWND 经 `WindowInteropHelper` 交给 `IWindowStyleService` 追加 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`(App 层无裸 P/Invoke);鼠标进入 `Popup` 展开桌面列表(当前桌面高亮 + 显示名 + 快捷方式数),底部固定【管理桌面】;`DragMove()` 拖动,松手 `BallPlacementCalculator.Snap` 吸附最近屏幕边缘,位置按**停靠角 + 停靠边基准百分比**记录(v1 限主显示器,T-03)。
  6. **主程序三页签(6.2 / 6.3 / 6.4)**:左侧导航 + 健康提示条 + 底部状态条。桌面页(指示条 / 切换 / 新建并勾选清单 / 重命名 / 两次确认删除含 `keepFiles` / 拖拽链接到桌面行);链接库页(更新链接库 / 检查图标 / 新建 / 移除所选 / 移除失效项 / 搜索 / 四种筛选 / 详情面板,进入时先做 7.2.5 轻量对账);设置页五组(每次改动立即 `ISettingsStore.Save`,缺字段项只展示说明不做假开关,清理残留只统计不删文件)。
  7. **5 步向导(4.x)**:选仓库根 / 挪走大文件 / 收集快捷方式 / 公共桌面 / 建默认桌面;每步可回退(回退前先 `RollbackAsync`,步骤 2 用反向计划撤销),中断不破坏系统状态;`IProgress` 进度 + 取消令牌。
  8. **文案规范(6.5)**:`ViewModels/Copy.cs` 集中全部面向用户文案,用"换到这套桌面""把桌面上的大文件挪走""快捷方式仓库""这个图标用不了了""所有人都能看到的桌面图标"等用户语言,不用内部术语。
  9. **测试(9.1 / 9.5)**:`tests/SmartDesktop.App.Tests/**`(E 轨独立项目)内含 11 契约 + 10 端口的内存假实现与 `FakeAppServicesProvider`,**假实现不进 Core**;`SMARTDESKTOP_FAKE_NOT_INITIALIZED` 环境变量可手工走通向导路径。
  10. **修掉的真 bug**:`BallPlacementCalculator.FromTopLeft` 原以左/上边距为百分比基准,`ToTopLeft` 以停靠角所在边为基准,右侧 / 底部停靠往返不一致(单测 `Snap_NearRightEdge` / `Snap_NearBottomEdge` 暴露)→ 统一为"以停靠边为基准 + 球心判断靠哪一侧"。
- **涉及文件**:

  实现(新增,`src/SmartDesktop.App/`,66 个文件,共 7730 行):

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `app.manifest` | 新增,共 35 行 | `dpiAwareness=PerMonitorV2` / `longPathAware` / `asInvoker`(8.6 / 8.7) |
  | `Composition/IAppServices.cs` | 新增,共 83 行 | 11 契约 + 10 端口聚合 |
  | `Composition/AppServices.cs` | 新增,共 167 行 | 聚合实现 + 端口包装 |
  | `Composition/IAppServicesProvider.cs` | 新增,共 21 行 | 装配来源抽象 |
  | `Composition/AppServicesLoader.cs` | 新增,共 283 行 | `--services` / 反射组合根装配 |
  | `Ports/IWindowStyleService.cs` | 新增,共 27 行 | G1 窗口样式 |
  | `Ports/IDesktopLinkEditor.cs` | 新增,共 27 行 | G2 桌面清单写入 |
  | `Ports/ILibraryItemEditor.cs` | 新增,共 47 行 | G3 链接库条目治理 |
  | `Ports/IRepositoryInitializer.cs` | 新增,共 23 行 | G4 仓库初始化 |
  | `Ports/IFileSystemProbe.cs` | 新增,共 22 行 | 磁盘 / 目录探测 |
  | `Ports/IShellLauncher.cs` | 新增,共 17 行 | 打开目标位置 |
  | `Ports/IFolderPicker.cs` | 新增,共 16 行 | 选目录抽象 |
  | `Ports/IDialogService.cs` | 新增,共 52 行 | 确认 / 输入 / 报告 / 选择桌面 / 选链接 |
  | `Ports/IElevationPayloadWriter.cs` | 新增,共 29 行 | 提权 payload 落盘 |
  | `Ports/IWindowHost.cs` | 新增,共 22 行 | 窗口创建抽象 |
  | `Ports/Models/*.cs`(7 个) | 新增,共 124 行 | `RootCandidate` / `LibraryReconcileReport` / `ConfirmRequest` / `InputRequest` / `ChooseDesktopRequest` / `LinkPickerRequest` / `ReportRequest` |
  | `ViewModels/ObservableObject.cs` | 新增,共 48 行 | 手写 `INotifyPropertyChanged` |
  | `ViewModels/RelayCommand.cs` | 新增,共 78 行 | 同步命令 |
  | `ViewModels/AsyncRelayCommand.cs` | 新增,共 71 行 | 异步命令(暴露 `ExecuteAsync` 供测试等待) |
  | `ViewModels/ProgressInfo.cs` | 新增,共 8 行 | 进度模型 |
  | `ViewModels/ViewModelBase.cs` | 新增,共 148 行 | 长耗时操作统一入口 |
  | `ViewModels/Copy.cs` | 新增,共 54 行 | 6.5 文案常量 |
  | `ViewModels/MainViewModel.cs` | 新增,共 194 行 | 三页签宿主 |
  | `ViewModels/DesktopsPageViewModel.cs` | 新增,共 467 行 | 6.2 桌面页 |
  | `ViewModels/DesktopRowViewModel.cs` | 新增,共 139 行 | 行内命令 |
  | `ViewModels/LibraryPageViewModel.cs` | 新增,共 674 行 | 6.3 快捷方式库页 |
  | `ViewModels/LibraryItemViewModel.cs` | 新增,共 83 行 | 库条目 |
  | `ViewModels/SettingsPageViewModel.cs` | 新增,共 379 行 | 6.4 设置页五组 |
  | `ViewModels/FloatingBallViewModel.cs` | 新增,共 165 行 | 悬浮球 + `BallDesktopItem` |
  | `ViewModels/DialogViewModel.cs` | 新增,共 197 行 | 对话框 VM |
  | `ViewModels/WizardViewModel.cs` | 新增,共 241 行 | 向导编排(5 步 / 回退 / 中断) |
  | `ViewModels/Wizard/WizardStepViewModel.cs` | 新增,共 123 行 | 步骤基类 + `WizardContext` / `StepOutcome` |
  | `ViewModels/Wizard/ChooseRootStepViewModel.cs` | 新增,共 156 行 | 步骤 1 |
  | `ViewModels/Wizard/MoveFilesStepViewModel.cs` | 新增,共 316 行 | 步骤 2(含反向计划回退) |
  | `ViewModels/Wizard/CollectShortcutsStepViewModel.cs` | 新增,共 104 行 | 步骤 3 |
  | `ViewModels/Wizard/PublicDesktopStepViewModel.cs` | 新增,共 264 行 | 步骤 4 |
  | `ViewModels/Wizard/CreateDefaultDesktopStepViewModel.cs` | 新增,共 187 行 | 步骤 5 |
  | `Views/MainWindow.xaml` | 新增,共 515 行 | 导航 + 三页签 + 状态条 |
  | `Views/MainWindow.xaml.cs` | 新增,共 113 行 | 拖拽手势(无 P/Invoke) |
  | `Views/FloatingBallWindow.xaml` | 新增,共 125 行 | 悬浮球 + `Popup` + 右键菜单 |
  | `Views/FloatingBallWindow.xaml.cs` | 新增,共 162 行 | `DragMove` + 吸附 + 提交位置 |
  | `Views/WizardWindow.xaml` | 新增,共 206 行 | 5 步隐式 `DataTemplate` |
  | `Views/WizardWindow.xaml.cs` | 新增,共 60 行 | 上一步 / 下一步 / 中断 |
  | `Views/DialogWindow.xaml` | 新增,共 155 行 | 通用对话框窗口 |
  | `Views/DialogWindow.xaml.cs` | 新增,共 36 行 | 对话框宿主 |
  | `Services/BallPlacementCalculator.cs` | 新增,共 209 行 | 吸附 + 百分比往返(含 bug 修复) |
  | `Services/SingleInstance.cs` | 新增,共 175 行 | Mutex + 命名管道转发 |
  | `Services/DialogService.cs` | 新增,共 159 行 | `IDialogService` 实现 |
  | `Services/WindowHost.cs` | 新增,共 90 行 | `Configure(Func<Window>, Func<Window>)` 破循环构造 |
  | `Services/ThemeManager.cs` | 新增,共 90 行 | 主题切换(本次运行内) |
  | `Services/FileSystemProbe.cs` | 新增,共 133 行 | 磁盘 / 目录探测 |
  | `Services/ElevationPayloadWriter.cs` | 新增,共 83 行 | payload 落盘 |
  | `Services/FolderPickerService.cs` | 新增,共 36 行 | `Microsoft.Win32.OpenFolderDialog` |
  | `Services/ShellLauncherService.cs` | 新增,共 41 行 | 打开目标位置 |
  | `Resources/Styles.xaml` | 新增,共 132 行 | 全局样式 |
  | `Resources/Theme.Light.xaml` / `Theme.Dark.xaml` | 新增,各 20 行 | 主题色板 |
  | `Controls/OperationStatusBar.xaml`(.cs) | 新增,共 38 / 20 行 | 长耗时操作状态条 |
  | `Converters/InverseBooleanConverter.cs` | 新增,共 21 行 | 布尔取反 |

  测试(新增,`tests/SmartDesktop.App.Tests/`,8 个文件,共 1816 行):

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `SmartDesktop.App.Tests.csproj` | 新增,共 29 行 | `UseWPF=true` + xUnit 17.14.1 / 2.9.3 / 3.1.4 |
  | `Fakes/FakeServices.cs` | 新增,共 770 行 | 11 契约 + 10 端口内存假实现 + `FakeBundle` / `FakeAppServicesProvider` |
  | `BallPlacementTests.cs` | 新增,共 110 行 | 吸附 / 百分比往返 |
  | `DesktopsPageViewModelTests.cs` | 新增,共 171 行 | 桌面页 |
  | `LibraryPageViewModelTests.cs` | 新增,共 220 行 | 链接库页 |
  | `SettingsPageViewModelTests.cs` | 新增,共 146 行 | 设置页 |
  | `WizardViewModelTests.cs` | 新增,共 222 行 | 向导五步与回退 |
  | `AppServicesLoaderTests.cs` | 新增,共 148 行 | 装配 + 对话框 VM |

  修改 / 删除 / 文档:

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/App.xaml` | L1-L16 | 重写:去掉 `StartupUri`,合并 `Resources/Styles.xaml`(原 8 行空壳) |
  | `src/SmartDesktop.App/App.xaml.cs` | L1-L183 | 重写:启动编排(原 15 行空壳) |
  | `src/SmartDesktop.App/SmartDesktop.App.csproj` | L9-L10 | 新增 `<ApplicationManifest>app.manifest</ApplicationManifest>` |
  | `src/SmartDesktop.App/MainWindow.xaml` | 删除 L1-L8 | A 轨空壳,由 `Views/MainWindow.xaml` 取代 |
  | `src/SmartDesktop.App/MainWindow.xaml.cs` | 删除 L1-L15 | 同上 |
  | `SmartDesktop.sln` | L16-L17、L64-L75、L84 | 加入 `SmartDesktop.App.Tests` 项目(共 15 行) |
  | `docs/adr/ADR-017-e-track-missing-contracts.md` | 新增,共 74 行 | G1 ~ G8 契约缺口 + 端口方案 + 组合根加载器契约。起草时编号 ADR-014,先后与台账 ADR-14 / ADR-15 及 DOC 轨新登记的 ADR-16(原生互操作层)冲突,最终定为 ADR-017;**0.3 台账登记行待 DOC 轨补写**(E 轨不改 `DESIGN.md`) |

- **回滚方式**:E 轨改动尚未提交,整体回滚 = 删除 `src/SmartDesktop.App/{Composition,Controls,Converters,Ports,Resources,Services,ViewModels,Views}/` 与 `app.manifest`、删除 `tests/SmartDesktop.App.Tests/`、删除 `docs/adr/ADR-017-e-track-missing-contracts.md`,并把上表「修改 / 删除」四行还原(`App.xaml` / `App.xaml.cs` 回到 8 / 15 行空壳、还原 `MainWindow.xaml(.cs)`、删掉 csproj L9-L10 与 sln L16-L17 / L64-L75 / L84);本条 DEVLOG 记录保留(只增不删)。提交后回滚用 `git revert <hash>`。
- **验证**:
  - 仓库根目录 `dotnet build` 当前失败:`src/SmartDesktop.Core/Shortcuts/ShortcutParser.cs(60,20) error CS0030`(`ShellLinkCoClass` → `IShellLinkW`),属 **C 轨在途改动**,E 轨不触碰;改用 `git archive HEAD` 隔离副本验证本轨。
  - 隔离副本:`dotnet build` **0 错误 0 警告**;`dotnet test` **56 通过 / 0 失败**(App.Tests 全部用例)。
  - 真机(125% 缩放,`AppliedDPI=120`)两次启动均正常起窗不崩溃:已初始化 → 主窗口 + 悬浮球;`SMARTDESKTOP_FAKE_NOT_INITIALIZED=1` → 向导;验证后已清理进程。
  - **未验证**:100% 与 150% 缩放布局(本机仅 125%,需人工复核 9.4 的缩放验收);与 B / C / D 真实实现的联调(当前全部走测试假实现)。

---

### [DOC] C 轨验收后续:ADR-16 原生互操作层收敛、7.3.1 相对路径回退语义澄清

- **提交**:与本条记录同一提交
- **分支**:`feature/DOC-wave3`(独立 worktree 提交)
- **改动原因**:C 轨交付(`1b743f8`)验收通过,但发现两处需在下一波修正的问题,先落文档:
  1. **重复的 COM 声明**:B 轨 `Core/Shell/Native/ShellLinkInterop.cs` 与 C 轨 `Core/Shortcuts/Native/ShellLinkInterop.cs` 各声明了一份 `IShellLinkW`/`IPersistFile`,vtable 顺序与返回语义已漂移(HRESULT vs void),违反 8.5 集中约定,且 C 侧无法检查 HRESULT。
  2. **7.3.1 相对路径回退**:文档写的是"先工作目录、再 .lnk 目录"两级回退,C 的实现是"有工作目录就用工作目录,否则用 .lnk 目录"的二选一,工作目录下的相对路径不存在时不会回退,会把可达目标误判为失效。
- **改动内容**:新增 ADR-16;0.3 台账登记;8.5 把互操作层位置改为共享的 `Core/Native/**` 并补"同一程序集内不得出现第二份同名 COM 接口声明"与"COM 方法一律返回 int HRESULT";9.1 轨道表 B 轨增列 `Core/Native/**`;7.3.1 步骤 3 补明"a 不成立才走 b,两级都要求真实存在"。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L56 | 0.3 台账新增 ADR-16 行 |
  | `DESIGN.md` | 8.5 节 | P/Invoke 集中位置改为 `Core/Native/**`;补 COM HRESULT 约定 |
  | `DESIGN.md` | 9.1 轨道表 | B 轨行增列 `Core/Native/**` |
  | `DESIGN.md` | 7.3.1 步骤 3 | 补明相对路径两级回退的判定条件 |
  | `docs/adr/ADR-016-native-interop-layer.md` | 新增 | 共享原生互操作层决策 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或按上表逐处还原;ADR-016 文件可删除。
- **验证**:全文检索 ADR-16 在 0.3 台账、8.5、9.1 与 `docs/adr/` 四处一致;8.5 与 9.1 对互操作层路径的表述统一为 `Core/Native/**`;本次未触碰任何代码。

---



### [C] 扫描同步:IShortcutParser / IShortcutScanner / ILibraryService + DesktopLinkSynchronizer

- **提交**:与本条记录同一提交
- **分支**:`feature/C-sync`(自 `8125b4a` 切出)
- **改动原因**:Wave 2 的 C 轨任务,实现 A 轨已冻结的三个接口 `IShortcutParser` / `IShortcutScanner` / `ILibraryService`,对应 DESIGN.md 7.3.1(.lnk 解析 + 7 步目标规范化)、7.3.2(四类可达性,绝不执行目标程序)、7.2.2(桌面←清单幂等同步)、7.2.3(links←扫描源去重取最新)、7.2.4(removed 只标记不删文件)、7.2.5(进链接库页轻量对账)、5.7(更新链接库 + 全量核验 + 报告)、3.2(id 由 `LinkId.FromNormalizedTarget` 生成)。
- **改动内容**:
  1. **Native 互操作(7.3.1)**:`ShellLinkInterop` 用 `ComImport` 显式声明 `IShellLinkW` + `IPersistFile`(vtable 顺序完整);.NET Core 下不用 `new ShellLinkCoClass`(CS0030),改为 `Type.GetTypeFromCLSID(CLSID_ShellLink)` + `Activator.CreateInstance` 后强转。
  2. **解析与规范化(7.3.1)**:`ShortcutParser.Parse` 读目标 / 参数 / 工作目录 / 描述 / 图标 / 是否目录;`NormalizeTarget` 执行 7 步:空值判定 → 展开环境变量 → `shell:` 前缀映射到 `SpecialFolder` → 相对路径(工作目录优先、否则 .lnk 所在目录)→ 统一分隔符并去尾部反斜杠(裸盘符 `X:` 补 `\`)→ 转小写 → UNC 去尾部空格;`Check` 四类判定:无目标 → `NoTarget`、UNC(非 `\\?\`)→ `UncheckedNetwork`、目录 / 文件存在 → `Reachable` / `Broken`。
  3. **扫描(7.2.3)**:`ShortcutScanner.Scan` 顶层枚举 `.lnk` / `.url`,按名称排序,`.lnk` 走 parser(解析失败给空 `ShortcutInfo`),`.url` 标记 `Kind=Url`。
  4. **链接库(5.7 / 7.2.x)**:`LibraryService` 实现 Upsert 去重(id 由 `LinkId.FromNormalizedTarget`)、同名不同目标追加父目录名、两阶段取最新(比 `LastWriteTimeUtc`)、removed 跳过回填、`UpdateLibrary` 输出 `LinkUpdateReport`(新增 / 更新 / 移除 / 失效计数)、`AuditReachability` 全量核验 links 副本并标记 `isBroken`;`DesktopLinkSynchronizer.Synchronize` 两遍幂等算法(先覆盖 / 删除、后补齐),普通文件不动。
- **涉及文件**:

  实现(新增,`src/SmartDesktop.Core/`,共 856 行):

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `Shortcuts/Native/ShellLinkInterop.cs` | 新增,共 74 行 | `IShellLinkW` / `IPersistFile` / GUID 常量 |
  | `Shortcuts/ShortcutParser.cs` | 新增,共 194 行 | 7.3.1 解析 + 7 步规范化 + 7.3.2 四类可达性 |
  | `Sync/ShortcutScanner.cs` | 新增,共 79 行 | 扫描 .lnk / .url |
  | `Sync/DesktopLinkSynchronizer.cs` | 新增,共 125 行 | 7.2.2 幂等同步 |
  | `Sync/LibraryService.cs` | 新增,共 384 行 | 5.7 / 7.2.x 链接库 |

  测试(新增,`tests/SmartDesktop.Core.Tests/`,共 513 行,命名空间 `SmartDesktop.Core.Tests.Shortcuts` / `.Sync`):

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `Shortcuts/LnkFixture.cs` | 新增,共 49 行 | WScript.Shell 造 .lnk 夹具 |
  | `Shortcuts/ShortcutParserTests.cs` | 新增,共 148 行 | 规范化 9 + 可达性 5 + 解析 2 |
  | `Sync/ShortcutScannerTests.cs` | 新增,共 65 行 | 扫描 5 |
  | `Sync/DesktopLinkSynchronizerTests.cs` | 新增,共 90 行 | 同步 4 |
  | `Sync/LibraryServiceTests.cs` | 新增,共 161 行 | 库 7(九类场景) |

- **回滚方式**:`git revert <本次提交>`;或删除 `src/SmartDesktop.Core/Shortcuts/`、`src/SmartDesktop.Core/Sync/`、`tests/SmartDesktop.Core.Tests/Shortcuts/`、`tests/SmartDesktop.Core.Tests/Sync/` 四个目录。本提交不含任何运行时状态改动(不启动目标程序、不删桌面文件)。
- **验证**:
  - `dotnet build` 0 错误 0 警告;`dotnet test` **141 通过 / 0 失败**(A 66 + B 43 + C 32)。
  - 单测覆盖验收九类:同名不同目标、失效目标、UNC、`shell:` 路径、环境变量、相对路径、大小写、尾空格、removed 不回填。

---

### [B] Shell 互操作层:KnownFolder 读写 / 两级刷新 / 自启 / 提权子进程 / 健康检查

- **提交**:与本条记录同一提交
- **分支**:`feature/B-shell`(基于 `2ae62e7`,即含 9.5 测试归属修订的最新文档状态)
- **改动原因**:Wave 2 的 B 轨任务(9.1)要求实现 `IKnownFolderService` / `IShellRefreshService` / `IStartupService` / `IElevationService` / `IHealthService` 五个已冻结接口,对应 DESIGN.md 7.1(KnownFolder 读写与四级兜底)、5.4(两级刷新,明确不重启 explorer.exe)、5.1(开机自启 `.lnk` + `--tray`)、7.5(UAC 提权子进程与 payload 校验)、5.5(健康检查与回退)、8.5(互操作约定)。本条记录**仅覆盖 B 轨的 `Core/Shell/**` 与 `tests/SmartDesktop.Core.Tests/Shell/**`**;同期 C / E 轨在各自目录并行开发,不在本条范围内。
- **改动内容**:
  1. **Native 层**(8.5):`ShellConstants` 集中全部常量(含附录 A 的 8 个刷新常量,取值未改);`KnownFolderIds` 给出 FOLDERID_Desktop / PublicDesktop / Startup;`ShellNativeMethods` 用 `LibraryImport` 声明 `SHGetKnownFolderPath` / `SHSetKnownFolderPath` / `SHChangeNotify` / `SendMessageTimeoutW` / `FindWindowW` / `FindWindowExW` / `EnumWindows` / `PostMessageW` / `CoInitializeEx` / `CoCreateInstance` / `CoTaskMemFree`;`ShellLinkInterop` 用 `ComImport` 显式声明 `IShellLinkW` + `IPersistFile` + `WIN32_FIND_DATAW`(vtable 顺序完整保留占位成员)并提供 `ComApartment` 套间守卫;`ShellHResult` 统一 `hr < 0` 判失败。每个 class 顶部注明 MSDN 链接与最小支持版本。
  2. **KnownFolder(7.1)**:`GetDesktopPath` / `GetPublicDesktopPath` 走 `SHGetKnownFolderPath`,失败时依次降级注册表 → `Environment.SpecialFolder`;`TrySetDesktopPath` 先校验"绝对路径 + 目录存在"(7.1.2),再按 7.1.4 四级兜底:官方 API → **重试一次** → 写注册表(`User Shell Folders\Desktop` REG_EXPAND_SZ + `Shell Folders\Desktop` REG_SZ,第二个键失败时回滚第一个键)→ 广播 `WM_SETTINGCHANGE("ShellState")` → 全部失败则报错且**不改状态**;每次 API 调用成功后读回校验。
  3. **两级刷新(5.4)**:`ShellNotifier` 封装 `SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST)`、逐项 `SHCNE_UPDATEITEM + SHCNF_PATHW`,以及 `SendMessageTimeoutW(HWND_BROADCAST, WM_SETTINGCHANGE, "ShellState", SMTO_ABORTIFHUNG, 2000ms)`;`ForceRefresh` 兜底找到 `SHELLDLL_DefView`(先 `Progman` 后枚举 `WorkerW`)投递 F5。**全程不重启 explorer.exe**。
  4. **开机自启(5.1)**:`StartupService` 在 `FOLDERID_Startup` 下用 `IShellLinkW` + `IPersistFile` 写 `SmartDesktop.lnk`,参数 `--tray`;`IsEnabled` 额外比对目标是否为当前 exe(程序被移动后视为未启用)。
  5. **提权(7.5)**:`ElevationService`(父)以 `Verb = "runas"` 启动 `Environment.ProcessPath` + `--elevated-apply <payload>`,启动前删除旧 result,`WaitForExitAsync` 后轮询读取 result;UAC 被拒(`ERROR_CANCELLED 1223`)返回 `IsCancelled`。`ElevatedApplyRunner`(子)逐项执行并写 `payloadPath + ".result"`(临时文件 + 原子改名,UTF-8 无 BOM + LF);**安全边界**由 `PublicDesktopPathGuard` 统一收口:必须是绝对路径、无通配符、无备用数据流、规范化后严格位于公共桌面内(不能是目录本身)、路径链上无重解析点、v1 只处理文件;未知 `op` 一律拒绝。
  6. **健康检查(5.5)**:`HealthService.Check()` 只读,`DriveInfo.IsReady` 整体 try/catch(USB / 未挂载卷会抛异常),UNC 根目录降级为目录存在性判定;`TryRestoreOriginalDesktop` 写意图日志后调用 KnownFolder + 刷新。`SettingsUnreadable` 通过具体类型 `SettingsStore.LoadStatus` 读取(冻结接口不暴露加载状态)。
  7. **日志(7.7)**:`ShellLog` 落 `%LOCALAPPDATA%\SmartDesktop\logs\yyyy-MM-dd.log`,只记路径不记文件内容;**所有破坏性操作(改桌面路径、写注册表、删自启 .lnk、删公共桌面项、删旧 result)先 `Intent` 落盘再执行**。
  8. **单测(9.5)**:`tests/SmartDesktop.Core.Tests/Shell/` 下三个文件,覆盖路径白名单 12 个边界、子进程参数校验与文件协议、健康检查与回退(全部走假实现,**不触碰真实系统桌面**)。
- **涉及文件**:

  实现(新增,`src/SmartDesktop.Core/Shell/`,共 2491 行):

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `Native/ShellConstants.cs` | 新增,共 170 行 | 全部 Win32 / Shell / COM 常量 |
  | `Native/KnownFolderIds.cs` | 新增,共 20 行 | FOLDERID_Desktop / PublicDesktop / Startup |
  | `Native/ShellNativeMethods.cs` | 新增,共 134 行 | `LibraryImport` P/Invoke 声明 |
  | `Native/ShellLinkInterop.cs` | 新增,共 318 行 | `IShellLinkW` / `IPersistFile` / `WIN32_FIND_DATAW` / `ComApartment` |
  | `Native/ShellHResult.cs` | 新增,共 36 行 | HRESULT 判定与技术描述 |
  | `ShellNotifier.cs` | 新增,共 88 行 | SHChangeNotify + WM_SETTINGCHANGE 广播 |
  | `ShellLog.cs` | 新增,共 88 行 | 7.7 文件日志 |
  | `KnownFolderService.cs` | 新增,共 337 行 | 7.1 读写 + 7.1.4 四级兜底 |
  | `ShellRefreshService.cs` | 新增,共 135 行 | 5.4 两级刷新 + 兜底 F5 |
  | `StartupService.cs` | 新增,共 233 行 | 5.1 自启 .lnk |
  | `PublicDesktopPathGuard.cs` | 新增,共 160 行 | 7.5 路径白名单 |
  | `ElevationResultDocument.cs` | 新增,共 41 行 | result 文件格式 |
  | `ElevatedApplyRunner.cs` | 新增,共 265 行 | 7.5 提权子进程入口 |
  | `ElevationService.cs` | 新增,共 216 行 | 7.5 父进程侧 |
  | `HealthService.cs` | 新增,共 250 行 | 5.5 健康检查与回退 |

  测试(新增,`tests/SmartDesktop.Core.Tests/Shell/`,共 651 行,命名空间 `SmartDesktop.Core.Tests.Shell`):

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `PublicDesktopPathGuardTests.cs` | 新增,共 204 行 | 白名单 12 个边界用例 |
  | `ElevatedApplyRunnerTests.cs` | 新增,共 195 行 | 参数形状、result 协议、拒绝路径 |
  | `HealthServiceTests.cs` | 新增,共 252 行 | 检查与回退(假实现) |

  修改已有文件:

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/SmartDesktop.Core.csproj` | L9-L14 | 新增 `AllowUnsafeBlocks`(8.5 的 `LibraryImport` 生成代码含 unsafe 块) |
  | `src/SmartDesktop.Core/SmartDesktop.Core.csproj` | L22-L29 | 新增 `InternalsVisibleTo(SmartDesktop.Core.Tests)`(9.5:测试内部安全边界) |
  | `DEVLOG.md` | 本条 | 本条记录 |

- **回滚方式**:`git revert <本次提交>`;或删除 `src/SmartDesktop.Core/Shell/`、`tests/SmartDesktop.Core.Tests/Shell/` 两个目录,并还原 `SmartDesktop.Core.csproj` 的 L9-L14 与 L22-L29。本提交不含任何运行时状态改动(未改用户桌面路径、未写注册表、未删公共桌面文件)。
- **验证**:
  - `dotnet build` 0 错误 0 警告;`dotnet test` **109 通过 / 0 失败**(A 轨 66 + B 轨 43)。
  - 真机只读探针(仓库外临时控制台项目,不提交):`GetDesktopPath` / `GetPublicDesktopPath` 返回真实路径且目录存在;`TrySetDesktopPath` 对不存在目录与相对路径均拒绝且桌面路径未变;`ForceRefresh` 找到桌面列表窗口并返回 true;健康检查在"已初始化 / 未初始化 / 盘符不存在"三种场景下问题项正确;提权子进程对**公共桌面外路径、`..` 穿越、未知 op、公共桌面目录本身、不存在文件、空路径、通配符**七类 payload 全部拒绝,受害文件与 `System32\drivers\etc\hosts` 均未被删除 —— 全部 PASS。
  - 单测发现并修复一处缺陷:payload 位于 `.smartsd` 时子进程仍会往数据目录写 result 文件;现改为**直接返回且不写任何文件**。
  - **未验证(需用户真机确认)**:切桌面后图标立即刷新、提权子进程真实删除公共桌面项 —— 二者都会改动真实系统状态并需要 UAC 交互,未擅自执行。

---


### [DOC] B 轨验收后续:ADR-14 本地状态指针、ADR-15 提权 payload 目标白名单、9.6 共享工作区提交纪律

- **提交**:与本条记录同一提交
- **分支**:`feature/DOC-wave3`(自 `2ae62e7` 切出,独立 worktree 提交,不影响共享目录)
- **改动原因**:
  1. B 轨交付验收时提出五个待拍板项,经评估拆为两条 ADR + 一条归属分配 + 两条接线约定。
  2. **流程事故**:9.5 节(测试代码归属)在共享工作区"消失"。根因是各轨在**共享目录**里切分支 / reset,C 轨的一次 `reset --hard` 把基于 `06b723d` 的 DESIGN.md 与 DEVLOG.md 冲回了旧版本;该提交(`2ae62e7`)本身未丢失,仍挂在 `feature/E-ui` 与 `feature/B-shell` 上,已恢复。
  3. 为杜绝同类事故,新增 9.6 共享工作区提交纪律。
- **改动内容**:
  - 新增 ADR-014:本地状态指针 `%LOCALAPPDATA%\SmartDesktop\state.json` + `systemDefaultDesktopPath` 字段(R-01 与"恢复系统默认桌面"语义)
  - 新增 ADR-015:提权 payload 增加 `targetDirectory` 与 `moveToFile`;目标白名单来自本地状态指针而非 payload
  - 0.3 台账登记 ADR-14 / ADR-15
  - 3.4 schema 示例补 `systemDefaultDesktopPath`,并重写 `originalDesktopPath` 语义、补本地状态指针说明
  - 7.5 补 payload 的 op 取值与目标白名单规则
  - 9.1 轨道表:B 轨增列 `Core/Diagnostics/**`;新增 **A2 追加波次** 行
  - 恢复并保留 9.5 节(测试代码归属),A 轨行恢复"测试项目共享,写入边界见 9.5"标注
  - 新增 9.6 共享工作区提交纪律
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L54-L55 | 0.3 台账新增 ADR-14 / ADR-15 两行 |
  | `DESIGN.md` | L264 | 3.4 schema 示例新增 `systemDefaultDesktopPath` |
  | `DESIGN.md` | L279-L281 | 3.4 重写 `originalDesktopPath` 语义、新增 `systemDefaultDesktopPath` 与本地状态指针两条 |
  | `DESIGN.md` | L636-L637 | 7.5 新增 op 取值说明与目标白名单规则 |
  | `DESIGN.md` | L880 | 9.1 轨道表新增 A2 追加波次行 |
  | `DESIGN.md` | L879 | 9.1 A 轨行恢复"测试项目共享,写入边界见 9.5"标注 |
  | `DESIGN.md` | L912-L928 | 恢复 9.5 节(测试代码归属) |
  | `DESIGN.md` | L931-L947 | 新增 9.6 共享工作区提交纪律 |
  | `docs/adr/ADR-014-local-state-pointer.md` | 新增,共 62 行 | 本地状态指针与系统默认桌面路径 |
  | `docs/adr/ADR-015-elevation-payload-target.md` | 新增,共 60 行 | 提权 payload 目标目录与目标白名单 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或按上表行号逐处还原;两份 ADR 文件可删除。9.5 节的恢复若需回退,注意 `2ae62e7` 中仍保有原始版本。
- **验证**:
  - 全文检索确认 ADR-14 / ADR-15 在 0.3 台账、正文对应章节与 `docs/adr/` 三处一致
  - 9.1 表格中 `Core/Diagnostics/**` 归 B 轨、`Core/Composition/**` 归 A2、测试目录归属见 9.5、无重复归属
  - 本次仅改文档与 ADR,未触碰 `src/` 与 `tests/` 任何代码;B 轨交付 `767d24d` 的 109 项测试在纯净 worktree 复跑仍全绿

---



### [DOC] 补齐测试代码归属(9.5):单一测试项目 + 按轨道子目录

- **提交**:与本条记录同一提交
- **分支**:`main`
- **改动原因**:C 轨提问"C 轨的单测放在哪里"暴露出上一轮修订的漏洞——9.1 只把 `tests/SmartDesktop.Core.Tests/**` 整块划给 A 轨,B/C/D 轨的单测无合法落点,按"同一目录同一时间只有一个轨道写入"会导致三轨互相阻塞,或迫使它们去改 A 轨的测试文件。
- **改动内容**:新增 9.5 节,明确 Core 侧共用一个测试项目、各轨按子目录划分写入边界与命名空间;9.1 轨道表 A 轨行的测试目录标注为"共享,写入边界见 9.5"。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L873 | 9.1 轨道表 A 轨行标注测试项目共享并指向 9.5 |
  | `DESIGN.md` | L898-L916 | 新增 9.5 节「测试代码归属」 |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或删除 9.5 节并还原 L873 标注。
- **验证**:9.5 表格覆盖 A/B/C/D/E 五轨,测试目录无重叠;A 轨现有 6 个根级测试文件与 `TempDirectory.cs` 仍归 A 轨,其他轨只读;C 轨落点为 `Shortcuts/` 与 `Sync/`,D 轨为 `Migration/` 与 `Desktops/`;SDK 风格项目免改 csproj,无写冲突面。

---



### [DOC] 补齐测试目录所有权(A / E 轨)

- **提交**:与本条记录同一提交
- **分支**:`main`
- **改动原因**:9.1 轨道表只列了 `src/` 下的目录,未覆盖 `tests/`。现有测试项目 `tests/SmartDesktop.Core.Tests` 无人认领,E 轨做 UI 时按 9.2「需要 Mock 时在各自测试项目里写假实现」将无处安放假实现,易造成假实现混进 Core 或污染 A 轨的测试项目。
- **改动内容**:9.1 轨道表 A 轨行增列 `tests/SmartDesktop.Core.Tests/**`;E 轨行增列 `tests/SmartDesktop.App.Tests/**`(新建项目,归 E 轨,假实现只放此处,不得进入 Core)。
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L873 | 9.1 轨道表 A 轨行增列 `tests/SmartDesktop.Core.Tests/**` |
  | `DESIGN.md` | L877 | 9.1 轨道表 E 轨行增列 `tests/SmartDesktop.App.Tests/**` |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>`;或按上表行号还原两行表格。
- **验证**:检索 9.1 表格,6 条轨道的负责文件列已无未归属目录;Core 与 App 的测试归属互不重叠。

---



### [DOC] Wave 2 前置修订:IDesktopService 归属、组合根、T-01 关闭、AppSettings 补齐

- **提交**:与本条记录同一提交
- **分支**:`feature/DOC-wave2`(自 `feature/A-model` 切出,含 A 轨交付)
- **改动原因**:A 轨验收(提交 `bcfd52d`)通过后,逐条核对 DESIGN.md 与实现,发现三处结构性缺口会阻塞 Wave 2 并行:(1) 8.4 冻结的 11 个接口中,`IDesktopService` 在 9.1 轨道表**无任何实现归属**,D 轨(删除归档)与 E 轨(桌面页/悬浮球)都依赖它;(2) 全文**无组合根约定**,导致"App 不得引用 Core 实现类"这条规则在落地时没有合法装配路径;(3) T-01(桌面显示名重名策略)仍为待定,而 `Create` 需要确定规则。另有 8.9 环境表事实陈旧、6.4 三项设置字段未落盘两处小缺口。按铁律先改文档再改代码,本条只动文档,不动代码。
- **改动内容**:
  - 新增 4 条 ADR(0.3 台账同步登记),并把 4 条对应行写入台账
  - 8.4 契约规则补充"组合根"合法装配路径
  - 8.9 环境表更新为本机实测现状(SDK 与 Inno Setup 均已安装)
  - 9.1 轨道表:D 轨增列 `Core/Desktops/**` 与 `IDesktopService` 实现;A 轨增列 Wave 2 收口时补 `Core/Composition/**`
  - 12 章 T-01 由"待定"改为"已定(ADR-12)"
  - `.gitignore` 增补 `.workbuddy/`,并将该目录从 git 索引移除(文件保留在磁盘)
- **涉及文件**:
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L50-L53 | 0.3 台账新增 ADR-10 ~ ADR-13 四行 |
  | `DESIGN.md` | L807 | 8.4 新增「组合根(ADR-11)」规则段 |
  | `DESIGN.md` | L851-L852 | 8.9 环境表 .NET SDK / Inno Setup 两行改为已安装实测现状 |
  | `DESIGN.md` | L873 | 9.1 轨道表 A 轨行增列 `Core/Composition/**` |
  | `DESIGN.md` | L876 | 9.1 轨道表 D 轨行增列 `Core/Desktops/**` 与 `IDesktopService` 实现 |
  | `DESIGN.md` | L941 | 12 章 T-01 行改为「已定(ADR-12)」并写明规则 |
  | `docs/adr/ADR-010-desktop-service-ownership.md` | 新增,共 71 行 | IDesktopService 实现归属 D 轨 |
  | `docs/adr/ADR-011-composition-root.md` | 新增,共 59 行 | 组合根与 App 依赖规则澄清 |
  | `docs/adr/ADR-012-desktop-folder-name-uniqueness.md` | 新增,共 45 行 | 关闭 T-01:显示名可重名,目录名唯一 |
  | `docs/adr/ADR-013-app-settings-fields.md` | 新增,共 51 行 | AppSettings 补 theme / uiLanguage / startupDelaySeconds |
  | `.gitignore` | L10-L11 | 增补 `.workbuddy/` |
  | `DEVLOG.md` | 本条 | 本条记录 |
- **回滚方式**:`git revert <本次提交>` 整体撤销;若只需撤销部分,按上表行号逐处还原(DESIGN.md 六处、.gitignore 一处);四份 ADR 文件可直接删除。`git rm --cached` 的还原命令为 `git add .workbuddy/memory/2026-12-18.md`。
- **验证**:
  - 全文检索 `IDesktopService`:除 8.4 接口清单外,0.3 台账、9.1 轨道表、ADR-010 三处均可检索到,归属唯一
  - 全文检索 `组合根`:8.4 规则段、9.1 A 轨行、ADR-011 三处一致
  - 8.9 环境表与本机实测一致(`dotnet --list-sdks` → 10.0.405;`ISCC.exe` 位于 `%LOCALAPPDATA%\Programs\Inno Setup 6\`)
  - 本次仅改文档,未触碰任何 `src/` 下代码;A 轨 `bcfd52d` 的 66 项测试仍全绿(隔离 artifacts 目录复跑:失败 0 / 通过 66 / 跳过 0)

---



### [A] 解决方案骨架 + Contracts 冻结 + 数据模型与 JSON 原子存储

- **提交**：未提交（与本条记录同一提交）
- **分支**：`feature/A-model`
- **改动原因**：DESIGN.md 9.2「接口先行」要求 A 轨道先产出并冻结 Contracts，作为 Wave 2 启动信号；第 3 章规定了三份 JSON 的数据模型与存储约定（UTF-8 无 BOM、LF、临时文件 + 原子替换、写入串行化、schema 迁移预留）；8.2 / 8.3 / 8.4 规定了技术栈、解决方案结构与接口契约。
- **改动内容**：
  1. 建解决方案骨架：`SmartDesktop.sln`（经典 sln 格式）+ Core（类库，不引用 WPF）+ App（WPF 空壳）+ Core.Tests（xUnit）。
  2. 按 8.4 节**逐字**产出 11 个契约接口到 `Core/Contracts/`（签名未做任何增删，含 `out string? error` 等可空标注），并产出接口涉及的全部 DTO 到 `Core/Models/`。
  3. 实现第 3 章的数据模型：三份 JSON 的文档根（`LinkLibraryDocument` / `DesktopCatalogDocument` / `AppSettings`）与全部条目模型，JSON 键名用 `[JsonPropertyName]` 显式标注，落盘格式与 3.2 / 3.3 / 3.4 示例一致。
  4. 实现 `IJsonStore` / `JsonStore`：UTF-8 无 BOM + LF、临时文件 + `File.Replace` 原子替换（失败保留 `.bak`）、损坏文件隔离为 `.corrupt-<UTC 时间戳>` 并尝试从 `.bak` 恢复、进程内按路径共享 `SemaphoreSlim` + 跨进程 `<path>.lock`（`FileShare.None`）串行化。
  5. 实现 `ISchemaMigrator` / `SchemaMigratorChain`：当前仅版本 1，链为空；预留逐级升级接口，缺级或版本过新时返回 `UnsupportedVersion` 且不改写用户文件。
  6. 附带实现 `SettingsStore`（`ISettingsStore` 的默认实现），使 E 轨道可直接使用设置读写。
  7. 补齐仓库基础设施：`Directory.Build.props`（LangVersion 14 / Nullable / ImplicitUsings）、`.editorconfig`、`.gitignore`、`.gitattributes`（代码统一 LF，`.sln` 保持 CRLF）。
- **涉及文件**：

  仓库基础设施（新增）：

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `SmartDesktop.sln` | 新增，共 71 行 | 解决方案，含三个项目 |
  | `Directory.Build.props` | 新增，共 13 行 | 全局 LangVersion 14 / Nullable enable / ImplicitUsings |
  | `.editorconfig` | 新增，共 18 行 | 4 空格、UTF-8、LF（`.sln` 例外为 CRLF） |
  | `.gitignore` | 新增，共 14 行 | 忽略 bin/obj/.vs/TestResults 等 |
  | `.gitattributes` | 新增，共 6 行 | 代码与文档统一 LF，`.sln` 保持 CRLF |

  项目文件（新增）：

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/SmartDesktop.Core.csproj` | 新增，共 16 行 | net10.0-windows 类库，开启 XML 文档文件 |
  | `src/SmartDesktop.App/SmartDesktop.App.csproj` | 新增，共 15 行 | net10.0-windows + UseWPF，引用 Core |
  | `tests/SmartDesktop.Core.Tests/SmartDesktop.Core.Tests.csproj` | 新增，共 26 行 | xUnit 2.9.3 + Test SDK，仅测试项目引入 |

  App 空壳（新增，E 轨道将替换 `App/**` 内容）：

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.App/App.xaml` | 新增，共 8 行 | 应用入口 |
  | `src/SmartDesktop.App/App.xaml.cs` | 新增，共 15 行 | 空壳 Code-Behind，无 P/Invoke |
  | `src/SmartDesktop.App/MainWindow.xaml` | 新增，共 8 行 | 空窗口 |
  | `src/SmartDesktop.App/MainWindow.xaml.cs` | 新增，共 15 行 | 空壳 Code-Behind |
  | `src/SmartDesktop.App/AssemblyInfo.cs` | 新增，共 6 行 | WPF ThemeInfo |

  Contracts（新增，11 个接口，签名与 8.4 逐字一致）：

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Contracts/IKnownFolderService.cs` | 新增，共 27 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IShellRefreshService.cs` | 新增，共 23 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IShortcutParser.cs` | 新增，共 31 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IShortcutScanner.cs` | 新增，共 20 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/ILibraryService.cs` | 新增，共 41 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IDesktopService.cs` | 新增，共 40 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IFileMigrationService.cs` | 新增，共 28 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IStartupService.cs` | 新增，共 23 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IHealthService.cs` | 新增，共 23 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/IElevationService.cs` | 新增，共 21 行 | 8.4 接口 |
  | `src/SmartDesktop.Core/Contracts/ISettingsStore.cs` | 新增，共 24 行 | 8.4 接口 |

  Models（新增，DTO 与 JSON 文档模型）：

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Models/SchemaVersions.cs` | 新增，共 14 行 | 当前 schema 版本 = 1 |
  | `src/SmartDesktop.Core/Models/ISchemaVersioned.cs` | 新增，共 14 行 | 带 schemaVersion 的文档根 |
  | `src/SmartDesktop.Core/Models/LibraryItem.cs` | 新增，共 73 行 | links.json 条目（3.2） |
  | `src/SmartDesktop.Core/Models/LinkLibraryDocument.cs` | 新增，共 21 行 | links.json 文档根 |
  | `src/SmartDesktop.Core/Models/DesktopKind.cs` | 新增，共 13 行 | Normal / Files |
  | `src/SmartDesktop.Core/Models/DesktopDefinition.cs` | 新增，共 40 行 | desktops.json 条目（3.3） |
  | `src/SmartDesktop.Core/Models/DesktopCatalogDocument.cs` | 新增，共 24 行 | desktops.json 文档根 |
  | `src/SmartDesktop.Core/Models/AppSettings.cs` | 新增，共 53 行 | settings.json 文档根（3.4） |
  | `src/SmartDesktop.Core/Models/FloatingBallSettings.cs` | 新增，共 29 行 | floatingBall 节点 |
  | `src/SmartDesktop.Core/Models/FloatingBallPosition.cs` | 新增，共 23 行 | 停靠位置枚举 |
  | `src/SmartDesktop.Core/Models/ShortcutInfo.cs` | 新增，共 36 行 | .lnk 解析结果 |
  | `src/SmartDesktop.Core/Models/ShortcutKind.cs` | 新增，共 18 行 | Lnk / Url |
  | `src/SmartDesktop.Core/Models/ShortcutHit.cs` | 新增，共 28 行 | 扫描命中 |
  | `src/SmartDesktop.Core/Models/ReachabilityStatus.cs` | 新增，共 19 行 | 可达性四态 |
  | `src/SmartDesktop.Core/Models/Reachability.cs` | 新增，共 63 行 | 可达性结果 + 工厂方法 |
  | `src/SmartDesktop.Core/Models/ReachabilityAuditItem.cs` | 新增，共 22 行 | 核验单条 |
  | `src/SmartDesktop.Core/Models/ReachabilityAudit.cs` | 新增，共 48 行 | 核验汇总 |
  | `src/SmartDesktop.Core/Models/LinkUpdateReport.cs` | 新增，共 57 行 | 更新报告 |
  | `src/SmartDesktop.Core/Models/IgnoredShortcutEntry.cs` | 新增，共 23 行 | removed 条目重新出现 |
  | `src/SmartDesktop.Core/Models/MigrationItemKind.cs` | 新增，共 16 行 | File / Directory / NetworkShortcut |
  | `src/SmartDesktop.Core/Models/MigrationPlanItem.cs` | 新增，共 37 行 | 计划项（Selected 可写） |
  | `src/SmartDesktop.Core/Models/MigrationPlan.cs` | 新增，共 36 行 | 迁移计划 |
  | `src/SmartDesktop.Core/Models/MigrationStatus.cs` | 新增，共 16 行 | Moved / Failed / Skipped |
  | `src/SmartDesktop.Core/Models/MigrationResultItem.cs` | 新增，共 22 行 | 单项结果 |
  | `src/SmartDesktop.Core/Models/MigrationResult.cs` | 新增，共 43 行 | 迁移结果报告 |
  | `src/SmartDesktop.Core/Models/HealthIssueCode.cs` | 新增，共 22 行 | 健康问题类型 |
  | `src/SmartDesktop.Core/Models/HealthIssue.cs` | 新增，共 13 行 | 健康问题 |
  | `src/SmartDesktop.Core/Models/HealthReport.cs` | 新增，共 48 行 | 健康检查结果 |
  | `src/SmartDesktop.Core/Models/ElevationOperationKinds.cs` | 新增，共 14 行 | 7.5 已知 op 取值 |
  | `src/SmartDesktop.Core/Models/ElevationOperation.cs` | 新增，共 21 行 | payload 操作 |
  | `src/SmartDesktop.Core/Models/ElevationPayload.cs` | 新增，共 17 行 | payload 文件内容（7.5） |
  | `src/SmartDesktop.Core/Models/ElevationOperationResult.cs` | 新增，共 16 行 | 逐项结果 |
  | `src/SmartDesktop.Core/Models/ElevationResult.cs` | 新增，共 48 行 | 提权结果 |
  | `src/SmartDesktop.Core/Models/RepositoryLayout.cs` | 新增，共 118 行 | 目录布局、保留名、桌面目录名派生（3.1） |
  | `src/SmartDesktop.Core/Models/LinkId.cs` | 新增，共 55 行 | id = MD5(规范化目标) 32 位小写十六进制（3.2） |

  Storage（新增）：

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `src/SmartDesktop.Core/Storage/IJsonStore.cs` | 新增，共 54 行 | 读写契约（同步 + 异步） |
  | `src/SmartDesktop.Core/Storage/JsonLoadStatus.cs` | 新增，共 22 行 | Loaded / Missing / RecoveredFromBackup / Corrupted / UnsupportedVersion |
  | `src/SmartDesktop.Core/Storage/JsonLoadResult.cs` | 新增，共 41 行 | 读取结果 |
  | `src/SmartDesktop.Core/Storage/JsonStoreOptions.cs` | 新增，共 31 行 | 锁超时、后缀等选项 |
  | `src/SmartDesktop.Core/Storage/JsonStore.cs` | 新增，共 329 行 | 原子写、串行化、损坏隔离与备份恢复 |
  | `src/SmartDesktop.Core/Storage/JsonSerialization.cs` | 新增，共 57 行 | 统一序列化选项、UTF-8 无 BOM、LF 归一化 |
  | `src/SmartDesktop.Core/Storage/UtcDateTimeConverter.cs` | 新增，共 45 行 | 时间戳统一 UTC（落盘带 `Z`） |
  | `src/SmartDesktop.Core/Storage/ISchemaMigrator.cs` | 新增，共 25 行 | 单步迁移器（预留） |
  | `src/SmartDesktop.Core/Storage/SchemaMigratorChain.cs` | 新增，共 110 行 | 迁移链 + 校验 |
  | `src/SmartDesktop.Core/Storage/SettingsStore.cs` | 新增，共 65 行 | `ISettingsStore` 默认实现 |

  测试（新增）：

  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `tests/SmartDesktop.Core.Tests/TempDirectory.cs` | 新增，共 46 行 | 临时目录辅助 |
  | `tests/SmartDesktop.Core.Tests/JsonStoreTests.cs` | 新增，共 399 行 | 读写、原子替换、损坏恢复、并发、锁超时 |
  | `tests/SmartDesktop.Core.Tests/DocumentSerializationTests.cs` | 新增，共 268 行 | 用 3.2 / 3.3 / 3.4 样例校验字段名、枚举、时间戳 |
  | `tests/SmartDesktop.Core.Tests/SchemaMigratorChainTests.cs` | 新增，共 115 行 | 迁移链与非法构造 |
  | `tests/SmartDesktop.Core.Tests/SettingsStoreTests.cs` | 新增，共 95 行 | 设置加载、快照、立即落盘 |
  | `tests/SmartDesktop.Core.Tests/RepositoryLayoutTests.cs` | 新增，共 70 行 | 保留名与目录名派生 |
  | `tests/SmartDesktop.Core.Tests/LinkIdTests.cs` | 新增，共 64 行 | id 稳定性与 MD5 标准向量 |

- **回滚方式**：本条全部为新增文件，回滚 = 删除 `src/`、`tests/`、`SmartDesktop.sln`、`Directory.Build.props`、`.editorconfig`、`.gitignore`、`.gitattributes`，或直接 `git revert <本次提交>`。未修改任何既有文件（`DESIGN.md` / `DEVLOG.md` / `README.md` 除本条记录外未改动）。
- **验证**：
  - `dotnet build`：0 错误 0 警告（Core 开启 XML 文档文件，缺注释会告警，当前无告警）。
  - `dotnet test`：66 个用例全部通过，覆盖 JSON 读写、UTF-8 无 BOM + LF、原子替换与 `.bak`、损坏文件隔离与备份恢复、缺失 / 损坏 / 版本不受支持路径、24 路并发写、并发读写不出现撕裂、跨实例串行化、文件锁超时。
  - 全部新增文件编码校验：UTF-8 无 BOM + LF（`SmartDesktop.sln` 按 Visual Studio 惯例保留 BOM + CRLF，由 `.gitattributes` 声明）。
- **实现说明 / 待确认项**（不影响本次冻结，但需要其他轨道或 ADR 确认）：
  1. `IJsonStore` / `ISchemaMigrator` 放在 `Core/Storage` 而**不是** `Core/Contracts`：8.4 只列了 11 个接口，Contracts 保持"原样 11 个"；C / D 轨道同在 Core 程序集内，可直接依赖 `SmartDesktop.Core.Storage`。
  2. DTO 放在 `Core/Models`（8.3 的职责划分），Contracts 接口引用它们；App 层因此会用到 `SmartDesktop.Core.Models` 的数据类型，但不会引用任何实现类。
  3. 跨进程锁落在旁路文件 `<path>.lock`（`FileShare.None`），而不是目标文件本身——`File.Replace` 需要替换目标文件，持有其句柄会冲突。`.smartsd` 下因此会多出 `*.lock` 文件。
  4. `FloatingBallPosition` 补齐了四个角（3.4 示例只给出 `BottomRight`，5.2 要求吸附最近屏幕边缘）；若最终方案不同需走 ADR。
  5. 6.4 设置页提到但 3.4 未落盘的项（主题、界面语言、开机后延迟出现秒数）**未建模**，避免自行扩充 `settings.json` 字段。
  6. `.url` 的处理在文档内存在张力：5.3 说同步"只管理 .lnk 与 .url"，T-02 说"v1 按普通项处理"。`ShortcutKind` 只做类型标注，是否扫描 / 同步 `.url` 交由 C 轨道按 ADR 结论决定。
  7. `ShortcutInfo.IconIndex` 已建模，但 3.2 的 `links.json` 无对应键，v1 不持久化图标索引。
  8. `Save` 不检查目标文件是否已是更高 schema 版本；`UnsupportedVersion` 场景下调用方不应覆盖原文件（读取端不会隔离、不改写）。

---

### [DOC] 技术栈由 .NET 8 升级为 .NET 10

- **提交**：未提交（仓库尚未创建）
- **分支**：`main`
- **改动原因**：.NET 8 的支持已于 2026-11-10 终止（已过期一个多月），继续使用意味着运行时不再获得安全补丁。.NET 10 LTS 支持至 2028-11-14。项目尚未开始写代码，此时迁移无任何代码成本。对应 DESIGN.md 第 0.3 节 ADR-05。
- **改动内容**：
  - 目标框架 `net8.0-windows` → `net10.0-windows`（App 与 Core）
  - C# 语言版本 12 → 14（.NET 10 默认对应 C# 14）
  - 运行时标注 `.NET 8 LTS` → `.NET 10 LTS`
  - 8.9 节安装命令 `Microsoft.DotNet.SDK.8` → `Microsoft.DotNet.SDK.10`
  - 分层图两行同步调整尾部填充空格，保持 64 列对齐
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DESIGN.md` | L9 | 技术栈表 `.NET 8` → `.NET 10` |
  | `DESIGN.md` | L45 | ADR-05 `.NET 8 + WPF` → `.NET 10 + WPF` |
  | `DESIGN.md` | L108 | 分层图 App 框架标注 → `net10.0-windows`（填充空格 22→21） |
  | `DESIGN.md` | L114 | 分层图 Core 框架标注 → `net10.0-windows`（填充空格 19→18） |
  | `DESIGN.md` | L668 | 8.1 选型结论 `.NET 10` |
  | `DESIGN.md` | L675 | 体积行「需机器预装 .NET 10 Runtime」 |
  | `DESIGN.md` | L683 | 目标框架 App / Core 均 → `net10.0-windows` |
  | `DESIGN.md` | L684 | C# 语言版本 `12` → `14` |
  | `DESIGN.md` | L685 | 运行时 `.NET 8 LTS` → `.NET 10 LTS` |
  | `DESIGN.md` | L697 | 解决方案结构树 Core → `net10.0-windows` |
  | `DESIGN.md` | L706 | 解决方案结构树 App → `net10.0-windows` |
  | `DESIGN.md` | L845 | 8.9 环境表「安装 .NET 10 SDK」 |
  | `DESIGN.md` | L853 | winget 命令 → `Microsoft.DotNet.SDK.10` |
- **回滚方式**：将上述 13 处 `.NET 10` / `net10.0-windows` / `C# 14` 逐处改回 `.NET 8` / `net8.0-windows` / `C# 12`，并还原 L108、L114 的填充空格数（21→22、18→19）。仓库建立后可用 `git revert` 整体撤销。
- **验证**：
  - 全文检索 `net8`、`.NET 8`、`SDK.8`、`C# 12` 均无残留
  - 分层图 L107-L126 各行显示宽度核验：L108、L114 均为 64 列，与上下边框一致
  - 本机已实测 .NET SDK 10.0.405：新建 WPF 项目 `dotnet build` 0 错 0 警告；DESIGN.md 8.7 的单文件发布命令产出 62 MB exe；ISCC 编译 .iss 成功产出安装包

---

### [DOC] 新建 README.md

- **提交**：未提交
- **分支**：`main`
- **改动原因**：项目需要一份文档导航，说明各文档职责与权威性，并明确验收基准与 DEVLOG 规则。
- **改动内容**：新建 README.md，包含文档导航表、DESIGN.md 章节导读与阅读路径、验收基准（以 DESIGN.md 为最终唯一参考）、DEVLOG 强制规则、开发环境与构建命令、提交前自检清单、仓库结构、协作红线。
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `README.md` | 新增，共 164 行 | 新建文档导航 |
- **回滚方式**：删除 `README.md`。
- **验证**：人工通读；确认引用的 DESIGN.md 章节号（0.3 / 1.4 / 8.3 / 8.4 / 8.7 / 9.1）与实际文档一致。

---

### [DOC] 新建 DEVLOG.md

- **提交**：未提交
- **分支**：`main`
- **改动原因**：建立可回滚的改动历史记录机制。每次代码修改须说明改动内容、文件路径与行号。
- **改动内容**：新建 DEVLOG.md（本文档），包含条目格式模板、轨道编号表、行号约定、回滚方式写法，以及 2026-12-18 的三条实际改动记录。
- **涉及文件**：
  | 文件 | 行号 | 改动 |
  | --- | --- | --- |
  | `DEVLOG.md` | 新增 | 新建开发日志 |
- **回滚方式**：删除 `DEVLOG.md`，同时删除 `README.md` 中「DEVLOG 规则」一节与文档导航表中对应行。
- **验证**：条目模板中的轨道编号与 DESIGN.md 第 9.1 节一致。
