# ADR-016:统一原生互操作层到 Core/Native/**(单一 COM / P/Invoke 声明)

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-18 |
| 相关章节 | DESIGN.md 8.5、7.3.1 |

---

## 背景

B 轨与 C 轨各自在自己的目录下声明了一份 COM 互操作:

- `Core/Shell/Native/ShellLinkInterop.cs`(B 轨,318 行):`IShellLinkW` / `IPersistFile` 方法返回 `int` HRESULT,调用方显式判负。
- `Core/Shortcuts/Native/ShellLinkInterop.cs`(C 轨,104 行):同名接口,但方法返回 `void`,COM 失败以异常形式抛出,调用方无法显式判 HRESULT。

后果:

1. 违反 8.5「所有 P/Invoke 集中在同一处」的集中约定 —— 同一程序集里存在两套同源声明。
2. 两份声明的 vtable 顺序与返回语义已经漂移(`GetHotkey` 的 `out short` vs `out ushort`、`GetCurFile` vs `GetCurFileName`、HRESULT vs void),任何一侧改动都不会同步到另一侧,行为会分叉。
3. C 轨的 `persist.Load` 无法检查 HRESULT,损坏或非标准 .lnk 的失败会以未预期的 COMException 冒出,而非返回可判定的结果。

## 决策

1. 新增**共享原生互操作层** `Core/Native/**`,由 **B 轨**维护(B 是互操作轨,且已有完整的 `Shell/Native` 资产)。
2. B2:把 `Core/Shell/Native/*` 迁入 `Core/Native/*`;C2:删除自己那份 `Core/Shortcuts/Native/ShellLinkInterop.cs`,改为引用 `Core/Native` 中的唯一声明。
3. 统一错误语义:COM 方法**一律声明为返回 `int` HRESULT**,由调用方显式判负并转成面向用户的中文文案;不依赖运行时的隐式异常转换。
4. 8.5 同步修订为「所有 P/Invoke 与 COM 声明集中在 `Core/Native/**`」。
5. 迁移后,COM 声明只保留**实际被调用到**的方法集,但 **vtable 顺序必须完整占位**(缺一个成员会导致后续方法错位调用),此点沿用 B 轨现有做法。

## 影响

- B2 / C2 各有一次文件移动与 using 调整,不改任何公开契约。
- D 轨与 E 轨只通过 Contracts 接口消费,不直接依赖互操作层,无需改动。
- 本 ADR 不涉及任何已冻结接口签名,无需重新冻结。
