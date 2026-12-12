using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Localization;
using Malco.Models;
using Malco.Scene;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class SceneContractTests
    {
        [Fact]
        public void ShapesKeepTheirKeysWhenValuesAndPositionsChange()
        {
            var builder = new SceneBuilder(new FakeResources());
            var settings = Settings();

            builder.Build(Input(settings, Snapshot(workers: 10, idle: 2, Gas(1, 100, 100), Gas(2, 400, 300))));
            var before = Keys(builder.Shapes);
            builder.Build(Input(settings, Snapshot(workers: 14, idle: 3, Gas(1, 120, 90), Gas(2, 400, 300))));
            var after = Keys(builder.Shapes);

            Assert.NotEmpty(before);
            Assert.DoesNotContain(0u, before);
            Assert.Equal(before.Count, before.Distinct().Count());
            Assert.Equal(before.OrderBy(key => key), after.OrderBy(key => key));

            builder.Build(Input(settings, Snapshot(workers: 14, idle: 3, Gas(1, 120, 90), Gas(2, 400, 300), Gas(3, 700, 500))));
            Assert.Superset(new HashSet<uint>(after), new HashSet<uint>(Keys(builder.Shapes)));
        }

        [Fact]
        public void AnUnchangedFrameIsNotSentAgain()
        {
            var builder = new SceneBuilder(new FakeResources());
            var settings = Settings();
            var snapshot = Snapshot(workers: 10, idle: 2, Gas(1, 100, 100));

            Assert.True(builder.Build(Input(settings, snapshot)));
            builder.MarkSent();
            Assert.False(builder.Build(Input(settings, snapshot)));
            Assert.True(builder.Build(Input(settings, Snapshot(workers: 11, idle: 2, Gas(1, 100, 100)))));
        }

        [Fact]
        public void TextWithoutAFontLeavesTheFontColumnsEmpty()
        {
            var builder = new SceneBuilder(new FontlessResources());
            builder.Build(Input(Settings(), Snapshot(workers: 10, idle: 2, Gas(1, 100, 100))));

            var texts = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).Where(shape => shape.Kind == BwrShapeKind.Text).ToList();
            Assert.NotEmpty(texts);
            Assert.All(texts, text =>
            {
                Assert.Equal(0u, text.Font);
                Assert.Equal((0, 0u, 0, 0, 0, 0u), (text.Outline, text.OutlineColor, text.ShadowX, text.ShadowY, text.ShadowBlur, text.ShadowColor));
                Assert.Equal((BwrTextAlign.Left, BwrTextVAlign.Top, 0, (ushort)0), (text.Align, text.Valign, text.WrapWidth, text.MaxLines));
            });
        }

        [Fact]
        public void FeaturesTurnedOffDrawNothingAndSubscribeNothing()
        {
            var builder = new SceneBuilder(new FakeResources());
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var widget in layout.Widgets.Values) widget.Enabled = false;
            layout.ShowTransportCargo = false;
            layout.ShowLarvaCountdown = false;
            layout.ShowSpellTimers = false;
            layout.ShowMorphTargetIcons = false;
            layout.ShowBurrowedUnits = false;
            layout.ShowUnexploredTerrain = false;
            layout.AbilityDisplayModes.Clear();
            var off = new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));

            Assert.Equal(BwrSource.None, builder.Sources(off));
            builder.Build(Input(off, Snapshot(workers: 10, idle: 2, Gas(1, 100, 100))));
            Assert.Equal(0, builder.Shapes.Count);

            var hidden = new SceneSettings(false, HudLayoutSnapshot.FromLayout(HudLayoutConfig.CreateDefault()));
            Assert.Equal(BwrSource.None, builder.Sources(hidden));
            builder.Build(Input(hidden, Snapshot(workers: 10, idle: 2, Gas(1, 100, 100))));
            Assert.Equal(0, builder.Shapes.Count);
        }

        [Fact]
        public void OnlyEnabledFeaturesAddTheirTables()
        {
            var builder = new SceneBuilder(new FakeResources());
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var widget in layout.Widgets.Values) widget.Enabled = false;
            layout.Widgets[HudWidgetRegistry.Workers].Enabled = true;
            layout.ShowTransportCargo = false;
            layout.ShowLarvaCountdown = false;
            layout.ShowSpellTimers = false;
            layout.ShowMorphTargetIcons = false;
            layout.ShowBurrowedUnits = false;
            layout.ShowUnexploredTerrain = false;
            layout.AbilityDisplayModes.Clear();

            var sources = builder.Sources(new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout)));

            Assert.NotEqual(BwrSource.None, sources & BwrSource.Units);
            Assert.Equal(BwrSource.None, sources & (BwrSource.UnitCounts | BwrSource.Orders | BwrSource.Bullets | BwrSource.Upgrades | BwrSource.Techs));
        }

        [Fact]
        public void WidgetLayoutScalesWithTheGameScreen()
        {
            var layout = HudLayoutConfig.CreateDefault();
            var workers = HudLayoutSnapshot.FromLayout(layout).Widgets[HudWidgetRegistry.Workers];

            var small = WidgetPlacement.Place(workers, HudWidgetRegistry.Workers, 1280, 720, 574);
            var large = WidgetPlacement.Place(workers, HudWidgetRegistry.Workers, 2560, 1440, 1148);

            Assert.Equal(BwrDrawLayer.World, small.Layer);
            Assert.InRange(large.X, small.X * 2 - 1, small.X * 2 + 1);
            Assert.InRange(large.Y, small.Y * 2 - 1, small.Y * 2 + 1);
            Assert.InRange(large.Width, small.Width * 2 - 1, small.Width * 2 + 1);
            Assert.InRange(large.Height, small.Height * 2 - 1, small.Height * 2 + 1);
        }

        [Theory]
        [InlineData(640, 480)]
        [InlineData(960, 720)]
        [InlineData(1024, 768)]
        [InlineData(1280, 960)]
        [InlineData(1280, 720)]
        [InlineData(1920, 1080)]
        public void DefaultLayoutAtDefaultSizesNeitherOverlapsNorLeavesTheScreen(int width, int height)
        {
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var key in LayoutEditor.Keys) layout.Widgets[key].Enabled = true;

            var rects = LayoutEditor.Keys.Select(key => Placed(layout, key, width, height)).ToArray();

            for (var index = 0; index < rects.Length; index++)
            {
                var rect = rects[index];
                Assert.True(rect.X >= 0 && rect.Y >= 0 && rect.Right <= width && rect.Bottom <= height, LayoutEditor.Keys[index] + " leaves the screen");
                for (var other = index + 1; other < rects.Length; other++)
                {
                    Assert.False(rect.Overlaps(rects[other].X, rects[other].Y, rects[other].Width, rects[other].Height),
                        LayoutEditor.Keys[index] + " overlaps " + LayoutEditor.Keys[other]);
                }
            }
        }

        [Fact]
        public void APanelShowsWhereItIsStoredWhateverOverlapsIt()
        {
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var key in LayoutEditor.Keys) layout.Widgets[key].Enabled = true;
            var alone = Placed(layout, HudWidgetRegistry.Buildings, 1280, 720);

            layout.SetIconSize(HudWidgetRegistry.Units, MalcoPreferenceValues.IconLarge);
            layout.Widgets[HudWidgetRegistry.Units].Width *= 1.5;
            layout.Widgets[HudWidgetRegistry.Units].UpdateRelativeSize(WidgetLayout.CanvasWidth, WidgetLayout.CanvasHeight);
            var units = Placed(layout, HudWidgetRegistry.Units, 1280, 720);
            var buildings = Placed(layout, HudWidgetRegistry.Buildings, 1280, 720);

            Assert.True(units.Overlaps(buildings.X, buildings.Y, buildings.Width, buildings.Height));
            Assert.Equal((alone.X, alone.Y), (buildings.X, buildings.Y));
        }

        private static WidgetRect Placed(HudLayoutConfig layout, string key, int width, int height)
        {
            var input = new SceneInput
            {
                Settings = new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout)),
                Snapshot = Snapshot(workers: 4, idle: 0),
                RenderWidth = width,
                RenderHeight = height,
                ConsoleTop = height * 0.8,
            };
            Assert.True(WidgetPlacement.TryPlace(input, key, out var rect));
            return rect;
        }

        [Fact]
        public void WidgetOverTheConsoleUsesTheConsoleLayerAndHidesUnderAMenu()
        {
            var layout = HudLayoutConfig.CreateDefault();
            var widget = layout.Widgets[HudWidgetRegistry.Workers];
            widget.YRatio = 0.95;
            widget.XRatio = 0.99;
            var settings = new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));
            var input = Input(settings, Snapshot(workers: 1, idle: 0));

            Assert.True(WidgetPlacement.TryPlace(input, HudWidgetRegistry.Workers, out var rect));
            Assert.Equal(BwrDrawLayer.Console, rect.Layer);
            Assert.True(rect.Right <= input.RenderWidth - 8 && rect.Bottom <= input.RenderHeight - 8);

            input.MenuOpen = true;
            Assert.False(WidgetPlacement.TryPlace(input, HudWidgetRegistry.Workers, out _));
        }

        [Fact]
        public void IconsOfTheRaceAreAskedForAtOnceAndAWaitingIconLeavesItsTileEmpty()
        {
            var resources = new WaitingResources();
            var builder = new SceneBuilder(resources);
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var widget in layout.Widgets.Values) widget.Enabled = false;
            layout.Widgets[HudWidgetRegistry.Units].Enabled = true;
            var settings = new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));
            var marines = new GameSnapshot(
                true, Race.Terran, 0, 0, 0,
                new[] { new UnitCount { UnitId = 0, Count = 3 } },
                Array.Empty<UnitCount>(), Array.Empty<GasWorkerGroup>(), Array.Empty<MineralWorkerGroup>(),
                Array.Empty<UpgradeState>(), Array.Empty<UpgradeState>(), Array.Empty<UnitSpatialState>());

            builder.Build(Input(settings, marines));

            Assert.Contains(106, resources.Asked);
            Assert.Contains(12, resources.Asked);
            Assert.DoesNotContain(41, resources.Asked);
            var texts = Enumerable.Range(0, builder.Shapes.Count).Count(index => builder.Shapes[index].Kind == BwrShapeKind.Text);
            Assert.Equal(1, texts);
        }

        [Fact]
        public void EggAndTransportIconsSitOnTheirArtsDarkShapeSoTheyReadOnAnyColor()
        {
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var widget in layout.Widgets.Values) widget.Enabled = false;
            layout.ShowTransportCargo = true;
            layout.ShowMorphTargetIcons = true;
            var egg = new UnitSpatialState { Handle = 1, Entity = 1, UnitId = 36, HitPointsRaw = 200, MorphTargetUnitId = 43 };
            var dropship = new UnitSpatialState { Handle = 2, Entity = 2, UnitId = 11, HitPointsRaw = 200 };
            dropship.Cargo.Add(new CargoUnitCount { UnitId = 0, Count = 4 });
            var snapshot = new GameSnapshot(
                true, Race.Zerg, 0, 0, 0,
                Array.Empty<UnitCount>(), Array.Empty<UnitCount>(), Array.Empty<GasWorkerGroup>(), Array.Empty<MineralWorkerGroup>(),
                Array.Empty<UpgradeState>(), Array.Empty<UpgradeState>(), new[] { egg, dropship });
            var builder = new SceneBuilder(new FakeResources());

            builder.Build(Input(new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout)), snapshot));

            var resources = new FakeResources();
            foreach (var (unit, icon) in new[] { (1ul, 43), (2ul, 0) })
            {
                var sprites = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index])
                    .Where(shape => shape.Kind == BwrShapeKind.Sprite && shape.TargetId == unit).ToList();
                var bright = sprites.FindIndex(shape => shape.Image == resources.CommandIcon(icon, IconArt.Silhouette));
                var backing = sprites.FindIndex(shape => shape.Image == resources.CommandIcon(icon, IconArt.Shaded) &&
                    shape.X1 == sprites[bright].X1 && shape.Y1 == sprites[bright].Y1);
                Assert.InRange(backing, 0, bright - 1);
                Assert.True((sprites[backing].Color & 0xFFu) < 64u && sprites[backing].Color >> 24 > 192u, "the backing is dark and nearly opaque");
            }
        }

        private static SceneSettings Settings()
        {
            var layout = HudLayoutConfig.CreateDefault();
            layout.Widgets[HudWidgetRegistry.Workers].Enabled = true;
            layout.Widgets[HudWidgetRegistry.GasWorkers].Enabled = true;
            return new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));
        }

        private static SceneInput Input(SceneSettings settings, GameSnapshot snapshot) => new SceneInput
        {
            Settings = settings,
            Snapshot = snapshot,
            RenderWidth = 1280,
            RenderHeight = 720,
            ConsoleTop = 574,
        };

        private static GameSnapshot Snapshot(int workers, int idle, params GasWorkerGroup[] gas) =>
            new GameSnapshot(
                true,
                Race.Terran,
                0,
                workers,
                idle,
                Array.Empty<UnitCount>(),
                Array.Empty<UnitCount>(),
                gas,
                Array.Empty<MineralWorkerGroup>(),
                Array.Empty<UpgradeState>(),
                Array.Empty<UpgradeState>(),
                Array.Empty<UnitSpatialState>());

        private static GasWorkerGroup Gas(ulong id, int x, int y) => new GasWorkerGroup
        {
            GasId = id,
            UnitId = 110,
            MapX = x,
            MapY = y,
            WorkerCount = 3,
        };

        private static List<uint> Keys(ShapeList shapes)
        {
            var keys = new List<uint>(shapes.Count);
            for (var index = 0; index < shapes.Count; index++) keys.Add(shapes[index].Key);
            return keys;
        }

        private sealed class FakeResources : ISceneResources
        {
            public uint Font(double pixelSize, int weight) => 1;

            public uint CommandIcon(int frame, IconArt art) => frame < 0 ? 0u : (uint)(frame * 2 + (int)art) + 1;

            public int TextWidth(ReadOnlySpan<byte> utf8, uint font, double pixelSize) => (int)Math.Round(utf8.Length * pixelSize * 0.55);
        }

        private sealed class FontlessResources : ISceneResources
        {
            public uint Font(double pixelSize, int weight) => 0;

            public uint CommandIcon(int frame, IconArt art) => frame < 0 ? 0u : (uint)(frame * 2 + (int)art) + 1;

            public int TextWidth(ReadOnlySpan<byte> utf8, uint font, double pixelSize) => 0;
        }

        private sealed class WaitingResources : ISceneResources
        {
            public HashSet<int> Asked { get; } = new HashSet<int>();

            public uint Font(double pixelSize, int weight) => 1;

            public uint CommandIcon(int frame, IconArt art)
            {
                Asked.Add(frame);
                return 0;
            }

            public int TextWidth(ReadOnlySpan<byte> utf8, uint font, double pixelSize) => (int)Math.Round(utf8.Length * pixelSize * 0.55);
        }
    }
}
