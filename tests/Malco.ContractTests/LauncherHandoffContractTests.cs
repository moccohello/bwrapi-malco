using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Malco.Updates;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class LauncherHandoffContractTests : IDisposable
    {
        private const int ExitedProcessId = int.MaxValue;
        private static readonly byte[] NewLauncher = Encoding.ASCII.GetBytes("new launcher");
        private readonly string _root = Path.Combine(Path.GetTempPath(), "malco-launcher-handoff-" + Guid.NewGuid().ToString("N"));
        private readonly NextLauncher _next = new NextLauncher(
            new Uri("https://update.example/releases/1.0.12/Malco.Launcher.exe"),
            NewLauncher.Length,
            Convert.ToHexString(SHA256.HashData(NewLauncher)));

        public LauncherHandoffContractTests()
        {
            Directory.CreateDirectory(_root);
            File.WriteAllText(Path.Combine(_root, "Malco.Launcher.exe"), "old launcher");
        }

        public void Dispose() => Directory.Delete(_root, true);

        [Fact]
        public void InstallRootGetsTheDownloadedLauncher()
        {
            Assert.True(LauncherHandoff.TryReplaceLauncher(_root, _next, ExitedProcessId, 0, new Server(HttpStatusCode.OK, NewLauncher)));

            Assert.Equal("new launcher", File.ReadAllText(Path.Combine(_root, "Malco.Launcher.exe")));
            Assert.Single(Directory.GetFiles(_root));
        }

        [Theory]
        [InlineData(HttpStatusCode.NotFound, "new launcher")]
        [InlineData(HttpStatusCode.OK, "new launcheR")]
        [InlineData(HttpStatusCode.OK, "new launcher and more")]
        public void FailedDownloadKeepsTheOldLauncher(HttpStatusCode status, string body)
        {
            Assert.False(LauncherHandoff.TryReplaceLauncher(_root, _next, ExitedProcessId, 0, new Server(status, Encoding.ASCII.GetBytes(body))));

            Assert.Equal("old launcher", File.ReadAllText(Path.Combine(_root, "Malco.Launcher.exe")));
            Assert.Single(Directory.GetFiles(_root));
        }

        [Fact]
        public void LockedLauncherIsLeftInPlace()
        {
            using (new FileStream(Path.Combine(_root, "Malco.Launcher.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.False(LauncherHandoff.TryReplaceLauncher(_root, _next, ExitedProcessId, 0, new Server(HttpStatusCode.OK, NewLauncher)));
            }

            Assert.Equal("old launcher", File.ReadAllText(Path.Combine(_root, "Malco.Launcher.exe")));
            Assert.Single(Directory.GetFiles(_root));
        }

        private sealed class Server : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly byte[] _body;

            public Server(HttpStatusCode status, byte[] body)
            {
                _status = status;
                _body = body;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(new HttpResponseMessage(_status) { Content = new ByteArrayContent(_body) });
        }
    }
}
