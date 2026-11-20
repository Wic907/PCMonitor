using PCMonitor.Services;
using Xunit;

namespace PCMonitor.Tests;

public sealed class WindowsAutostartServiceTests
{
    [Fact]
    public void BuildTaskXml_WithMinimizedFlag_ContainsHighestRunLevelBatterySettingsAndMinimizedArg()
    {
        string xml = WindowsAutostartService.BuildTaskXml(
            executablePath: @"C:\Program Files\PCMonitor\PCMonitor.exe",
            userId: @"PC\Alice",
            startMinimizedToTray: true);

        Assert.Contains("<LogonTrigger>", xml, StringComparison.Ordinal);
        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", xml, StringComparison.Ordinal);
        Assert.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", xml, StringComparison.Ordinal);
        Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", xml, StringComparison.Ordinal);
        Assert.Contains(@"<Command>C:\Program Files\PCMonitor\PCMonitor.exe</Command>", xml, StringComparison.Ordinal);
        Assert.Contains("<Arguments>--minimized</Arguments>", xml, StringComparison.Ordinal);
        Assert.Contains(@"<UserId>PC\Alice</UserId>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTaskXml_WithoutMinimizedFlag_OmitsArgumentsElement()
    {
        string xml = WindowsAutostartService.BuildTaskXml(
            executablePath: @"C:\Tools\PCMonitor.exe",
            userId: null,
            startMinimizedToTray: false);

        Assert.DoesNotContain("<Arguments>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("<UserId>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void SetEnabled_TrueAndFalse_InvokesSchtasksCreateAndDelete()
    {
        var recordedCalls = new List<(string FileName, string Args)>();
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
            userIdResolver: () => @"TEST\User");

        Assert.False(service.IsEnabled());

        bool enabledResult = service.SetEnabled(true, startMinimizedToTray: true);
        Assert.True(enabledResult);
        Assert.True(service.IsEnabled());
        Assert.Contains(recordedCalls, c => c.FileName == "schtasks.exe" && c.Args.Contains("/Create /TN \"PCMonitorAutostart\" /XML", StringComparison.Ordinal));

        bool disabledResult = service.SetEnabled(false);
        Assert.True(disabledResult);
        Assert.False(service.IsEnabled());
        Assert.Contains(recordedCalls, c => c.FileName == "schtasks.exe" && c.Args == "/Delete /TN \"PCMonitorAutostart\" /F");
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
}
