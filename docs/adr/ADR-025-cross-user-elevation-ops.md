# ADR-025:跨用户写入与删除的提权 op 与白名单守卫

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-19 |
| 相关章节 | DESIGN.md 7.5、8.5 |

---

## 背景

用户裁决要求「跨用户写入和删除都做上」。其他用户目录通常不可写;公共桌面写入已有 ADR-019 的提权 op(`restoreToPublicDesktop`)。

## 决策

1. **新增提权 op**(7.5 规定新增取值必须走 ADR):
   - `writeToUserDesktop`:把仓库 `links` 内的 `.lnk` 复制到指定用户桌面(源必须在仓库白名单内);
   - `deleteFromUserDesktop`:删除指定用户桌面内的指定 `.lnk`(**必须先过备份闸门**);
   - `backupUserDesktops`:见 ADR-026 决策 4。
2. **新增白名单守卫 `UserDesktopPathGuard`**(与 `PublicDesktopPathGuard` / `RepositoryPathGuard` 同构、从严):
   - 目标必须落在「**子进程自行枚举**得到的某个用户 `Desktop` 目录」之内,不能是目录本身;
   - 用户根**绝不接受 payload 提供** —— 与 ADR-015 第 3 条「白名单根不来自 payload」同一原则;payload 里的 `owner` 只是意图声明,子进程必须用自己的枚举结果复核;
   - 禁通配符、禁备用数据流、禁 `..` 逃逸、路径链上禁重解析点;
   - **只允许 `.lnk` / `.url`**,其余扩展名一律拒绝(防止提权子进程变成「删除任意用户文件」的工具)。
3. **提权是唯一写删路径**:非提权进程对他人桌面**只读**(且多数情况读不到);任何写删都必须经 `IElevationService.RunElevatedAsync`。
4. **删除凭据(本 ADR 相对草案的更正)**:草案写的是 `backupEntryId`,**不采纳** —— 条目 id 只能证明「清单里有这条」,不能证明副本未被损坏。统一改为 payload 带 `backupEntrySha256` + `backupSourcePath`,子进程**独立复核**备份副本存在且哈希匹配,否则拒绝该项删除。
5. 保留 `RepositoryPathGuard` / `PublicDesktopPathGuard` 现有白名单**不放宽**;新守卫只覆盖「用户桌面」这一类新目标。

## 影响

- 攻击面显著扩大(提权子进程可写删他人桌面快捷方式),因此守卫必须从严,且单测至少覆盖四类:拒绝非 `.lnk`、拒绝 payload 指定用户根、拒绝重解析点、拒绝无备份删除。
- F 轨安装器需明示该能力。
- 模型侧:`ElevationOperation` 增 `owner` / `backupEntrySha256` / `backupSourcePath` 三个可选字段(ADR-02 契约面 v3)。
