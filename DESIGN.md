# Smart Desktop 设计文档

| 项目 | 内容 |
| --- | --- |
| 项目代号 | SmartDesktop |
| 文档版本 | v0.1(设计冻结候选) |
| 状态 | 待评审;评审通过后冻结为 v1.0,后续变更须走 ADR 流程 |
| 目标平台 | Windows 10 22H2 及以上 / Windows 11,x64 |
| 技术栈 | C# / .NET 10 / WPF / Inno Setup 6.x(定调见第 8 章) |
| 文档定位 | 本项目唯一设计事实来源(SSOT)。代码与本文冲突时以本文为准 |

> 本文档面向多 Agent 协作开发编写:关键设计给出**为什么**与**怎么做**,接口给出可直接落地的签名草案,模块划分给出**文件所有权边界**以避免并行开发时的冲突。

---

## 0. 文档说明

### 0.1 目的与读者路径

- **新加入的开发 Agent**:读第 0 章 → 第 2 章(架构)→ 第 3 章(数据模型)→ 第 8 章(技术栈)→ 第 9 章(协作指南)。
- **实现具体模块的 Agent**:读对应功能章节 + 第 8.4 节接口契约 + 第 9.2 节所有权表。
- **测试人员**:读第 4、5、6 章(功能规格)与第 10 章(测试要点)。

### 0.2 术语表

| 术语 | 含义 |
| --- | --- |
| 【桌面】/ 虚拟桌面 | 本程序管理的**一个文件夹**,其路径可被设为系统桌面根目录。注意:与 Windows 11 任务视图中的"虚拟桌面"无关,本程序不操作任务视图 |
| 桌面根路径 | 系统当前用户的桌面文件夹绝对路径(FOLDERID_Desktop),本程序可动态切换 |
| 公共桌面 | C:\Users\Public\Desktop,内容对所有用户显示;Explorer 将公共桌面与用户桌面**合并渲染** |
| 链接库 (links) | 全局快捷方式唯一副本库,位于 <root>\links,内部 .lnk 是唯一真源 |
| 桌面清单 | 某个【桌面】包含哪些链接的清单,存于 desktops.json |
| 仓库根目录 | 用户初始化时选定的目录,如 D:\SmartDesktop |
| 文件仓库 | 特殊【桌面】,对应 <root>\files,既存放迁入的普通文件,又是删除桌面时的归档区 |
| 通用项 | 仍留在公共桌面中的快捷方式,天然出现在**所有**桌面 |

### 0.3 关键设计决策台账(ADR 摘要)

| # | 决策 | 理由 | 状态 |
| --- | --- | --- | --- |
| ADR-01 | 链接模型:全局唯一副本 + 每桌面清单 | 避免同一 .lnk 存在多处副本导致状态漂移 | 已定 |
| ADR-02 | 切换策略:保守(校验 + 健康检查 + 回退) | D/E 盘未就绪时桌面会直接空白 | 已定 |
| ADR-03 | 公共桌面:初始化时逐项由用户决定归属 | 兼顾"桌面纯净"与"尽量免提权" | 已定 |
| ADR-04 | 普通文件:经用户逐项同意后才迁入 files | 移动用户文件不可逆,必须显式授权 | 已定 |
| ADR-05 | 技术栈:.NET 10 + WPF + Inno Setup | Shell 互操作直接、单文件部署、安装体验可控 | 已定 |
| ADR-06 | v1 不含壁纸与图标自定义 | 控制工期,核心链路优先 | 已定 |
| ADR-07 | files 双重身份:文件仓库 + 归档区 | 用户明确要求 | 已定 |
| ADR-08 | 链接库提供"更新"动作 + 全量可达性核验 | 用户明确要求 | 已定 |
| ADR-09 | 删除桌面:先备份 .lnk 到 links,普通文件归档到 files | 防止误删导致数据不可恢复 | 已定 |
| ADR-10 | `IDesktopService` 实现归属 D 轨,代码置于 `Core/Desktops/**` | 8.4 的 11 个接口原本无实现归属;删除归档本属 D,Create/Rename/SwitchTo 需编排 B/C,依赖方向单向无环 | 已定 |
| ADR-11 | Core 提供组合根,App 只依赖 Contracts + 组合根 | 原「App 不得引用 Core 实现类」缺合法装配路径,实现层无处安放 | 已定 |
| ADR-12 | 桌面显示名允许重名,目录名必须唯一(冲突加序号) | 关闭 T-01,`Create` 需确定规则 | 已定 |
| ADR-13 | `AppSettings` 补齐 6.4 的主题/界面语言/开机延迟三项字段 | 设置页需要落盘字段,避免 E 轨硬编码 | 已定 |
| ADR-14 | 本地状态指针 `%LOCALAPPDATA%\SmartDesktop\state.json` + 独立字段 `systemDefaultDesktopPath` | R-01:仓库盘掉线读不到 settings 则无法回退;"恢复系统默认桌面"不能退到用户既有重定向 | 已定 |
| ADR-15 | 提权 payload 增加目标目录与目标白名单 | 7.6 公共桌面普通文件迁往 files 现有 payload 表达不了 | 已定 |
| ADR-16 | 原生互操作层统一到 `Core/Native/**`,由 B 轨维护 | B/C 两轨各写了一份 IShellLinkW 声明,vtable 与 HRESULT 语义已漂移,违反 8.5 集中约定 | 已定 |
| ADR-17 | E 轨暴露的 8 处契约缺口全部受理,契约面 v1 → v2 | v1 的 11 个接口覆盖不到界面所需的写入能力;v1 签名不变,只增接口与成员 | 已定 |
| ADR-18 | 契约面 v2 冻结:G1 ~ G5 逐条定稿 | ADR-017 只受理缺口未冻结签名,9.2 要求「提出 → 通知 → 冻结新版本」 | 已定 |
| ADR-19 | 新增提权 op `restoreToPublicDesktop` | 7.5 规定新增 op 必须单独走 ADR;ADR-17 的 G6 授权「放回公共桌面」 | 已定 |
| ADR-20 | 删除桌面时,切换当前桌面**前置**到所有变更动作之前 | 备份会往 links 写副本、归档会把普通文件移出待删桌面,两者都是变更动作;若它们先执行而切换失败,待删桌面已被改动,「中止删除」名不副实。前置后切换失败时待删桌面零改动,无需回滚 | 已定 |
| ADR-21 | 引入 `WPF-UI` 4.3.0 作为 App 层外观依赖,8.2 第三方依赖改为白名单 | 8.2 原条款的动机是「避免用户装完还要装第三方依赖」,而 8.7 单文件自包含发布会把依赖一起打包,该顾虑不成立;手写整套 Fluent 控件模板的长期维护成本高于引入成熟 MIT 库 | 已定 |
| ADR-22 | 扫描范围扩展到 `C:\Users` 下所有用户桌面 | 用户裁决要求维护覆盖「每个用户的桌面路径」;4.4 扫描源只有三类,`IKnownFolderService` 也无「所有用户」概念 | 已定 |
| ADR-23 | 外部桌面语义(`DesktopKind.External`)与维护边界 | 裁决要求跨用户写入与删除都做上,但必须先有备份;外部桌面运行时枚举、不落 `desktops.json` | 已定 |
| ADR-24 | 图标提取契约 `IIconService` | UI 要展示图标,全仓库无图标提取代码;Core 不得依赖 WPF / System.Drawing.Common | 已定 |
| ADR-25 | 跨用户写入与删除的提权 op + `UserDesktopPathGuard` | 他人桌面不可写;新增 op 必须走 ADR,且白名单根绝不来自 payload | 已定 |
| ADR-26 | 首次运行全量备份(备份本体即 links + `backup-manifest.json` 覆盖清单) | 裁决要求安装后首次运行即全量备份,且「有这个备份在」是维护前置条件 | 已定 |
| ADR-27 | 维护的备份闸门 + 同步后可达性巡检 | 裁决要求同步后巡检并提示删除不可达项;删除必须先过备份闸门 | 已定 |

### 0.4 术语与实现的对应约定

- 全文出现的 `<root>` 指仓库根目录;`%USERPROFILE%` 指当前用户配置文件目录。
- 代码块中的路径一律为**逻辑路径**,实现时用 `Environment.SpecialFolder` / `SHGetKnownFolderPath` 取真实值,不得硬编码用户名。
- 本文档中的 C# 代码是**签名草案**,用于对齐接口;实现细节以官方 API 文档为准,并在实现时补充引用注释。

---

## 1. 项目目标

### 1.1 一句话目标

让 Windows 桌面变成**可切换、可管理、可卸载**的形态:文件本体搬离 C 盘,桌面按场景分套,切换一次即可整套换装。

### 1.2 要解决的问题

1. C 盘空间被桌面上的大文件(安装包、素材、临时文件)持续占用,而这些文件其实不该待在桌面。
2. 桌面图标混杂:工作 / 游戏 / 私人场景的快捷方式混在一起,数量膨胀后失去可读性。
3. 切换场景需要手动整理桌面,成本高。

### 1.3 v1 范围

**做**:

- 初始化向导:选根目录 → 挪走桌面文件 → 快捷方式入库 → 收拾公共桌面 → 建立默认桌面。
- 开机自启(默认开启,可在设置关闭)。
- 悬浮球:无边框置顶,悬停展开【桌面】下拉列表 + 【管理】入口。
- 桌面切换:切换系统桌面根路径并刷新,免重启 explorer。
- 主程序:桌面增删改查与切换、快捷方式库管理、更新链接库 + 可达性核验、设置。
- 健康检查与回退:仓库盘不可用时自动恢复系统默认桌面。

**不做(v1 明确排除)**:

- 壁纸随桌面切换、桌面文件夹自定义图标、任务视图虚拟桌面编排。
- 多用户 / 域环境下的跨用户切换。
- 云同步、多机漫游、快捷方式目标内容的实际启动与运行检测。
- 自动化脚本 / CLI(留接口,v1 不暴露)。

### 1.4 成功判据

| 编号 | 判据 |
| --- | --- |
| AC-01 | 初始化后,原私人桌面与公共桌面中不再有非快捷方式文件(用户已确认迁移的部分) |
| AC-02 | 任意两个【桌面】之间切换耗时 < 1.5 秒,且桌面图标正确刷新、无需重启 explorer |
| AC-03 | 仓库所在磁盘不可用时,程序在启动 5 秒内自动恢复系统默认桌面并给出提示 |
| AC-04 | "更新链接库"一次扫描可正确完成去重、取最新、可达性核验,并输出可读的变更报告 |
| AC-05 | 删除任一【桌面】后,其内全部 .lnk 在 links 中有备份,普通文件可在 files 中找到 |
| AC-06 | 卸载后系统桌面路径、开机自启项均被还原,不残留脏状态 |

---

## 2. 架构总览

### 2.1 分层图

```text
┌──────────────────────────────────────────────────────────────┐
│  SmartDesktop.App (net10.0-windows, WPF)                     │
│  ├─ 悬浮球窗口 (FloatingBall)      ├─ 主程序窗口 (MainWindow) │
│  ├─ 初始化向导窗口 (Wizard)        └─ 提权子进程入口          │
└───────────────┬──────────────────────────────────────────────┘
                │ 只依赖 Contracts 接口,禁止直接 P/Invoke
┌───────────────▼──────────────────────────────────────────────┐
│  SmartDesktop.Core (net10.0-windows, 无 UI)                  │
│  ├─ Models      数据模型与 JSON Schema                        │
│  ├─ Storage     原子读写、版本迁移、并发锁                    │
│  ├─ Shell       KnownFolder / ChangeNotify / Startup / UAC    │
│  ├─ Shortcuts   .lnk 解析、目标规范化、版本判定、可达性核验    │
│  ├─ Sync        扫描、去重、同步、回填、报告                   │
│  ├─ Migration   普通文件迁移、桌面删除归档、备份               │
│  └─ Contracts   跨模块接口(唯一对外契约面)                   │
└───────────────┬──────────────────────────────────────────────┘
                │
┌───────────────▼──────────────────────────────────────────────┐
│  Shell32 / ole32 / shlwapi / Windows Registry / File IO      │
└──────────────────────────────────────────────────────────────┘
```

### 2.2 进程与窗口模型

- **单实例**:主进程使用命名互斥体 `Mutex` 保证唯一实例;第二个实例把激活参数转发给已有实例,直接唤起主窗口。
- **两个主窗口 + 一个向导窗口**:
  - 悬浮球窗口:`AllowsTransparency=true`、`WindowStyle=None`、`ShowInTaskbar=false`、`Topmost=true`,并追加扩展窗口样式 `WS_EX_NOACTIVATE`(点击不抢焦点,不打断用户当前输入)。鼠标进入即展开下拉列表。
  - 主程序窗口:常规窗口,承载桌面管理、快捷方式库、设置三个页签。
  - 初始化向导:模态窗口,只在未初始化或用户主动"重新初始化"时出现。
- **提权子进程**:同一可执行文件以 `--elevated-apply <payload.json>` 参数重新启动并提权,用于修改公共桌面(删除 `C:\Users\Public\Desktop` 下文件)。父进程用 `ProcessStartInfo{Verb="runas"}` 启动,子进程把结果写入 payload 同目录的 result 文件,由父进程轮询读取。

### 2.3 核心数据流

1. **入库流**:扫描源(各虚拟桌面目录 / 旧私人桌面 / 公共桌面)→ 解析 .lnk → 目标规范化 → 与 links.json 比对(去重、取最新)→ 复制副本进 links → 写 links.json。
2. **切换流**:选择桌面 → 校验目录可访问 → 按 desktops.json 的链接 ID 集合同步该桌面目录下的 .lnk → SHSetKnownFolderPath → SHChangeNotify + WM_SETTINGCHANGE → 更新 settings.CurrentDesktopId。
3. **治理流**:链接库页勾选 → 变更归属(加入 / 移出某个桌面清单、标记通用、移除)→ 写 JSON → 若当前桌面受影响则立即同步一次。

---

## 3. 目录结构与数据模型

### 3.1 目录布局

```text
D:\SmartDesktop\                  ← 仓库根目录(用户选定)
├─ links\                         ← 链接库:.lnk 唯一真源 + 指向 files 的文件夹快捷方式
│   ├─ Chrome.lnk
│   ├─ Steam.lnk
│   ├─ 文件仓库.lnk                 ← 指向 ..\files 的目录快捷方式
│   └─ ...
├─ files\                         ← 文件仓库(特殊桌面) + 删除桌面的归档区
│   ├─ 已迁移的普通文件...
│   └─ 工作桌面\                    ← 删除「工作桌面」时生成的同名归档
├─ 默认桌面\                       ← 一个普通【桌面】
├─ 游戏桌面\
├─ 素材桌面\
└─ .smartsd\                      ← 程序数据目录(隐藏)
    ├─ desktops.json
    ├─ links.json
    └─ settings.json
```

**目录约定**

- 每个【桌面】= 根目录下的一个**一级子文件夹**;`links`、`files`、`.smartsd` 三个名字被保留,不得用作桌面名。
- 桌面文件夹名由显示名派生(去除非法字符 `\ / : * ? " < > |`,空名回退为 `新建桌面n`),与显示名解耦,允许重命名显示名而不动磁盘结构。
- 桌面目录内允许存在两类内容:**受管的 .lnk**(由程序同步,与清单一致)与**用户自由放入的普通文件**(程序不主动删除,除非用户显式删除桌面)。

### 3.2 links.json

```json
{
  "schemaVersion": 1,
  "updatedAt": "2026-12-18T08:00:00Z",
  "items": [
    {
      "id": "a3f1c9d2e5b64a7c8d9e0f1a2b3c4d5e",
      "displayName": "Google Chrome",
      "fileName": "Google Chrome.lnk",
      "targetPath": "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
      "normalizedTarget": "c:\\program files\\google\\chrome\\application\\chrome.exe",
      "arguments": "",
      "workingDirectory": "",
      "description": "",
      "isFolder": false,
      "iconPath": null,
      "removed": false,
      "isBroken": false,
      "isCommon": false,
      "addedAt": "2026-12-18T07:50:00Z",
      "lastSeenAt": "2026-12-18T08:00:00Z",
      "sourcePaths": [
        "C:\\Users\\Public\\Desktop\\Google Chrome.lnk",
        "D:\\SmartDesktop\\默认桌面\\Google Chrome.lnk"
      ]
    }
  ]
}
```

**字段语义**

| 字段 | 说明 |
| --- | --- |
| `id` | 稳定标识。由 `normalizedTarget` 计算得到(小写规范化路径 → MD5 → 32 位十六进制)。同一目标在不同机器 / 时间入库时 id 保持一致 |
| `normalizedTarget` | 去重键。小写化、去除尾部反斜杠、解析相对路径与环境变量、去掉 UNC 尾部空格 |
| `fileName` | 在 links 目录内的实际文件名。不同目标同名时追加父目录名,如 `chrome (Google).lnk` |
| `removed` | 用户在链接库中手动移除的标记。为 true 时,"更新链接库"不再把该目标的副本回填进 links(见 7.2.4) |
| `isBroken` | 上次可达性核验的目标不可达。**仅标记,不自动删除** |
| `isCommon` | 通用项标记:为 true 表示「所有人都能看到的桌面图标」(仍留在公共桌面)。旧数据缺该字段时按 false 读取 |
| `sourcePaths` | 本次扫描发现该目标的全部位置,用于 UI 展示"来自哪里"与冲突提示 |

#### 3.2.1 backup-manifest.json(备份覆盖清单,ADR-026)

> **备份本体就是链接库本身** —— 备份副本存放在 `<root>\links`,与既有链接库同一套 `links.json` 登记(ADR-026 决策 1)。本文件只是**索引 / 判据**,不是另一份备份。

```json
{
  "schemaVersion": 1,
  "completedAt": "2026-12-19T08:00:00Z",
  "scanRoots": [
    "C:\\Users\\Bob\\Desktop",
    "D:\\SmartDesktop\\默认桌面"
  ],
  "entries": [
    {
      "sourcePath": "C:\\Users\\Bob\\Desktop\\Google Chrome.lnk",
      "linkFileName": "Google Chrome.lnk",
      "size": 1945,
      "writtenAt": "2026-12-19T07:59:58Z",
      "sha256": "9f2c1ab4..."
    }
  ]
}
```

| 字段 | 说明 |
| --- | --- |
| `completedAt` | 备份完成时间(UTC) |
| `scanRoots` | 本次扫描覆盖的根目录列表 |
| `sourcePath` | 被备份的源 `.lnk` 绝对路径 |
| `linkFileName` | `links` 目录内的副本文件名 |
| `size` / `writtenAt` | 副本大小与最后写入时间 |
| `sha256` | 副本的 SHA-256;**删除闸门以此为凭据**(ADR-025 决策 4) |

- **「第一次运行」判定**:本文件**不存在**即视为尚未备份;存在但校验失败(缺副本 / 哈希不符)视为**备份损坏**,必须重建后才允许维护(ADR-026 决策 3)。
- 删除凭据在 payload 中的字段名为 `backupEntrySha256` + `backupSourcePath`(**不用** `backupEntryId` —— id 无法证明副本未损坏)。

### 3.3 desktops.json

```json
{
  "schemaVersion": 1,
  "currentDesktopId": "d-0001",
  "desktops": [
    {
      "id": "d-0001",
      "displayName": "默认桌面",
      "folderName": "默认桌面",
      "path": "D:\\SmartDesktop\\默认桌面",
      "kind": "Normal",
      "owner": null,
      "shortcutIds": ["a3f1c9d2e5b64a7c8d9e0f1a2b3c4d5e"],
      "createdAt": "2026-12-18T08:05:00Z"
    },
    {
      "id": "d-0002",
      "displayName": "文件仓库",
      "folderName": "files",
      "path": "D:\\SmartDesktop\\files",
      "kind": "Files",
      "owner": null,
      "shortcutIds": [],
      "createdAt": "2026-12-18T08:05:00Z"
    }
  ]
}
```

- `kind`:`Normal` 普通桌面 | `Files` 文件仓库(不可删除,可重命名显示名)| `External` 外部用户桌面(ADR-023,**运行时枚举得到,不写入本文件**)。
- `owner`:所属用户名(ADR-023)。仓库内桌面恒为 `null`;`External` 桌面带用户名。旧数据缺该字段时按 `null` 读取。
- `shortcutIds`:该桌面包含的链接库条目 id 集合。
- `currentDesktopId`:与 settings.json 的 `currentDesktopId` 冗余保存一份,便于崩溃后恢复;以 settings 为准。

### 3.4 settings.json

```json
{
  "schemaVersion": 1,
  "rootPath": "D:\\SmartDesktop",
  "currentDesktopId": "d-0001",
  "originalDesktopPath": "C:\\Users\\Administrator\\Desktop",
  "systemDefaultDesktopPath": "C:\\Users\\Administrator\\Desktop",
  "autoStartEnabled": true,
  "fallbackToOriginalDesktop": true,
  "restoreLastDesktopOnStartup": false,
  "theme": "System",
  "uiLanguage": "zh-CN",
  "startupDelaySeconds": 0,
  "floatingBall": {
    "position": "BottomRight",
    "placement": null,
    "offsetX": 24,
    "offsetY": 24,
    "autoHideOnIdle": false,
    "idleHideSeconds": 30
  },
  "crossUserConsentShown": false,
  "autoMaintainOnStartup": false,
  "legacyCleanupPrompted": false,
  "oneDriveConflictWarned": false
}
```

- `originalDesktopPath`:**首次初始化时、任何切换发生之前**捕获的用户原始桌面路径。语义是"回退到上次可用位置",**不是**"系统默认桌面"(ADR-14)。
- `systemDefaultDesktopPath`:**系统默认桌面路径**,取 `%USERPROFILE%\Desktop`,**不随用户既有的桌面重定向而变**。"恢复系统默认桌面"与卸载还原(AC-06)只用它;若用户在装本程序前就已重定向过桌面,卸载后必须退到真正的系统默认,而不是他重定向到的目录(ADR-14)。
- **本地状态指针**:`%LOCALAPPDATA%\SmartDesktop\state.json` 镜像上述关键字段(仓库盘掉线时 R-01 的回退依据,ADR-14)。`settings.json` 仍是权威源,指针只是离线备份。这是"恢复系统默认桌面"的唯一可靠依据——切换之后再读 `Environment.GetFolderPath(SpecialFolder.DesktopDirectory)` 只会拿到新路径。
- `fallbackToOriginalDesktop`:健康检查发现仓库盘不可用时是否自动回退(默认开)。
- `restoreLastDesktopOnStartup`:启动时自动切换到上次桌面(6.4 通用组),默认关闭。
- `theme` / `uiLanguage` / `startupDelaySeconds`:主题(跟随系统 / 浅色 / 深色)、界面语言、开机后悬浮球延迟出现的秒数(ADR-13)。
- `floatingBall.placement`:用户手动摆放后的位置(所在显示器 + 相对百分比),为 null 时用默认停靠位置(5.2)。
- `crossUserConsentShown`:是否已展示过「会读取并备份其他用户桌面」的隐私告知(ADR-22 决策 4)。跨用户备份前**必须先明示并取得同意**。
- `autoMaintainOnStartup`:启动时是否自动执行一次维护(ADR-27 决策 5)。自动维护**仍受备份闸门约束**:备份清单缺失或校验失败时只允许只读扫描,不得删除。

### 3.5 存储约定

- 编码:UTF-8 **无 BOM**,换行 LF(仓库内统一,写文件时显式指定)。
- 写入方式:**临时文件 + 原子替换**。先写 `*.tmp`,再用 `File.Replace` 覆盖目标;替换失败则保留 `.bak`。
- 写入串行化:所有对 `.smartsd` 的写操作必须经 `IJsonStore` 内部锁(进程内 `SemaphoreSlim` + 文件级 `FileShare.None` 打开),避免向导与主窗口并发写坏文件。
- 写入时机:每次变更后立即落盘,不依赖退出时保存(悬浮球常驻,进程可能长期不退出)。
- 版本迁移:`schemaVersion` 不匹配时,读取端走 `ISchemaMigrator` 链升级;当前仅有版本 1,预留迁移接口即可。

---

## 4. 初始化向导

向导共 5 步,每步可回退,任何一步失败都可中断且不破坏已有系统状态。

### 4.1 流程图

```text
[1 选择根目录] → [2 挪走桌面文件] → [3 收集快捷方式] → [4 收拾公共桌面] → [5 建立默认桌面]
      │                  │                  │                   │                  │
   建目录结构        勾选后移动到 files   复制副本进 links    逐项决定归属     设为当前桌面
                    (可跳过)           (去重/取最新)     (移出需提权)     写自启快捷方式
```

### 4.2 步骤 1:选择根目录

- 目录选择器默认定位到 D 盘 / E 盘(检测可写的大容量非系统盘并置顶推荐项)。
- 校验:目录可写、不在 C 盘根、不与已知仓库根冲突。
- 通过后创建 `links`、`files`、`.smartsd` 及初始 JSON 文件。
- **同时**在此刻捕获 `originalDesktopPath` = 当前 `Environment.GetFolderPath(SpecialFolder.DesktopDirectory)`。

### 4.3 步骤 2:挪走桌面文件

- 扫描源:`%USERPROFILE%\Desktop` 与 `C:\Users\Public\Desktop` 下的**非 .lnk 项**(普通文件、文件夹);.url 视为"网络快捷方式"单列一组,是否一并迁移由用户勾选。
- UI:表格展示 `名称 / 类型 / 大小 / 修改时间 / 所在桌面`,默认**全选**,逐项可取消;顶部显示合计大小与"这些文件将不再出现在桌面上"的解释文案。
- 执行:移动到 `<root>\files`(保留文件名;**同名冲突时加序号后缀** `报告.txt` → `报告 (2).txt`)。
- **失败策略**:单文件失败(占用、无权限、跨卷异常)不中断整批,记入结果报告,由用户决定重试或跳过。
- 用户可整体跳过此步。

### 4.4 步骤 3:收集快捷方式

- 扫描源:`%USERPROFILE%\Desktop`、`C:\Users\Public\Desktop`,以及已有的所有【桌面】目录。
- 扫描源:`%USERPROFILE%\Desktop`、`C:\Users\Public\Desktop`、**`C:\Users` 下每个用户的 `Desktop`**(ADR-022),以及已有的所有【桌面】目录。
  - 枚举用户桌面时跳过重解析点(`Default` / `Default User` / `All Users`);`Public` 仍单独走公共桌面目录。
  - 跨用户读取通常被 ACL 拒绝:**无权限目录一律跳过并记日志**,不报错、不中断整批。
  - **首次全量备份必须提权执行**(ADR-026),否则备份必然残缺 —— 残缺备份比没有备份更危险。
  - 隐私:只读 `.lnk` 元数据(目标 / 参数 / 图标位置 / 时间戳),**不读文件内容**;首次运行与设置页明示「会读取并备份本机其他用户的桌面快捷方式」。
- 对每个 .lnk:解析目标 → 规范化 → 与 links.json 比对。
  - 库中无此目标 → 新增条目,复制 .lnk 进 links。
  - 库中已有 → 比较 .lnk 的 **最后写入时间**;更新的覆盖 links 中的副本并更新 `sourcePaths` 与元数据;旧的丢弃。
  - 库中已有且 `removed=true` → **不回填**(尊重用户移除决定),仅在报告中提示"有 N 个此前移除的链接重新出现,已忽略,可在链接库中手动恢复"。
- 结束时给出统计:新增 N / 更新 M / 忽略 K。

### 4.5 步骤 4:收拾公共桌面

- 上一步已把公共桌面的 .lnk 复制进 links(备份),因此此步之后的任何删除都可恢复。
- UI:逐项列出公共桌面快捷方式,每项给两个选择:
  - **"留在公共桌面,所有桌面都能看到"** → 标记为通用项,公共桌面文件不动(零权限)。
  - **"收进链接库,我自己分配到具体桌面"** → 从公共桌面**移除**该 .lnk(需管理员权限,见 7.5),并把该条目加入至少一个【桌面】的清单。
- 提权体验:首次发生移除时弹出一次 UAC;批量移除合并为一次提权(同一子进程批量执行)。
- 用户可整体跳过 → 公共桌面保持原样,所有公共项按"通用"处理。

### 4.6 步骤 5:建立默认桌面

- 创建 `<root>\默认桌面`;若根目录已存在名为"默认桌面"的文件夹则沿用。
- 建立"文件仓库"桌面条目(指向 `<root>\files`),并在 links 中创建指向 files 的目录快捷方式。
- 把"默认桌面"设为当前桌面并执行一次切换(此时它可能就是原始桌面路径,仍走标准切换流程以保证状态一致)。
- 创建开机自启快捷方式(默认开启),提示用户可在设置中关闭。
- 写入 `settings.json`,标记初始化完成(根目录存在 `.smartsd` 即视为已初始化)。

### 4.7 初始化失败与回滚

- 每步开始前做**状态快照**(记录已移动的文件原路径、已复制的 .lnk)。
- 中途失败 → 提供"回退到上一步"按钮;涉及文件移动的步骤回退时把文件移回原处(原路径若已被占用则提示)。
- 向导完成后不自动卸载任何东西,所有回退动作都在用户明确点击时发生。

---

## 5. 日常运行

### 5.1 开机自启

- 实现:在 `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup` 下创建名为 `SmartDesktop.lnk` 的快捷方式,指向当前可执行文件。
- 自启参数:`--tray`(仅启动悬浮球,不弹主窗口)。
- 关闭方式:设置页开关 → 删除该 .lnk。
- 安装器(Inno Setup)提供"开机自启"安装选项,默认为勾选;程序内设置与安装器选项互为镜像,运行时以程序设置为准。

### 5.2 悬浮球

- 形态:直径约 48px 的圆形窗口,无边框、无任务栏项、置顶、不抢焦点。
- 交互:鼠标悬停 → 向下展开列表(当前【桌面】高亮,列表项显示显示名 + 快捷方式数量);列表底部为固定项 **【管理桌面】**。
- 点击某个【桌面】→ 执行切换流程(5.3)。
- 位置:默认右下角,偏移 24px;设置页可调整,多显示器时记录所在显示器的相对偏移(百分比),换分辨率后不跑偏。
- 拖动:按住拖动可自由摆放,松手后吸附到最近屏幕边缘。

### 5.3 桌面切换流程

```text
用户选择目标桌面
   │
   ├─ 1. 校验:目标目录存在且可写           ── 失败 → 提示并中止(不改动系统)
   │
   ├─ 2. 同步 .lnk:按 desktops.json 的 shortcutIds 集合
   │      · 清单内条目 → 复制 links 中的副本到目标目录(覆盖同名)
   │      · 目录内存在但不在清单 → 删除该 .lnk(仅删除 .lnk,普通文件不动)
   │
   ├─ 3. SHSetKnownFolderPath(FOLDERID_Desktop, 0, NULL, targetPath)
   │      · 失败 → 写注册表兜底(见 7.1.4);仍失败 → 报错并保持旧路径
   │
   ├─ 4. 刷新 Shell(见 5.4)
   │
   ├─ 5. 更新 settings.currentDesktopId + desktops.json.currentDesktopId
   │
   └─ 6. 失败回滚:若 3 或 4 抛异常,尝试把桌面路径改回切换前的值
```

**关键约束**:步骤 2 只管理 `.lnk` 与 `.url`,用户放进桌面目录的普通文件永远不被自动删除。

**外部桌面(ADR-023)**:目标桌面可以是 `C:\Users` 下其他用户的桌面(`DesktopKind.External`,**运行时枚举,不写入 `desktops.json`**)。
- 切换前同样走步骤 1 校验;**UI 必须二次确认并明示**「这会把你的桌面指向别人的桌面目录」这一语义。
- 对外部桌面允许做「清单内覆盖 / 清单外删除」的维护同步,但**删除类动作受备份闸门硬性约束**(ADR-026 / ADR-027):备份清单缺失、校验失败或未覆盖该项时,**拒绝删除该项**。
- **仍然禁止**:删除外部桌面本身、归档其非快捷方式文件、任何目录级破坏。外部桌面的普通文件**永不触碰**。
- 写删外部桌面一律走提权(ADR-025),非提权路径下只读。

### 5.4 Shell 刷新机制

刷新是本程序最容易被"看起来没生效"坑到的地方,采用**两级刷新**:

1. **主手段**:
   - `SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, NULL, NULL)` —— 通知 Shell 关联发生变化,强制桌面重新枚举。
   - 向 `HWND_BROADCAST` 广播 `WM_SETTINGCHANGE`,`lParam = "ShellState"` —— 这是桌面路径变化后 Shell 重新读取已知文件夹的关键通知。
   - 若目标目录内有增删,再对每个变更项调用 `SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW, path, NULL)`。
   - 广播使用 `SendMessageTimeout` + `SMTO_ABORTIFHUNG`(2 秒超时),避免 Shell 卡死时本程序被拖死。
2. **兜底**:用户实测 F5 可刷新。若主手段未生效,提供"强制刷新"动作,尝试向 Shell 的桌面列表窗口发送刷新命令;此为尽力而为,不作为主路径。

> **明确不做**:不重启 explorer.exe。重启会丢失任务栏状态、未保存窗口、造成用户可感知的黑屏闪烁,与"规避潜在风险"的产品目标冲突。

### 5.5 健康检查与回退

启动时(自启场景尤其重要)执行:

1. 读取 settings;若未初始化 → 直接启动主程序并引导初始化。
2. 检查仓库根目录所在**卷**是否可用:取根路径的盘符,`new DriveInfo(driveRoot).IsReady`(需 try/catch,USB / 未挂载卷会抛异常)。
3. 不可用 → 若 `fallbackToOriginalDesktop=true` 且 `originalDesktopPath` 存在 → 调用 `SHSetKnownFolderPath` 恢复原路径 → 弹出桌面通知:"仓库磁盘不可用,已恢复系统默认桌面" → 悬浮球图标置为警示态,主程序提供"重新选择根目录"。
4. 可用 → 校验当前桌面目录存在;不存在则回退到 `originalDesktopPath` 或默认桌面。
5. 每次检查结果写入日志(见 7.7)。

### 5.6 删除桌面的备份与归档流程

删除一个【桌面】(文件仓库除外)时,按下列顺序执行:

1. **只读校验**:确认待删桌面存在且不是文件仓库(`files`);若删的是当前桌面,确认存在可切换的备用桌面——不存在则中止删除,原桌面与设置均不改动。
2. **切换**(仅当删的是当前桌面;ADR-20):先切换到默认桌面(若默认桌面被删则切换到第一个剩余桌面),并确认切换成功。**切换之前不做任何变更动作**——切换失败时待删桌面的目录、文件、links、JSON 条目与 `currentDesktopId` 均零改动,无需回滚。
3. **备份**:遍历该桌面目录内所有 .lnk,确保 links 中存在对应副本;缺失则补入(记录来源路径)。备份不全则中止删除(AC-05 要求删除后全部 .lnk 可在 links 中找到)。
4. **询问**:弹窗"是否保留这个桌面里的文件?"
   - **保留**:在 `<root>\files` 下新建与桌面**同名**的文件夹(已存在则追加时间戳后缀,如 `工作桌面 (20261218-160500)`),把该桌面目录下所有**非快捷方式**文件移动进去;然后删除桌面文件夹与 desktops.json 条目。
   - **不保留**:完成 .lnk 备份后,直接删除整个桌面文件夹与 JSON 条目。
5. 删除的链接清单项:从该桌面清单移除即可,**链接库条目保留**(其他桌面可能仍在用)。
6. **失败中止**:第 3~5 步任一步失败即中止删除,待删桌面目录与 JSON 条目保留;归档有失败项时绝不删除桌面文件夹,否则丢数据。此时当前桌面已切到备用桌面——这是有效且安全的状态,异常消息须写明。
7. 删除 JSON 条目前必须**重新读取** desktops.json / settings:切换动作已改写 `currentDesktopId`,用删除前的旧快照覆盖会把刚切换成功的当前桌面改回被删桌面。
8. 全程不触碰 `files` 内的内容,除非用户显式进入文件仓库操作。

> 步骤编号按 ADR-20 重排(切换由原第 4 步前置为第 2 步)。实现侧引用旧步骤号的注释须同步更新。

### 5.7 更新链接库 + 可达性核验

链接库页提供 **【更新链接库】** 主按钮,行为固定为:

1. **全量扫描**下列来源,只收集快捷方式:
   - 所有【桌面】目录(含 files 仓库内被同步过的 .lnk);
   - 旧私人桌面 `%USERPROFILE%\Desktop`;
   - 公共桌面 `C:\Users\Public\Desktop`。
2. **同步进 links**:按 4.4 的规则去重、取时间最新版本、复制副本。
3. **可达性核验**:遍历 links 下**全部** .lnk,解析其目标并判断是否可达。**只做存在性判断,绝不启动目标程序**。
4. **输出报告**:新增 N / 更新 M / 已移除 K / 失效 J,并列出失效项(名称 + 目标路径 + 判定原因),提供"移除失效项"批量操作。

**可达性判定规则**(7.3 详述):绝对路径 → `File.Exists` / `Directory.Exists`;相对路径 → 相对 .lnk 所在目录与工作目录依次尝试;含环境变量 → 先展开;`shell:` 前缀 → 映射已知文件夹 ID 后取路径;UNC 网络路径 → **不做判定**,标记为"未检测(网络路径)";空目标 → 标记"无目标"。

---

## 6. 主程序界面规格

### 6.1 窗口结构

主程序使用左侧导航 + 右侧内容区,三个页签:**桌面**、**快捷方式库**、**设置**。

### 6.2 桌面页

- 顶部:当前桌面指示条("现在你在:游戏桌面 · 共 12 个图标")+ **【换到这套桌面】** 主按钮。
- 列表:每个【桌面】一行,显示显示名、路径、快捷方式数、是否为文件仓库;操作列:**切换** / **编辑链接** / **重命名** / **删除**。
- **新建桌面**:弹出输入框,默认名 `新建桌面n`(n 取当前最小可用整数)。创建时**默认勾选当前桌面的链接清单**作为初始清单,创建后立即弹出链接勾选面板供用户调整。
- **编辑链接(桌面级)**:复选列表列出链接库全部条目,并把"所有桌面都能看到"的公共项单列一个分区;勾选即写入该桌面的 `shortcutIds`。
- 拖拽:支持把链接库条目拖到某个桌面行上,快速加入该桌面。

### 6.3 快捷方式库页

- 工具栏:**【更新链接库】**(主按钮)、**【新建快捷方式】**、**【移除所选】**、搜索框、筛选(全部 / 失效 / 已移除 / 通用)。
- 列表列:图标、名称、指向位置、来源、状态(正常 / **已失效** / 已移除)、是否通用。
- 行操作:**加入某个桌面**(弹出桌面选择)、**设为通用**(即放回公共桌面,需提权)、**移除**(标记 removed=true)、**重命名**(只改显示名与 links 内文件名,不改目标)、**定位**(打开目标所在文件夹)。
- 详情面板:目标路径、参数、工作目录、说明、原始来源列表、上次核验时间。
- 底部状态栏:上次更新时间、条目总数、失效数、链接库目录路径(可点击打开)。

### 6.4 设置页

| 分组 | 项 |
| --- | --- |
| 通用 | 开机自启(开关)、启动时自动切换到上次桌面(开关) |
| 桌面仓库 | 仓库根目录(显示 + **更换**)、恢复系统默认桌面(**危险操作**,二次确认)、清理旧桌面文件夹残留快捷方式(显示数量 + 按钮) |
| 悬浮球 | 位置、偏移、自动隐藏、空闲隐藏秒数、开机后延迟出现秒数 |
| 外观 | 主题(跟随系统 / 浅色 / 深色)、界面语言(简体中文) |
| 高级 | 日志目录(打开)、检查更新(占位)、关于 |

### 6.5 文案规范

面向普通用户,不用工程术语。已确定的表达方式:

| 避免 | 使用 |
| --- | --- |
| 迁移普通文件至 files 目录 | **把桌面上的大文件挪到 D 盘** |
| 链接库 / 快捷方式唯一副本库 | **快捷方式仓库**(首次出现时加一句说明) |
| 目标不可达 / 失效快捷方式 | **这个图标用不了了** |
| FOLDERID_Desktop 路径切换 | **换一套桌面** |
| 公共桌面项 | **所有人都能看到的桌面图标** |
| 核验可达性 | **检查图标还有效吗** |

按钮文案用动词短语:**【换到这套桌面】**、**【把文件挪走】**、**【收进仓库】**、**【检查图标】**。

---

## 7. 关键设计详解

### 7.1 桌面切换的 Windows 机制

#### 7.1.1 已知文件夹模型

Windows 用 *Known Folder ID* 描述系统目录位置。桌面有两个相关 ID:

| ID | 路径 | 权限 |
| --- | --- | --- |
| `FOLDERID_Desktop` | 当前用户的桌面文件夹,可重定向 | 用户权限即可 |
| `FOLDERID_PublicDesktop` | C:\Users\Public\Desktop | **管理员**才能改动 |

Explorer 在渲染桌面时**同时合并**用户桌面与公共桌面两处内容。因此:

- 切换 `FOLDERID_Desktop` 不会让公共桌面的图标消失,公共项在每个【桌面】里都会出现 —— 这是 v1 的既定语义(通用项)。
- 想让某个【桌面】"完全干净",必须把公共项移出公共桌面(ADR-03)。

#### 7.1.2 调用契约

```csharp
// 签名草案:实现时以 Microsoft Learn 文档核对签名与错误码
HRESULT SHSetKnownFolderPath(REFKNOWNFOLDERID rfid, DWORD dwFlags, HANDLE hToken, PCWSTR pszPath);
HRESULT SHGetKnownFolderPath(REFKNOWNFOLDERID rfid, DWORD dwFlags, HANDLE hToken, PWSTR* ppszPath);
void    SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
```

- 传入路径**必须真实存在且可访问**,否则调用失败。
- 调用成功后系统会写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders\Desktop`,**重启后依然生效** —— 这正是"仓库盘没插上就登录"会导致桌面空白的原因,由 5.5 的健康检查兜底。

#### 7.1.3 切换前的持久化副作用

- 路径写入注册表后是持久的。若用户之后直接用资源管理器访问旧桌面路径 `shell:Desktop`,看到的会是新目录 —— 符合预期。
- OneDrive 的"桌面备份"功能(KFM)会尝试接管桌面路径,与本程序冲突。初始化时检测 OneDrive 桌面备份状态,若已启用则提示用户,允许其保留但不做自动接管。

#### 7.1.4 注册表兜底

`SHSetKnownFolderPath` 在个别系统上可能返回失败(例如策略限制)。兜底顺序:

1. 重试一次(部分失败是瞬时的)。
2. 写注册表 `User Shell Folders\Desktop`(REG_EXPAND_SZ)+ `Shell Folders\Desktop`(REG_SZ)。
3. 广播 `WM_SETTINGCHANGE`("ShellState")。
4. 全部失败 → 明确报错,保持原桌面路径不变,**不写入 settings.currentDesktopId**。

### 7.2 快捷方式库模型与同步算法

#### 7.2.1 为什么是"唯一副本 + 清单"

若每个桌面各存一份 .lnk,同一目标会在多处产生副本,用户删掉一处后其它地方仍在,状态必然漂移。唯一副本模型把"事实"集中在 links,桌面目录里的 .lnk 退化为**由清单派生的投影**,可随时重建。

#### 7.2.2 同步算法(桌面 ← 清单)

```text
for each .lnk in 目标桌面目录:
    if 文件名匹配清单中某条目的 fileName:
        比较内容哈希;不同则用 links 副本覆盖
    else:
        删除该 .lnk(仅快捷方式,普通文件不动)

for each 条目 in 清单:
    if links/条目.fileName 不存在:
        从 links 复制到目标桌面目录
```

同步是**幂等**的:重复执行结果一致。

#### 7.2.3 同步算法(links ← 扫描源)

见 4.4。补充规则:

- **不同目标同名**时并存,后者文件名追加父目录名:`chrome.lnk` → `chrome (Google).lnk`。
- **同目标多来源**时合并 `sourcePaths`,只保留最新副本。

#### 7.2.4 移除标记(removed)的语义

用户在链接库点"移除"时,程序**不删除** links 下的 .lnk 文件(避免误删导致其他桌面丢图标),而是:

1. 把条目 `removed=true`;
2. 从所有桌面的 `shortcutIds` 中移除该 id;
3. 从目标桌面目录中删除对应 .lnk。

后续"更新链接库"跳过 removed 条目,若扫描到同名目标则在报告中提示"有 N 个你移除过的图标又出现了,已忽略,想用可手动恢复"。

#### 7.2.5 元数据与投影分离

`links.json` 存元数据,`.lnk` 存真实快捷方式。二者可能失步(用户手动改了 links 里的文件、文件被外部删除)。因此**每次进入链接库页**先做一次轻量对账:比对 links 目录实际文件与 JSON 条目,缺失的条目标记 `isBroken=true` 并在 UI 提示,而不是默默消失。

### 7.3 快捷方式目标解析与可达性判定

#### 7.3.1 解析

使用 `IShellLinkW` 或 `WScript.Shell.CreateShortcut` 读取 .lnk 的目标路径、参数、工作目录、图标、描述。二选一,实现时统一封装在 `IShortcutParser` 后面。

**路径规范化(去重键)**算法:

```text
1. 取 TargetPath;为空 → 视为"无目标",该 .lnk 单独以文件名参与去重
2. 展开环境变量 %VAR%
3. 若为相对路径:
     a. 先相对 WorkingDirectory 解析(**解析结果必须真实存在**,否则走 b)
     b. 再相对 .lnk 所在目录解析(**必须真实存在**)
     c. 两级都不成立则保持相对原样,标记为"相对路径"
4. 展开 shell: 前缀 → 通过 SHGetKnownFolderPath 取对应已知文件夹的绝对路径
5. 规范分隔符、去掉尾部反斜杠、"C:" 与 "C:\" 视为同一形式
6. 转小写作为 normalizedTarget(Windows 路径大小写不敏感)
7. UNC 路径去掉尾部空格(Windows 会吞掉 UNC 尾部空格)
```

#### 7.3.2 可达性判定

```text
if Target 为空                     → 状态 = 无目标
if 目标在网络路径(UNC)             → 状态 = 未检测(网络路径),不计入失效
if IsFolder:
    Directory.Exists(target)      → 正常 ; 否则 → 已失效
else:
    File.Exists(target)           → 正常 ; 否则 → 已失效
```

**绝不执行目标程序** —— 可达性只做存在性判断。

#### 7.3.3 失效项处理

失效项**只标记不自动删除**。UI 提供"移除失效项"批量操作(逻辑删除,遵循 7.2.4 的 removed 语义)。这样避免误删用户只是暂时没插盘的移动硬盘上的图标。

**维护后的巡检与删除提示(ADR-027)**:同步结束后追加一次可达性巡检,结果按四态分类:
- **只有 `Broken`(已失效)才进入「是否删除」提示**;`NoTarget`(无目标)与 `UncheckedNetwork`(网络路径未检测)**不得**提示删除 —— 前者可能是解析失败,后者是网络盘未挂载,删了会误伤。
- 提示必须区分两种动作,**不得混用**:**「从链接库移除(可恢复)」**(默认选项)与**「彻底删除桌面上的快捷方式文件(需备份才允许)」**(显式二次确认的次级选项)。
- 彻底删除逐项走备份闸门 + 提权 op `deleteFromUserDesktop`(ADR-025);备份清单缺失、校验失败或该项未覆盖时,**拒绝删除该项**,并在报告中列为「未备份,已跳过删除」。

### 7.4 files 的双重身份

`files` 同时是:

1. **文件仓库桌面**:注册为 `kind = "Files"` 的【桌面】,可直接切换过去;此时桌面上显示的是迁入的普通文件。
2. **删除桌面的归档区**:删除【桌面】时,其中的普通文件移入 `files\<桌面名>` 子目录。

两条用途不冲突(归档的是子目录)。但要注意:当 files 作为当前桌面时,切换流程会按其 `shortcutIds` 同步 .lnk 进 `files` 根目录,可能与归档子目录里的文件混淆 —— 因此 **files 桌面的快捷方式同步只允许写入 files 根目录**,归档一律进子目录,两者不冲突。

同时在 links 中放置一个指向 `..\files` 的目录快捷方式(显示名"文件仓库"),使其在链接库列表中可见可点。

### 7.5 公共桌面治理与 UAC 提权

- 公共桌面目录 `C:\Users\Public\Desktop` 对普通用户**只读**,删除 / 移动其中文件需要管理员权限。
- 提权实现:同一 exe 以 `--elevated-apply <payloadPath>` 重新启动并使用 `runas` 动词。
  - payload 为 JSON:`{ "operations": [ { "op": "moveToLibrary", "sourcePath": "...", "targetName": "..." } ] }`。`op` 取值见 `ElevationOperationKinds`,新增取值必须走 ADR(ADR-15 已批准新增 `moveToFile` 与可选 `targetDirectory`;ADR-19 已批准新增 `restoreToPublicDesktop`:源必须落在仓库白名单根下,目标固定为公共桌面目录,**不接受** `targetDirectory`)。

- **跨用户写删与备份的新 op**(ADR-25 / ADR-26):`writeToUserDesktop`(把仓库 `links` 内的 `.lnk` 复制到指定用户桌面)、`deleteFromUserDesktop`(删除指定用户桌面内的指定 `.lnk`,**必须先过备份闸门**)、`backupUserDesktops`(枚举全部用户桌面并把 `.lnk` 副本备份进 `links`)。
  - 用户根**一律由子进程自行枚举**(`C:\Users` + 跳重解析点),**绝不接受 payload 提供**;payload 里的 `owner` 只是意图声明,不构成授权。
  - 删除类操作还须带 `backupEntrySha256` + `backupSourcePath`,由子进程**独立复核**副本存在且哈希匹配,否则拒绝该项。
- **目标白名单不来自 payload**:子进程从本地状态指针(ADR-14)读取仓库根目录,只允许目标落在 `<root>\files` 或 `<root>\links` 之下;payload 自带的 `targetDirectory` 必须落在该白名单内,否则拒绝(ADR-15)。
- **两类 op 的校验方向不同**:从公共桌面**移出**(`moveToLibrary` / `moveToFile`)的源必须在公共桌面目录内;向公共桌面**写入**(`restoreToPublicDesktop`)的源必须在仓库白名单根内、目标固定为公共桌面目录,不得由 payload 指定(ADR-19)。
- **三类守卫分工**(ADR-16 / ADR-25):仓库侧 `RepositoryPathGuard`(根取自本地状态指针)、公共桌面侧 `PublicDesktopPathGuard`、用户桌面侧 `UserDesktopPathGuard`。用户桌面守卫只允许 `.lnk` / `.url`,并禁通配符 / 备用数据流 / `..` 逃逸 / 路径链上的重解析点;既有白名单**不放宽**。
  - 子进程执行后写入 `payloadPath + ".result"`,父进程轮询读取并提示每项成功 / 失败。
  - 子进程必须做**参数校验**:只允许操作 payload 中明确列出的路径,且必须位于公共桌面目录内,防止被利用为任意文件提权工具。
- 失败处理:某项失败(如文件被占用)→ 保留该项在公共桌面,报告给用户,不阻断其余项。

### 7.6 普通文件迁移

- 迁移范围:`%USERPROFILE%\Desktop` 与 `C:\Users\Public\Desktop` 下的非 .lnk 项;公共桌面的移动同样需要提权(见 7.5 的批量 payload)。
- 跨卷移动使用 `File.Move`(同卷)或 `Microsoft.VisualBasic.FileIO.FileSystem.MoveFile`(跨卷);跨卷大文件失败时**保留原文件**,报告错误,绝不"搬一半丢一半"。
- 同名冲突:加 ` (2)`、` (3)` 序号后缀。
- 迁移完成后,旧桌面目录**保留**(不删除),因为它是"旧桌面文件夹残留快捷方式"提示的数据源;清理由用户在设置页显式触发。

### 7.7 并发、一致性与日志

- 进程内:所有 JSON 写入经 `IJsonStore` 的锁;UI 操作走 Dispatcher,后台扫描走 `Task.Run` + `IProgress<T>` + 取消令牌。
- 跨进程:提权子进程与主进程之间只通过 payload / result 文件通信,不做共享内存。
- 日志:`%LOCALAPPDATA%\SmartDesktop\logs\yyyy-MM-dd.log`,记录切换、迁移、提权结果、失败堆栈。日志不含用户文件内容,只记路径。
- 崩溃恢复:JSON 采用原子替换,最坏情况是丢失最后一次写入(可接受);切换桌面路径这类系统级操作**先写日志再执行**,便于事后排查。

### 7.8 异常与边界情况表

| 场景 | 预期行为 |
| --- | --- |
| 仓库盘未就绪 / 被拔出 | 启动健康检查回退原桌面;运行中拔出 → 下次切换前校验失败,提示并保留当前桌面 |
| 目标目录被手动删除 | 校验失败,提示"这个桌面文件夹不见了",提供重建 |
| SHSetKnownFolderPath 失败 | 注册表兜底 → 仍失败则报错不改状态 |
| 公共桌面文件被占用导致无法移除 | 保留该项,报告中标注,不影响其他项 |
| 目标路径超过 MAX_PATH | 统一使用 `\\?\` 长路径前缀处理 |
| 高 DPI / 多显示器缩放不一致 | WPF 启用 PerMonitorV2,悬浮球按百分比记录位置 |
| 用户手工改了注册表桌面路径 | 启动时检测到与 settings 不一致 → 以 settings 为准重新切换,并在日志记录 |
| 公共桌面里出现非 .lnk 文件 | 步骤 2 中列为"普通文件"参与迁移决策 |
| links 里出现 JSON 中没有的 .lnk | 链接库页对账时提示,可一键"登记到链接库"或"移到回收站" |
| 快捷方式指向 UNC 网络路径 | 不做可达性判定,标"未检测" |
| OneDrive 接管桌面 | 初始化时检测并提示冲突,提供"让 OneDrive 放弃桌面备份"的操作指引 |

---

## 8. 技术栈定调

### 8.1 选型结论

**C# / .NET 10 / WPF / Inno Setup 6.x**

| 维度 | 评估 |
| --- | --- |
| Shell 互操作 | P/Invoke + COM(shell32 / ole32 / shlwapi)全部有官方 .NET 绑定路径,Windows 专属 API 覆盖完整 |
| UI | WPF 支持无边框置顶窗口、透明度、PerMonitorV2 高 DPI;样式统一(XAML 资源字典)成本低 |
| 部署 | 单文件发布 + Inno Setup 打包成安装包,可做静默安装 |
| 体积 | 自包含发布约 60–80 MB;自托管框架发布约 5 MB(需机器预装 .NET 10 Runtime) |
| 长尾维护 | 生态最成熟,后续若要做托盘、文件预览、扩展支持成本最低 |
| 替代方案排除 | WinUI 3 包更大、沙箱化影响注册表与 Shell 调用;Tauri / Rust 的 UI 成本高;Electron 内存与体积不划算 |

### 8.2 版本与依赖

| 项目 | 版本 |
| --- | --- |
| 目标框架 | App:`net10.0-windows` + `UseWPF=true`;Core:`net10.0-windows`(不引用 WPF) |
| C# 语言版本 | 14,`Nullable enable` |
| 运行时 | .NET 10 LTS |
| 安装器 | Inno Setup 6.x |
| 第三方依赖 | 白名单:`Microsoft.VisualBasic.Core`(回收站 API)、`WPF-UI` 4.3.0(App 层外观用途,MIT,ADR-21)。其余能力用 BCL 实现,不引入其他第三方 NuGet |
| 测试 | xUnit(仅测试项目引入) |

> 明确约束:**不引入第三方 Shell / 快捷方式库**。所有 Shell 互操作自行实现,以便精确控制刷新与回退行为(第三方库往往把重启 explorer 作为刷新手段,与本项目原则冲突)。
>
> **UI 外观库例外(ADR-21)**:允许 `WPF-UI` 4.3.0,**仅限 `src/SmartDesktop.App/**` 使用**,Core 与契约层不得引用;必须随仓库保留其 MIT 许可副本。该例外的成立前提是 **8.7 的单文件自包含发布会把依赖一起打包**,用户无需另行安装任何依赖或运行时;若改用自托管框架发布,须重新评估此前提。悬浮球窗口保持原生 `Window`(2.2 的 `AllowsTransparency` + `WS_EX_NOACTIVATE` 约束),不套用 `FluentWindow`。

### 8.3 解决方案结构

```text
SmartDesktop.sln
├─ src/
│  ├─ SmartDesktop.Core/            net10.0-windows,类库
│  │  ├─ Contracts/                  接口契约(唯一对外门面)
│  │  ├─ Models/                     数据模型
│  │  ├─ Storage/                    JSON 存储、原子写、Schema 迁移
│  │  ├─ Shell/                      KnownFolder / ChangeNotify / Startup / Elevation / RecycleBin
│  │  ├─ Shortcuts/                  解析、规范化、版本判定、可达性核验
│  │  ├─ Sync/                       扫描、去重、同步、报告
│  │  ├─ Migration/                  文件迁移、桌面删除归档、备份
│  │  └─ Diagnostics/                日志
│  ├─ SmartDesktop.App/             net10.0-windows, WPF + WPF-UI 4.3.0(ADR-21)
│  │  ├─ Views/                      FloatingBall(原生 Window), MainWindow / Wizard / Dialog(ui:FluentWindow)
│  │  ├─ ViewModels/                 MVVM,手写 INotifyPropertyChanged,不引入 MVVM 框架
│  │  ├─ Ports/                      契约缺口端口 + 请求模型(ADR-17)
│  │  ├─ Services/                   端口实现、主题管理、单实例、悬浮球位置计算
│  │  ├─ Composition/                组合根装配(AppServicesLoader,只按接口反射)
│  │  ├─ Controls/                   可复用控件
│  │  ├─ Converters/                 值转换器
│  │  └─ Resources/                  Styles / ThemeBridge(旧画刷键 → WPF-UI 主题资源)/ Overrides
│  └─ SmartDesktop.Bootstrapper/    可选:提权子进程独立入口(v1 可与 App 共用 exe,用参数区分)
├─ tests/
│  ├─ SmartDesktop.Core.Tests/      xUnit,覆盖 Storage / Shortcuts / Sync
│  └─ SmartDesktop.App.Tests/       xUnit,ViewModel 与端口假实现(9.5)
├─ licenses/                        第三方许可副本(WPF-UI,MIT)
├─ installer/
│  └─ SmartDesktop.iss              Inno Setup 脚本
└─ docs/
   ├─ DESIGN.md                     本文档
   └─ adr/                          后续 ADR 记录
```

### 8.4 核心接口契约(实现必须遵守)

```csharp
namespace SmartDesktop.Core.Contracts;

public interface IKnownFolderService
{
    string GetDesktopPath();
    string GetPublicDesktopPath();
    bool TrySetDesktopPath(string path, out string? error);
}

public interface IShellRefreshService
{
    void NotifyPathChanged(string path);
    void NotifyAssociationsChanged();
    bool ForceRefresh();
}

public interface IShortcutParser
{
    ShortcutInfo Parse(string lnkPath);
    string? NormalizeTarget(ShortcutInfo info, string lnkPath);
    Reachability Check(ShortcutInfo info, string lnkPath);
}

public interface IShortcutScanner
{
    IReadOnlyList<ShortcutHit> Scan(IEnumerable<string> roots, CancellationToken ct);
}

public interface ILibraryService
{
    IReadOnlyList<LibraryItem> GetItems(bool includeRemoved = false);
    LibraryItem Upsert(LibraryItem item, string lnkSourcePath);
    void SetRemoved(string id, bool removed);
    LinkUpdateReport UpdateLibrary(IEnumerable<string> scanRoots, CancellationToken ct);
    ReachabilityAudit AuditReachability(CancellationToken ct);
}

public interface IDesktopService
{
    IReadOnlyList<DesktopDefinition> GetDesktops();
    DesktopDefinition Create(string displayName, IEnumerable<string>? initialShortcutIds = null);
    void Rename(string desktopId, string newDisplayName);
    void Delete(string desktopId, bool keepFiles);
    bool SwitchTo(string desktopId, out string? error);
}

public interface IFileMigrationService
{
    MigrationPlan Plan(IReadOnlyList<string> sourceRoots);
    MigrationResult Execute(MigrationPlan plan, bool useRecycleBin);
}

public interface IStartupService
{
    bool IsEnabled();
    void Enable();
    void Disable();
}

public interface IHealthService
{
    HealthReport Check();
    bool TryRestoreOriginalDesktop(out string? error);
}

public interface IElevationService
{
    Task<ElevationResult> RunElevatedAsync(string payloadPath, CancellationToken ct);
}

public interface ISettingsStore
{
    AppSettings Current { get; }
    void Save(AppSettings settings);
}
```

**契约规则**:App 层**只能**依赖 Contracts 中的接口,不得直接引用 Core 内部实现类,不得在 XAML-Code-Behind 中调用 P/Invoke。Core 不得引用任何 WPF 命名空间。

**组合根(ADR-11)**:App 获取实现的唯一合法路径是 Core 提供的组合根(位于 `Core/Composition/**`,由 A 轨在 Wave 2 收口时产出)。App 允许引用 Contracts 接口与该组合根,**不得**直接 `new` 或引用其他实现类。

**契约面 v2(ADR-17 / ADR-18)**:v1 的 11 个接口签名**保持不变**(只增不改),由 ADR-17 受理缺口、ADR-18 冻结签名 —— 新增 `IWindowStyleService`(B 轨实现)、`ILibraryItemEditor`(C 轨实现)、`IRepositoryInitializer`(A2 轨实现);`IDesktopService` 增加清单写入成员 `SetShortcutIds` / `AddShortcuts`(D 轨实现,订正见 ADR-18 §3);`LibraryItem` 增 `isCommon` 字段(A2 轨同步 3.2)。**最终签名以 ADR-18 为准**,真实契约文件由 A2 轨按 ADR-18 产出后冻结为 Contracts v2;G6 的新提权 op 见 ADR-19。

**契约面 v3(ADR-22 ~ ADR-27)**:v1 / v2 的既有签名**全部保持不变**(只增不改)。本批只新增:`IKnownFolderService.GetAllUserDesktopPaths()`(ADR-22,B 轨实现)、`IIconService`(ADR-24,B 轨实现)、`IBackupManifestStore`(ADR-26,C 轨实现)、`IBackupGate`(ADR-027,C 轨实现);模型侧新增 `UserDesktopPath` / `BackupManifest` / `BackupManifestEntry` / `BackupManifestValidation`、`DesktopKind.External`、`DesktopDefinition.owner`、`AppSettings.crossUserConsentShown` / `autoMaintainOnStartup`。
- 新增接口的**实现归 B / C 轨,各自把组合根工厂接上**(沿用 C 轨 / D 轨既有做法:实现交付时改同一文件)。
- `GetAllUserDesktopPaths()` 在 B 轨交付前以**默认接口实现**占位,调用抛 `NotSupportedException`(响亮失败,避免空列表被误读成「本机没有别的用户」);B 轨覆盖后默认实现不再被触发。

### 8.5 Shell 互操作层约定

- 所有 P/Invoke 与 COM 声明集中在共享原生层 `SmartDesktop.Core/Native/`(ADR-16;B 轨维护,C/D/E 轨只读依赖),每个 class 顶部注明对应的 MSDN 文档链接与最小支持版本。**同一程序集内不得出现第二份同名 COM 接口声明**。
- 使用源生成互操作(`LibraryImport`)而非 DllImport,便于 AOT 与裁剪分析。
- COM 互操作(IShellLinkW)使用 `ComImport` 显式声明,不使用动态 late-binding,以获得可预测的内存行为。COM 方法**一律返回 `int` HRESULT** 并由调用方显式判负(ADR-16),不依赖运行时的隐式异常转换;
- 错误处理:所有 HRESULT 必须检查,错误信息转成面向用户的中文文案,技术细节只写日志。
- 常量集中定义(`ShellConstants`),禁止魔法数字。

### 8.6 WPF 实现约束

- MVVM,ViewModel 不出现 UI 逻辑;View 不写业务判断。
- 弹窗一律用 MVVM 对话框服务抽象,便于自动化测试与后续换壳。
- 悬浮球窗口:`WindowStyle=None`、`AllowsTransparency=True`、`ShowInTaskbar=False`、`Topmost=True`,并追加扩展窗口样式 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`(避免抢焦点与在 Alt-Tab 中出现)。**悬浮球保持原生 `Window`,不套用 `ui:FluentWindow`**(ADR-21 决策 6:其标题栏与 Mica / Acrylic 机制与上述约束冲突)。
- 主窗口 / 向导 / 对话框使用 WPF-UI 的 `ui:FluentWindow`(ADR-21);控件外观统一由 `ui:ControlsDictionary` 接管,自有样式只作覆盖层(`Resources/Overrides.xaml`),不与 WPF-UI 隐式样式争优先级。
- 窗口背景效果(Mica / Acrylic)**必须**配合 `ExtendsContentIntoTitleBar=True` + `ui:TitleBar` 自绘标题栏,否则 WPF-UI 抛 `InvalidOperationException`;模态小窗(向导 / 对话框)默认不启用背景效果,保留系统标题栏。
- 主题切换统一走 `ApplicationThemeManager`(WPF-UI),不自建明暗主题字典;旧画刷键名经 `Resources/ThemeBridge.xaml` 用 `DynamicResource` 映射到 WPF-UI 主题资源,保证切换主题不需要改视图。
- 高 DPI:app.manifest 声明 `dpiAwareness=PerMonitorV2`;不混用 WinForms 缩放体系,避免两套 DPI 模型打架。
- 长耗时操作(扫描、迁移、核验)在后台线程执行,UI 用进度条 + 日志流展示,保证悬浮球与主窗口不卡顿。
- 不引入 MVVM 框架与 DI 容器(仍手写 `INotifyPropertyChanged`);不因 WPF-UI 放宽「App 层不得 P/Invoke、不得引用 Core 实现类」的约束。

### 8.7 打包与分发

- Inno Setup 脚本要求:
  - 安装目录默认 `%LOCALAPPDATA%\Programs\SmartDesktop`(程序本体免管理员权限安装),但**公共桌面治理动作**在运行时按需提权。
  - 安装选项:**开机自启**(默认勾选)、**创建桌面快捷方式**(默认勾选)。
  - 卸载时:删除自启快捷方式、删除程序文件;**不自动**删除仓库数据(避免误删用户文件),但在卸载界面明确提示数据位置,并提供"同时删除数据目录"的复选框(需用户主动勾选)。
- 单文件发布命令:

```text
dotnet publish src/SmartDesktop.App -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=None
```

### 8.8 编码规范

- 4 空格缩进,文件级命名空间(file-scoped),UTF-8 无 BOM,LF 换行。
- 命名:接口以 `I` 前缀;实现类以具体语义结尾(如 `KnownFolderService`);异步方法以 `Async` 结尾;布尔属性用 `Is / Has / Can` 前缀。
- 所有公共类型必须有 XML 文档注释;内部实现注释解释**为什么**而非复述代码。
- 禁止裸 P/Invoke 出现在 App 层;禁止在 ViewModel 里做 IO。
- 提交粒度:一个轨道一次提交,提交信息带轨道编号前缀(如 `[C] 扫描器去重逻辑`)。

### 8.9 本机环境现状与前置条件

| 项 | 现状 | 需要 |
| --- | --- | --- |
| .NET SDK | **已安装 10.0.405**(运行时 10.0.16;6.0.36 并存,无害) | 新机器按下方命令安装 |
| Inno Setup | **已安装 6.x**,位于 `%LOCALAPPDATA%\Programs\Inno Setup 6\`(用户级,**不在 PATH**) | 构建脚本写全路径或自行加 PATH |
| Git | 2.52.0 已安装 | 直接建仓 |
| 磁盘 | D 盘 296 GB 可用、E 盘 426 GB 可用 | 足够 |

参考安装命令(需用户确认后执行):

```text
winget install Microsoft.DotNet.SDK.10
winget install JRSoftware.InnoSetup
```

---

## 9. 多 Agent 协作指南

### 9.1 轨道划分与文件所有权

并行开发按下表切分。**同一目录同一时间只允许一个轨道写入**,避免合并冲突。

| 轨道 | 负责文件 | 交付物 | 验收 |
| --- | --- | --- | --- |
| **A 基础层** | `Core/Models`、`Core/Storage`、`Core/Contracts`、`tests/SmartDesktop.Core.Tests/**`(测试项目**共享**,写入边界见 9.5);Wave 2 收口时补 `Core/Composition/**` | 数据模型、三份 JSON 的原子读写、Schema 迁移桩;**组合根(ADR-11)** | 单测覆盖读写与异常路径 |
| **A2 追加波次** | 同 A 轨目录 | `AppSettings` 补三字段(ADR-13)、`systemDefaultDesktopPath` 与本地状态指针(ADR-14)、`ElevationOperation` 目标目录与 `moveToFile`(ADR-15)、`restoreToPublicDesktop` op 常量(ADR-19)、组合根(ADR-11,须按 E 轨加载器契约以公开成员暴露契约接口)、**契约面 v2 四个契约文件与 `IRepositoryInitializer` 实现(ADR-17 / ADR-18)** | 单测覆盖新字段往返与指针读写;组合根可被 E 轨反射装配 |
| **B Shell 互操作** | `Core/Shell/**`、`Core/Native/**`(共享原生互操作层,ADR-16)、`Core/Diagnostics/**`(统一日志入口,7.7) | KnownFolder 读写、ChangeNotify 刷新、Startup 快捷方式、回收站、提权子进程;**`IWindowStyleService` 实现(ADR-17)** | 真机验证:**切桌面后图标立即刷新 已通过(2026-12-18,验收方代跑 + 用户肉眼确认)**;提权子进程能删公共项(**待 UAC 交互**,需用户在场确认) |
| **C 扫描同步** | `Core/Shortcuts/**`、`Core/Sync/**` | .lnk 解析、目标规范化、去重取最新、可达性核验、更新报告;**`ILibraryItemEditor` 实现(ADR-17)** | 用夹具目录(含同名不同目标、失效目标、UNC、shell: 路径)跑单测 |
| **D 迁移归档** | `Core/Migration/**`、`Core/Desktops/**` | 普通文件迁移计划与执行、删除桌面备份与归档;**`IDesktopService` 实现(ADR-10)** 与清单写入能力(ADR-17) | 在临时目录构造场景验证,含同名冲突与占用失败 |
| **E UI** | `App/**`、`tests/SmartDesktop.App.Tests/**`(新建,假实现放此处) | 悬浮球、主程序三页签、初始化向导 | 走通完整初始化 + 切换 + 删除的端到端路径 |
| **F 打包安装** | `installer/**`、`build/**` | Inno Setup 脚本、单文件发布脚本、卸载还原逻辑 | 干净虚拟机安装 / 卸载,验证自启项与桌面路径还原 |

### 9.2 接口先行原则

1. A 轨道先产出 Contracts 接口文件并**冻结**(提交后如需改动,必须通知所有轨道)。
2. 其余轨道按接口并行实现;需要 Mock 时在各自测试项目里写假实现,Core 不把 Mock 框架引入主工程。
3. 接口变更走"提出 → 通知 → 冻结新版本"三步,不接受"实现者自行改接口"。

### 9.3 集成顺序

```text
A(模型与存储) ──→ B(Shell) ──→ C(扫描) ──→ D(迁移) ──→ E(UI) ──→ F(打包)
     │              │            │            │
     └──────────────┴────────────┴────────────┘
              E 可在 A+C 接口就绪后并行起步(Mock 掉 B/D)
```

E 轨道不必等 B / D 完成:用假实现先做界面与交互,最后联调。

### 9.4 提交与验收约定

- 每个轨道独立分支:`feature/A-model`、`feature/B-shell` …,合入 `main` 前须自测通过并附验收说明。
- 每个轨道提交前必须本地跑通:`dotnet build` 无错误、`dotnet test` 全绿(测试项目覆盖到的部分)。
- UI 轨道额外要求:在 100% / 125% / 150% 缩放下检查悬浮球与主窗口布局无截断。

---

### 9.5 测试代码归属(单一测试项目 + 按轨道子目录)

Core 侧**共用一个测试项目** `tests/SmartDesktop.Core.Tests`(不按轨道拆 csproj),各轨通过**子目录**划分写入边界,避免同目录竞争:

| 轨道 | 测试文件位置 | 命名空间 |
| --- | --- | --- |
| A | `tests/SmartDesktop.Core.Tests/Storage/`、`/Models/`;现有根级文件(`JsonStoreTests.cs` 等)与 `TempDirectory.cs` 归 A 轨 | `SmartDesktop.Core.Tests` |
| B | `tests/SmartDesktop.Core.Tests/Shell/`、`/Diagnostics/` | `SmartDesktop.Core.Tests.Shell` / `.Diagnostics` |
| C | `tests/SmartDesktop.Core.Tests/Shortcuts/`、`/Sync/` | `SmartDesktop.Core.Tests.Shortcuts` / `.Sync` |
| D | `tests/SmartDesktop.Core.Tests/Migration/`、`/Desktops/` | `SmartDesktop.Core.Tests.Migration` / `.Desktops` |
| E | `tests/SmartDesktop.App.Tests/**`(**独立项目**,假实现也放这里) | `SmartDesktop.App.Tests` |

约定:

1. SDK 风格项目自动包含 `**/*.cs`,**新增测试文件不需要改 csproj**,因此不存在 csproj 写冲突。
2. `TempDirectory.cs` 等公共 helper 归 A 轨维护,其他轨**只读不改**;子目录命名空间可直接访问外层命名空间中的公共类型,无需额外 using。
3. 其他轨若需要新增公共 helper,先请 A 轨添加,或走 ADR;不得直接改 A 轨的 helper 文件。
4. 各轨测试只引用自己拥有的实现,跨轨依赖用假实现(fake)替代,不引入 Mock 框架到主工程(9.2)。

### 9.6 共享工作区提交纪律

各轨共用同一个工作目录,因此 **git 的暂存区(index)也是共享的**:任何不带路径限定的 `git commit` 都会把**别人已暂存的内容一起提交**。

1. **禁止** `git add -A` / `git add .` / 不带路径的 `git commit`。
2. 推荐做法:用**独立 worktree** 提交 —— `git worktree add --detach <独立目录> <基线commit>`,在独立目录里提交,完全不影响共享目录。
3. 无法用 worktree 时,至少用路径限定提交:`git commit -m "..." -- <自己的文件路径>`。
4. 提交前必查:`git diff --cached --name-status` 应只含自己的文件;若混入了他人内容,先 `git restore --staged <路径>` 取消暂存(不要动工作区文件)。
5. 共享工作区里其他轨的**未跟踪**文件(例如 B 轨的 `Core/Shell/`、`tests/.../Shell/`)是刻意保留供各轨编译联调的,提交时不得误收。
6. **禁止**对 `main` 执行 `reset` / `checkout --` / `restore` / `stash` 等会移动 `main` 指针或丢弃工作区改动的操作;`main` 只由验收方推进。
7. 建分支前先确认基线:`git log --oneline -n 1 main`;若发现自己的分支落后于 main,先 rebase 或 merge main 再提交。
8. **禁止**用 `git restore --worktree <目录>` 或 `git checkout -- <目录>` 处理含他人在途文件的目录:这会**删除目录下的未跟踪文件**(验收方在 2026-12-18 就因此误删过 E 轨一份未提交的 ADR,已按原文还原)。只取消暂存请用 `git restore --staged -- <路径>`,不碰工作区。

---

## 10. 测试要点

| 类别 | 用例 |
| --- | --- |
| 单元 | 目标规范化(相对 / 绝对 / 环境变量 / shell: / UNC / 大小写 / 尾空格);去重取最新;removed 不回填;可达性判定四类;JSON 原子写与损坏恢复 |
| 集成 | 切换桌面 → 桌面目录 .lnk 与清单一致 → 系统桌面路径已变 → 刷新生效;删除桌面 → links 有备份 → files 有归档 → desktops.json 正确更新 |
| 异常 | 仓库盘拔出、目标目录被删、公共文件被占用、提权被取消、注册表兜底路径 |
| 回归 | 初始化向导五步可回退;重复执行初始化不产生重复条目;升级旧版本 schema 后数据可读 |

---

## 11. 里程碑

| 里程碑 | 内容 | 估算 |
| --- | --- | --- |
| M1 | A 轨道:模型 + 存储 + Contracts 冻结 | 2 人日 |
| M2 | B 轨道:Shell 互操作 + 最小切换验证(控制台验证即可) | 3 人日 |
| M3 | C 轨道:扫描、去重、核验 + 更新报告 | 3 人日 |
| M4 | D 轨道:迁移与删除归档 | 2 人日 |
| M5 | E 轨道:悬浮球 + 主程序 + 向导 | 6 人日 |
| M6 | F 轨道:打包、自启、健康检查、卸载还原 | 2 人日 |
| M7 | 联调、测试、文档收尾 | 2 人日 |

合计约 20 人日,单人开发约 4–5 周。

---

## 12. 风险登记与待定项

| 编号 | 风险 / 待定 | 影响 | 应对 |
| --- | --- | --- | --- |
| R-01 | 仓库盘在登录时不可用导致桌面空白 | 高 | 5.5 健康检查 + 回退;根目录选择页默认推荐固定内置盘 |
| R-02 | Explorer 刷新行为在个别 Windows 版本上不生效 | 中 | 5.4 双级刷新 + 兜底"强制刷新";保留 F5 手动方案 |
| R-03 | 公共桌面提权被用户拒绝 | 低 | 该项降级为"留在公共桌面(所有桌面通用)",流程不中断 |
| R-04 | OneDrive / 公司策略接管桌面路径 | 中 | 7.8 表中的检测与提示;不做自动对抗 |
| R-05 | 大量图标时同步耗时 | 中 | 同步只做差异比较(文件名 + 大小 + 时间),避免逐字节哈希全量 |
| T-01 | 桌面显示名是否允许重名 | **已定(ADR-12)** | 允许重名;**目录名必须唯一**,冲突追加 ` (2)` 序号;新建默认名 `新建桌面n` 取最小可用 n |
| T-02 | 是否需要支持 .url 快捷方式 | 待定 | v1 按"普通项"处理并提示;若确认需要,单独开 ADR |
| T-03 | 多显示器下悬浮球的跨屏行为 | 待定 | v1 限制在主显示器,设置项预留"跟随鼠标所在屏幕" |

---

## 附录 A:常用 Win32 常量速查

```text
SHCNE_UPDATEDIR    = 0x00001000
SHCNE_UPDATEITEM   = 0x00002000
SHCNE_CREATE       = 0x00000002
SHCNE_ASSOCCHANGED = 0x08000000
SHCNF_IDLIST       = 0x0000
SHCNF_PATHW        = 0x0005
WM_SETTINGCHANGE   = 0x001A
HWND_BROADCAST     = 0xFFFF
SMTO_ABORTIFHUNG   = 0x0002
REG_EXPAND_SZ      = 2
```

## 附录 B:关键注册表路径

```text
HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders\Desktop
HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders\Desktop
```

---

**文档维护**:本文件随设计演进更新;任何与实现不一致的描述,必须在同一提交里修正本文档。每次重要设计变更在 `docs/adr/` 下新增一份 ADR,编号与 0.3 节台账对应。
