using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal sealed class SelectionMarksDisplay : ISceneDisplay
    {
        private static readonly TextStyle Energy = new TextStyle(SceneTokens.SelectionEnergySize, SceneTokens.Bold, SceneTokens.EnergyText, TextShadow.Drop, BwrTextAlign.Center, BwrTextVAlign.Bottom);
        private static readonly TextStyle Seconds = new TextStyle(SceneTokens.SelectionEnergySize, SceneTokens.Bold, SceneTokens.EnergyText, TextShadow.Drop, BwrTextAlign.Left, BwrTextVAlign.Middle);
        private readonly List<UnitEffect> _effects = new List<UnitEffect>();
        private readonly Comparer<UnitEffect> _effectOrder = Comparer<UnitEffect>.Create((left, right) =>
            string.CompareOrdinal(left.Kind, right.Kind));

        public BwrSource Sources(SceneSettings settings)
        {
            if (!settings.HudVisible) return BwrSource.None;
            var sources = BwrSource.None;
            if (settings.Preferences.AbilitiesInSelection)
                sources |= BwrSource.Units | BwrSource.Selection | BwrSource.Upgrades | BwrSource.Techs | BwrSource.UnitCounts;
            if (settings.Preferences.ShowSpellTimers) sources |= BwrSource.Units | BwrSource.Selection;
            return sources;
        }

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            var selection = input.SelectedUnits;
            var preferences = input.Settings.Preferences;
            if (!input.Settings.HudVisible || input.MenuOpen || selection.Length == 0) return;
            if (!preferences.AbilitiesInSelection && !preferences.ShowSpellTimers) return;
            var states = input.Snapshot.UnitSpatialStates;
            if (selection.Length == 1)
            {
                var single = Find(states, selection[0]);
                if (single != null && Effects(single, preferences))
                    Row(canvas, input, SceneTokens.SelectionSingleControl, SceneTokens.SelectionSingleX, SceneTokens.SelectionSingleY, 0, -1, true);
                return;
            }

            var slots = Math.Min(selection.Length, SceneTokens.SelectionSlots);
            var energyHeight = canvas.LineHeight(Energy);
            for (var slot = 0; slot < slots; slot++)
            {
                var state = Find(states, selection[slot]);
                if (state == null) continue;
                var marks = UnitOverlayRules.InSelection(input.Snapshot, state, preferences);
                var lift = canvas.S(SceneTokens.SelectionEnergyLift);
                if (marks.Energy.HasValue)
                {
                    Number(canvas, slot, marks.Energy.Value, UnitEnergy.Max(input.Snapshot, state));
                    lift += energyHeight;
                }

                for (var tech = 0; tech < marks.Slots; tech++)
                {
                    if (marks.IsReady(tech)) Dot(canvas, slot, tech, marks.Slots);
                }

                if (Effects(state, preferences))
                    Row(canvas, input, SceneTokens.SelectionFirstControl + slot, 0.5f, 1f, lift, slot, false);
            }
        }

        private bool Effects(UnitSpatialState state, HudDisplayPreferences preferences)
        {
            _effects.Clear();
            if (!preferences.ShowSpellTimers || state.Effects == null) return false;
            foreach (var effect in state.Effects)
            {
                if (preferences.IsSpellTimerShown(effect.Kind)) _effects.Add(effect);
            }

            _effects.Sort(_effectOrder);
            return _effects.Count > 0;
        }

        // A row of the effects' icons, centered over its bottom `lift` pixels above the control's point; a lone unit's row
        // has room for the time left beside each icon, a slot of several fits only icons.
        private void Row(SceneCanvas canvas, SceneInput input, int control, float shareX, float shareY, int lift, int slot, bool timed)
        {
            var place = canvas.ControlSlot(SceneTokens.SelectionScreen, control, shareX, shareY, BwrDrawLayer.Console);
            var icon = canvas.S(SceneTokens.SelectionEffectIcon);
            var gap = Math.Max(1, canvas.S(SceneTokens.SelectionEffectGap));
            var count = timed ? _effects.Count : Math.Min(_effects.Count, SceneTokens.SelectionSlotEffects);
            var width = 0;
            for (var index = 0; index < count; index++)
            {
                width += icon + (index > 0 ? gap : 0);
                if (timed && _effects[index].Timed) width += gap + SecondsWidth(canvas, _effects[index]);
            }

            var x = -width / 2;
            var y = -lift - gap - icon;
            var first = canvas.Shapes.Count;
            for (var index = 0; index < count; index++)
            {
                var effect = _effects[index];
                var key = SceneCanvas.Key(DisplayId.SelectionEffects, (ulong)(slot + 1), index * 2);
                var frame = SceneLookup.EffectIconFrame(effect, input);
                if (frame >= 0) canvas.MapIcon(key, place, frame, x, y, icon, icon);
                x += icon;
                if (timed && effect.Timed)
                {
                    x += gap;
                    WriteSeconds(canvas, effect);
                    canvas.Text(key + 1u, place, x, y + icon / 2, Seconds);
                    x += SecondsWidth(canvas, effect);
                }

                x += gap;
            }

            canvas.Fade(first);
        }

        private static int SecondsWidth(SceneCanvas canvas, UnitEffect effect)
        {
            WriteSeconds(canvas, effect);
            var width = canvas.TextWidth(Seconds);
            canvas.Shapes.DiscardText();
            return width;
        }

        private static void WriteSeconds(SceneCanvas canvas, UnitEffect effect)
        {
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(UnitEffectProjector.DisplaySeconds(effect)).Write("s");
        }

        private static void Number(SceneCanvas canvas, int slot, int energy, int max)
        {
            var place = canvas.ControlSlot(SceneTokens.SelectionScreen, SceneTokens.SelectionFirstControl + slot, 0.5f, 1f, BwrDrawLayer.Console);
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(energy).Write("/").Write(max);
            canvas.Text(SceneCanvas.Key(DisplayId.SelectionAbility, (ulong)slot, 0), place, 0, -canvas.S(SceneTokens.SelectionEnergyLift), Energy, 1);
        }

        private static void Dot(SceneCanvas canvas, int slot, int tech, int techs)
        {
            var place = canvas.ControlSlot(SceneTokens.SelectionScreen, SceneTokens.SelectionFirstControl + slot, 1f, 0f, BwrDrawLayer.Console);
            var inset = canvas.S(SceneTokens.SelectionDotInset);
            var radius = Math.Max(2, canvas.S(SceneTokens.SelectionDotRadius));
            var outline = Math.Max(1, canvas.S(1d));
            var x = -inset - (techs - 1 - tech) * (2 * (radius + outline) + outline);
            var key = SceneCanvas.Key(DisplayId.SelectionAbility, (ulong)slot, 2 + tech * 2);
            var first = canvas.Shapes.Count;
            canvas.Circle(key + 1u, place, x, inset, radius + outline, SceneTokens.AbilityDotOutline, true);
            canvas.Circle(key, place, x, inset, radius, SceneTokens.AbilityReadyDot, true);
            canvas.Fade(first);
        }

        private static UnitSpatialState Find(IReadOnlyList<UnitSpatialState> states, ulong handle)
        {
            for (var index = 0; index < states.Count; index++)
            {
                if (states[index].Handle == handle) return states[index];
            }

            return null;
        }
    }

    internal static class UnitEnergy
    {
        private const int Base = 200;
        private const int Raised = 250;

        private static readonly (int Unit, string Upgrade)[] Raises =
        {
            (UnitIds.Ghost, "Moebius_Reactor"),
            (UnitIds.Wraith, "Apollo_Reactor"),
            (UnitIds.ScienceVessel, "Titan_Reactor"),
            (UnitIds.Battlecruiser, "Colossus_Reactor"),
            (UnitIds.Medic, "Caduceus_Reactor"),
            (UnitIds.Queen, "Gamete_Meiosis"),
            (UnitIds.Defiler, "Metasynaptic_Node"),
            (UnitIds.Corsair, "Argus_Jewel"),
            (UnitIds.DarkArchon, "Argus_Talisman"),
            (UnitIds.HighTemplar, "Khaydarin_Amulet"),
            (UnitIds.Arbiter, "Khaydarin_Core")
        };

        private static readonly int[] Upgrades = UpgradeIds();

        public static int Max(GameSnapshot snapshot, UnitSpatialState state)
        {
            if (state.ShownEnergy > Base) return Raised;
            for (var index = 0; index < Raises.Length; index++)
            {
                if (Raises[index].Unit == state.UnitId) return Researched(snapshot, Upgrades[index]) ? Raised : Base;
            }

            return Base;
        }

        private static bool Researched(GameSnapshot snapshot, int upgrade)
        {
            var upgrades = snapshot.Upgrades;
            for (var index = 0; index < upgrades.Count; index++)
            {
                var item = upgrades[index];
                if (item.IsComplete && item.Kind == TechTreeItemKind.Upgrade && item.Id == upgrade) return true;
            }

            return false;
        }

        private static int[] UpgradeIds()
        {
            var ids = new int[Raises.Length];
            for (var index = 0; index < Raises.Length; index++)
            {
                ids[index] = BwapiBroodWarTables.TryGetUpgradeIndex(Raises[index].Upgrade, out var upgrade) ? upgrade : -1;
            }

            return ids;
        }
    }
}
