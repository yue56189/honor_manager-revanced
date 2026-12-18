using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using Xunit;

namespace ECController.App.Tests;

/// <summary>
/// 整个测试程序集唯一的 WPF 应用宿主。
///
/// 同一个 AppDomain 只能有一个 <see cref="Application"/> 实例
/// （重复 new 会抛「不能在同一 AppDomain 中创建多个 System.Windows.Application 实例」）。
/// 因此所有需要真实渲染的用例都通过 <see cref="Run"/> 在这条唯一的 STA 线程（唯一 Dispatcher）上执行：
/// 既保证只 new 一次 Application，也保证 WPF 对象始终在同一线程上被访问。
/// </summary>
/// <remarks>
/// 这里用普通 <see cref="Application"/> 而不是 <c>ECController.App.App</c>：
/// <c>App</c> 的 <c>OnStartup</c> 会走真实启动流程（UAC 提权重启 / 单实例守卫 / Shutdown），
/// 而 <see cref="Application"/> 的构造函数会把 <c>OnStartup</c> 作为 Send 优先级回调投递到 Dispatcher，
/// 宿主一跑起消息循环就会触发它，导致资源包被清空（后续报「应用程序对象正在关闭。」）。
/// 另外 <c>App</c> 的 <c>InitializeComponent()</c> 只认 <c>App</c> 自身的类型，子类无法复用。
/// 所以宿主自己按 App.xaml 的顺序合并同样的两本字典（顺序由 ThemeResourceTests 守护）。
/// </remarks>
public sealed class WpfTestHost : IDisposable
{
    private const string AssemblyPrefix = "/ECController.App;component/";

    /// <summary>与 App.xaml 的 MergedDictionaries 保持一致：颜色字典在前，样式在后。</summary>
    private static readonly string[] MergedSources = { "Theme/Colors.xaml", "Theme/Styles.xaml" };

    private readonly ManualResetEventSlim _ready = new(false);
    private readonly Thread _thread;

    private Dispatcher? _dispatcher;
    private Exception? _startupError;
    private bool _disposed;

    public WpfTestHost()
    {
        _thread = new Thread(ThreadMain)
        {
            IsBackground = true,
            Name = "WpfTestHost"
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();

        _ready.Wait();

        if (_startupError is not null)
            throw new InvalidOperationException("WPF 测试宿主启动失败。", _startupError);
    }

    /// <summary>宿主线程上创建的唯一 <see cref="Application"/>（即 <see cref="Application.Current"/>）。</summary>
    public Application App { get; private set; } = null!;

    /// <summary>在宿主线程上同步执行 <paramref name="action"/>；其中的异常原样抛回调用线程。</summary>
    public void Run(Action action)
    {
        if (action is null)
            throw new ArgumentNullException(nameof(action));

        Dispatcher? dispatcher = _dispatcher;

        if (dispatcher is null)
            throw new InvalidOperationException("WPF 测试宿主尚未就绪。");

        if (dispatcher.CheckAccess())
        {
            action();
            return;
        }

        Exception? failure = null;
        using ManualResetEventSlim done = new(false);

        dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                done.Set();
            }
        }));

        done.Wait();

        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            _dispatcher?.BeginInvokeShutdown(DispatcherPriority.Normal);
        }
        catch
        {
            // best effort
        }

        _thread.Join(TimeSpan.FromSeconds(5));

        try
        {
            _ready.Dispose();
        }
        catch
        {
            // best effort
        }
    }

    private void ThreadMain()
    {
        try
        {
            _dispatcher = Dispatcher.CurrentDispatcher;

            // 关窗不自动退出：渲染用例会反复开关窗口，Dispatcher 必须留到整个集合跑完。
            App = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

            foreach (string source in MergedSources)
            {
                App.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(AssemblyPrefix + source, UriKind.Relative)
                });
            }
        }
        catch (Exception ex)
        {
            _startupError = ex;
            _ready.Set();
            return;
        }

        _ready.Set();

        // 不调用 App.Run()：只跑消息循环，让宿主线程上的 Dispatcher 能处理 BeginInvoke 与渲染。
        Dispatcher.Run();
    }
}

/// <summary>把需要 WPF 渲染的用例收进同一个集合：串行执行，共用 <see cref="WpfTestHost"/>。</summary>
[CollectionDefinition(Name)]
public sealed class WpfAppCollection : ICollectionFixture<WpfTestHost>
{
    public const string Name = "WpfApp";
}
