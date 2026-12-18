# ADR-014:本地状态指针与系统默认桌面路径

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-18 |
| 相关章节 | DESIGN.md 3.4、5.5、7.8、8.7、R-01、AC-06 |

---

## 背景

两个问题指向同一处:

1. **R-01 缺口**:`settings.json` 位于 `<root>\.smartsd\`,仓库盘掉线时读不到它,`originalDesktopPath` 与 `fallbackToOriginalDesktop` 都拿不到,5.5 的"自动回退"因此没有依据 —— 而这恰恰是仓库盘掉线时最需要回退的场景。
2. **语义混淆**:本机当前桌面已被用户手动重定向到 `E:\personalProjects\便捷桌面实验目录\Agent`(用户自己的实验结构)。若程序把"初始化时的当前路径"当作"系统默认桌面",那么"恢复系统默认桌面"与卸载还原(AC-06)会把用户还原到一个实验目录,而不是真正的系统默认位置。

## 决策

1. **新增本地状态指针** `%LOCALAPPDATA%\SmartDesktop\state.json`,镜像关键字段:`rootPath` / `originalDesktopPath` / `systemDefaultDesktopPath` / `fallbackToOriginalDesktop` / `currentDesktopId`。
   - 存放位置在系统盘,与仓库盘解耦,仓库盘不可用时仍可读。
   - `settings.json` 仍是权威源;指针是**只读兜底副本**,任何时候都可以被删除(删除后健康检查退化为"只能恢复到 systemDefaultDesktopPath")。
   - 由 A2 轨实现为 `LocalStateStore`(位于 `Core/Storage/`),每次 settings 变更后刷新;B 轨的健康检查改为**优先读指针**。
2. **拆分两个路径字段**:
   | 字段 | 含义 | 用在哪 |
   | --- | --- | --- |
   | `originalDesktopPath` | 初始化时捕获的**当时**桌面路径 | 回退到"上次可用位置" |
   | `systemDefaultDesktopPath` | `%USERPROFILE%\Desktop`,**不随既有重定向而变** | "恢复系统默认桌面"、卸载还原(AC-06) |
3. **捕获时机**:初始化向导第 1 步同时捕获两者 —— `originalDesktopPath` 取当时的实际桌面路径,`systemDefaultDesktopPath` 固定取 `%USERPROFILE%\Desktop`。
4. 指针文件不含用户文件内容与任何敏感信息。

## 影响

- A2 轨新增 `LocalStateStore` 与 `AppSettings.systemDefaultDesktopPath` 字段(Models 目录,归 A2)。
- B 轨健康检查读取顺序变为:本地状态指针 → 仓库盘 settings.json → `Environment.SpecialFolder`。
- F 轨的卸载还原(AC-06)改用 `systemDefaultDesktopPath`,避免把用户留在实验目录。
- 不修改任何已冻结的 Contracts 接口签名。
