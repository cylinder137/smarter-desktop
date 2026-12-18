# SmartDesktop

让 Windows 桌面变成**可切换、可管理、可卸载**的形态：文件本体搬离 C 盘，桌面按场景分套，切换一次即可整套换装。

> 目标平台：Windows 10 22H2 及以上 / Windows 11，x64
> 技术栈：C# / .NET 10 / WPF / Inno Setup 6.x；App 层外观使用 WPF-UI 4.3.0（MIT，ADR-21）

---

## 文档导航

本仓库的文档各司其职，**不要混用它们的权威性**。

| 文档 | 作用 | 权威性 |
| --- | --- | --- |
| [`DESIGN.md`](./DESIGN.md) | 项目设计文档：目标、架构、数据模型、功能规格、接口契约、协作指南、测试要点、里程碑 | **验收最终唯一参考** |
| [`DEVLOG.md`](./DEVLOG.md) | 开发日志：每次代码/文档改动的记录，含文件路径与行号 | 改动历史的唯一来源 |
| `docs/adr/` | 架构决策记录（ADR），编号对应 DESIGN.md 第 0.3 节台账 | 设计变更的追溯依据 |

### DESIGN.md 是什么

它是本项目的**唯一设计事实来源（SSOT）**，共 13 章：

| 章节 | 内容 | 谁该读 |
| --- | --- | --- |
| 0 | 术语表、ADR 台账、约定 | 所有 Agent，必读 |
| 1 | 项目目标、v1 范围、成功判据（AC-01 ~ AC-06） | 所有 Agent，必读 |
| 2 | 架构总览、分层图、进程模型、数据流 | 所有 Agent，必读 |
| 3 | 目录布局、三份 JSON 的数据模型、存储约定 | A 轨道必读 |
| 4 | 初始化向导（5 步） | D / E 轨道 |
| 5 | 日常运行：自启、悬浮球、切换流程、Shell 刷新、健康检查 | B / E 轨道 |
| 6 | 主程序界面规格、文案规范 | E 轨道 |
| 7 | 关键设计详解（Win32 机制、同步算法、UAC 提权、边界情况表） | B / C / D 轨道 |
| 8 | 技术栈定调、**接口契约（8.4）**、Shell 互操作约定、打包分发 | 所有 Agent，必读 |
| 9 | 多 Agent 协作指南：轨道划分、文件所有权、集成顺序 | 所有 Agent，必读 |
| 10 | 测试要点 | 负责测试的 Agent |
| 11 | 里程碑 | 排期参考 |
| 12 | 风险登记与待定项 | 遇到设计空白时查这里 |

### 阅读路径建议

- **新加入的开发 Agent**：第 0 章 → 第 2 章 → 第 3 章 → 第 8 章 → 第 9 章
- **实现具体模块的 Agent**：对应功能章节 + 第 8.4 节接口契约 + 第 9.1 节文件所有权表
- **测试人员**：第 4、5、6 章 + 第 10 章

---

## 验收基准（重要）

> **本项目的验收，以 `DESIGN.md` 作为最终唯一参考。**

具体含义：

1. **代码与文档冲突时，以 DESIGN.md 为准。** 任何实现如果与设计文档描述不一致，判定为缺陷，而不是"文档过时了"。
2. **不接受"我按自己的理解实现了"作为偏离理由。** 如果认为设计文档有误，走 ADR 流程修改文档，再改代码——顺序不能反。
3. **成功判据以第 1.4 节的 AC-01 ~ AC-06 为准。** 全部达成才算 v1 完成。
4. **接口契约以第 8.4 节为准。** App 层只能依赖 Contracts 接口，不得直接引用 Core 内部实现类，不得在 XAML Code-Behind 中调用 P/Invoke；Core 不得引用任何 WPF 命名空间。
5. **协作规则以第 9 章为准。** 同一目录同一时间只允许一个轨道写入；接口变更走"提出 → 通知 → 冻结新版本"三步。

设计文档第 12 节登记了风险与待定项（T-01 ~ T-03），遇到文档没写明的情况，先查这里；仍然空白则提问，不要自行发挥。

---

## DEVLOG 规则（强制）

> **每一次代码或文档修改，都必须在 `DEVLOG.md` 里说明：改了什么、对应哪个文件的哪几行。**

目的：让任何一次改动都能被精确定位并回滚。

具体要求：

1. **只增不删。** DEVLOG 是追加式日志，历史条目永不删除、永不改写。发现写错了就新增一条更正说明。
2. **每次提交至少一条记录。** 没有 DEVLOG 记录的提交视为无效提交，不得合入。
3. **必须精确到行号。** 写明文件路径 + 行号区间（如 `src/SmartDesktop.Core/Shell/KnownFolderService.cs` L42-L78）。新增文件注明"新增"及总行数。
4. **必须可回滚。** 每条记录写明回滚方式：删除文件 / 还原某段代码 / `git revert <commit>`。
5. **按轨道编号归档。** 提交信息与 DEVLOG 条目都带轨道编号前缀（A ~ F，见 DESIGN.md 第 9.1 节），如 `[B] KnownFolder 读写实现`。

条目格式见 [`DEVLOG.md`](./DEVLOG.md) 顶部的模板。

---

## 开发环境

### 需要

| 工具 | 版本 | 用途 | 必需性 |
| --- | --- | --- | --- |
| .NET SDK | 10.0.405 | 编译、测试、发布 | 必需 |
| Inno Setup | 6.x | 打包安装程序 | 必需（仅 F 轨道） |
| Git | 任意近期版本 | 版本控制 | 必需 |

### 构建与验证

```bash
# 克隆后还原依赖
dotnet restore

# 编译（提交前必须无错误）
dotnet build

# 单元测试（提交前必须全绿）
dotnet test

# 单文件自包含发布（详见 DESIGN.md 8.7）
dotnet publish src/SmartDesktop.App -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=None
```

### 提交前自检清单

- [ ] `dotnet build` 无错误
- [ ] `dotnet test` 全绿（测试项目覆盖到的部分）
- [ ] UI 轨道额外：在 100% / 125% / 150% 缩放下检查悬浮球与主窗口布局无截断
- [ ] 未违反文件所有权边界（DESIGN.md 9.1）
- [ ] 未绕过接口契约（DESIGN.md 8.4）
- [ ] DEVLOG 已补条目，含文件路径与行号

---

## 仓库结构

```text
SmartDesktop/
├─ src/
│  ├─ SmartDesktop.Core/          核心库（不引用 WPF）
│  ├─ SmartDesktop.App/           WPF 应用（WPF-UI 4.3.0 外观，ADR-21）
│  └─ SmartDesktop.Bootstrapper/  可选：提权子进程入口
├─ tests/
│  ├─ SmartDesktop.Core.Tests/    xUnit
│  └─ SmartDesktop.App.Tests/     xUnit（ViewModel + 端口假实现，DESIGN 9.5）
├─ licenses/                      第三方许可副本（WPF-UI，MIT）
├─ installer/
│  └─ SmartDesktop.iss            Inno Setup 脚本
├─ docs/
│  └─ adr/                        架构决策记录
├─ DESIGN.md                      设计文档（验收唯一参考）
├─ DEVLOG.md                      开发日志
├─ THIRD-PARTY-NOTICES.md         第三方组件声明
└─ README.md                      本文件
```

完整结构与各目录职责见 DESIGN.md 第 8.3 节。

---

## 多 Agent 协作

轨道划分、文件所有权、集成顺序见 DESIGN.md 第 9 章。三条最容易踩的红线：

1. **A 轨道先冻结 Contracts 接口**，其余轨道才能并行。接口冻结后如需改动，必须通知所有轨道。
2. **同一目录同一时间只有一个轨道写入。** 跨轨道改动要拆成两次提交。
3. **E（UI）轨道可以 Mock 掉 B / D 先行起步**，不必等 Shell 和迁移实现完成。

---

## 当前状态

- 设计文档：v0.1（设计冻结候选），待评审后冻结为 v1.0
- 代码：尚未开始
- 开发环境：本机已就绪（.NET SDK 10.0.405 + Inno Setup 6.x，已实测跑通编译到打包全链路）

---

## 许可

本项目许可：待定。

第三方组件：App 层使用 [WPF-UI](https://github.com/lepoco/wpfui) 4.3.0（MIT），许可副本与传递依赖声明见 [`licenses/`](./licenses/) 与 [`THIRD-PARTY-NOTICES.md`](./THIRD-PARTY-NOTICES.md)；引入范围与前提见 DESIGN.md 8.2 与 ADR-21。
