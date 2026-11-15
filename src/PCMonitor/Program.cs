using System.Windows.Forms;
using PCMonitor.Services;
using PCMonitor.UI;

namespace PCMonitor;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using ISystemMetricsProvider metricsProvider = new LibreHardwareMetricsProvider();
        using var mainForm = new MainForm(metricsProvider);
        Application.Run(mainForm);
    }
}
