using PCMonitor.Services;
using Xunit;

namespace PCMonitor.Tests;

public sealed class WindowsAutostartServiceTests
{
    [Fact]
    public void BuildTaskXml_WithMinimizedFlag_ContainsHighestRunLevelDelayWorkingDirAndMinimizedArg()
    {
        string xml = WindowsAutostartService.BuildTaskXml(
            executablePath: @"C:\Program Files\PCMonitor\PCMonitor.exe",
            userId: @"PC\Alice",
            startMinimizedToTray: true);

        Assert.Contains("<LogonTrigger>", xml, StringComparison.Ordinal);
        Assert.Contains("<Delay>PT3S</Delay>", xml, StringComparison.Ordinal);
        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", xml, StringComparison.Ordinal);
        Assert.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", xml, StringComparison.Ordinal);
        Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", xml, StringComparison.Ordinal);
        Assert.Contains(@"<Command>C:\Program Files\PCMonitor\PCMonitor.exe</Command>", xml, StringComparison.Ordinal);
        Assert.Contains("<Arguments>--minimized</Arguments>", xml, StringComparison.Ordinal);
        Assert.Contains(@"<WorkingDirectory>C:\Program Files\PCMonitor</WorkingDirectory>", xml, StringComparison.Ordinal);
        Assert.Contains(@"<UserId>PC\Alice</UserId>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTaskXml_WithAdministratorsGroupFallback_UsesBuiltinAdministratorsSid()
    {
        string xml = WindowsAutostartService.BuildTaskXml(
            executablePath: @"C:\Program Files\PCMonitor\PCMonitor.exe",
            userId: null,
            startMinimizedToTray: true,
            useAdministratorsGroup: true);

        Assert.Contains("<GroupId>S-1-5-32-544</GroupId>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("S-1-5-32-545", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("<UserId>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void SetEnabled_TrueAndFalse_InvokesSchtasksAndSyncsRunRegistry()
    {
        var recordedCalls = new List<(string FileName, string Args)>();
        var registryStates = new List<bool>();
        bool taskExists = false;

        int FakeRunner(string fileName, string args)
        {
            recordedCalls.Add((fileName, args));
            if (args.StartsWith("/Create ", StringComparison.Ordinal))
            {
                taskExists = true;
                return 0;
            }

            if (args.StartsWith("/Delete ", StringComparison.Ordinal))
            {
                taskExists = false;
                return 0;
            }

            if (args.StartsWith("/Query ", StringComparison.Ordinal))
            {
                return taskExists ? 0 : 1;
            }

            return 1;
        }

        var service = new WindowsAutostartService(
            executablePathResolver: () => @"C:\Program Files\PCMonitor\PCMonitor.exe",
            commandRunner: FakeRunner,
            userIdResolver: () => @"TEST\User",
            registryUpdater: state => registryStates.Add(state));

        Assert.False(service.IsEnabled());

        bool enabledResult = service.SetEnabled(true, startMinimizedToTray: true);
        Assert.True(enabledResult);
        Assert.True(service.IsEnabled());
        Assert.Equal([true], registryStates);
        Assert.Contains(recordedCalls, c => c.FileName == "schtasks.exe" && c.Args.Contains("/Create /TN \"PCMonitorAutostart\" /XML", StringComparison.Ordinal));

        bool disabledResult = service.SetEnabled(false);
        Assert.True(disabledResult);
        Assert.False(service.IsEnabled());
        Assert.Equal([true, false], registryStates);
        Assert.Contains(recordedCalls, c => c.FileName == "schtasks.exe" && c.Args == "/Delete /TN \"PCMonitorAutostart\" /F");
    }

    [Fact]
    public void SetEnabled_WhenUserIdXmlFails_FallsBackToAdministratorsGroupXml()
    {
        int createAttempts = 0;

        int FakeRunner(string fileName, string args)
        {
            if (args.StartsWith("/Create ", StringComparison.Ordinal))
            {
                createAttempts++;
                return createAttempts == 2 ? 0 : 1;
            }

            return 0;
        }

        var service = new WindowsAutostartService(
            executablePathResolver: () => @"C:\Program Files\PCMonitor\PCMonitor.exe",
            commandRunner: FakeRunner,
            userIdResolver: () => @"MSA\User@outlook.com",
            registryUpdater: _ => { });

        Assert.True(service.SetEnabled(true));
        Assert.Equal(2, createAttempts);
    }

    [Theory]
    [InlineData("--minimized", true)]
    [InlineData("--tray", true)]
    [InlineData("--hidden", true)]
    [InlineData("-m", true)]
    [InlineData("--normal", false)]
    public void ShouldStartMinimized_RecognizesTrayStartupFlags(string flag, bool expected)
    {
        Assert.Equal(expected, Program.ShouldStartMinimized([flag]));
    }

    [Fact]
    public void AutostartCliFlags_AreRecognized()
    {
        Assert.True(Program.IsRegisterAutostartCommand(["--register-autostart"]));
        Assert.True(Program.IsUnregisterAutostartCommand(["--unregister-autostart"]));
        Assert.False(Program.IsRegisterAutostartCommand(["--minimized"]));
    }
}
