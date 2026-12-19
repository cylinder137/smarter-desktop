# SmartDesktop 安装包 · 实机测试 / Debug 指南

> 这份文档**自包含**：把它和安装包一起拷到另一台电脑，照着做即可，不需要仓库源码或设计文档。
> 目标：验收 DESIGN.md **8.7**（安装/卸载）、**AC-06**（卸载还原不残留脏状态）、**5.1**（开机自启），并能在出问题时把有效信息回传。

## 0. 交付物与版本

| 项 | 值 |
| --- | --- |
| 安装包 | `SmartDesktop-Setup-0.1.0-win-x64.exe`（62,405,278 字节） |
| SHA256 | `736e951b70aa6c349e1b3810a763b0dcd1e57a36bdf5d68eb28750f6912c06a5` |
| 内部主程序 | `SmartDesktop.App.exe`（67,532,646 字节，单文件自包含发布） |
| 打包形态 | .NET 10 / win-x64 / self-contained / `PublishSingleFile` + 压缩 / Inno Setup 6.7.3 lzma2 |
| 构建基线 | `main @ d5c180b` + B 轨 `6629aa2`（自启修复）+ F 轨 `a10f769` / `51d652c` |
| 测试数 | build 0 错 0 警告；test App 78 / Core 299 全绿 |
| 适用系统 | Windows 10/11 **x64**，**普通用户权限即可**，不需要预装 .NET 运行时 |

拷过去后先校验哈希，避免文件损坏导致误判：

```powershell
(Get-FileHash .\SmartDesktop-Setup-0.1.0-win-x64.exe -Algorithm SHA256).Hash
```

---

## 1. ⚠️ 开始前必读：安全边界

**本测试会修改系统级状态**：桌面文件夹重定向（Known Folder）、「启动」文件夹快捷方式。请遵守：

1. **只在干净虚拟机 / 专用测试机上做**，不要在主力工作机或有重要桌面文件的机器上做。
2. 初始化向导会把桌面**切换**到仓库内的「默认桌面」，原桌面的快捷方式会暂时从桌面消失（**文件不丢**），卸载还原后回来。
3. **卸载必须用交互界面**，不要用 `/VERYSILENT` 卸载 —— 卸载流程会弹一个自定义窗口（显示数据位置 + 删除数据复选框），静默模式会卡住。
4. 测试前先做第 2 节备份；任何时候搞坏了，按 **6.4 手动还原**。

## 2. 测试前备份（PowerShell，管理员不需要）

```powershell
$bk = "$env:USERPROFILE\Desktop\sd-backup-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $bk -Force | Out-Null

# ① 桌面文件清单
$desk = [Environment]::GetFolderPath('Desktop')
Get-ChildItem -LiteralPath $desk -Force |
  Select-Object Name,Length,LastWriteTime,Attributes |
  Export-Csv "$bk\desktop-inventory.csv" -NoTypeInformation -Encoding UTF8
"DESKTOP=$desk" | Out-File "$bk\paths.txt" -Encoding utf8

# ② 桌面重定向注册表值（最重要）
reg export "HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders" "$bk\user-shell-folders.reg" /y

# ③ 「启动」文件夹清单
$startup = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup"
Get-ChildItem -LiteralPath $startup -Force |
  Select-Object Name,Length,LastWriteTime,Attributes |
  Export-Csv "$bk\startup-inventory.csv" -NoTypeInformation -Encoding UTF8

# ④ 记录备份位置
"BACKUP=$bk" | Out-File "$bk\paths.txt" -Encoding utf8 -Append
Write-Host "备份完成：$bk"
```

把 `$bk` 路径记下来，6.4 要用。

---

## 3. 安装阶段验收（8.7）

### 3.1 交互安装

双击安装包，逐页记录：

| # | 检查点 | 期望 | 实测 |
| --- | --- | --- | --- |
| A1 | 是否弹 UAC 提权 | **不弹**（`PrivilegesRequired=lowest`），普通用户可装 | ☐ |
| A2 | 默认安装目录 | `%LOCALAPPDATA%\Programs\SmartDesktop` | ☐ |
| A3 | 「安装选项」页 | **开机自启**、**创建桌面快捷方式** 两项**默认勾选** | ☐ |
| A4 | 安装完成页 | 「启动 SmartDesktop」可勾选，勾选后程序自动启动 | ☐ |

装完检查这些路径：

```powershell
$app   = "$env:LOCALAPPDATA\Programs\SmartDesktop"
$desk  = [Environment]::GetFolderPath('Desktop')
$startup = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup"
Get-ChildItem $app
Get-Item "$desk\SmartDesktop.lnk"          -ErrorAction SilentlyContinue  # 勾选 desktopicon 时存在
Get-Item "$startup\SmartDesktop.lnk"       -ErrorAction SilentlyContinue  # 勾选 autostart 时存在

# 读 .lnk 的目标/参数必须走 COM（FileInfo 没有 Target 属性）
$sh  = New-Object -ComObject WScript.Shell
$lnk = $sh.CreateShortcut("$startup\SmartDesktop.lnk")
$lnk.TargetPath; $lnk.Arguments; $lnk.WorkingDirectory
```

| # | 检查点 | 期望 |
| --- | --- | --- |
| A5 | 程序目录 | `SmartDesktop.App.exe`、`THIRD-PARTY-NOTICES.md`、`licenses\`、`unins000.exe` |
| A6 | 开始菜单 | `{autoprograms}\SmartDesktop` 存在 |
| A7 | 桌面快捷方式 | 仅勾选「创建桌面快捷方式」时存在 |
| A8 | 自启快捷方式 | `SmartDesktop.lnk`，参数 `--tray`，工作目录 = `{app}` |
| A9 | 免管理员 | 整个安装过程无 UAC |

### 3.2 可选：静默安装（用于重装/复现）

```text
SmartDesktop-Setup-0.1.0-win-x64.exe /VERYSILENT /DIR="%LOCALAPPDATA%\Programs\SmartDesktop" /TASKS="autostart,desktopicon"
SmartDesktop-Setup-0.1.0-win-x64.exe /VERYSILENT /TASKS=""     :: 两项都不勾
```

静默安装**不会**启动主程序（`skipifsilent`），适合隔离安装步骤。

---

## 4. 首次启动 / 初始化向导

首次启动（无 `state.json`）应进入 5 步向导。**每步截图留档**：

| 步骤 | 内容 | 关注点 |
| --- | --- | --- |
| 1 | 选择仓库根目录 | 自动推荐可用空间最大的盘；底部状态文案是否在推荐算出后仍显示「正在看看哪些盘空间大…」（已知非阻塞小瑕疵） |
| 2 | 挪走桌面文件 | 扫描到的项可跳过，避免动真实文件 |
| 3 | 收集快捷方式 | 识别当前桌面 + 公共桌面 |
| 4 | 收拾公共桌面 | 异步加载时「下一步」短暂禁用属正常 |
| 5 | 建立默认桌面 | **关键**：会真实切换桌面 + 开启开机自启 |

第 5 步完成后检查：

```powershell
Get-Content "$env:LOCALAPPDATA\SmartDesktop\state.json"
Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup"
[Environment]::GetFolderPath('Desktop')
```

期望：`state.json` 有 `rootPath` / `originalDesktopPath` / `systemDefaultDesktopPath` / `currentDesktopId`；自启目录出现 `SmartDesktop.lnk`；桌面已切到仓库内的「默认桌面」。

> **本轮重点待测项**：B 轨 `6629aa2` 修了自启 `Enable()`。E 轨上一台机器向导第 5 步曾报 `0x80070005`，B 轨隔离复现证明**不是「进程运行中」导致**，真因是**目标位置带只读属性**或**该路径已被目录占用**。若新机器仍失败，按 **6.3** 定位并回传日志。

---

## 5. 卸载阶段验收（8.7 + AC-06）

### 5.1 触发卸载

从「设置 → 应用 → SmartDesktop → 卸载」，或直接跑 `%LOCALAPPDATA%\Programs\SmartDesktop\unins000.exe`。**必须交互**，会依次出现：

1. `--print-data-paths` 被静默调用读取路径（无界面）
2. `--exit` 让正在运行的程序退出；若程序没退出，弹「请先关闭主窗口和悬浮球，再选择重试」，选「取消」则**中止卸载且不删任何东西**
3. **自定义卸载窗口**：显示「桌面仓库：<路径>」「本地设置与日志：<路径>」，以及 **「同时删除数据目录」复选框（默认不勾）**
4. `--uninstall-restore` 执行桌面还原
5. Inno Setup 删程序文件/快捷方式

### 5.2 验收表

| # | 场景 | 期望 | 实测 |
| --- | --- | --- | --- |
| U1 | **不勾选**复选框 → 继续卸载 | 只删程序、桌面快捷方式、开始菜单项、自启 `SmartDesktop.lnk`；**仓库目录与 `%LOCALAPPDATA%\SmartDesktop` 保留** | ☐ |
| U2 | **勾选**复选框 → 继续卸载 | 额外删除 `repositoryRoot` 与 `localDataDirectory`；删除失败会列清单提示手动检查 | ☐ |
| U3 | 卸载窗口点击「取消」 | 完全不删任何文件，桌面/自启不变 | ☐ |
| U4 | 还原失败时 | 弹中文错误并**中止卸载**（不会「程序删了但桌面没还原」） | ☐ |
| U5 | 自启清理 | 只删 `SmartDesktop.lnk`，**同目录其他 .lnk 不受影响** | ☐ |

### 5.3 AC-06 最终判据（卸载后逐项确认）

```powershell
[Environment]::GetFolderPath('Desktop')                       # 应回到 originalDesktopPath / 系统默认桌面
Get-ChildItem ([Environment]::GetFolderPath('Desktop')) -Force # 原始文件应全部回来
Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup"
Get-Process SmartDesktop.App -ErrorAction SilentlyContinue       # 无残留进程
Test-Path "$env:LOCALAPPDATA\Programs\SmartDesktop"              # 应为 False
```

**判定**：桌面路径与开机自启项均被还原、无残留进程、无残留脏状态 → AC-06 通过。若桌面仍指向仓库，见 6.4。

---

## 6. Debug 手册

### 6.1 日志与数据位置

| 内容 | 路径 |
| --- | --- |
| 日志（按天） | `%LOCALAPPDATA%\SmartDesktop\logs\yyyy-MM-dd.log` |
| 本地状态指针 | `%LOCALAPPDATA%\SmartDesktop\state.json`（另有 `.bak` / `.lock`） |
| 安装目录 | `%LOCALAPPDATA%\Programs\SmartDesktop` |
| 自启快捷方式 | `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\SmartDesktop.lnk` |
| 卸载临时报告 | `%LOCALAPPDATA%\Temp\SmartDesktop-uninstall-data-paths.txt`（正常结束后自动删） |
| 仓库 | `state.json` 的 `rootPath`（含 `.smartsd` / `files` / `links` / `默认桌面`） |

`state.json` 关键字段：

| 字段 | 含义 |
| --- | --- |
| `rootPath` | 桌面仓库根目录 |
| `originalDesktopPath` | **首次初始化前**捕获的原桌面路径（卸载还原目标） |
| `systemDefaultDesktopPath` | 系统默认桌面 `%USERPROFILE%\Desktop`（不随用户既有重定向变化） |
| `currentDesktopId` | 当前桌面 ID |
| `fallbackToOriginalDesktop` | 仓库盘掉线时是否自动回退 |

### 6.2 三个进程命令（F 轨卸载流程依赖）

以 `%LOCALAPPDATA%\Programs\SmartDesktop\SmartDesktop.App.exe` 为入口，`--out` **必须是绝对路径**（相对路径会被拒）：

```text
SmartDesktop.App.exe --print-data-paths --out "%LOCALAPPDATA%\Temp\paths.txt"
SmartDesktop.App.exe --exit
SmartDesktop.App.exe --uninstall-restore
echo %ERRORLEVEL%
```

**`--print-data-paths`**：输出 UTF-8 BOM + CRLF 的 `key=value`，7 个 key：
`repositoryRoot` / `localDataDirectory` / `localStateFile` / `logDirectory` / `startupShortcut` / `originalDesktopPath` / `systemDefaultDesktopPath`。

| 命令 | 退出码 | 含义 |
| --- | --- | --- |
| `--print-data-paths` | 0 / 2 / 3 | 成功 / 参数非法（`--out` 缺值或不是绝对路径）/ 写文件失败 |
| `--exit` | 0 | 幂等；无进程时也是 0，有进程时结束之 |
| `--uninstall-restore` | **0** | 还原成功 |
| | 1 | 桌面路径重定向失败 → **安装器中止卸载** |
| | 2 | 指针无原始桌面，未动桌面 → 视为无需处理，继续卸载 |
| | 3 | 目标目录都不存在，未动桌面 → 视为无需处理，继续卸载 |
| | 4 | 参数非法 → 安装器报「执行失败」并中止 |
| | 5 | 桌面已还原但自启清理失败 → 安装器提示后直接删该快捷方式，再校验 |

### 6.3 故障 → 定位速查

| 现象 | 先看哪里 | 处理 |
| --- | --- | --- |
| 向导第 5 步报 `IPersistFile.Save 失败 0x80070005` | 日志 `EnableAutoStart` / `ClearReadOnlyAttribute`；检查启动目录里 `SmartDesktop.lnk` 是否带 **ReadOnly 属性**，或该路径是否是**一个目录** | B 轨修复后：只读会**自动清除并成功**（日志有 `ClearReadOnlyAttribute`）；被目录占用会给出「自启快捷方式路径已被一个目录占用，无法创建快捷方式（未做任何改动）」，需手动删掉那个目录 |
| `0x80070020` | 目标 .lnk 被其他程序占用 | 关闭占用程序（资源管理器/杀软）后重试 |
| `0x80070003` | 目标「启动」目录不存在 | 检查用户配置/profile |
| 日志反复出现 `SHGetKnownFolderPath(FOLDERID_Startup) 失败 0x80070002` | 正常回退到 `Environment.SpecialFolder.Startup`，**两条路径实际一致** | 已知日志噪音，功能无损，不用当缺陷报 |
| 卸载卡住不动 | 多半是用了 `/VERYSILENT` 卸载，自定义窗口在等交互 | 改用交互卸载；若已卡住，结束 `unins000.exe` 后重来 |
| 卸载报「卸载还原命令执行失败（退出码 N）」 | 按 6.2 查 N | 1 / 4 属真失败；5 会走自启兜底 |
| `--print-data-paths` 返回 2 | `--out` 用了相对路径或没给值 | 改绝对路径 |
| 桌面没还原 | `state.json` 是否有 `originalDesktopPath` | 为空时 `--uninstall-restore` 返回 2（未动桌面），按 6.4 手动还原 |
| 仓库盘掉线时行为异常 | `fallbackToOriginalDesktop` 与日志 | 记录日志回传 |

### 6.4 手动还原 / 回滚（测试搞坏时）

```powershell
# ① 还原桌面重定向（用第 2 节备份）
reg import "<第2节 $bk 路径>\user-shell-folders.reg"

# 或只改 Desktop 值（替换为备份里读到的原值）
Set-ItemProperty -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders" `
  -Name Desktop -Value "<原值>"

# ② 删自启快捷方式（固定文件名，不要通配）
Remove-Item "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup\SmartDesktop.lnk" -Force -ErrorAction SilentlyContinue

# ③ 结束残留进程
Get-Process SmartDesktop.App -ErrorAction SilentlyContinue | Stop-Process -Force

# ④ 让 Shell 重新读取路径
Stop-Process -Name explorer -Force   # 会自动重启；或注销重新登录
```

**注意**：仓库数据（`rootPath`）与 `%LOCALAPPDATA%\SmartDesktop` 默认**不删**，需要清理时手动确认后再删，避免误删桌面文件。

### 6.5 回传信息清单（发给 F 轨，缺一项定位就慢一截）

1. 安装包 SHA256、Windows 版本、是否管理员账户、是否虚拟机
2. 验收表（3.1 / 5.2 / 5.3）的逐项结果 + 失败步骤截图
3. `%LOCALAPPDATA%\SmartDesktop\logs\` 下**当天** `.log` 全文
4. `state.json`（卸载前后各一份，如存在）
5. `--print-data-paths --out` 生成的报告文件 + 三个命令的**退出码**
6. 第 2 节的 `desktop-inventory.csv` / `startup-inventory.csv` / `user-shell-folders.reg`（用于比对脏状态）
7. 若复现自启失败：目标路径的 `Attributes`、是否为目录、日志里 `EnableAutoStart` / `ClearReadOnlyAttribute` 附近片段

---

## 7. 建议测试顺序

```text
备份(§2) → 安装(§3.1) → 首次启动向导(§4) → 正常使用/切换桌面
→ 三命令验证(§6.2) → 交互卸载(§5) → AC-06 判据(§5.3)
→ 卸载后重装(§3.2) → 再卸载一次（幂等性）
```

**仍未覆盖**：100% / 150% DPI 观感、Mica 观感、`ILibraryItemEditor` / `ILegacyShortcutCleaner` 真机读写与清理。这几项若顺手验到，一并记进验收表。

---

## 附录 A · 命令速查

| 用途 | 命令 |
| --- | --- |
| 交互安装 | 双击 exe |
| 静默安装 | `/VERYSILENT /TASKS="autostart,desktopicon"` |
| 交互卸载 | `unins000.exe`（**不要加 /VERYSILENT**） |
| 打印路径 | `--print-data-paths --out <绝对路径>` |
| 请求退出 | `--exit` |
| 卸载还原 | `--uninstall-restore` |
| 托盘启动（自启项参数） | `--tray` |

## 附录 B · 安装器关键行为对照（DESIGN 8.7）

| 8.7 要求 | 实现 |
| --- | --- |
| 默认 `%LOCALAPPDATA%\Programs\SmartDesktop`，免管理员 | `DefaultDirName={localappdata}\Programs\SmartDesktop` + `PrivilegesRequired=lowest` |
| 开机自启 / 桌面快捷方式默认勾选 | `[Tasks]` 两项 `Flags: checkedonce`（首次安装默认勾选） |
| 卸载删自启快捷方式、删程序文件 | `[UninstallDelete]` 兜底 `{userstartup}\SmartDesktop.lnk` + Inno Setup 删文件 |
| 不自动删仓库数据，但提示数据位置 | 自定义卸载窗口显示 `repositoryRoot` / `localDataDirectory` |
| 「同时删除数据目录」复选框需主动勾选 | 默认 `Checked := False`，仅 `usPostUninstall` 阶段按勾选删除；`IsSafeDeletionTarget` 拒绝盘根、`{userprofile}`、`{localappdata}`、`{appdata}` |
| AC-06 不残留脏状态 | 卸载顺序：取路径 → `--exit` 等 0 → `--uninstall-restore` → 删程序 → 可选删数据；还原失败即中止 |
