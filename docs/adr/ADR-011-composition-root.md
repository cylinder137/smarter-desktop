# ADR-011:Core 组合根与 App 层依赖规则

| 项 | 内容 |
| --- | --- |
| 状态 | 已接受 |
| 日期 | 2026-12-18 |
| 相关章节 | DESIGN.md 0.3 决策台账、8.4 接口契约、9.1 轨道划分、12 章待定项 |

---

## 背景

8.4 的契约规则写明"App 层只能依赖 Contracts 中的接口,不得直接引用 Core 内部实现类"。但全文**没有任何组合根或工厂约定**,导致这条规则在落地时没有合法装配路径:

- 若组合根放 App 层(App/Composition),App 必须引用 Core 的实现类 → 违反规则字面。
- 若 App 直接 new 实现类 → 同样违反规则字面。

## 决策

1. Core 新增目录 `src/SmartDesktop.Core/Composition/**`,由 **A 轨在 Wave 2 收口时**(B/C/D 实现就位后)产出组合根,建议类型 `SmartDesktop.Core.Composition.CoreServiceProvider`,对外只暴露 Contracts 接口。
2. 8.4 契约规则补充:**App 获取实现的唯一合法路径是 Contracts 接口 + Core 组合根**;App 不得直接 `new` 或引用组合根以外的实现类。
3. 组合根不得含业务逻辑,只做装配与生命周期管理;不引入第三方 DI 容器,使用手写静态工厂即可。

## 备选方案与理由

- **放宽规则允许 App 引用实现类**:实现成本最低,但会失去"App 依赖抽象"这层保护,后续换壳或替换实现时 App 需要跟着改。
- **引入第三方 DI 容器**:与"不引入第三方依赖(仅 Microsoft.VisualBasic.Core)"的约束冲突,且收益不足。

## 影响

- 依赖方向保持单向,无循环依赖。
- 本 ADR 不修改任何已冻结的接口签名,无需重新冻结 Contracts。
