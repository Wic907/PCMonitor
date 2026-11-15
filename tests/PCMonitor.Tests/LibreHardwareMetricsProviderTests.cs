using PCMonitor.Services;
using Xunit;

namespace PCMonitor.Tests;

public sealed class LibreHardwareMetricsProviderTests
{
    [Theory]
    [InlineData(null, false, false)]
    [InlineData(0.0, false, false)]
    [InlineData(0.0, true, false)]
    public void NormalizeCpuReading_TreatsMissingOrZeroReadingAsUnavailable(
        double? rawTemp,
        bool driverInstalled,
        bool isElevated)
    {
        var (temp, diagnostic) = LibreHardwareMetricsProvider.NormalizeCpuReading(
            rawTemp,
            driverInstalled,
            isElevated);

        Assert.Null(temp);
        Assert.False(string.IsNullOrWhiteSpace(diagnostic));
    }

    [Fact]
    public void NormalizeCpuReading_PreservesPositiveTemperatureAndClearsDiagnostic()
    {
        var (temp, diagnostic) = LibreHardwareMetricsProvider.NormalizeCpuReading(
            53.4,
            isDriverInstalled: true,
            isElevated: true,
            existingDiagnostic: "stale hint");

        Assert.Equal(53.4, temp);
        Assert.Null(diagnostic);
    }

    [Fact]
    public void BuildCpuDiagnostic_DistinguishesMissingDriverFromElevation()
    {
        string missingDriver = LibreHardwareMetricsProvider.BuildCpuDiagnostic(isDriverInstalled: false, isElevated: false);
        string needsAdmin = LibreHardwareMetricsProvider.BuildCpuDiagnostic(isDriverInstalled: true, isElevated: false);

        Assert.Contains("PawnIO", missingDriver);
        Assert.Contains("Administrador", needsAdmin);
    }
}
