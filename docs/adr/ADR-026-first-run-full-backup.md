# ADR-026:首次运行全量备份(备份本体即 links,外加一份覆盖清单)

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-19 |
| 相关章节 | DESIGN.md 3.2、4.4、7.5、7.6 |

---

## 背景

用户裁决要求「安装后第一次运行时即进行全量扫描对所有用户目录下的快捷方式录入备份」,且「**有这个备份在**」是后续维护的前置条件。

已核实的现状:`links` 本来就是「全局唯一副本」目录 —— `ILibraryService.Upsert(item, lnkSourcePath)` 会把 `.lnk` 副本复制进 `<root>\links` 并在 `links.json` 登记 `sourcePaths`;`UpdateLibrary(scanRoots, ct)` 就是「扫描给定根 → 副本收进 links → 记录来源」。**所以「备份到 links」不需要新机制,缺的只是「覆盖清单 + 完成判据 + 提权读取」。**

## 决策

1. **备份位置**:**备份本体就是链接库本身** —— 首次全量扫描把每个用户桌面上的 `.lnk` 副本收进 `<root>\links`,与既有链接库同一目录、同一套 `links.json` 登记。
   - 直接复用 `UpdateLibrary(scanRoots, ct)`,扫描根 = `GetAllUserDesktopPaths()` + 仓库各【桌面】+ 公共桌面;
   - **不新建** `.smartsd\backup\` 目录、不新建备份文件布局;`links` 已在 `RepositoryPathGuard` 白名单内,提权写入**无需放宽白名单**。
2. **「备份已完成」的判据**:不能只看 `links` 非空(可能是用户自己放的)。新增 **覆盖清单**(索引,不是备份本体) `<root>\.smartsd\backup-manifest.json`:记录完成时间、扫描根列表、每个已备份源路径 → `links` 内文件名 + 大小 + 最后写入时间 + **SHA-256**。用 `IJsonStore` 原子写(与 `links.json` 同机制)。
3. **「第一次运行」判定**:以 `backup-manifest.json` **不存在**为准(不用 settings 布尔标记 —— 设置可能来自旧版本或被用户替换;清单本身是最可靠判据)。清单存在但校验失败(缺副本 / 哈希不符)视为**备份损坏**,必须重建后才能维护。
4. **必须提权执行**:跨用户**读取**他人 `Desktop` 通常也被 ACL 拒绝;备份不全 = 后续可能删掉无备份的快捷方式。新提权 op **`backupUserDesktops`**:子进程**自行枚举**用户桌面(用户根不来自 payload),把副本写入 `<root>\links`、写清单。目标侧白名单沿用 `RepositoryPathGuard`(根取自本地状态指针)。
5. **只增不改**:已存在且哈希一致的条目跳过;源文件变化的条目**追加新版本**,不覆盖 —— 删除后要能恢复。
6. **恢复入口**:提供「从 links 恢复到原路径」,作为删除动作的兜底;F 轨卸载时**不**自动恢复他人桌面(卸载只还原当前用户原始桌面)。
7. **失败处理**:备份失败 / 用户取消 UAC → **不得进入维护**(ADR-027),UI 明示「备份未完成,暂不能管理其他用户桌面」。
8. **命名统一(本 ADR 相对草案的更正)**:草案 ADR-025 决策 4 写 `backupEntryId`,**不采纳**;清单条目字段统一为 **`backupEntrySha256`**(副本哈希)+ **`backupSourcePath`**(原始来源路径),与 `BackupManifestEntry` 模型一致。id 无法证明副本未损坏,哈希才是证据。

## 影响

- 备份占用磁盘(用户数 × 桌面快捷方式数,量级很小)。
- `links` 内文件增多会让对账逻辑的孤儿 / 缺失统计变大 —— 需确认 `ILibraryItemEditor.Reconcile()` 不受影响(C 轨确认:备份副本**不产生** `OrphanFileNames`)。
- 引入 SHA-256(Core 侧 `System.Security.Cryptography`)。
- 契约面新增 `IBackupManifestStore`(C 轨实现:读写 `<root>\.smartsd\backup-manifest.json`)。
