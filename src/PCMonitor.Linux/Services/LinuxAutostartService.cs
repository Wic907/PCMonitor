namespace PCMonitor.Services;

/// <summary>
/// Manages the Linux XDG autostart desktop entry (~/.config/autostart/pcmonitor.desktop)
/// so the user can toggle starting PCMonitor automatically on login in tray-only mode (--minimized).
/// </summary>
public sealed class LinuxAutostartService
{
    public const string DesktopFileName = "pcmonitor.desktop";
    private const string InstalledBinaryPath = "/usr/bin/pcmonitor";

    private readonly string _autostartFilePath;
    private readonly Func<string> _executablePathResolver;

    public LinuxAutostartService(
        string? autostartFilePath = null,
        Func<string>? executablePathResolver = null)
    {
        if (!string.IsNullOrWhiteSpace(autostartFilePath))
        {
            _autostartFilePath = autostartFilePath;
        }
        else
        {
            string configDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(configDir))
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                configDir = Path.Combine(home, ".config");
            }

            _autostartFilePath = Path.Combine(configDir, "autostart", DesktopFileName);
        }

        _executablePathResolver = executablePathResolver ?? ResolveDefaultExecutablePath;
    }

    public string AutostartFilePath => _autostartFilePath;

    public bool IsEnabled()
    {
        try
        {
            if (!File.Exists(_autostartFilePath))
            {
                return false;
            }

            string content = File.ReadAllText(_autostartFilePath);
            return !content.Contains("X-GNOME-Autostart-enabled=false", StringComparison.OrdinalIgnoreCase)
                && !content.Contains("Hidden=true", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void SetEnabled(bool enabled, bool startMinimizedToTray = true)
    {
        try
        {
            if (!enabled)
            {
                if (File.Exists(_autostartFilePath))
                {
                    File.Delete(_autostartFilePath);
                }

                return;
            }

            string? directory = Path.GetDirectoryName(_autostartFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string execPath = _executablePathResolver();
            string desktopContent = BuildDesktopEntry(execPath, startMinimizedToTray);
            File.WriteAllText(_autostartFilePath, desktopContent);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore write errors in restricted environments.
        }
    }

    public static string BuildDesktopEntry(string executablePath, bool startMinimizedToTray = true)
    {
        string quotedExec = executablePath.Contains(' ', StringComparison.Ordinal)
            ? $"\"{executablePath}\""
            : executablePath;
        string args = startMinimizedToTray ? " --minimized" : string.Empty;

        return $"""
            [Desktop Entry]
            Type=Application
            Version=1.0
            Name=PC Monitor
            Comment=Monitor de temperatura CPU, GPU y uso de memoria RAM
            Exec={quotedExec}{args}
            Icon=pcmonitor
            Terminal=false
            Categories=System;Monitor;HardwareSettings;
            StartupNotify=false
            X-GNOME-Autostart-enabled=true
            """.Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
    }

    private static string ResolveDefaultExecutablePath()
    {
        if (File.Exists(InstalledBinaryPath))
        {
            return InstalledBinaryPath;
        }

        return Environment.ProcessPath ?? InstalledBinaryPath;
    }
}
