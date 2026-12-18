namespace SmartDesktop.App.Composition;

/// <summary>
/// 依赖提供者：组合根或测试项目假实现的统一入口。
/// </summary>
/// <remarks>
/// <para>
/// 组合根（ADR-11，<c>Core/Composition/**</c>）尚未产出，且它由 Core 持有、不能反向依赖 App，
/// 因此 App 通过"加载一个实现本接口的类型"来取得依赖：
/// </para>
/// <list type="bullet">
/// <item><description>开发期：<c>--services &lt;程序集路径&gt;</c> 指定测试项目的假实现（9.2 允许 Mock）。</description></item>
/// <item><description>正式期：Core 组合根就绪后由 <see cref="AppServicesLoader"/> 反射适配。</description></item>
/// </list>
/// </remarks>
public interface IAppServicesProvider
{
    /// <summary>创建一份依赖集合。</summary>
    /// <returns>装配完成的依赖。</returns>
    IAppServices Create();
}
