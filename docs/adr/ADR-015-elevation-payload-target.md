# ADR-015:提权 payload 的目标目录与目标白名单

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-18 |
| 相关章节 | DESIGN.md 7.5、7.6、4.5 |

---

## 背景

B 轨实现时发现:提权 payload 的操作项只有 `op` / `sourcePath` / `targetName`,**没有目标目录**。因此 7.6 要求的"公共桌面的普通文件迁到 `files`"无法表达 —— `moveToLibrary` 只能表达"把 .lnk 移出公共桌面(副本已在 links)"。

若靠 payload 携带目标目录来补齐,会引入新的提权风险:payload 是攻击者可构造的文件,里面的目标目录也会被攻击者控制,等于允许"把公共桌面的文件挪到任意目录"。

## 决策

1. `ElevationOperation` 增加可选字段 `targetDirectory`;`targetName` 保留。
2. `op` 新增取值 `moveToFile`(把公共桌面的普通文件移到目标目录),与既有 `moveToLibrary` 并列。新增 op 取值必须走 ADR(本条即授权)。
3. **目标白名单不来自 payload**:子进程从**本地状态指针**(ADR-014)读取仓库根目录,只允许目标落在 `<root>\files` 或 `<root>\links` 之下;payload 中的 `targetDirectory` 必须落在该白名单内,否则拒绝并记录原因。
   - 信任链:白名单根来自程序自己写的本地指针(同一用户权限),不是来自 payload。
4. 源侧白名单不变:仍由 `PublicDesktopPathGuard` 把关(绝对路径、禁通配符、禁 ADS、禁目录本身、禁重解析点、禁目录)。
5. **依赖顺序**:ADR-014 必须先落地,ADR-015 才能实现目标侧白名单。

## 影响

- A2 轨:在 `Core/Models` 扩展 `ElevationOperation` 与 `ElevationOperationKinds`(属 Models,不是冻结的 Contracts,**无需重新冻结 11 个接口**)。
- B 轨:子进程增加目标侧校验,并读取本地状态指针。
- D 轨:7.6 公共桌面普通文件迁移改用 `moveToFile`。
- E 轨:提权 payload 写盘逻辑(App 侧 `IElevationPayloadWriter`)需支持新的 op 与字段。
