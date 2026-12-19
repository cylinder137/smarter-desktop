# ADR-022:扫描范围扩展到 `C:\Users` 下所有用户桌面

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-19 |
| 提出方 | 主轨(验收方裁决:E 轨代办起草) |
| 相关章节 | DESIGN.md 4.4、5.3、7.3.3、8.4、8.8 |

---

## 背景

用户裁决原文:「……后续自动刷新查询**每个用户的桌面路径**以及 smartdesktop 路径下每个桌面路径里的快捷方式进行维护……」。

DESIGN 4.4 规定的扫描源只有三类:`%USERPROFILE%\Desktop`、`C:\Users\Public\Desktop`、仓库内已有【桌面】目录。`IKnownFolderService` 也只有 `GetDesktopPath` / `GetPublicDesktopPath` / `TrySetDesktopPath` 三个成员,没有「所有用户」概念。

## 决策

1. **修订 DESIGN 4.4**:扫描源增加「`C:\Users` 下每个用户的 `Desktop`」(含当前用户,以 `FOLDERID_Desktop` 为准)。
2. **枚举规则**:跳过重解析点(`Default` / `Default User` / `All Users`);`Public` 仍单独走 `GetPublicDesktopPath()`;缺失 `Desktop` 的用户如实返回 `DesktopPath = null`。
3. **权限(重要)**:跨用户**读取**他人 `Desktop` 通常也被 ACL 拒绝(默认只给该用户 + SYSTEM + Administrators)。因此:
   - 无权限目录**一律跳过并记日志**,不报错、不中断整批(与 `ShortcutScanner.Scan` 既有语义一致);
   - **首次全量备份(ADR-026)必须走提权**,否则备份必然残缺 —— 残缺备份比没有备份更危险(ADR-027 决策 3)。
4. **隐私**:只读 `.lnk` 元数据(目标、参数、图标位置、时间戳),**不读文件内容**;日志只记路径(7.7);首次运行与设置页**明示**「会读取并备份本机其他用户的桌面快捷方式」,并落 `AppSettings.crossUserConsentShown` 记录已告知。
5. **新增契约成员** `IKnownFolderService.GetAllUserDesktopPaths()`,返回 `IReadOnlyList<UserDesktopPath>`(模型五字段:用户名 / `DesktopPath` / `Exists` / `HasShortcut` / `Accessible`);**永不抛异常**,单个用户枚举失败只跳过。
6. **过渡期占位(本次裁决)**:该成员在 A 轨以**默认接口实现**占位,调用抛 `NotSupportedException` —— 刻意做成响亮失败,避免「枚举到空列表」被误读成「本机没有别的用户」,同时不打断 B/C/D/E 轨已有的 6 个实现者与测试假件。**B 轨在 `KnownFolderService` 上覆盖为真实实现**;覆盖后默认实现不再被触发。

## 影响

- 扫描量随用户数增长(需保持取消令牌与单目录容错)。
- 引入跨用户数据访问的告知义务(决策 4)。
- `removed` / 去重语义不变。
- 不修改 v1 / v2 已冻结接口的既有成员签名,只新增一个成员(契约面 v3,见 ADR-018 补充)。
