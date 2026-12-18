using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 普通文件迁移契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 4.3 / 7.6：迁移 <c>%USERPROFILE%\Desktop</c> 与公共桌面下的非 .lnk 项；
/// 同名冲突加序号后缀；单文件失败不中断整批；跨卷失败时保留原文件，绝不"搬一半丢一半"。
/// 公共桌面项的移动需要提权（7.5）。
/// </remarks>
public interface IFileMigrationService
{
    /// <summary>生成迁移计划（只读扫描，不移动任何文件）。</summary>
    /// <param name="sourceRoots">待扫描的源根目录集合。</param>
    /// <returns>迁移计划；默认全选，调用方可逐项取消勾选。</returns>
    MigrationPlan Plan(IReadOnlyList<string> sourceRoots);

    /// <summary>执行迁移计划。</summary>
    /// <param name="plan">已确认的迁移计划。</param>
    /// <param name="useRecycleBin">
    /// 跨卷复制后删除源文件时是否走回收站（唯一允许的第三方能力
    /// <c>Microsoft.VisualBasic.Core</c>，DESIGN.md 8.2）。
    /// </param>
    /// <returns>逐项结果报告；失败项不影响其余项。</returns>
    MigrationResult Execute(MigrationPlan plan, bool useRecycleBin);
}
