using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Link;
using Malco.Models;
using Malco.Scene;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class AttackAwarenessContractTests
    {
        private const uint Match = 7;

        [Fact]
        public void TargetedUnitTurnsRedOverAFewFramesAndFadesBackAfterwards()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Enable(HudWidgetRegistry.TargetHighlight));
            input.Targeted.Add(5);

            Assert.Empty(Step(builder, input));
            Assert.True(builder.TintsMoving);

            var levels = new List<int>();
            for (input.NowMs = 16; input.NowMs < SceneTokens.TargetFadeInMs; input.NowMs += 16)
            {
                var tints = Step(builder, input);
                if (tints.Count == 0) continue;
                Assert.Equal(5ul, tints.Single().Unit);
                levels.Add(tints.Single().Level);
            }

            Assert.True(levels.Distinct().Count() >= SceneTokens.TintLevels / 2);
            Assert.All(levels.Zip(levels.Skip(1)), step => Assert.InRange(step.Second - step.First, 0, 2));
            Assert.True(levels[^1] < SceneTokens.TintLevels);

            input.NowMs = SceneTokens.TargetFadeInMs;
            Assert.Equal(SceneTokens.TintLevels, Step(builder, input).Single().Level);
            Assert.False(builder.TintsMoving);

            input.Targeted.Clear();
            input.NowMs += SceneTokens.TargetFadeOutMs / 2;
            var fading = Step(builder, input).Single().Level;
            Assert.True(fading < SceneTokens.TintLevels);

            input.NowMs += SceneTokens.TargetFadeOutMs / 2;
            Assert.Empty(Step(builder, input));
        }

        [Fact]
        public void TargetedAgainWhileFadingRisesFromWhereItWas()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Enable(HudWidgetRegistry.TargetHighlight));
            input.Targeted.Add(5);
            Step(builder, input);
            input.NowMs = SceneTokens.TargetFadeInMs;
            Step(builder, input);

            input.Targeted.Clear();
            input.NowMs += SceneTokens.TargetFadeOutMs / 3;
            var fading = Step(builder, input).Single().Level;

            input.Targeted.Add(5);
            input.NowMs += 1;
            Assert.True(Step(builder, input).Single().Level >= fading);
        }

        [Fact]
        public void TargetHighlightDrawsNoShapes()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Enable(HudWidgetRegistry.TargetHighlight));
            input.Targeted.Add(1);

            builder.Build(input);

            Assert.Equal(0, builder.Shapes.Count);
        }

        [Fact]
        public void TargetedSelectedUnitsGetARedBarOnTheirSlotThatFadesWithTheTarget()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Targets(MalcoPreferenceValues.AbilityPlaceSelection));
            input.SelectedUnits = new ulong[] { 10, 11, 12 };
            input.Targeted.AddRange(new ulong[] { 11, 40 });
            builder.Build(input);
            Assert.Empty(Bars(builder));

            input.NowMs = SceneTokens.TargetFadeInMs / 2;
            builder.Build(input);
            var rising = Bars(builder);
            Assert.Empty(builder.Tints(input));

            input.NowMs = SceneTokens.TargetFadeInMs;
            builder.Build(input);
            var full = Bars(builder);
            Assert.All(full, shape => Assert.Equal((ulong)SceneTokens.SelectionFirstControl + 1, shape.TargetId));
            Assert.All(full, shape => Assert.Equal("StatData", Name(builder.Shapes, shape)));
            var bar = full.OrderByDescending(shape => shape.Color >> 24).First();
            Assert.Equal((0f, 0f, 1f, 0f), (bar.TargetX, bar.TargetY, bar.SpanX, bar.SpanY));
            Assert.True(bar.X1 > 0 && bar.X2 < 0 && bar.Y1 > 0 && bar.Y2 > bar.Y1, "the bar lies inside the slot's top edge");
            Assert.True(bar.Radius > 0);
            Assert.True(Alpha(rising) < Alpha(full));

            input.Targeted.Clear();
            input.NowMs += SceneTokens.TargetFadeOutMs / 2;
            builder.Build(input);
            Assert.InRange(Alpha(Bars(builder)), 1u, Alpha(full) - 1u);

            input.NowMs += SceneTokens.TargetFadeOutMs / 2;
            builder.Build(input);
            Assert.Empty(Bars(builder));

            input.Targeted.AddRange(new ulong[] { 11, 40 });
            input.Settings = Targets(MalcoPreferenceValues.AbilityPlaceUnit);
            builder.Build(input);
            input.NowMs += SceneTokens.TargetFadeInMs;
            builder.Build(input);
            Assert.Empty(Bars(builder));
            Assert.Equal(new ulong[] { 11, 40 }, builder.Tints(input).Select(tint => tint.Unit).OrderBy(unit => unit));
        }

        [Fact]
        public void SelectionBarGrowsWithTheHudScale()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Targets(MalcoPreferenceValues.AbilityPlaceSelection));
            input.SelectedUnits = new ulong[] { 10, 11 };
            input.Targeted.Add(10);
            builder.Build(input);
            input.NowMs = SceneTokens.TargetFadeInMs;
            builder.Build(input);
            var small = Bars(builder).Max(shape => shape.Y2 - shape.Y1);

            input.RenderWidth = 2560;
            input.RenderHeight = 1440;
            builder.Build(input);
            Assert.True(Bars(builder).Max(shape => shape.Y2 - shape.Y1) > small);
        }

        private static List<SceneTint> Step(SceneBuilder builder, SceneInput input)
        {
            builder.Build(input);
            return builder.Tints(input);
        }

        private static List<BwrShape> Bars(SceneBuilder builder) =>
            Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).Where(shape => shape.Target == BwrShapeTarget.Control).ToList();

        private static uint Alpha(List<BwrShape> bars) => bars.Max(shape => shape.Color >> 24);

        [Fact]
        public void LeavingTheMatchDropsTints()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Enable(HudWidgetRegistry.TargetHighlight));
            input.Targeted.Add(5);
            Step(builder, input);
            input.NowMs = SceneTokens.TargetFadeInMs / 2;
            Assert.NotEmpty(Step(builder, input));

            builder.Clear();
            input.Targeted.Clear();

            Assert.Empty(builder.Tints(input));
            builder.Build(input);
            Assert.Equal(0, builder.Shapes.Count);
        }

        [Fact]
        public void AbilityModeBackToTheDefaultLeavesNoEntry()
        {
            var layout = HudLayoutConfig.CreateDefault();
            Assert.True(layout.SetAbilityDisplayMode("unit:34", MalcoPreferenceValues.AbilityEnergy));
            Assert.True(layout.SetAbilityDisplayMode("unit:34", MalcoPreferenceValues.AbilityHidden));
            Assert.False(layout.AbilityDisplayModes.ContainsKey("unit:34"));
            Assert.False(layout.SetAbilityDisplayMode("unit:34", MalcoPreferenceValues.AbilityHidden));
        }

        [Fact]
        public void OnlyVisibleEnemiesAttackingOwnUnitsAreMarked()
        {
            var units = new[]
            {
                Unit(1, 0, owner: 0, order: 0, visible: true),
                Unit(2, 1, owner: 0, order: 10, visible: true),
                Unit(3, 1, owner: 1, order: 10, visible: true),
                Unit(4, 1, owner: 1, order: 10, visible: false),
                Unit(5, 2, owner: 1, order: 6, visible: true),
                Unit(6, 1, owner: 1, order: 10, visible: true)
            };
            units[5].Hallucination = true;
            var result = new List<ulong>();

            TargetedUnits.Collect(units, 0, new HashSet<ulong>(), result);

            Assert.Equal(new ulong[] { 1 }, result);

            units[4].OrderTarget = 1;
            units[4].Order = 10;
            TargetedUnits.Collect(units, 0, new HashSet<ulong>(), result);
            Assert.Equal(new ulong[] { 1 }, result);
        }

        [Fact]
        public void SelectionShowsEveryCastersEnergyAndReadinessOnlyForSeveralSelectedUnits()
        {
            var builder = new SceneBuilder(new Resources());
            var settings = Abilities(MalcoPreferenceValues.AbilityPlaceSelection, ("unit:1", MalcoPreferenceValues.AbilityEnergy), ("unit:9", "tech:6,energy"));
            var ghost = Vessel(10, energy: 100);
            ghost.UnitId = 1;
            var input = Input(settings, ghost, Vessel(11, energy: 100));
            input.SelectedUnits = new ulong[] { 10, 11, 12 };

            builder.Build(input);

            var shapes = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).ToList();
            Assert.All(shapes, shape => Assert.Equal(BwrShapeTarget.Control, shape.Target));
            Assert.All(shapes, shape => Assert.Equal("StatData", Name(builder.Shapes, shape)));
            var energy = Assert.Single(shapes, shape => shape.TargetId == (ulong)SceneTokens.SelectionFirstControl);
            Assert.Equal(BwrShapeKind.Text, energy.Kind);
            Assert.Equal("100/200", Text(builder.Shapes, energy));
            var vessel = shapes.Where(shape => shape.TargetId == (ulong)SceneTokens.SelectionFirstControl + 1).ToList();
            Assert.Equal("100/200", Text(builder.Shapes, Assert.Single(vessel, shape => shape.Kind == BwrShapeKind.Text)));
            Assert.Equal(2, vessel.Count(shape => shape.Kind != BwrShapeKind.Text));
            Assert.DoesNotContain(shapes, shape => shape.TargetId == (ulong)SceneTokens.SelectionFirstControl + 2);

            input.SelectedUnits = new ulong[] { 10 };
            builder.Build(input);
            Assert.Equal(0, builder.Shapes.Count);
        }

        [Fact]
        public void SelectionFollowsTheUnitsOwnAbilityMode()
        {
            var builder = new SceneBuilder(new Resources());
            var medic = Vessel(10, energy: 200);
            medic.UnitId = 34;
            var marine = Vessel(11, energy: 0);
            marine.UnitId = 0;
            var input = Input(Abilities(MalcoPreferenceValues.AbilityPlaceSelection, ("unit:34", MalcoPreferenceValues.AbilityEnergy)), medic, marine);
            input.SelectedUnits = new ulong[] { 10, 11 };
            builder.Build(input);
            var text = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).Where(shape => shape.Kind == BwrShapeKind.Text).ToList();
            Assert.Equal("200/200", Text(builder.Shapes, Assert.Single(text)));

            input.Settings = Abilities(MalcoPreferenceValues.AbilityPlaceSelection);
            builder.Build(input);
            Assert.Equal(0, builder.Shapes.Count);
        }

        [Fact]
        public void ChosenTechsWithoutEnergyShowDotsInSettingsOrderAndNoNumber()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Abilities(MalcoPreferenceValues.AbilityPlaceSelection, ("unit:9", "tech:6")), Vessel(10, energy: 100), Vessel(11, energy: 100));
            input.SelectedUnits = new ulong[] { 10, 11 };
            builder.Build(input);
            var shapes = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).ToList();
            Assert.DoesNotContain(shapes, shape => shape.Kind == BwrShapeKind.Text);
            var single = shapes.Where(shape => shape.TargetId == (ulong)SceneTokens.SelectionFirstControl).Max(shape => shape.X1);

            input.Settings = Abilities(MalcoPreferenceValues.AbilityPlaceSelection, ("unit:9", "tech:7,tech:6"));
            builder.Build(input);
            var dots = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index])
                .Where(shape => shape.TargetId == (ulong)SceneTokens.SelectionFirstControl).ToList();
            Assert.Equal(2, dots.Count);
            Assert.True(dots.Max(shape => shape.X1) < single, "the ready first tech sits left of the empty place kept for the second");
        }

        [Fact]
        public void SelectionEnergyMaximumFollowsTheEnergyUpgrade()
        {
            var builder = new SceneBuilder(new Resources());
            var settings = Abilities(MalcoPreferenceValues.AbilityPlaceBoth, ("unit:9", MalcoPreferenceValues.AbilityEnergy));
            var input = Input(settings, Vessel(10, energy: 230), Vessel(11, energy: 40));
            input.SelectedUnits = new ulong[] { 10, 11 };
            builder.Build(input);
            var selection = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).Where(shape => shape.Target == BwrShapeTarget.Control).ToList();
            Assert.Equal(new[] { "230/250", "40/200" }, selection.Select(shape => Text(builder.Shapes, shape)));

            var plain = input.Snapshot;
            input.Snapshot = WithUpgrade(plain, 19, complete: false);
            builder.Build(input);
            selection = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).Where(shape => shape.Target == BwrShapeTarget.Control).ToList();
            Assert.Equal(new[] { "230/250", "40/200" }, selection.Select(shape => Text(builder.Shapes, shape)));

            input.Snapshot = WithUpgrade(plain, 19);
            builder.Build(input);
            selection = Enumerable.Range(0, builder.Shapes.Count).Select(index => builder.Shapes[index]).Where(shape => shape.Target == BwrShapeTarget.Control).ToList();
            Assert.Equal(new[] { "230/250", "40/250" }, selection.Select(shape => Text(builder.Shapes, shape)));
        }

        [Fact]
        public void AbilityPlaceChoosesBetweenUnitsAndTheSelection()
        {
            var builder = new SceneBuilder(new Resources());
            var input = Input(Abilities(MalcoPreferenceValues.AbilityPlaceUnit, ("unit:9", MalcoPreferenceValues.AbilityEnergy)), Vessel(10, energy: 100), Vessel(11, energy: 40));
            input.SelectedUnits = new ulong[] { 10, 11 };

            builder.Build(input);
            Assert.DoesNotContain(Enumerable.Range(0, builder.Shapes.Count), index => builder.Shapes[index].Target == BwrShapeTarget.Control);
            Assert.Contains(Enumerable.Range(0, builder.Shapes.Count), index => builder.Shapes[index].Target == BwrShapeTarget.Unit);

            input.Settings = Abilities(MalcoPreferenceValues.AbilityPlaceSelection, ("unit:9", MalcoPreferenceValues.AbilityEnergy));
            builder.Build(input);
            Assert.DoesNotContain(Enumerable.Range(0, builder.Shapes.Count), index => builder.Shapes[index].Target == BwrShapeTarget.Unit);
            Assert.Contains(Enumerable.Range(0, builder.Shapes.Count), index => builder.Shapes[index].Target == BwrShapeTarget.Control);
        }

        [Fact]
        public void FeaturesOffMeanNoTintsNoShapes()
        {
            var builder = new SceneBuilder(new Resources());
            var settings = new SceneSettings(true, HudLayoutSnapshot.FromLayout(Off()));
            var input = Input(settings, Vessel(10, energy: 100));
            input.SelectedUnits = new ulong[] { 10, 11 };
            input.Targeted.Add(1);

            builder.Build(input);

            Assert.Empty(builder.Tints(input));
            Assert.Equal(0, builder.Shapes.Count);
        }

        [Fact]
        public unsafe void TintTableSendsTheWholeTableOnlyWhenItChanges()
        {
            var calls = new List<BwrTint[]>();
            var table = new TintTable(tints => calls.Add(tints.ToArray()));
            var wanted = new List<SceneTint>
            {
                new SceneTint(1, SceneTokens.TintLevels),
                new SceneTint(2, 2),
            };

            table.Apply(wanted);
            Assert.Single(calls);
            var sent = calls[0];
            Assert.Equal(2, sent.Length);
            Assert.All(sent, tint => Assert.Equal(BwrShapeTarget.Unit, tint.Target));
            Assert.Equal(new ulong[] { 1, 2 }, sent.Select(tint => tint.TargetId));
            Assert.True(sent[0].Multiply[0] > 1f && sent[0].Multiply[1] < 1f);
            Assert.True(sent[1].Multiply[0] < sent[0].Multiply[0]);

            table.Apply(wanted);
            Assert.Single(calls);

            wanted.RemoveAt(1);
            table.Apply(wanted);
            Assert.Equal(2, calls.Count);
            Assert.Single(calls[1]);

            table.Clear();
            table.Clear();
            Assert.Equal(3, calls.Count);
            Assert.Empty(calls[2]);

            table.Forget();
            table.Clear();
            Assert.Equal(4, calls.Count);
        }

        private static SceneSettings Enable(params string[] keys)
        {
            var layout = Off();
            foreach (var key in keys) layout.Widgets[key].Enabled = true;
            return new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));
        }

        private static SceneSettings Targets(string place)
        {
            var layout = Off();
            layout.Widgets[HudWidgetRegistry.TargetHighlight].Enabled = true;
            layout.TargetHighlightPlace = place;
            return new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));
        }

        private static SceneSettings Abilities(string place, params (string Unit, string Mode)[] modes)
        {
            var layout = Off();
            layout.AbilityDisplayPlace = place;
            foreach (var mode in modes) layout.SetAbilityDisplayMode(mode.Unit, mode.Mode);
            return new SceneSettings(true, HudLayoutSnapshot.FromLayout(layout));
        }

        private static GameSnapshot WithUpgrade(GameSnapshot snapshot, int upgrade, bool complete = true) => new GameSnapshot(
            true, Race.Terran, 0, 0, 0,
            Array.Empty<UnitCount>(), Array.Empty<UnitCount>(), Array.Empty<GasWorkerGroup>(), Array.Empty<MineralWorkerGroup>(),
            new[] { new UpgradeState { Kind = TechTreeItemKind.Upgrade, Id = upgrade, Level = 1, MaxLevel = 1, IsComplete = complete, IsInProgress = !complete } },
            Array.Empty<UpgradeState>(), snapshot.UnitSpatialStates)
        {
            TechEnergyCost = FrameFixtures.TechEnergyCost
        };

        private static string Text(ShapeList shapes, BwrShape shape) =>
            Encoding.UTF8.GetString(shapes.Text.Slice((int)shape.DataOffset, (int)shape.DataLen));

        private static HudLayoutConfig Off()
        {
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var widget in layout.Widgets.Values) widget.Enabled = false;
            layout.ShowTransportCargo = false;
            layout.ShowLarvaCountdown = false;
            layout.ShowSpellTimers = false;
            layout.ShowMorphTargetIcons = false;
            layout.ShowBurrowedUnits = false;
            layout.AbilityDisplayModes.Clear();
            return layout;
        }

        private static SceneInput Input(SceneSettings settings, params UnitSpatialState[] states) => new SceneInput
        {
            Settings = settings,
            MatchId = Match,
            NowMs = 0,
            Snapshot = new GameSnapshot(
                true, Race.Terran, 0, 0, 0,
                Array.Empty<UnitCount>(), Array.Empty<UnitCount>(), Array.Empty<GasWorkerGroup>(), Array.Empty<MineralWorkerGroup>(),
                Array.Empty<UpgradeState>(), Array.Empty<UpgradeState>(), states)
            {
                TechEnergyCost = FrameFixtures.TechEnergyCost
            },
            RenderWidth = 1280,
            RenderHeight = 720,
            ConsoleTop = 574,
            ViewX = 0,
            ViewY = 0,
            ViewWidth = 853,
            ViewHeight = 383
        };

        private static FrameUnit Unit(ulong id, ulong target, int owner, int order, bool visible) => new FrameUnit
        {
            Id = id,
            OrderTarget = target,
            Owner = owner,
            Order = order,
            Visible = visible,
            HitPoints = 100
        };

        private static UnitSpatialState Vessel(ulong id, int energy) => new UnitSpatialState
        {
            Handle = id,
            Entity = id,
            UnitId = 9,
            HitPointsRaw = 100,
            Energy = energy,
            ShownEnergy = energy,
            IsCompleted = true,
            IsLoaded = false,
            IsInterruptible = true,
            LockdownTimer = 0,
            MaelstromTimer = 0,
            StasisTimer = 0
        };

        private static string Name(ShapeList shapes, BwrShape shape) =>
            Encoding.UTF8.GetString(shapes.Text.Slice((int)shape.TargetNameOffset, (int)shape.TargetNameLen));

        private sealed class Resources : ISceneResources
        {
            public uint Font(double pixelSize, int weight) => 1;

            public uint CommandIcon(int frame, IconArt art) => frame < 0 ? 0u : (uint)(frame * 2 + (int)art) + 1;

            public int TextWidth(ReadOnlySpan<byte> utf8, uint font, double pixelSize) => utf8.Length * 6;
        }
    }
}
