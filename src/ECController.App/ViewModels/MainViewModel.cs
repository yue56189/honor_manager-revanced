using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.ViewModels;

/// <summary>
/// 窗口级视图模型：把 <c>ec ADDRESS.txt</c> 里的功能组归到「性能控制」与「电量控制」两页，
/// 两页共享同一份 <see cref="ApplyOptions"/>（「应用后读回校验」勾选即同步 + 落盘）。
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private const string PerformanceTitle = "性能控制";
    private const string BatteryTitle = "电量控制";

    private const string PerformanceEmptyHint =
        "未在 ec ADDRESS.txt 中找到性能功能组。可参考 Data\\ec ADDRESS.txt";

    private const string BatteryEmptyHint =
        "未在 ec ADDRESS.txt 中找到电池管理功能组。可参考 Data\\ec ADDRESS.txt";

    private readonly IRemoteTransport _remoteTransport;

    /// <summary>
    /// 创建窗口级视图模型。
    /// </summary>
    /// <param name="ecService">EC 读写服务。</param>
    /// <param name="remoteTransport">远程传输通道（当前为占位实现，留给「远程」页）。</param>
    /// <param name="parse">地址解析结果；没有功能组时两页都显示空态。</param>
    /// <param name="settings">
    /// 应用设置；传入时与本视图模型共享（例如 <c>VerifyAfterApply</c> 会立即反映到共享配置上），
    /// 为 null 时使用一份新的默认设置，便于测试与独立使用。
    /// </param>
    /// <param name="settingsPath">
    /// 配置文件路径。非 null 时「应用后读回校验」的勾选会立即落盘（勾选即保存，无需再去设置页点保存）；
    /// 为 null 时只改内存，便于单测。
    /// </param>
    public MainViewModel(
        EcService ecService,
        IRemoteTransport remoteTransport,
        ParseResult parse,
        AppSettings? settings = null,
        string? settingsPath = null)
    {
        if (ecService is null)
            throw new ArgumentNullException(nameof(ecService));

        _remoteTransport = remoteTransport ?? throw new ArgumentNullException(nameof(remoteTransport));

        AppSettings effectiveSettings = settings ?? new AppSettings();
        Options = new ApplyOptions(effectiveSettings, settingsPath);

        (EcGroup? performanceGroup, EcGroup? batteryGroup) = GroupAssignments.Split(parse?.Groups);

        Performance = new ModeGroupViewModel(PerformanceTitle, PerformanceEmptyHint, performanceGroup, ecService, Options);
        Battery = new ModeGroupViewModel(BatteryTitle, BatteryEmptyHint, batteryGroup, ecService, Options);
    }

    /// <summary>两页共享的「应用后读回校验」开关。</summary>
    public ApplyOptions Options { get; }

    /// <summary>「性能控制」页。</summary>
    public ModeGroupViewModel Performance { get; }

    /// <summary>「电量控制」页。</summary>
    public ModeGroupViewModel Battery { get; }
}
