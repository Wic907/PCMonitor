using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace PCMonitor.Services;

/// <summary>
/// Manages autonomous Windows startup via Windows Task Scheduler (schtasks.exe)
/// with HighestAvailable privileges plus a synchronized HKCU\...\Run trigger
/// so elevated UAC apps (requireAdministrator) start reliably on Windows logon
/// without UAC prompts, battery blocks, or Fast Startup timing issues.
/// </summary>
public sealed class WindowsAutostartService
{
    public const string TaskName = "PCMonitorAutostart";
    public const string RunRegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string RunRegistryValueName = "PCMonitor";
    public const string AdministratorsGroupSid = "S-1-5-32-544";
    private const string InstalledBinaryPath = @"C:\Program Files\PCMonitor\PCMonitor.exe";

    private readonly Func<string> _executablePathResolver;
    private readonly Func<string, string, int> _commandRunner;
    private readonly Func<string> _userIdResolver;
    private readonly Action<bool>? _registryUpdater;

    public WindowsAutostartService(
        Func<string>? executablePathResolver = null,
        Func<string, string, int>? commandRunner = null,
        Func<string>? userIdResolver = null,
        Action<bool>? registryUpdater = null)
    {
        _executablePathResolver = executablePathResolver ?? ResolveDefaultExecutablePath;
        _commandRunner = commandRunner ?? RunHiddenProcess;
        _userIdResolver = userIdResolver ?? ResolveDefaultUserId;
        _registryUpdater = registryUpdater ?? UpdateCurrentUserRunRegistry;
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
                _registryUpdater?.Invoke(false);
                int deleteExit = _commandRunner("schtasks.exe", BuildDeleteArguments());
                return deleteExit == 0 || !IsEnabled();
            }

            string execPath = _executablePathResolver();
            string userId = _userIdResolver();

            bool created = TryCreateTaskFromXml(
                BuildTaskXml(execPath, userId, startMinimizedToTray, useAdministratorsGroup: false));

            if (!created)
            {
                // Fallback 1: use BUILTIN\Administrators group SID (S-1-5-32-544) in case of MSA/Domain UserId mismatch.
                created = TryCreateTaskFromXml(
                    BuildTaskXml(execPath, userId: null, startMinimizedToTray, useAdministratorsGroup: true));
            }

            if (!created)
            {
                // Fallback 2: direct schtasks CLI switches.
                int cliExit = _commandRunner("schtasks.exe", BuildDirectCreateArguments(execPath, startMinimizedToTray));
                created = cliExit == 0;
            }

            if (created)
            {
                _registryUpdater?.Invoke(true);
            }

            return created;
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

    public static string BuildDirectCreateArguments(string executablePath, bool startMinimizedToTray = true)
    {
        string args = startMinimizedToTray ? " --minimized" : string.Empty;
        return $"/Create /TN \"{TaskName}\" /TR \"\\\"{executablePath}\\\"{args}\" /SC ONLOGON /RL HIGHEST /F";
    }

    public static string BuildRunRegistryCommand() =>
        $"schtasks.exe /Run /TN \"{TaskName}\"";

    public static string BuildTaskXml(
        string executablePath,
        string? userId,
        bool startMinimizedToTray = true,
        bool useAdministratorsGroup = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        string escapedCommand = SecurityElement.Escape(executablePath) ?? executablePath;
        string? workingDir = Path.GetDirectoryName(executablePath);
        string escapedWorkingDir = string.IsNullOrWhiteSpace(workingDir)
            ? string.Empty
            : $"      <WorkingDirectory>{SecurityElement.Escape(workingDir)}</WorkingDirectory>\n";

        string escapedArgs = startMinimizedToTray ? "--minimized" : string.Empty;
        string argumentsElement = string.IsNullOrWhiteSpace(escapedArgs)
            ? string.Empty
            : $"      <Arguments>{escapedArgs}</Arguments>\n";

        string principalIdentityElement;
        if (useAdministratorsGroup || string.IsNullOrWhiteSpace(userId))
        {
            principalIdentityElement = $"      <GroupId>{AdministratorsGroupSid}</GroupId>\n";
        }
        else
        {
            principalIdentityElement =
                $"      <UserId>{SecurityElement.Escape(userId)}</UserId>\n" +
                "      <LogonType>InteractiveToken</LogonType>\n";
        }

        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Inicia PC Monitor automaticamente al arrancar Windows.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <Delay>PT3S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
            {principalIdentityElement}      <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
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
            {argumentsElement}{escapedWorkingDir}    </Exec>
              </Actions>
            </Task>
            """;

        return xml.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private bool TryCreateTaskFromXml(string xml)
    {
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

    private static void UpdateCurrentUserRunRegistry(bool enabled)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunRegistryKeyPath, writable: true);
            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                key.SetValue(RunRegistryValueName, BuildRunRegistryCommand(), RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(RunRegistryValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry access failures; Task Scheduler LogonTrigger remains active.
        }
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
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            if (!string.IsNullOrWhiteSpace(identity.Name))
            {
                return identity.Name;
            }
        }
        catch
        {
            // Fallback to environment variables below.
        }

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

        process.WaitForExit(8000);
        return process.HasExited ? process.ExitCode : -1;
    }
}
