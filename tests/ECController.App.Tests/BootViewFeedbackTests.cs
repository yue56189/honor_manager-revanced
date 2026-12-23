using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ECController.App.ViewModels;
using ECController.App.Views;
using ECController.Core.Models;
using ECController.Core.Startup;

namespace ECController.App.Tests;

/// <summary>「开机应用」页点「保存配置」后必须在界面上看到反馈文本。</summary>
[Collection(WpfAppCollection.Name)]
public sealed class BootViewFeedbackTests
{
    private readonly WpfTestHost _host;

    public BootViewFeedbackTests(WpfTestHost host)
    {
        _host = host;
    }

    [Fact]
    public void Boot_view_renders_save_feedback()
    {
        _host.Run(() =>
        {
            string settingsPath = Path.Combine(Path.GetTempPath(), "ECController.BootViewFeedback", Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);

            EcGroup performance = new() { Name = "性能模式" };
            performance.Modes.Add(new EcMode { Name = "智能模式" });
            performance.Modes.Add(new EcMode { Name = "Hunter5" });

            BootSettingsViewModel vm = new(
                new AppSettings { AutoStart = true, ApplyOnBoot = true },
                new StubStartupManager(),
                settingsPath,
                new[] { performance });
            BootView view = new() { DataContext = vm };

            Window window = new()
            {
                Content = view,
                Width = 700,
                Height = 500,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000
            };

            try
            {
                window.Show();
                window.ApplyTemplate();
                view.ApplyTemplate();
                window.UpdateLayout();
                for (int i = 0; i < 5; i++)
                    Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);

                Assert.Contains("就绪", vm.StatusText);

                CheckBox? groupCheck = FindFirst<CheckBox>(view, cb => Equals(cb.Content, "性能模式"));
                Assert.NotNull(groupCheck);
                groupCheck!.IsChecked = true;
                for (int i = 0; i < 5; i++)
                    Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);

                vm.Save();
                for (int i = 0; i < 5; i++)
                    Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);

                TextBlock? feedback = FindFirst<TextBlock>(view, tb => tb.Text.Contains("配置已保存", StringComparison.Ordinal));
                Assert.NotNull(feedback);
                Assert.Contains("开机自启已启用", feedback!.Text);
                Assert.Contains("（1 个功能组）", feedback.Text);
                Assert.False(vm.HasError);
            }
            finally
            {
                window.Close();
                if (File.Exists(settingsPath))
                    File.Delete(settingsPath);
            }
        });
    }

    private static T? FindFirst<T>(DependencyObject root, Func<T, bool> predicate)
        where T : DependencyObject
    {
        if (root is T match && predicate(match))
            return match;

        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            T? found = FindFirst<T>(VisualTreeHelper.GetChild(root, i), predicate);
            if (found is not null)
                return found;
        }
        return null;
    }

    private sealed class StubStartupManager : IStartupManager
    {
        public bool IsEnabled() => true;
        public bool Apply(bool enable) => true;
        public string GetCommand() => "\"C:\\app.exe\" --apply-only";
    }
}
