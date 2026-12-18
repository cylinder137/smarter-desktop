# ADR-019:新增提权 op `restoreToPublicDesktop`(把条目放回公共桌面)

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-18 |
| 提出方 | 验收方(DOC 轨) |
| 前置 | ADR-014(本地状态指针)、ADR-015(目标白名单)、ADR-018(契约面 v2) |
| 相关章节 | DESIGN.md 4.5、6.3、7.5、7.6、8.5 |

---

## 背景

6.3 的链接库行操作有【设为通用】(= 放回公共桌面,需提权),4.5 阶段 4 也需要「回退」这一动作。但 7.5 规定 `op` 的新增取值必须走 ADR,ADR-017 的 G6 也只写了「需单独 ADR」,至今没有这份 ADR —— B 轨因此无法实现(不擅自实现未授权的提权动作是对的)。

同时,现有两个 op(`moveToLibrary` / `moveToFile`)的方向都是**从公共桌面移出**,无法表达「写回公共桌面」。

## 决策

1. **新增 op**:`ElevationOperationKinds.RestoreToPublicDesktop = "restoreToPublicDesktop"`。
2. **语义**:把仓库内的一个 .lnk **复制**回公共桌面目录,使它成为通用项(所有人都能看到的桌面图标)。
   - 原文件保留在 `<root>\links` 内不动 —— links 是 .lnk 真源(ADR-01),公共桌面只是它的投影之一。
   - 复制而非移动:避免把真源搬出仓库。
3. **payload 形状**:
   ```json
   { "op": "restoreToPublicDesktop", "sourcePath": "<root>\\links\\Foo.lnk", "targetName": "Foo.lnk" }
   ```
   - `targetName` 必须是**纯文件名**(不含目录分隔符、不含 `..`、不含通配符、不含 ADS);
   - **不接受** `targetDirectory`:目标固定为公共桌面目录,不允许 payload 指定。
4. **校验(子进程侧,双重)**:
   - 源侧:`sourcePath` 必须落在**仓库白名单根**之下 —— 根目录取自**本地状态指针**(ADR-014),只允许 `<root>\links` 与 `<root>\files`;白名单**不来自 payload**(ADR-015)。
   - 目标侧:固定为公共桌面目录;同名文件**已存在则不覆盖**,该项记为「已存在」并视为成功(幂等)。
   - 沿用既有源侧防线:绝对路径、禁通配符、禁 ADS、禁目录本身、禁重解析点(ADR-015 第 4 条)。
5. **两类 op 的校验方向不同**(7.5 已同步修订):
   - 从公共桌面**移出**(`moveToLibrary` / `moveToFile`):源必须在公共桌面目录内;
   - 向公共桌面**写入**(`restoreToPublicDesktop`):源必须在仓库白名单根内,目标固定为公共桌面目录。
   - 两条规则都写进 7.5,避免实现方误读成「所有 op 的源都得在公共桌面里」。
6. **职责边界**:子进程只做文件复制,**不写任何 JSON**;条目标记为通用(`LibraryItem.isCommon = true`,ADR-018)由父进程在收到成功结果后更新(实现方:C 轨)。
7. **失败处理**:文件被占用 → 保留现状、该项失败并报告,不阻断其余项(7.5 失败处理不变)。
8. **权限**:写入 `C:\Users\Public\Desktop` 需要管理员权限,与其他 op 走同一提权通道(同一子进程可批量执行,4.5 的「批量移除合并为一次提权」同理适用)。

## 影响

- A2 轨:`Core/Models/ElevationOperationKinds.cs` 增加常量;`ElevationOperation` 已按 ADR-015 具备 `targetDirectory`,本 op 不使用该字段。
- B 轨:子进程增加 `restoreToPublicDesktop` 分支 + 仓库白名单校验(依赖 ADR-014 的 `LocalStateStore` 落地)。
- C 轨:`ILibraryItemEditor.TrySetCommon(itemId, true)` 走该 op;成功后更新 `isCommon`。
- E 轨:`IElevationPayloadWriter` 需支持该 op(只写 `sourcePath` + `targetName`)。
- 不修改任何已冻结的 Contracts 接口签名(Models 扩展,非契约面)。
