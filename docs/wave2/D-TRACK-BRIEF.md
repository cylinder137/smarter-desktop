# D 轨任务书:迁移归档 + IDesktopService 实现

> 本文件是 D 轨的开工依据,与 DESIGN.md 同为事实来源。任务书只做**任务指派**,设计细节一律以 DESIGN.md 相应章节为准。
> 派发方:验收方(协调)。基线 commit:`b358b6d`(main,含 A / B / C 三轨交付与 ADR-10 ~ ADR-17)。

---

## 0. 基线、分支与工作区纪律

- **基线**:\`main\`(当前 `b358b6d`)。开工前先执行 \`git log --oneline -n 1 main\` 确认;若期间 main 已推进(C2 / B2 / A2 已在并行),**先 rebase 或 merge main 再提交**。
- **分支**:\`feature/D-migration\`。
- **必须用独立 worktree**,禁止在共享目录切分支:

```text
git worktree add -b feature/D-migration <你的独立目录> main
```

  共享目录已有其他轨在作业(E 轨的 \`App/**\`、C2 的互操作层迁移),在其目录里切分支或 reset 会改写所有人的工作区文件 —— 2026-12-18 已因��发生过一次(详见 9.6 第 6~8 条)。
- **提交**:\`git add -- <只属于你的路径>\` + \`git commit -m "[D] ..."\`;**禁止** \`git add -A\` 与不带路径的 \`git commit\`。

## 1. 你拥有的目录(其他轨不得写入,你也不得写入其他轨目录)

| 用途 | 路径 |
| --- | --- |
| 实现 | `src/SmartDesktop.Core/Migration/**` |
| 实现 | `src/SmartDesktop.Core/Desktops/**` |
| 单元测试 | `tests/SmartDesktop.Core.Tests/Migration/**` |
| 单元测试 | `tests/SmartDesktop.Core.Tests/Desktops/**` |

**例外(唯一一处)**:\`src/SmartDesktop.Core/SmartDesktop.Core.csproj\` 里**只允许**新增一条 \`Microsoft.VisualBasic.Core\` 的 \`PackageReference\`(回收站 API)。A2 轨随后动 csproj 时不要重复添加。

## 2. 必读

- DESIGN.md:第 3 章(数据模型与存储约定)、4.3、4.5、4.7、5.3、5.6、5.7、7.2.2、7.4、7.6、7.7、7.8、8.5、8.8、9.1、9.3、9.5、9.6
- ADR:\`docs/adr/ADR-010-desktop-service-ownership.md\`(你的归属)、\`ADR-012-desktop-folder-name-uniqueness.md\`(Create 定名)、\`ADR-014-local-state-pointer.md\`(\`systemDefaultDesktopPath\` 语义)、\`ADR-015-elevation-payload-target.md\`(提权 payload)、\`ADR-017-e-track-contract-gaps.md\`(契约面 v2 与 E 轨已确认的实现假设)

## 3. 你要实现的契约

### 3.1 IFileMigrationService(v1 冻结,2 个成员)

```csharp
MigrationPlan Plan(IReadOnlyList<string> sourceRoots);
MigrationResult Execute(MigrationPlan plan, bool useRecycleBin);
```

### 3.2 IDesktopService(v1 冻结,5 个成员)

```csharp
IReadOnlyList<DesktopDefinition> GetDesktops();
DesktopDefinition Create(string displayName, IEnumerable<string>? initialShortcutIds = null);
void Rename(string desktopId, string newDisplayName);
void Delete(string desktopId, bool keepFiles);
bool SwitchTo(string desktopId, out string? error);
```

### 3.3 ADR-17 追加的 2 个成员(**接口文件尚未更新,你要先实现**)

```csharp
void SetShortcutIds(string desktopId, IEnumerable<string> shortcutIds);
void AddShortcut(string desktopId, string shortcutId);
```

A2 轨会把这 2 个成员加进 \`IDesktopService\`。你**现在就按上面的精确签名实现这两个 public 方法**,接口文件更新后你的类自动满足契约、不会编译失败。签名不得改写(含可空标注与参数名)。

## 4. 关键行为规格

### 4.1 普通文件迁移(4.3 / 7.6)

1. 扫描源:`%USERPROFILE%\Desktop` 与 `C:\Users\Public\Desktop` 下的**非 .lnk 项**;\`.url\` 单列一组由用户勾选(它们既不是快捷方式也不是普通文件)。
2. 计划项默认**全选**且 \`Selected\` 可写(向导要逐项取消);每项带 \`PlannedTargetPath`(已处理同名冲突)。
3. **同名冲突加序号**:`报告.txt` → `报告 (2).txt` → `报告 (3).txt`。
4. **跨卷**用 \`Microsoft.VisualBasic.FileIO.FileSystem.MoveFile`;**失败必须保留原文件**,绝不"搬一半丢一半"——单项失败不中断整批,记入 \`MigrationResult\`。
5. 位于公共桌面的项标 \`RequiresElevation = true`,执行时走 B 轨的 \`IElevationService`。
6. 长路径统一加 `\\?\` 前缀(7.8)。
7. 4.7:每步开始前做**状态快照**(记录已移动文件的原路径),回退时把文件移回原处;原路径被占用则提示而非覆盖。

### 4.2 IDesktopService 实现(ADR-10)

| 成员 | 规格 |
| --- | --- |
| \`GetDesktops\` | 经 \`IJsonStore\` 读 \`desktops.json`(\`DesktopCatalogDocument`);文件缺失 → 空列表;状态非 \`Loaded` 时不覆盖原文件(3.5) |
| \`Create\` | 按 **ADR-12** 定名:显示名可重名,**目录名必须唯一**,冲突追加 \` (2)` 序号;默认名 \`新建桌面n` 取最小可用 n;默认勾选当前桌面的链接清单(6.2);写 \`desktops.json` |
| \`Rename\` | **只改显示名,不动磁盘目录名**(3.1 显示名与目录名解耦) |
| \`Delete\` | 严格按 **5.6** 六步(见 4.3) |
| \`SwitchTo\` | 严格按 **5.3** 六步(见 4.4) |
| \`SetShortcutIds` / \`AddShortcut` | 写该桌面的 \`shortcutIds` 并落盘;受影响时同步投影(4.5) |

### 4.3 Delete 的执行顺序(5.6,顺序不可调换)

1. **备份**:遍历该桌面目录内所有 .lnk,确保 links 中有副本;缺失则用 C 轨的 \`ILibraryService.Upsert` 补入并记录来源路径。
2. **询问**:是否保留这个桌面里的文件?(UI 层负责弹窗,Core 只接收 \`keepFiles` 布尔)
3. **保留** → 在 \`<root>\files` 下新建与桌面**同名**的文件夹(已存在则追加时间戳后缀,如 \`工作桌面 (20261218-160500)`),把该桌面目录下**所有非快捷方式文件**移进去;然后删除桌面文件夹与 JSON 条目。
4. **不保留** → 完成 .lnk 备份后,直接删除整个桌面文件夹与 JSON 条目。
5. 删除的是当前桌面 → 切到默认桌面(默认桌面也被删则切到第一个剩余桌面)。
6. **文件仓库桌面(kind=Files)不可删除**。
7. 链接库条目**保留**(其他桌面可能仍在用),只从本桌面清单移除。

### 4.4 SwitchTo 的执行顺序(5.3)

1. 校验目标目录存在且可写 —— 失败即中止,**不改动系统**。
2. 同步 .lnk:用 C 轨的 \`DesktopLinkSynchronizer` 按清单投影(只动 .lnk/.url,普通文件永不被删)。
3. 调 B 轨的 \`IKnownFolderService.TrySetDesktopPath` 切系统桌面路径。
4. 调 B 轨的 \`IShellRefreshService` 刷新(两级刷新,B 已实现;**不要自己重启 explorer**)。
5. **成功后更新两个 currentDesktopId**:\`settings.currentDesktopId` 与 \`desktops.json.currentDesktopId`(ADR-17 已确认这条实现假设,E 轨依赖它)。
6. 失败回滚:第 3 或第 4 步异常时,尝试把桌面路径改回切换前的值。

### 4.5 files 的双重身份(7.4)

- \`files` 注册为 \`kind = "Files"` 的桌面,可直接切换过去。
- **快捷方式同步只写 files 根目录;归档一律进子目录**,两者不冲突。

### 4.6 旧桌面残留清理(G7,不新增接口)

清理旧私人桌面残留 = 把其中的 .lnk **迁进 links(移动)**,复用 \`IFileMigrationService` 的逐项 \`PlannedTargetPath` 语义;普通文件不动。统计与删除入口由 6.4 设置页触发。

### 4.7 提权 payload(ADR-15)

- 公共桌面**普通文件**迁移用 \`op = "moveToFile"` + 可选 \`targetDirectory`。
- **目标白名单不来自 payload**:子进程从本地状态指针(ADR-14)读仓库根,只允许目标落在 \`<root>\files` 或 \`<root>\links` 之下 —— 这是 B 轨实现的校验,你的责任是**不要自行放宽**。
- 你负责用 \`Core.Models\` 里的 \`ElevationPayload` / \`ElevationOperation` 构造 payload(直接 \`System.Text.Json` 序列化即可,**不要等 B2 的公共 writer**,集成波再抽公共实现),再调 \`IElevationService.RunElevatedAsync`。
- UAC 被拒(1223)→ \`ElevationResult.IsCancelled` → 该项降级为"留在公共桌面",不阻断其余项(R-03)。

### 4.8 日志(7.7)

破坏性操作(移动 / 删除文件、删除桌面目录、写入归档)**先写意图日志再执行**。统一日志入口 \`Core/Diagnostics/**` 由 **B2 轨**建立(9.1 归 B 轨);在你交付时若它尚未落地,先在自己目录内用最小日志抽象,**不要新建 \`Core/Diagnostics/**` 目录**,B2 落地后统一切换并在 DEVLOG 说明。

### 4.9 工程约束(8.5 / 8.8)

- 你的目录里**不需要**任何 P/Invoke 或 COM 声明;原生互操作层正在由 C2 / B2 收敛到 \`Core/Native/**`。
- 4 空格缩进、file-scoped namespace、\`Nullable enable`、公共类型必须有 XML 文档注释。
- 不引入第三方依赖(除第 1 节允许的那一条)。
- **Core 不得引用任何 WPF 命名空间**;不得在 App 层做 IO。

## 5. 跨轨依赖(已在 main,直接调用,不要自己实现)

| 需要 | 来自 | 位置 |
| --- | --- | --- |
| \`IKnownFolderService` / \`IShellRefreshService` / \`IElevationService` / \`IHealthService` | B 轨 | \`Core/Shell/**` |
| \`ILibraryService`(Upsert 用于备份 .lnk)/ \`DesktopLinkSynchronizer` / \`IShortcutScanner` | C 轨 | \`Core/Shortcuts/**`、\`Core/Sync/**` |
| \`IJsonStore` / \`ISettingsStore` / \`DesktopCatalogDocument` / \`DesktopDefinition` / \`AppSettings` / \`MigrationPlan` / \`MigrationPlanItem` / \`MigrationResult` / \`ElevationPayload` / \`RepositoryLayout` | A 轨 | \`Core/Models`、\`Core/Storage/**` |

## 6. 验收标准

**单元测试**(落在 9.5 规定的子目录,命名空间 \`SmartDesktop.Core.Tests.Migration` / \`.Desktops`)必测场景:

1. 同名冲突加序号(2)/(3)。
2. 跨卷失败**保留原文件**,且不中断整批。
3. 文件被占用 → 跳过并记录,其余继续。
4. Delete 前该桌面独有的 .lnk 全部进了 links(可恢复)。
5. keepFiles = true → files 下生成同名归档目录;同名已存在时加时间戳后缀;普通文件确在其中、.lnk 不在其中。
6. keepFiles = false → 桌面文件夹与 JSON 条目都被删除,链接库条目保留。
7. Create 按 ADR-12 定名(含重名与 "新建桌面n" 两种路径)。
8. SwitchTo 六步顺序:校验失败不改动系统;同步后目录 .lnk 与清单一致;成功后**两个 currentDesktopId 都被更新**;第 3 步失败时回滚。
9. **普通文件永不被同步删除**(5.3 关键约束)。

**质量门**:\`dotnet build\` 0 错 0 警告;\`dotnet test\` 全绿(基线 141 + 你的用例);跨卷 / 占用场景用临时目录构造,**不要在真机真实桌面上做破坏性验证**。

## 7. 汇报格式(与验收一致)

提交后请给出:分支 + commit hash;改动文件清单 + 行号区间;DEVLOG 条目(改了什么 / 哪个文件 / 哪几行 / 如何回滚);build 与 test 输出;以及四项自检 —— 是否越界写入他轨目录、是否引入第三方依赖、是否在 App 层出现 P/Invoke、Core 是否引用了 WPF 命名空间。**未验证项要明示**,不要写成"已验证"。

## 8. 明确不做

不改 \`Core/Contracts`(已冻结)、不改 \`Core/Models`(A2 负责 \`isCommon` 与 \`systemDefaultDesktopPath`)、不新建 \`Core/Diagnostics/**`、不改 \`Core/Native/**`、不动 \`App/**`。v1 不做壁纸与图标自定义(1.3 已排除)。
