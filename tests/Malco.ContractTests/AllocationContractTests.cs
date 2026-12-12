using System;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Link;
using Malco.Scene;
using Xunit;

namespace Malco.ContractTests
{
    /// <summary>
    /// The read-to-model path refills what it keeps instead of building it again, so a frame in
    /// which nothing new appears allocates close to nothing. The caps are generous: they catch a
    /// per-unit or per-row allocation, not a few bytes.
    /// </summary>
    public sealed class AllocationContractTests
    {
        private const int WarmupFrames = 300;
        private const int MeasuredFrames = 200;
        private const int SteadyCapBytes = 4 * 1024;
        private const int ChangingCapBytes = 32 * 1024;

        [Theory]
        [InlineData(200)]
        [InlineData(400)]
        public void FramesWithoutNewUnitsAllocateAlmostNothing(int units)
        {
            Assert.InRange(AllocatedPerFrame(units, newUnitsPerFrame: 0), 0, SteadyCapBytes);
        }

        [Fact]
        public void FramesWithNewUnitsAllocateOnlyForTheNewUnits()
        {
            Assert.InRange(AllocatedPerFrame(400, newUnitsPerFrame: 5), 0, ChangingCapBytes);
        }

        private static long AllocatedPerFrame(int units, int newUnitsPerFrame)
        {
            using var fixture = new NativeFrameFixture(units);
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var widget in layout.Widgets.Values) widget.Enabled = true;
            layout.ShowSpellTimers = true;
            layout.ShowBurrowedUnits = true;
            layout.ShowTransportCargo = true;
            layout.ShowLarvaCountdown = true;
            var settings = new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));
            var sources = new SceneBuilder(new Resources()).Sources(settings);
            var reader = new MatchReader();
            var input = new SceneInput { Settings = settings };

            for (var step = 0; step < WarmupFrames; step++)
            {
                Advance(fixture, step, newUnitsPerFrame);
                Assert.True(reader.Read(in fixture.Frame, sources, input));
            }

            long bytes = 0;
            for (var step = WarmupFrames; step < WarmupFrames + MeasuredFrames; step++)
            {
                Advance(fixture, step, newUnitsPerFrame);
                var before = GC.GetAllocatedBytesForCurrentThread();
                reader.Read(in fixture.Frame, sources, input);
                bytes += GC.GetAllocatedBytesForCurrentThread() - before;
            }

            return bytes / MeasuredFrames;
        }

        private static void Advance(NativeFrameFixture fixture, int step, int newUnitsPerFrame)
        {
            fixture.Tick(step);
            if (newUnitsPerFrame > 0) fixture.Churn(step, newUnitsPerFrame);
        }

        private sealed class Resources : ISceneResources
        {
            public uint Font(double pixelSize, int weight) => 1;

            public uint CommandIcon(int frame, IconArt art) => frame < 0 ? 0u : (uint)(frame * 2 + (int)art) + 1;

            public int TextWidth(ReadOnlySpan<byte> utf8, uint font, double pixelSize) => (int)Math.Round(utf8.Length * pixelSize * 0.55);
        }
    }
}
