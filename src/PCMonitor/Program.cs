using System.Windows.Forms;
using PCMonitor.Services;
using PCMonitor.UI;

namespace PCMonitor;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, eventArgs) => ShowFatalError(eventArgs.Exception);

        try
        {
            ApplicationConfiguration.Initialize();

            bool startMinimized = ShouldStartMinimized(args);
            using ISystemMetricsProvider metricsProvider = new LibreHardwareMetricsProvider();
            using var mainForm = new MainForm(metricsProvider, startMinimized);
            Application.Run(mainForm);
        }
        catch (Exception ex)
        {
            ShowFatalError(ex);
        }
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

    private static void ShowFatalError(Exception exception)
    {
        MessageBox.Show(
            $"No se pudo iniciar PC Monitor:\n\n{exception.Message}",
            "PC Monitor - Error",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
