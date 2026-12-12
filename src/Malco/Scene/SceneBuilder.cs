using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Scene.Displays;

namespace Malco.Scene
{
    internal sealed class SceneBuilder
    {
        public const BwrSource BaseSources =
            BwrSource.Players | BwrSource.Units | BwrSource.Viewport | BwrSource.Game | BwrSource.Selection |
            BwrSource.DatUnits | BwrSource.DatUpgrades | BwrSource.DatTech;

        private readonly IReadOnlyList<ISceneDisplay> _displays;
        private readonly ISceneDisplay[] _editing;
        private readonly LayoutEditorDisplay _editorMarks = new LayoutEditorDisplay();
        private readonly TargetHighlightDisplay _targets = new TargetHighlightDisplay();
        private readonly List<SceneTint> _tints = new List<SceneTint>();
        private readonly SceneLookup _lookup;
        private readonly SceneCanvas _canvas;
        private ShapeList _current = new ShapeList();
        private ShapeList _previous = new ShapeList();
        private bool _sent;

        public SceneBuilder(ISceneResources resources)
        {
            _lookup = new SceneLookup();
            var panels = new Dictionary<string, ISceneDisplay>(StringComparer.OrdinalIgnoreCase)
            {
                [HudWidgetRegistry.Workers] = new WorkersDisplay(),
                [HudWidgetRegistry.Units] = UnitCountsDisplay.Units(_lookup),
                [HudWidgetRegistry.Buildings] = UnitCountsDisplay.Buildings(_lookup),
                [HudWidgetRegistry.Upgrades] = new CompletedUpgradesDisplay(_lookup),
                [HudWidgetRegistry.AvailableUpgrades] = new AvailableUpgradesDisplay(_lookup),
                [HudWidgetRegistry.UpgradeCompletionWarnings] = new UpgradeWarningsDisplay(_lookup)
            };
            _displays = new ISceneDisplay[]
            {
                new CommandLinesDisplay(),
                new MineralWorkersDisplay(),
                new GasWorkersDisplay(),
                new UnitOverlaysDisplay(),
                panels[HudWidgetRegistry.Workers],
                panels[HudWidgetRegistry.Units],
                panels[HudWidgetRegistry.Buildings],
                panels[HudWidgetRegistry.Upgrades],
                panels[HudWidgetRegistry.AvailableUpgrades],
                panels[HudWidgetRegistry.UpgradeCompletionWarnings],
                new SelectionMarksDisplay()
            };
            _editing = new ISceneDisplay[LayoutEditor.Keys.Length];
            for (var index = 0; index < _editing.Length; index++) _editing[index] = panels[LayoutEditor.Keys[index]];
            _canvas = new SceneCanvas(_current, resources);
        }

        public ShapeList Shapes => _current;

        public BwrSource Sources(SceneSettings settings)
        {
            if (!settings.HudVisible) return BwrSource.None;
            var sources = _targets.Sources(settings);
            foreach (var display in _displays) sources |= display.Sources(settings);
            return sources == BwrSource.None ? BwrSource.None : sources | BaseSources;
        }

        public List<SceneTint> Tints(SceneInput input)
        {
            _tints.Clear();
            _targets.Tints(input, _tints);
            return _tints;
        }

        public bool TintsMoving => _targets.Moving;

        public bool Build(SceneInput input)
        {
            _targets.Advance(input);
            Swap();
            _current.Clear();
            if (input.Settings.HudVisible && input.Snapshot.IsInMatch &&
                input.RenderWidth > 0 && input.RenderHeight > 0)
            {
                _lookup.Prepare(input.Snapshot);
                _lookup.RequestIcons(input, _canvas.Resources);
                _canvas.Shapes = _current;
                _canvas.Scale = input.Scale;
                _canvas.Still = input.Editor != null;
                if (input.Editor == null)
                {
                    _targets.Bars(input, _canvas);
                    for (var index = 0; index < _displays.Count; index++) _displays[index].Build(input, _canvas);
                }
                else
                {
                    BuildSamples(input);
                }
            }

            return Changed();
        }

        private void BuildSamples(SceneInput input)
        {
            var selected = Array.IndexOf(LayoutEditor.Keys, input.Editor.Selected);
            for (var index = 0; index < _editing.Length; index++)
            {
                if (index != selected) BuildSample(input, index);
            }

            if (selected >= 0) BuildSample(input, selected);
            _editorMarks.Controls(input, _canvas);
        }

        private void BuildSample(SceneInput input, int index)
        {
            var first = _current.Count;
            _editing[index].Build(input, _canvas);
            if (!input.Editor.IsEnabled(LayoutEditor.Keys[index])) Dim(first);
            _editorMarks.Panel(input, _canvas, index);
        }

        private void Dim(int first)
        {
            for (var index = first; index < _current.Count; index++)
            {
                ref BwrShape shape = ref _current[index];
                shape.Color = SceneTokens.WithOpacity(shape.Color, SceneTokens.EditorHiddenOpacity);
                shape.OutlineColor = SceneTokens.WithOpacity(shape.OutlineColor, SceneTokens.EditorHiddenOpacity);
                shape.ShadowColor = SceneTokens.WithOpacity(shape.ShadowColor, SceneTokens.EditorHiddenOpacity);
            }
        }

        public bool Notice(string text, double scale)
        {
            Swap();
            _current.Clear();
            _canvas.Shapes = _current;
            _canvas.Scale = scale;
            _canvas.Still = false;
            NoticeDisplay.Build(_canvas, text);
            return Changed();
        }

        public bool Clear()
        {
            _targets.Reset();
            Swap();
            _current.Clear();
            return Changed();
        }

        public void MarkSent() => _sent = true;

        public void Forget()
        {
            _targets.Reset();
            _lookup.ForgetIcons();
            _sent = false;
            _previous.Clear();
        }

        private bool Changed() => !_sent || !_current.SameAs(_previous);

        private void Swap()
        {
            var previous = _previous;
            _previous = _current;
            _current = previous;
        }
    }
}
