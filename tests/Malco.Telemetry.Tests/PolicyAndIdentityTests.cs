using System;
using System.IO;
using System.Linq;
using System.Net;
using Xunit;

namespace Malco.Telemetry.Tests
{
    public sealed class PolicyAndIdentityTests : IDisposable
    {
        private readonly TestEnvironment _env = new TestEnvironment();

        public void Dispose() => _env.Dispose();

        [Fact]
        public void InstallRootCreationUsesTheDataDirectoryAndKeepsAnExistingId()
        {
            var id = "aaaaaaaa-1111-4222-8333-444444444444";
            var data = Path.Combine(_env.Root, "install", "data");
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(data, "telemetry-installation-id.txt"), id + Environment.NewLine);

            var client = TelemetryClient.TryCreateForInstallRoot(Path.Combine(_env.Root, "install"), "1.0.12");
            Assert.NotNull(client);
            client.Dispose();

            Assert.Equal(id, File.ReadAllText(Path.Combine(data, "telemetry-installation-id.txt")).Trim());
        }

        [Fact]
        public void InstallRootCreationMakesTheIdFileUnderData()
        {
            var root = Path.Combine(_env.Root, "fresh");
            var client = TelemetryClient.TryCreateForInstallRoot(root, "1.0.12");
            Assert.NotNull(client);
            var path = Path.Combine(root, "data", "telemetry-installation-id.txt");
            Assert.True(Wait.Until(() => File.Exists(path)));
            client.Dispose();
            Assert.True(InstallationIdStore.TryNormalizeUuidV4(File.ReadAllText(path).Trim(), out _));
        }

        [Fact]
        public void TwoClientsOnTheSameDataDirectoryShareOneId()
        {
            var handlerA = FakeHandler.Status(HttpStatusCode.Accepted);
            var handlerB = FakeHandler.Status(HttpStatusCode.Accepted);
            var a = _env.CreateClient(handlerA);
            var b = _env.CreateClient(handlerB);
            a.TrackUpdateResult("1.0.1", "1.0.2", TelemetryUpdateResult.Success, false);
            b.TrackAppStarted("ko_KR", true, TelemetryRunMode.Installed);
            a.Dispose();
            b.Dispose();
            var ids = handlerA.Requests.Concat(handlerB.Requests).Select(r => r.InstallId).Distinct().ToArray();
            Assert.Single(ids);
            Assert.Equal(2, handlerA.AllEvents.Concat(handlerB.AllEvents).Select(e => e.GetProperty("event_id").GetString()).Distinct().Count());
        }

        [Fact]
        public void InvalidIdFileIsReplacedAndMissingTelemetryIsNotFatal()
        {
            File.WriteAllText(_env.IdPath, "garbage");
            var handler = FakeHandler.Status(HttpStatusCode.Accepted);
            var client = _env.CreateClient(handler);
            client.TrackUpdateResult("1.0.1", "1.0.2", TelemetryUpdateResult.Success, false);
            client.Dispose();
            var sent = handler.Requests.Single().InstallId;
            Assert.Equal(sent, File.ReadAllText(_env.IdPath).Trim());
            Assert.Null(TelemetryClient.TryCreateForInstallRoot("", "1.0.12"));
        }
    }
}
