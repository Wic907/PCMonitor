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

            var provider = new LinuxSystemMetricsProvider();
            var mainWindow = new MainWindow(provider, () => desktop.Shutdown());
            desktop.MainWindow = mainWindow;
            desktop.Exit += (_, _) => provider.Dispose();

            mainWindow.Show();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
