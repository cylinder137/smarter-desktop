# C 轨 C3 任务书:补齐 7.3.1 相对路径两级回退

> 派发方:验收方。基线:`main`(当前 `bbf2be1`,已含 ADR-16 收敛成果)。分支:`feature/C3-relative`。

---

## 决策摘要

| C 轨待办 | 状态 | 本轮决定 |
| --- | --- | --- |
| ADR-16 原生互操作层收敛 | **已完成并合入 main**(`bbf2be1`) | 不重做;C 轨该部分收工 |
| 扫描忽略 `*.lock` / `*.corrupt-*` | **已天然满足**(`ShortcutScanner` 只收 `.lnk` 与 `.url`,其余扩展名一律不收) | 无需动作 |
| **7.3.1 相对路径两级回退** | **未完成** | **本轮补完** |

**为什么现在就做**:该项零依赖(不依赖 B2 / A2 / D),改动面只有一个私有方法 + 一个测试用例,但**影响面直达用户**——工作目录下的相对目标不在工作目录时,当前实现会算出错误路径,把可用的快捷方式判成"已失效",进而污染 5.7 的核验报告,并可能让用户用 6.3 的"移除失效项"批量操作误删真实可用的图标。这类错误越晚修,越可能被当成"链接库本来就这样"而被接受。

## 任务:三件事

### 1. 相对路径两级回退(必须)

```csharp
private static string ResolveRelativePath(string target, string workingDirectory, string lnkPath)
```

改为:

1. 基址一:**工作目录** —— 要求非空、`Path.IsPathRooted`,且按它解析出的完整路径**真实存在**(文件或目录皆可)。
2. 基址二:**.lnk 所在目录** —— 同样要求解析结果真实存在。
3. 两级都不成立 → 保持相对原样(7.3.1 步骤 3.c),由调用方按"相对路径"处理。

要点:判据从"工作目录非空"改为"工作目录非空 **且** 解析结果真实存在"。

### 2. 顺带修正 `IsFolder` 的判定基准(必须,同一方法簇)

```csharp
IsFolder = targetPath is not null && Directory.Exists(Environment.ExpandEnvironmentVariables(targetPath))
```

问题:这里用的是**未规范化的原始目标**,相对路径会被解析到**本进程的当前工作目录**,而不是 .lnk 所在目录或链接自带的工作目录 → 相对目标的文件夹会被误判为非文件夹。

改法:`Parse` 内先按 `NormalizeTarget` 得出规范化目标,再用它判定 `Directory.Exists`。注意 `NormalizeTarget` 需要 `ShortcutInfo` 实例,可先构造再回填 `IsFolder`。

### 3. 测试(必须)

- 新增用例:工作目录存在、但相对目标**不在**工作目录下 → 回退到 .lnk 所在目录,且判为**可达**。
- 保留现有两个用例(工作目录解析、回落 .lnk 目录)。
- 新增用例:相对目标指向**文件夹**时 `IsFolder` 应为 `true`(第 2 项的回归防护)。

## 工程约束

- 分支:`git worktree add -b feature/C3-relative <独立目录> main`(基线就是 main,不要再从已合入的 `feature/C2-native` 续写)。
- 只改 `src/SmartDesktop.Core/Shortcuts/**` 与 `tests/SmartDesktop.Core.Tests/Shortcuts/**`;**不动** `Core/Native/**`(ADR-16 已收工)、不动 Contracts / Models / App。
- 提交信息带 `[C]` 前缀;DEVLOG 追加条目(改了什么 / 哪个文件 / 哪几行 / 如何回滚)。
- 质量门:`dotnet build` 0 错 0 警告;`dotnet test` 全绿(基线 146 + 新增用例)。
- 不新增第三方依赖;不改任何冻结契约签名。
