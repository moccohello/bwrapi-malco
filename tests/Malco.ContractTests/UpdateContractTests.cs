using Malco.Integration.Telemetry;
using Malco.Updates;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class UpdateContractTests
    {
        [Theory]
        [InlineData(0, "", "None", "")]
        [InlineData(10, "1.0.12\r\n", "Optional", "1.0.12")]
        [InlineData(11, "1.0.13\n", "Required", "1.0.13")]
        public void LauncherCheckExitCodesBecomeAnUpdateStatus(int exitCode, string output, string kind, string version)
        {
            var status = LauncherCheck.Interpret(exitCode, output);

            Assert.Equal(kind, status.Kind.ToString());
            Assert.Equal(version, status.Version);
        }

        [Theory]
        [InlineData(20)]
        [InlineData(1)]
        [InlineData(-1)]
        public void LauncherCheckFailureIsNotAnUpdateStatus(int exitCode)
        {
            Assert.Null(LauncherCheck.Interpret(exitCode, "1.0.12"));
        }

        [Fact]
        public void UnsupportedBuildSizesAreReadFromTheSessionError()
        {
            const string message = "unsupported game build (image size 0x1a2b3c, build time 0x68f0a1b2): this bwrapi reads StarCraft: Remastered 1.23.10.14397";

            Assert.True(MalcoTelemetryIntegration.TryParseBuild(message, out var size, out var timestamp));
            Assert.Equal(0x1a2b3cu, size);
            Assert.Equal(0x68f0a1b2u, timestamp);
            Assert.False(MalcoTelemetryIntegration.TryParseBuild("unsupported game build (image size 0x1a2b3c, build time unreadable)", out _, out _));
            Assert.False(MalcoTelemetryIntegration.TryParseBuild(null, out _, out _));
        }
    }
}
