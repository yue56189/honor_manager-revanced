using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ECController.App.ViewModels;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 「状态」列回归守护。
///
/// 背景：WPF 的 <c>Style.Triggers</c> 里多个触发器修改同一属性时「后声明的胜出」。
/// 之前 MultiDataTrigger(一致) 声明在 DataTrigger(HasActual→不一致) 之前，导致校验通过的行
/// 被覆盖成「不一致」。这两个用例分别从「XAML 声明顺序」和「真实渲染结果」两个层面钉住它。
///
/// 渲染用例与 <see cref="ThemeRenderingTests"/> 共用 <see cref="WpfTestHost"/>：
/// 同一 AppDomain 只能有一个 Application，所有 WPF 渲染都跑在宿主那条 STA 线程上。
/// </summary>
[Collection(WpfAppCollection.Name)]
public class StatusColumnTests
{
    private readonly WpfTestHost _host;

    public StatusColumnTests(WpfTestHost host)
    {
        _host = host;
    }

    [Fact]
    public void Status_column_declares_triggers_from_general_to_specific()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        string xaml = File.ReadAllText(Path.Combine(appDir, "Views", "ModeGroupView.xaml"));

        int unverified = Index(xaml, "未校验");
        int mismatch = Index(xaml, "不一致");
        int match = Index(xaml, "一致");
        int error = Index(xaml, "异常");

        Assert.True(unverified >= 0, "缺少「未校验」兜底 Setter");
        Assert.True(mismatch >= 0, "缺少「不一致」触发器");
        Assert.True(match >= 0, "缺少「一致」触发器");
        Assert.True(error >= 0, "缺少「异常」触发器");

        // 兜底默认值必须先于所有触发器。
        Assert.True(unverified < mismatch, "「未校验」应作为默认 Setter 写在触发器之前");
        // 后声明者胜出 → 具体条件必须排在宽条件之后。
        Assert.True(mismatch < match, "「一致」(HasActual && Matches) 必须声明在「不一致」(HasActual) 之后，否则会被覆盖");
        Assert.True(match < error, "「异常」(Failed) 必须最后声明，作为最高优先级");
    }

    [Fact]
    public void Status_column_renders_expected_text_and_brush_for_all_four_states()
    {
        _host.Run(() =>
        {
            Application app = _host.App;

            var vm = new MainViewModel(
                new EcService(new FakeEcAccess(), 0),
                new NullRemoteTransport(),
                ParseWithPerformanceGroup(),
                new AppSettings());

            // 1) 未勾选校验：无 Actual、无 Error
            vm.Performance.Results.Add(new EcItemResult { Address = 0x78, Target = 0x01 });
            // 2) 已校验且一致
            vm.Performance.Results.Add(new EcItemResult { Address = 0x79, Target = 0xA0, Actual = 0xA0 });
            // 3) 已校验但不一致
            vm.Performance.Results.Add(new EcItemResult { Address = 0x7A, Target = 0x01, Actual = 0x02 });
            // 4) 读写出错（写入失败 / 读取不稳定）
            vm.Performance.Results.Add(new EcItemResult { Address = 0x7B, Target = 0x01, Error = "读取不稳定" });

            var view = new ECController.App.Views.ModeGroupView { DataContext = vm.Performance };
            Window window = new()
            {
                Content = view,
                Width = 900,
                Height = 600,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000
            };

            window.Show();
            window.UpdateLayout();
            Pump();

            try
            {
                string[] statusTexts = ["未校验", "一致", "不一致", "异常"];

                List<TextBlock> blocks = new();
                Collect(window, blocks);
                List<string> allTexts = blocks.Select(tb => tb.Text).ToList();
                List<(string Text, string Color)> actual = blocks
                    .Where(tb => statusTexts.Contains(tb.Text))
                    .Select(tb => (tb.Text, ColorOf(tb.Foreground)))
                    .ToList();

                List<(string Text, string Color)> expected =
                [
                    ("未校验", ColorOf(app.TryFindResource("TextSecondaryBrush"))),
                    ("一致", ColorOf(app.TryFindResource("SuccessBrush"))),
                    ("不一致", ColorOf(app.TryFindResource("ErrorBrush"))),
                    ("异常", ColorOf(app.TryFindResource("ErrorBrush")))
                ];

                Assert.Equal(expected, actual);

                // 「实际值」列：未校验 / 异常行应显示占位符「—」，校验行显示 0xNN，不能出现半截的 0x。
                Assert.Contains("—", allTexts);
                Assert.Contains("0xA0", allTexts);
                Assert.Contains("0x02", allTexts);
                Assert.DoesNotContain("0x", allTexts);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static ParseResult ParseWithPerformanceGroup()
    {
        EcMode mode = new() { Name = "智能模式" };
        EcGroup group = new() { Name = "性能模式" };
        group.Modes.Add(mode);

        ParseResult parse = new();
        parse.Groups.Add(group);
        return parse;
    }

    private static int Index(string xaml, string text)
    {
        return xaml.IndexOf($"<Setter Property=\"Text\" Value=\"{text}\" />", StringComparison.Ordinal);
    }

    private static string ColorOf(object? resource)
    {
        return resource is SolidColorBrush brush ? brush.Color.ToString() : "(missing)";
    }

    private static void Collect(DependencyObject root, List<TextBlock> sink)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);

        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is TextBlock textBlock)
                sink.Add(textBlock);

            Collect(child, sink);
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static string? FindAppProjectDir()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);

        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "ECController.App");

            if (Directory.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        return null;
    }

    private sealed class FakeEcAccess : IEcAccess
    {
        public bool IsReady => true;

        public void Initialize()
        {
        }

        public byte Read(byte address, int waitMs) => 0x00;

        public void Write(byte address, byte value, int waitMs)
        {
        }

        public void Dispose()
        {
        }
    }
}
