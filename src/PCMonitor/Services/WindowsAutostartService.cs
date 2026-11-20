using System.Diagnostics;
using System.Security;
using System.Text;

namespace PCMonitor.Services;

/// <summary>
/// Manages autonomous Windows startup via Windows Task Scheduler (schtasks.exe)
/// using HighestAvailable privileges so elevated UAC apps (requireAdministrator)
/// start seamlessly on logon without being blocked by UAC.
/// </summary>
public sealed class WindowsAutostartService
{
    public const string TaskName = "PCMonitorAutostart";
    private const string InstalledBinaryPath = @"C:\Program Files\PCMonitor\PCMonitor.exe";

    private readonly Func<string> _executablePathResolver;
    private readonly Func<string, string, int> _commandRunner;
    private readonly Func<string> _userIdResolver;

    public WindowsAutostartService(
        Func<string>? executablePathResolver = null,
        Func<string, string, int>? commandRunner = null,
        Func<string>? userIdResolver = null)
    {
        _executablePathResolver = executablePathResolver ?? ResolveDefaultExecutablePath;
        _commandRunner = commandRunner ?? RunHiddenProcess;
        _userIdResolver = userIdResolver ?? ResolveDefaultUserId;
    }

    public bool IsEnabled()
    {
        try
        {
            int exitCode = _commandRunner("schtasks.exe", BuildQueryArguments());
            return exitCode == 0;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return false;
        }
    }

    public bool SetEnabled(bool enabled, bool startMinimizedToTray = true)
    {
        try
        {
            if (!enabled)
            {
                int deleteExit = _commandRunner("schtasks.exe", BuildDeleteArguments());
                // Exit code 0 = deleted; also treat "not found" as cleanly disabled.
                return deleteExit == 0 || !IsEnabled();
            }

            string execPath = _executablePathResolver();
            string userId = _userIdResolver();
            string xml = BuildTaskXml(execPath, userId, startMinimizedToTray);

            string tempXmlPath = Path.Combine(
                Path.GetTempPath(),
                $"pcmonitor-task-{Guid.NewGuid():N}.xml");

            try
            {
                File.WriteAllText(tempXmlPath, xml, Encoding.Unicode);
                int createExit = _commandRunner("schtasks.exe", BuildCreateFromXmlArguments(tempXmlPath));
                return createExit == 0;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempXmlPath))
                    {
                        File.Delete(tempXmlPath);
                    }
                }
                catch
                {
                    // Ignore temp file cleanup errors.
                }
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
    }

    public static string BuildQueryArguments() => $"/Query /TN \"{TaskName}\"";

    public static string BuildDeleteArguments() => $"/Delete /TN \"{TaskName}\" /F";

    public static string BuildCreateFromXmlArguments(string xmlFilePath) =>
        $"/Create /TN \"{TaskName}\" /XML \"{xmlFilePath}\" /F";

    public static string BuildTaskXml(
        string executablePath,
        string? userId,
        bool startMinimizedToTray = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        string escapedCommand = SecurityElement.Escape(executablePath) ?? executablePath;
        string escapedArgs = startMinimizedToTray ? "--minimized" : string.Empty;
        string userIdElement = string.IsNullOrWhiteSpace(userId)
            ? string.Empty
            : $"      <UserId>{SecurityElement.Escape(userId)}</UserId>\n";
        string argumentsElement = string.IsNullOrWhiteSpace(escapedArgs)
            ? string.Empty
            : $"      <Arguments>{escapedArgs}</Arguments>\n";

        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Inicia PC Monitor automáticamente al arrancar Windows.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
            {userIdElement}    </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
            {userIdElement}      <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <WakeToRun>false</WakeToRun>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{escapedCommand}</Command>
            {argumentsElement}    </Exec>
              </Actions>
            </Task>
            """;

        return xml.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static string ResolveDefaultExecutablePath()
    {
        if (!string.IsNullOrWhiteSpace(Environment.ProcessPath) && File.Exists(Environment.ProcessPath))
        {
            return Environment.ProcessPath;
        }

        return InstalledBinaryPath;
    }

    private static string ResolveDefaultUserId()
    {
        string userName = Environment.UserName;
        string domainName = Environment.UserDomainName;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return string.Empty;
        }

        return string.IsNullOrWhiteSpace(domainName)
            ? userName
            : $"{domainName}\\{userName}";
    }

    private static int RunHiddenProcess(string fileName, string arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        if (!process.Start())
        {
            return -1;
        }

        process.WaitForExit(5000);
        return process.HasExited ? process.ExitCode : -1;
    }
}
