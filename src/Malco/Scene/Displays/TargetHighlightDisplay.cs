using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BwrApi.Native;

namespace Malco.Scene.Displays
{
    internal sealed class TargetHighlightDisplay
    {
        private struct Glow
        {
            public double Strength;
            public long At;
        }

        private readonly Dictionary<ulong, Glow> _glows = new Dictionary<ulong, Glow>();
        private readonly List<ulong> _faded = new List<ulong>();

        public bool Moving { get; private set; }

        public BwrSource Sources(SceneSettings settings)
        {
            if (!Enabled(settings)) return BwrSource.None;
            var sources = BwrSource.Units | BwrSource.Render;
            if (settings.Preferences.TargetsInSelection) sources |= BwrSource.Selection;
            return sources;
        }

        public void Tints(SceneInput input, List<SceneTint> tints)
        {
            if (!Enabled(input.Settings) || !input.Settings.Preferences.TargetsOnUnits) return;
            foreach (var entry in _glows)
            {
                var level = Level(entry.Value);
                if (level > 0) tints.Add(new SceneTint(entry.Key, level));
            }
        }

        public void Bars(SceneInput input, SceneCanvas canvas)
        {
            var selection = input.SelectedUnits;
            if (!Enabled(input.Settings) || !input.Settings.Preferences.TargetsInSelection || input.MenuOpen || selection.Length < 2) return;
            var slots = Math.Min(selection.Length, SceneTokens.SelectionSlots);
            for (var slot = 0; slot < slots; slot++)
            {
                if (_glows.TryGetValue(selection[slot], out var glow) && glow.Strength > 0d) Bar(canvas, slot, glow.Strength);
            }
        }

        private static void Bar(SceneCanvas canvas, int slot, double strength)
        {
            var place = canvas.ControlSlot(SceneTokens.SelectionScreen, SceneTokens.SelectionFirstControl + slot, 0f, 0f, BwrDrawLayer.Console).Spanning(1f, 0f);
            var side = canvas.S(SceneTokens.AttackBarSide);
            var top = canvas.S(SceneTokens.AttackBarTop);
            var height = Math.Max(2, canvas.S(SceneTokens.AttackBarHeight));
            var glow = Math.Max(1, canvas.S(SceneTokens.AttackBarGlow));
            var key = SceneCanvas.Key(DisplayId.AttackBars, (ulong)slot, 0);
            var halo = height + 2 * glow;
            canvas.Box(key + 1u, place, side - glow, top - glow, 2 * (glow - side), halo, SceneTokens.WithOpacity(SceneTokens.AttackBarHalo, strength), radius: halo / 2);
            canvas.Last.Feather = glow;
            canvas.Box(key, place, side, top, -2 * side, height, SceneTokens.WithOpacity(SceneTokens.AttackBar, strength), radius: height / 2);
        }

        private static int Level(in Glow glow) => (int)Math.Round(glow.Strength * SceneTokens.TintLevels);

        public void Advance(SceneInput input)
        {
            var settings = input.Settings;
            if (!Enabled(settings) || !settings.Preferences.TargetsOnUnits && !settings.Preferences.TargetsInSelection)
            {
                Reset();
                return;
            }

            var now = input.NowMs;
            var targeted = input.Targeted;
            for (var index = 0; index < targeted.Count; index++)
            {
                ref var added = ref CollectionsMarshal.GetValueRefOrAddDefault(_glows, targeted[index], out var exists);
                if (!exists) added.At = now;
            }

            _faded.Clear();
            var moving = false;
            foreach (var unit in _glows.Keys)
            {
                ref var glow = ref CollectionsMarshal.GetValueRefOrNullRef(_glows, unit);
                var elapsed = Math.Max(0L, now - glow.At);
                glow.At = now;
                var held = targeted.BinarySearch(unit) >= 0;
                glow.Strength = held
                    ? Math.Min(1d, glow.Strength + elapsed / (double)SceneTokens.TargetFadeInMs)
                    : glow.Strength - elapsed / (double)SceneTokens.TargetFadeOutMs;
                if (!held && glow.Strength <= 0d)
                {
                    _faded.Add(unit);
                    continue;
                }

                moving |= !held || glow.Strength < 1d;
            }

            for (var index = 0; index < _faded.Count; index++) _glows.Remove(_faded[index]);
            Moving = moving;
        }

        public void Reset()
        {
            _glows.Clear();
            Moving = false;
        }

        private static bool Enabled(SceneSettings settings) => settings.IsEnabled(HudWidgetRegistry.TargetHighlight);
    }
}
