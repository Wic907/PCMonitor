using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PCMonitor.Services;
using PCMonitor.UI;

namespace PCMonitor;

public sealed partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            bool startMinimized = ShouldStartMinimized(desktop.Args);
            var provider = new LinuxSystemMetricsProvider();
            var mainWindow = new MainWindow(provider, () => desktop.Shutdown(), startMinimized);
            desktop.MainWindow = mainWindow;
            desktop.Exit += (_, _) => provider.Dispose();

            if (!startMinimized)
            {
                mainWindow.Show();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static bool ShouldStartMinimized(string[]? args)
    {
        if (args is null || args.Length == 0)
        {
            return false;
        }

        return args.Any(arg =>
            arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase)
            || arg.Equals("--tray", StringComparison.OrdinalIgnoreCase)
            || arg.Equals("--hidden", StringComparison.OrdinalIgnoreCase)
            || arg.Equals("-m", StringComparison.OrdinalIgnoreCase));
    }
}
