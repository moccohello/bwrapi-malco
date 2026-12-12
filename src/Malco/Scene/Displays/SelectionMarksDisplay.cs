using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal sealed class SelectionMarksDisplay : ISceneDisplay
    {
        private static readonly TextStyle Energy = new TextStyle(SceneTokens.SelectionEnergySize, SceneTokens.Bold, SceneTokens.EnergyText, TextShadow.Drop, BwrTextAlign.Center, BwrTextVAlign.Bottom);

        public BwrSource Sources(SceneSettings settings) => Enabled(settings)
            ? BwrSource.Units | BwrSource.Selection | BwrSource.Upgrades | BwrSource.Techs | BwrSource.UnitCounts
            : BwrSource.None;

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            var selection = input.SelectedUnits;
            if (!Enabled(input.Settings) || input.MenuOpen || selection.Length < 2) return;
            var states = input.Snapshot.UnitSpatialStates;
            var preferences = input.Settings.Preferences;
            var slots = Math.Min(selection.Length, SceneTokens.SelectionSlots);
            for (var slot = 0; slot < slots; slot++)
            {
                var state = Find(states, selection[slot]);
                if (state == null) continue;
                var marks = UnitOverlayRules.InSelection(input.Snapshot, state, preferences);
                if (marks.Energy.HasValue)
                    Number(canvas, slot, marks.Energy.Value, UnitEnergy.Max(input.Snapshot, state));
                for (var tech = 0; tech < marks.Slots; tech++)
                {
                    if (marks.IsReady(tech)) Dot(canvas, slot, tech, marks.Slots);
                }
            }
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

        private static bool Enabled(SceneSettings settings) =>
            settings.HudVisible && settings.Preferences.AbilitiesInSelection;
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
