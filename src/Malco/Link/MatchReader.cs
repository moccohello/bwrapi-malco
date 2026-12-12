using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Data;
using Malco.Scene;

namespace Malco.Link
{
    internal sealed class MatchReader
    {
        private const double ConsoleShareAtNormalZoom = 383d / 480d;
        private readonly GameSnapshotMapper _snapshots = new GameSnapshotMapper();
        private readonly FrameReader _frames = new FrameReader();
        private readonly SelectedCommandLines _commandLines = new SelectedCommandLines();
        private readonly HashSet<ulong> _own = new HashSet<ulong>();
        private ushort[] _upgradeIcons;
        private ushort[] _techIcons;

        public void Reset()
        {
            _frames.Reset();
            _snapshots.ResetSessionState();
            _upgradeIcons = null;
            _techIcons = null;
        }

        public static MatchKind KindOf(in BwrFrame frame) =>
            (frame.Flags & BwrFrameFlags.Replay) != 0 ? MatchKind.Replay
            : (frame.Flags & BwrFrameFlags.Observer) != 0 ? MatchKind.Observer
            : MatchKind.Normal;

        public bool Read(in BwrFrame frame, BwrSource sources, SceneInput input)
        {
            if ((frame.Flags & BwrFrameFlags.Torn) != 0) return false;
            var semantic = _frames.ReadSemantic(in frame);
            if (!semantic.UnitsAvailable) return false;
            input.Snapshot = _snapshots.Build(semantic);
            if ((sources & BwrSource.Selection) != 0)
            {
                _frames.ReadCommandLines(in frame, _commandLines);
                input.Lines = _commandLines.Lines;
            }
            else
            {
                input.Lines = Array.Empty<SpatialLine>();
            }
            ReadScreen(in frame, input);
            input.Multiplayer = frame.Game is BwrGame network && network.Rows > 0 && network.Multiplayer[0] == 1;
            input.Paused = frame.Game is BwrGame game && game.Rows > 0 && game.Paused[0] == 1;
            input.SelectedUnits = semantic.SelectionIds ?? Array.Empty<ulong>();
            input.Targeted.Clear();
            if (input.Settings.IsEnabled(HudWidgetRegistry.TargetHighlight))
            {
                TargetedUnits.Collect(semantic.Units, _snapshots.Perspective.PlayerId, _own, input.Targeted);
            }

            if (_upgradeIcons == null && frame.DatUpgrades is BwrDatUpgrades upgrades) _upgradeIcons = upgrades.Icon.ToArray();
            if (_techIcons == null && frame.DatTech is BwrDatTech tech) _techIcons = tech.Icon.ToArray();
            input.UpgradeIcons = _upgradeIcons;
            input.TechIcons = _techIcons;
            return true;
        }

        private static void ReadScreen(in BwrFrame frame, SceneInput input)
        {
            input.ViewWidth = 0;
            input.MenuOpen = false;
            if (frame.Viewport is not BwrViewport viewport || viewport.Rows == 0) return;
            input.MenuOpen = viewport.MenuOpen[0] == 1;
            if (viewport.X[0] != int.MinValue && viewport.Y[0] != int.MinValue && viewport.Width[0] != int.MinValue && viewport.Height[0] != int.MinValue)
            {
                input.ViewX = viewport.X[0];
                input.ViewY = viewport.Y[0];
                input.ViewWidth = viewport.Width[0];
                input.ViewHeight = viewport.Height[0];
            }

            var width = viewport.RenderWidth[0];
            var height = viewport.RenderHeight[0];
            if (width <= 0 || height <= 0) return;
            input.RenderWidth = width;
            input.RenderHeight = height;
            var mapRows = viewport.Height[0];
            var zoom = viewport.Zoom[0];
            var screenRows = viewport.ScreenHeight[0];
            var share = mapRows > 0 && screenRows > 0 && !float.IsNaN(zoom) && zoom > 0f
                ? Math.Min(1d, mapRows * zoom / screenRows)
                : ConsoleShareAtNormalZoom;
            input.ConsoleTop = share * height;
        }
    }
}
