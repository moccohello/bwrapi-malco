using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal sealed class UnitOverlaysDisplay : ISceneDisplay
    {
        private const BwrDrawLayer Layer = BwrDrawLayer.Sprites;
        private static readonly TextStyle Label = new TextStyle(SceneTokens.OverlayFontSize, SceneTokens.Bold, SceneTokens.Text, TextShadow.Glow);
        private readonly List<UnitEffect> _effects = new List<UnitEffect>();
        private readonly Comparer<UnitEffect> _effectOrder = Comparer<UnitEffect>.Create((left, right) =>
            string.CompareOrdinal(left.Kind, right.Kind));
        private readonly Comparer<CargoUnitCount> _cargoOrder = Comparer<CargoUnitCount>.Create((left, right) =>
            left.UnitId.CompareTo(right.UnitId));
        private readonly List<CargoUnitCount> _cargo = new List<CargoUnitCount>();
        private readonly List<CargoUnitCount> _burrowed = new List<CargoUnitCount>();

        public BwrSource Sources(SceneSettings settings)
        {
            if (!settings.HudVisible || !settings.Preferences.HasUnitSpatialOverlays) return BwrSource.None;
            var preferences = settings.Preferences;
            var sources = BwrSource.Units | BwrSource.Upgrades | BwrSource.Techs | BwrSource.UnitCounts;
            if (preferences.ShowSpellTimers) sources |= BwrSource.Bullets | BwrSource.Render;
            return sources;
        }

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            var preferences = input.Settings.Preferences;
            if (!preferences.HasUnitSpatialOverlays) return;
            var states = input.Snapshot.UnitSpatialStates;
            for (var index = 0; index < states.Count; index++) Draw(input, canvas, states[index], preferences);
        }

        private void Draw(SceneInput input, SceneCanvas canvas, UnitSpatialState state, HudDisplayPreferences preferences)
        {
            var marks = UnitOverlayRules.OnUnit(input.Snapshot, state, preferences);
            var energy = marks.Energy.HasValue;
            var ready = marks.Ready != 0;
            var larva = UnitOverlayRules.LarvaSeconds(state, preferences);
            var morph = UnitOverlayRules.HasMorphTarget(state, preferences) &&
                        canvas.Resources.CommandIcon(state.MorphTargetUnitId.Value, IconArt.Silhouette) != 0;
            var cargo = UnitOverlayRules.HasCargo(state, preferences);
            _burrowed.Clear();
            if (UnitOverlayRules.HasBurrowed(state, preferences))
            {
                foreach (var item in state.BurrowedUnits)
                {
                    if (item != null && preferences.IsBurrowedUnitShown(item.UnitId)) _burrowed.Add(item);
                }
            }

            _effects.Clear();
            if (UnitOverlayRules.HasEffects(state, preferences))
            {
                foreach (var effect in state.Effects)
                {
                    if (effect.Timed && preferences.IsSpellTimerShown(effect.Kind)) _effects.Add(effect);
                }
            }

            var burrow = _burrowed.Count > 0;
            var effects = _effects.Count > 0;
            if (marks.IsEmpty && larva == 0 && !morph && !cargo && !burrow && !effects) return;

            var onUnit = state.Handle != 0;
            var place = onUnit
                ? Placement.Unit(state.Handle, 0.5f, larva > 0 ? 1f : 0.5f, Layer)
                : Placement.MapPoint(state.MapX, state.MapY, Layer);
            var entity = state.Entity;
            uint K(int part) => SceneCanvas.Key(DisplayId.UnitOverlays, entity, part);

            _cargo.Clear();
            if (cargo) _cargo.AddRange(state.Cargo);
            _cargo.Sort(_cargoOrder);
            _effects.Sort(_effectOrder);

            var lineHeight = canvas.LineHeight(Label);
            var dotStep = 2 * (ReadyDotRadius(canvas) + ReadyDotOutline(canvas)) + ReadyDotOutline(canvas);
            var cargoIcon = canvas.S(SceneTokens.CargoIcon * preferences.CargoIconScale);
            var burrowIcon = canvas.S(SceneTokens.BurrowIcon * preferences.BurrowedIconScale);
            var morphIcon = canvas.S(SceneTokens.MorphIcon * preferences.MorphIconScale);
            var effectIcon = canvas.S(SceneTokens.EffectIcon * preferences.SpellTimerIconScale);
            var cargoCount = CountStyle(preferences.CargoIconScale);
            var burrowCount = CountStyle(preferences.BurrowedIconScale);
            var countGap = Math.Max(1, canvas.S(0.5d));

            var width = 0;
            var height = 0;
            if (energy) Grow(ref width, ref height, MeasureNumber(canvas, marks.Energy.Value), lineHeight);
            if (ready) Grow(ref width, ref height, marks.Slots * dotStep, dotStep);
            if (cargo) Grow(ref width, ref height, UnitRowWidth(canvas, _cargo, cargoIcon, countGap, cargoCount, true), cargoIcon);
            if (larva > 0) Grow(ref width, ref height, MeasureSeconds(canvas, larva, -1), lineHeight);
            if (morph) Grow(ref width, ref height, morphIcon, morphIcon);
            if (burrow) Grow(ref width, ref height, UnitRowWidth(canvas, _burrowed, burrowIcon, countGap, burrowCount, false), burrowIcon);
            for (var index = 0; index < _effects.Count; index++)
            {
                var effect = _effects[index];
                var row = MeasureSeconds(canvas, UnitEffectProjector.DisplaySeconds(effect), effect.RemainingDamage ?? -1) + canvas.S(2d);
                if (SceneLookup.EffectIconFrame(effect, input) >= 0) row += effectIcon;
                Grow(ref width, ref height, row, Math.Max(effectIcon, lineHeight));
            }

            var y = -height / 2;
            if (energy)
            {
                canvas.Shapes.BeginText();
                canvas.Shapes.Write(marks.Energy.Value);
                canvas.Text(K(1), place, 0, y, Label.At(BwrTextAlign.Center, BwrTextVAlign.Top));
                y += lineHeight;
            }

            if (ready)
            {
                var x = -(marks.Slots - 1) * dotStep / 2;
                for (var slot = 0; slot < marks.Slots; slot++)
                {
                    if (marks.IsReady(slot)) ReadyDot(canvas, K(10 + slot * 2), place, x + slot * dotStep, y + dotStep / 2);
                }

                y += dotStep;
            }

            if (cargo)
            {
                UnitRow(canvas, entity, 100, place, _cargo, y, cargoIcon, countGap, cargoCount, true);
                y += cargoIcon;
            }

            if (larva > 0)
            {
                canvas.Shapes.BeginText();
                canvas.Shapes.Write(larva).Write("s");
                canvas.Text(K(4), place, 0, y, Label.At(BwrTextAlign.Center, BwrTextVAlign.Top));
                y += lineHeight;
            }

            if (morph)
            {
                canvas.MapIcon(K(5), place, state.MorphTargetUnitId.Value, -morphIcon / 2, y, morphIcon, morphIcon);
                y += morphIcon;
            }

            if (burrow)
            {
                UnitRow(canvas, entity, 200, place, _burrowed, y, burrowIcon, countGap, burrowCount, false);
                y += burrowIcon;
            }

            for (var index = 0; index < _effects.Count; index++)
            {
                var effect = _effects[index];
                var seconds = UnitEffectProjector.DisplaySeconds(effect);
                var damage = effect.RemainingDamage ?? -1;
                var frame = SceneLookup.EffectIconFrame(effect, input);
                var textWidth = MeasureSeconds(canvas, seconds, damage);
                var rowWidth = textWidth + canvas.S(2d) + (frame >= 0 ? effectIcon : 0);
                var rowHeight = Math.Max(effectIcon, lineHeight);
                var x = -rowWidth / 2;
                var rowKey = K(300 + index * 2);
                if (frame >= 0)
                {
                    canvas.MapIcon(rowKey, place, frame, x, y + (rowHeight - effectIcon) / 2, effectIcon, effectIcon);
                    x += effectIcon;
                }

                x += canvas.S(2d);
                WriteSeconds(canvas, seconds, damage);
                canvas.Text(K(301 + index * 2), place, x, y + rowHeight / 2, Label.At(BwrTextAlign.Left, BwrTextVAlign.Middle));
                y += rowHeight;
            }
        }

        private static int ReadyDotRadius(SceneCanvas canvas) => Math.Max(2, canvas.S(SceneTokens.AbilityReady / 2d));

        private static int ReadyDotOutline(SceneCanvas canvas) => Math.Max(1, canvas.S(1d));

        private static void ReadyDot(SceneCanvas canvas, uint key, in Placement place, int x, int y)
        {
            var radius = ReadyDotRadius(canvas);
            canvas.Circle(key + 1u, place, x, y, radius + ReadyDotOutline(canvas), SceneTokens.AbilityDotOutline, true);
            canvas.Circle(key, place, x, y, radius, SceneTokens.AbilityReadyDot, true);
        }

        private static TextStyle CountStyle(double scale) =>
            new TextStyle(SceneTokens.OverlayCountSize * scale, SceneTokens.Bold, SceneTokens.Text, TextShadow.Glow);

        private static void Grow(ref int width, ref int height, int rowWidth, int rowHeight)
        {
            width = Math.Max(width, rowWidth);
            height += rowHeight;
        }

        private static int MeasureNumber(SceneCanvas canvas, int value)
        {
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(value);
            var width = canvas.TextWidth(Label);
            canvas.Shapes.DiscardText();
            return width;
        }

        private static int MeasureSeconds(SceneCanvas canvas, int seconds, int damage)
        {
            WriteSeconds(canvas, seconds, damage);
            var width = canvas.TextWidth(Label);
            canvas.Shapes.DiscardText();
            return width;
        }

        private static void WriteSeconds(SceneCanvas canvas, int seconds, int damage)
        {
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(seconds).Write("s");
            if (damage >= 0) canvas.Shapes.Write(" · ").Write(damage);
        }

        private static int MeasureCount(SceneCanvas canvas, int count, in TextStyle style)
        {
            canvas.Shapes.BeginText();
            canvas.Shapes.Write("×").Write(count);
            var width = canvas.TextWidth(style);
            canvas.Shapes.DiscardText();
            return width;
        }

        private static int UnitRowWidth(SceneCanvas canvas, IReadOnlyList<CargoUnitCount> units, int icon, int gap, in TextStyle count, bool countsOne)
        {
            var width = 0;
            for (var index = 0; index < units.Count; index++)
            {
                var item = units[index];
                width += icon + gap;
                if (countsOne || item.Count != 1) width += MeasureCount(canvas, item.Count, count) + gap;
            }

            return width;
        }

        private static void UnitRow(SceneCanvas canvas, ulong entity, int part, in Placement place, IReadOnlyList<CargoUnitCount> units, int y, int icon, int gap, in TextStyle count, bool countsOne)
        {
            var x = -UnitRowWidth(canvas, units, icon, gap, count, countsOne) / 2;
            for (var index = 0; index < units.Count; index++)
            {
                var item = units[index];
                var itemKey = SceneCanvas.Key(DisplayId.UnitOverlays, entity, part + index * 2);
                canvas.MapIcon(itemKey, place, item.UnitId, x, y, icon, icon);
                x += icon + gap;
                if (!countsOne && item.Count == 1) continue;
                var width = MeasureCount(canvas, item.Count, count);
                canvas.Shapes.BeginText();
                canvas.Shapes.Write("×").Write(item.Count);
                canvas.Text(SceneCanvas.Key(DisplayId.UnitOverlays, entity, part + index * 2 + 1), place, x, y + icon / 2, count.At(BwrTextAlign.Left, BwrTextVAlign.Middle));
                x += width + gap;
            }
        }
    }
}
