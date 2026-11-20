using System.Runtime.InteropServices;
using System.Windows.Forms;
using PCMonitor.Services;
using PCMonitor.UI;

namespace PCMonitor;

public static class Program
{
    public const string ShowMainWindowMessageName = "PCMonitor_ShowMainWindow";
    private const string SingleInstanceMutexName = @"Local\PCMonitor_SingleInstance_Mutex";
    private static readonly IntPtr HwndBroadcast = new(0xFFFF);

    [STAThread]
    private static int Main(string[] args)
    {
        if (IsRegisterAutostartCommand(args))
        {
            var autostart = new WindowsAutostartService();
            return autostart.SetEnabled(true, startMinimizedToTray: true) ? 0 : 1;
        }

        if (IsUnregisterAutostartCommand(args))
        {
            var autostart = new WindowsAutostartService();
            return autostart.SetEnabled(false) ? 0 : 1;
        }

        bool startMinimized = ShouldStartMinimized(args);

        using var singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            if (!startMinimized)
            {
                uint showMsg = RegisterWindowMessage(ShowMainWindowMessageName);
                if (showMsg != 0)
                {
                    PostMessage(HwndBroadcast, showMsg, IntPtr.Zero, IntPtr.Zero);
                }
            }

            return 0;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, eventArgs) => ShowFatalError(eventArgs.Exception);

        try
        {
            ApplicationConfiguration.Initialize();

            using ISystemMetricsProvider metricsProvider = new LibreHardwareMetricsProvider();
            using var mainForm = new MainForm(metricsProvider, startMinimized);
            Application.Run(mainForm);
            return 0;
        }
        catch (Exception ex)
        {
            ShowFatalError(ex);
            return 1;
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

    public static bool IsRegisterAutostartCommand(string[]? args) =>
        args is not null && args.Any(a => a.Equals("--register-autostart", StringComparison.OrdinalIgnoreCase));

    public static bool IsUnregisterAutostartCommand(string[]? args) =>
        args is not null && args.Any(a => a.Equals("--unregister-autostart", StringComparison.OrdinalIgnoreCase));

    private static void ShowFatalError(Exception exception)
    {
        MessageBox.Show(
            $"No se pudo iniciar PC Monitor:\n\n{exception.Message}",
            "PC Monitor - Error",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
