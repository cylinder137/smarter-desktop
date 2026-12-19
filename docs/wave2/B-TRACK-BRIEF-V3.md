# B 轨任务书(第 3 版):跨用户桌面枚举 + 图标提取 + 跨用户提权 op 与守卫

| 项 | 内容 |
| --- | --- |
| 基线 | `main` = `1dceee1`(含 ADR-022 ~ ADR-027 裁决与契约面 v3) |
| 依据 | ADR-022(扫描范围)、ADR-024(图标契约)、ADR-025(跨用户提权 op 与守卫)、ADR-026(首次备份的提权执行) |
| 写入边界 | `src/SmartDesktop.Core/Shell/**`、`Core/Native/**`、`Core/Diagnostics/**`、`tests/SmartDesktop.Core.Tests/Shell/`(`/Diagnostics/`)、以及 `Core/Composition/CoreServiceProvider.cs` 中**属于 B 轨的成员与工厂** |

> 本任务书由验收方(DOC 轨)依据已入库的 ADR-022 / ADR-024 / ADR-025 / ADR-026 撰写,派发前请以仓库 `docs/adr/` 中的正式 ADR 为准。

## 必交付

### 1. `GetAllUserDesktopPaths()` 真实实现(ADR-022)

- 在 `Core/Shell/KnownFolderService.cs` 上**覆盖**契约里的默认接口实现;默认实现保留作为响亮失败护栏,但不再被触发。
- 枚举 `C:\Users` 下每个用户目录的 `Desktop`:
  - **跳过重解析点**(`Default` / `Default User` / `All Users`);
  - `Public` **不混入**本列表,仍走 `GetPublicDesktopPath()`;
  - 缺失 `Desktop` 的用户如实返回 `DesktopPath = null`;
  - **无权限目录一律跳过并记日志**,不报错、不中断整批;
- **永不抛异常**:单个用户枚举失败只跳过该用户。
- 返回 `UserDesktopPath` 五字段模型(用户名 / `DesktopPath` / `Exists` / `HasShortcut` / `Accessible`)。

### 2. `IIconService` 实现(ADR-024)

- 签名固定:`bool TryGetIconPng(string path, string? iconPath, int iconIndex, int size, out byte[]? png)`。
- **Core 不得依赖 WPF,也不得引入 `System.Drawing.Common`**(8.2 / 8.4):只返回 PNG 字节,App 侧转 `ImageSource` + `Freeze`。
- 原生声明收敛到 `Core/Native/**`(ADR-16);**句柄必须释放,含失败路径**。
- 失败返回 `false`,**不抛异常**;跨用户图标取不到**不是错误**,不得弹窗、不得中断列表渲染。
- 进程内缓存键:`path + iconPath + index + size + mtime`。
- 组合根工厂**不得**调用 `RequireRepositoryRoot()` —— 未初始化 / 卸载场景也要能取图标。

### 3. `UserDesktopPathGuard` 新守卫(ADR-025 决策 2)

- 与 `PublicDesktopPathGuard` / `RepositoryPathGuard` 同构、从严:
  - 目标必须落在**子进程自行枚举**得到的某个用户 `Desktop` 目录之内,不能是目录本身;
  - **用户根绝不接受 payload 提供** —— payload 的 `owner` 只是意图声明,不构成授权;
  - 禁通配符、禁备用数据流、禁 `..` 逃逸、路径链上禁重解析点;
  - **只允许 `.lnk` / `.url`**,其余扩展名一律拒绝。
- 既有 `RepositoryPathGuard` / `PublicDesktopPathGuard` 的白名单**不放宽**。

### 4. 三个新提权 op 的子进程实现(ADR-025 / ADR-026)

| op | 语义 | 强制校验 |
| --- | --- | --- |
| `writeToUserDesktop` | 把仓库 `links` 内的 `.lnk` 复制到指定用户桌面 | 源必须在仓库白名单内;目标须过 `UserDesktopPathGuard` |
| `deleteFromUserDesktop` | 删除指定用户桌面内的指定 `.lnk` | **必须带 `backupEntrySha256` + `backupSourcePath`,子进程独立复核副本存在且哈希匹配,否则拒绝该项** |
| `backupUserDesktops` | 枚举全部用户桌面,把 `.lnk` 副本备份进 `links` 并写清单 | 用户根由子进程枚举;目标侧白名单沿用 `RepositoryPathGuard`(根取自本地状态指针) |

- 未知 op 一律拒绝(现有「拒绝未知操作类型」断言不得放宽)。
- 失败处理沿用 7.5:单项失败不阻断其余项,逐项结果回写 result 文件。

### 5. 组合根接线

- 在 `Core/Composition/CoreServiceProvider.cs` 中接入 `IIconService` 成员与工厂(**只改 B 轨自己的成员与工厂**;C 轨同期也在改这个文件,按成员分块提交,不要顺手改别人的成员)。
- `GetAllUserDesktopPaths()` 的默认实现**不需要**在契约里删掉,但 B 轨的 `KnownFolderService` 必须是真实实现。

### 6. 顺带修一个已知偶发项(非本轮回归,但在真机打包前必须消掉)

- 现象:全量 `dotnet test` 偶发一例失败 —— `AppLogTests.并发写入_不丢行且每行完整`(读日志文件时抛 `IOException`);单跑该测试类 8/8 通过、全量复跑也通过。
- 归属:`Core/Diagnostics/AppLog.cs` 与 `tests/SmartDesktop.Core.Tests/Diagnostics/AppLogTests.cs` 属 **B 轨**。
- 要求:让**并发写日志 + 读日志**在文件被占用时不抛异常(例如以 `FileShare.ReadWrite` 打开并对 `IOException` 做有界重试),并加一条能稳定复现并发读写的用例。**这条在 F 轨出实机测试包之前必须收口** —— 打包给用户复现时,偶发红测会直接变成「装完就报错」的观感。

### 7. 测试(归 `tests/SmartDesktop.Core.Tests/Shell/`,**不要新建目录**)

- `UserDesktopPathGuard` 四类拒绝:**拒绝非 `.lnk` / 拒绝 payload 指定用户根 / 拒绝重解析点 / 拒绝无备份删除**。
- `GetAllUserDesktopPaths()`:跳过重解析点、无权限用户跳过不抛异常、`Public` 不混入。
- `IIconService`:成功返回 PNG 字节、失败返回 `false` 而非抛异常、缓存命中。
- 三个新 op:白名单外目标被拒、无备份的删除被拒、批量单项失败不阻断其余项。

## 约束

1. **先读 ADR-022 / ADR-024 / ADR-025 / ADR-026**,签名与语义逐字照抄;要改先走 ADR(9.2),不要「顺手调整」。
2. 写入边界只限上表所列目录;**不要碰** `Core/Shortcuts/**`、`Core/Sync/**`、`Core/Migration/**`、`Core/Desktops/**`、`Core/Models/**`、`Core/Contracts/**`、`App/**`、`Core/Storage/**`。
3. 共享目录 `E:\personalProjects\smarter desktop project file` 的 HEAD 停在 `feature/C-sync` 且有他人在途改动:**禁止**在那里切分支 / reset / `restore --worktree` / `checkout --`。用独立 worktree:`git worktree add -b feature/B-user-desktop-icon <独立目录> main`。
4. 提交带路径限定:**禁止** `git add -A` / `git add .` / 不带路径的 `git commit`;提交前查 `git diff --cached --name-status`。
5. **不要 push origin**;合入 main 由验收方推进。
6. 每次改动在 `DEVLOG.md` 追加记录(改了什么 + 文件路径 + 行号 + 回滚方式),DEVLOG 只增不删。
7. 提交前 `dotnet build` 0 错 0 警告、`dotnet test` 全绿;测试用独立 `--artifacts-path`,避免与他人抢 obj/bin 锁。
8. 跨用户写入与删除是**扩大攻击面**的改动,提交说明必须写清守卫为何从严;F 轨的实机包需要明示该能力。
