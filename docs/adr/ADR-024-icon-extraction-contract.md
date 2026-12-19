# ADR-024:图标提取契约 `IIconService`

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-19 |
| 相关章节 | DESIGN.md 6.3、8.2、8.4、8.5 |

---

## 背景

UI 需要展示快捷方式图标。`LibraryItem.IconPath` 已由 `ShortcutParser` 填充,但全仓库无任何图标提取 / 渲染代码。

## 决策

1. 新增契约 `IIconService.TryGetIconPng(string path, string? iconPath, int iconIndex, int size, out byte[]? png)`。
2. **Core 不依赖 WPF、也不引入 `System.Drawing.Common`**(8.2 / 8.4):契约只返回 PNG 字节,App 侧转 `ImageSource` + `Freeze`。
3. 实现收敛到 `Core/Native/**`(ADR-16);句柄必须释放(含失败路径);失败返回 `false`,**不抛异常**。
4. **缓存**:Core 按 `path + iconPath + index + size + mtime` 做进程内缓存;App 侧再缓存解码结果。
5. `IIconService` 的组合根工厂**不得**调用 `RequireRepositoryRoot()` —— 未初始化 / 卸载场景也要能取图标。
6. **跨用户图标**:他人桌面的 `.lnk` 可能无读权限,**取不到图标不是错误**,返回 `false` 即可,不得弹窗、不得中断列表渲染。

## 影响

- 新增原生互操作与(可能的)WIC 依赖;需在单文件发布形态下做探针验证。
- 实现归 B 轨(原生层归 B 轨维护,ADR-16)。
