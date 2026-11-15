using System.Windows.Forms;
using PCMonitor.Services;
using PCMonitor.UI;

namespace PCMonitor;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, args) => ShowFatalError(args.Exception);

        try
        {
            ApplicationConfiguration.Initialize();

            using ISystemMetricsProvider metricsProvider = new LibreHardwareMetricsProvider();
            using var mainForm = new MainForm(metricsProvider);
            Application.Run(mainForm);
        }
        catch (Exception ex)
        {
            ShowFatalError(ex);
        }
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
