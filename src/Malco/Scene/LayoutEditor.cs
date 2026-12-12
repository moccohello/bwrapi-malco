using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Settings.Contracts;

namespace Malco.Scene
{
    internal enum LayoutEditResult
    {
        Editing,
        Done,
        Cancelled
    }

    internal enum EditorButton
    {
        None,
        Done,
        Cancel,
        Defaults
    }

    internal enum EditorTool
    {
        None,
        Toggle,
        Small,
        Medium,
        Large
    }

    internal enum EditorGrab
    {
        Move,
        Right,
        Bottom,
        Corner
    }

    internal sealed class LayoutEditor
    {
        public static readonly string[] Keys =
        {
            HudWidgetRegistry.Workers,
            HudWidgetRegistry.Units,
            HudWidgetRegistry.Buildings,
            HudWidgetRegistry.Upgrades,
            HudWidgetRegistry.AvailableUpgrades,
            HudWidgetRegistry.UpgradeCompletionWarnings
        };

        private static readonly string[] SizedKeys =
        {
            HudWidgetRegistry.Units,
            HudWidgetRegistry.Buildings,
            HudWidgetRegistry.Upgrades,
            HudWidgetRegistry.AvailableUpgrades
        };

        private static readonly (EditorTool Tool, string Size)[] SizeTools =
        {
            (EditorTool.Small, MalcoPreferenceValues.IconSmall),
            (EditorTool.Medium, MalcoPreferenceValues.IconMedium),
            (EditorTool.Large, MalcoPreferenceValues.IconLarge)
        };

        private const uint EscapeKey = 0x1B;
        private const uint EnterKey = 0x0D;
        private const uint LeftKey = 0x25;
        private const uint UpKey = 0x26;
        private const uint RightKey = 0x27;
        private const uint DownKey = 0x28;
        private const int NudgeRepeatsPerDoubling = 3;
        private const int MaxNudgeDoublings = 4;

        private readonly HudLayoutSnapshot _original;
        private readonly Dictionary<string, WidgetLayoutSnapshot> _working = new Dictionary<string, WidgetLayoutSnapshot>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _sizes =new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _originalSizes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _dragKey;
        private double _pressX;
        private double _pressY;
        private WidgetRect _pressRect;
        private WidgetLayoutSnapshot _pressEntry;
        private EditorGrab _grab;
        private EditorButton _pressedButton;
        private EditorTool _pressedTool;
        private int _nudgeRun;

        public LayoutEditor(HudLayoutSnapshot layout)
        {
            _original = layout;
            foreach (var key in Keys) _working[key] = Entry(layout, key);
            var config = layout.ToMutable();
            foreach (var key in SizedKeys) _originalSizes[key] = _sizes[key] = config.GetIconSize(key);
        }

        public LayoutEditResult Result { get; private set; }
        public int Version { get; private set; }
        public int LayoutVersion { get; private set; }
        public LayoutSample Sample { get; } = new LayoutSample();
        public int RenderWidth { get; private set; }
        public int RenderHeight { get; private set; }
        public double ConsoleTop { get; private set; }
        public double Scale => SceneScale.For(RenderWidth, RenderHeight);
        public string Selected { get; private set; }
        public EditorButton Hovered { get; private set; }
        public EditorTool HoveredTool { get; private set; }
        public string Gripped { get; private set; }
        public EditorGrab Grip { get; private set; }

        public void Resize(int renderWidth, int renderHeight, double consoleTop)
        {
            if (renderWidth == RenderWidth && renderHeight == RenderHeight && consoleTop == ConsoleTop) return;
            RenderWidth = renderWidth;
            RenderHeight = renderHeight;
            ConsoleTop = consoleTop;
            Version++;
        }

        public bool IsEnabled(string key) => _working[key].Enabled;

        public bool HasIconSize(string key) => _sizes.ContainsKey(key);

        public bool IsCurrentSize(string key, EditorTool tool) =>
            _sizes.TryGetValue(key, out var size) && tool != EditorTool.Toggle && size == SizeOf(tool);

        public WidgetRect Rect(string key) => WidgetPlacement.Place(_working[key], key, RenderWidth, RenderHeight, ConsoleTop);

        public int TagHeight =>
            (int)Math.Ceiling(SceneTokens.EditorLabelSize * Scale * 1.33d) + 2 * (int)Math.Round(SceneTokens.EditorTagPad * Scale);

        public WidgetRect Frame(string key, out int tagY)
        {
            var content = Rect(key);
            var tag = TagHeight;
            var above = content.Y - tag >= 0;
            tagY = above ? content.Y - tag : content.Bottom;
            return new WidgetRect(content.X, above ? content.Y - tag : content.Y, content.Width, content.Height + tag, BwrDrawLayer.Console);
        }

        public WidgetRect Frame(string key) => Frame(key, out _);

        public WidgetRect BarRect()
        {
            var s = Scale;
            var pad = (int)Math.Round(SceneTokens.EditorBarPad * s);
            var buttons = (int)Math.Round((3 * SceneTokens.EditorButtonWidth + 2 * SceneTokens.EditorButtonGap) * s);
            var width = Math.Min(RenderWidth - 2 * pad, Math.Max(buttons, (int)Math.Round(SceneTokens.EditorBarWidth * s)) + 2 * pad);
            var height = pad + HintHeight + (int)Math.Round((SceneTokens.EditorButtonGap + SceneTokens.EditorButtonHeight) * s) + pad;
            var playHeight = ConsoleTop > 0d ? (int)ConsoleTop : RenderHeight;
            var clear = Math.Min(playHeight, (int)(RenderHeight * SceneTokens.ConsoleArtTop));
            var top = clear - (int)Math.Round(SceneTokens.WidgetEdge * s) - height;
            return new WidgetRect((RenderWidth - width) / 2, top, width, height, BwrDrawLayer.Console);
        }

        public int HintLine => (int)Math.Ceiling(SceneTokens.EditorHintSize * Scale * 1.33d);

        public int HintHeight => 3 * HintLine;

        public WidgetRect ButtonRect(EditorButton button)
        {
            var s = Scale;
            var width = (int)Math.Round(SceneTokens.EditorButtonWidth * s);
            var height = (int)Math.Round(SceneTokens.EditorButtonHeight * s);
            var gap = (int)Math.Round(SceneTokens.EditorButtonGap * s);
            var bar = BarRect();
            var left = (RenderWidth - (3 * width + 2 * gap)) / 2;
            var top = bar.Bottom - (int)Math.Round(SceneTokens.EditorBarPad * s) - height;
            var index = button == EditorButton.Done ? 0 : button == EditorButton.Cancel ? 1 : 2;
            return new WidgetRect(left + index * (width + gap), top, width, height, BwrDrawLayer.Console);
        }

        public WidgetRect ToolRect(EditorTool tool)
        {
            if (Selected == null || tool == EditorTool.None || (tool != EditorTool.Toggle && !HasIconSize(Selected))) return default;
            var s = Scale;
            var height = (int)Math.Round(SceneTokens.EditorToolHeight * s);
            var gap = (int)Math.Round(SceneTokens.EditorToolGap * s);
            var toggle = (int)Math.Round(SceneTokens.EditorToggleWidth * s);
            var size = (int)Math.Round(SceneTokens.EditorSizeWidth * s);
            var total = HasIconSize(Selected) ? toggle + SizeTools.Length * (size + gap) : toggle;
            var rect = Frame(Selected);
            var edge = (int)Math.Round(SceneTokens.WidgetEdge * s);
            var left = Math.Max(edge, Math.Min(rect.X + (rect.Width - total) / 2, RenderWidth - total - edge));
            var top = rect.Bottom + gap + height <= RenderHeight - edge ? rect.Bottom + gap : Math.Max(edge, rect.Y - gap - height);
            if (tool == EditorTool.Toggle) return new WidgetRect(left, top, toggle, height, BwrDrawLayer.Console);
            var index = Array.FindIndex(SizeTools, entry => entry.Tool == tool);
            return new WidgetRect(left + toggle + gap + index * (size + gap), top, size, height, BwrDrawLayer.Console);
        }

        public void Handle(in BwrInput input)
        {
            if (Result != LayoutEditResult.Editing) return;
            switch (input.Kind)
            {
                case BwrInputKind.KeyDown:
                    if (input.Key == EscapeKey) Result = LayoutEditResult.Cancelled;
                    else if (input.Key == EnterKey) Result = LayoutEditResult.Done;
                    else Nudge(input.Key, ((uint)input.Modifiers & (uint)BwrKeyAction.Shift) != 0, input.Repeat != 0);
                    break;
                case BwrInputKind.KeyUp:
                    _nudgeRun = 0;
                    break;
                case BwrInputKind.MouseDown:
                case BwrInputKind.MouseDouble:
                    if (input.Button == BwrButton.Left && Point(input, out var downX, out var downY)) Press(downX, downY);
                    break;
                case BwrInputKind.MouseMove:
                    if (Point(input, out var moveX, out var moveY)) Move(moveX, moveY);
                    break;
                case BwrInputKind.MouseUp:
                    if (input.Button == BwrButton.Left && Point(input, out var upX, out var upY)) Release(upX, upY);
                    break;
                case BwrInputKind.MouseWheel:
                    if (Point(input, out var wheelX, out var wheelY)) Wheel(wheelX, wheelY, input.Wheel);
                    break;
                case BwrInputKind.FocusLost:
                    if (_dragKey != null) Version++;
                    _dragKey = null;
                    _nudgeRun = 0;
                    _pressedButton = EditorButton.None;
                    _pressedTool = EditorTool.None;
                    break;
            }
        }

        public void Restore()
        {
            var defaults = HudLayoutSnapshot.FromLayout(HudLayoutConfig.CreateDefault());
            var config = defaults.ToMutable();
            foreach (var key in Keys) _working[key] = Entry(defaults, key);
            foreach (var key in SizedKeys) _sizes[key] = config.GetIconSize(key);
            Changed();
        }

        public HudLayoutSnapshot Layout()
        {
            var layout = _original.ToMutable();
            foreach (var entry in _sizes) layout.SetIconSize(entry.Key, entry.Value);
            foreach (var entry in _working) layout.Widgets[entry.Key] = entry.Value.ToMutable();
            return HudLayoutSnapshot.FromLayout(layout);
        }

        public List<SettingsEdit> Edits()
        {
            var edits = new List<SettingsEdit>();
            foreach (var entry in _sizes)
            {
                if (entry.Value != _originalSizes[entry.Key]) edits.Add(SettingsEdit.SetIconSize(entry.Key, entry.Value));
            }

            foreach (var key in Keys)
            {
                var entry = _working[key];
                var original = Entry(_original, key);
                if (entry.Enabled != original.Enabled) edits.Add(SettingsEdit.SetWidgetEnabled(key, entry.Enabled));
                if (Same(entry, original)) continue;
                edits.Add(SettingsEdit.SetWidgetBounds(key, new WidgetBoundsValue(
                    entry.X, entry.Y, entry.Width, entry.Height, true, entry.XRatio, entry.YRatio, entry.WidthRatio, entry.HeightRatio)));
            }

            return edits;
        }

        private void Press(double x, double y)
        {
            _pressedTool = ToolAt(x, y);
            if (_pressedTool != EditorTool.None) return;
            _pressedButton = ButtonAt(x, y);
            if (_pressedButton != EditorButton.None) return;
            var key = PanelAt(x, y);
            if (key == null) return;
            _dragKey = key;
            _pressX = x;
            _pressY = y;
            _pressRect = Rect(key);
            _pressEntry = _working[key];
            _grab = GrabAt(_pressRect, x, y);
            if (Selected != key) Version++;
            Selected = key;
        }

        private void Move(double x, double y)
        {
            var hovered = ButtonAt(x, y);
            var hoveredTool = ToolAt(x, y);
            var gripped = _dragKey ?? PanelAt(x, y);
            var grip = _dragKey != null ? _grab : gripped == null ? EditorGrab.Move : GrabAt(Rect(gripped), x, y);
            if (grip == EditorGrab.Move) gripped = null;
            if (hovered != Hovered || hoveredTool != HoveredTool || gripped != Gripped || grip != Grip)
            {
                Hovered = hovered;
                HoveredTool = hoveredTool;
                Gripped = gripped;
                Grip = grip;
                Version++;
            }

            if (_dragKey == null) return;
            var dx = x - _pressX;
            var dy = y - _pressY;
            if (dx == 0d && dy == 0d)
            {
                if (Same(_working[_dragKey], _pressEntry)) return;
                _working[_dragKey] = _pressEntry;
                Changed();
            }
            else if (_grab == EditorGrab.Move)
            {
                var left = SnapSpan(_pressRect.X + dx, _pressRect.Width, RenderWidth, true);
                var top = SnapSpan(_pressRect.Y + dy, _pressRect.Height, RenderHeight, false);
                Store(_dragKey, left, top, _pressRect.Width, _pressRect.Height);
            }
            else
            {
                var right = _grab == EditorGrab.Bottom ? _pressRect.Right : SnapSpan(_pressRect.Right + dx, 0d, RenderWidth, true);
                var bottom = _grab == EditorGrab.Right ? _pressRect.Bottom : SnapSpan(_pressRect.Bottom + dy, 0d, RenderHeight, false);
                StoreSize(_dragKey, _pressRect, right - _pressRect.X, bottom - _pressRect.Y);
            }
        }

        private string PanelAt(double x, double y)
        {
            for (var index = Keys.Length - 1; index >= 0; index--)
            {
                if (GrabAt(Rect(Keys[index]), x, y) != EditorGrab.Move) return Keys[index];
            }

            for (var index = Keys.Length - 1; index >= 0; index--)
            {
                if (Inside(Frame(Keys[index]), x, y)) return Keys[index];
            }

            return null;
        }

        private double Reach => SceneTokens.EditorEdgeReach * Scale;

        private EditorGrab GrabAt(WidgetRect rect, double x, double y)
        {
            var reach = Reach;
            if (x < rect.X || y < rect.Y || x >= rect.Right + reach || y >= rect.Bottom + reach) return EditorGrab.Move;
            var grip = SceneTokens.EditorGripSize * Scale;
            if (x >= rect.Right - grip && y >= rect.Bottom - grip) return EditorGrab.Corner;
            if (x >= rect.Right - reach) return EditorGrab.Right;
            if (y >= rect.Bottom - reach) return EditorGrab.Bottom;
            return EditorGrab.Move;
        }

        private void Nudge(uint key, bool resize, bool repeat)
        {
            if (Selected == null || _dragKey != null) return;
            var dx = key == LeftKey ? -1 : key == RightKey ? 1 : 0;
            var dy = key == UpKey ? -1 : key == DownKey ? 1 : 0;
            if (dx == 0 && dy == 0) return;
            _nudgeRun = repeat ? _nudgeRun + 1 : 0;
            var step = repeat ? 2 << Math.Min(MaxNudgeDoublings, (_nudgeRun - 1) / NudgeRepeatsPerDoubling) : 1;
            dx *= step;
            dy *= step;
            var rect = Rect(Selected);
            if (resize) StoreSize(Selected, rect, rect.Width + dx, rect.Height + dy);
            else Store(Selected, rect.X + dx, rect.Y + dy, rect.Width, rect.Height);
        }

        public void Cancel()
        {
            if (Result == LayoutEditResult.Editing) Result = LayoutEditResult.Cancelled;
        }

        private void Release(double x, double y)
        {
            Move(x, y);
            if (_dragKey != null) Version++;
            _dragKey = null;
            var tool = _pressedTool;
            _pressedTool = EditorTool.None;
            if (tool != EditorTool.None && ToolAt(x, y) == tool) Apply(tool);
            var pressed = _pressedButton;
            _pressedButton = EditorButton.None;
            if (pressed == EditorButton.None || ButtonAt(x, y) != pressed) return;
            switch (pressed)
            {
                case EditorButton.Done:
                    Result = LayoutEditResult.Done;
                    break;
                case EditorButton.Cancel:
                    Result = LayoutEditResult.Cancelled;
                    break;
                default:
                    Restore();
                    break;
            }
        }

        private void Apply(EditorTool tool)
        {
            if (tool == EditorTool.Toggle)
            {
                var layout = _working[Selected].ToMutable();
                layout.Enabled = !layout.Enabled;
                _working[Selected] = new WidgetLayoutSnapshot(layout);
            }
            else
            {
                SetSize(Selected, SizeOf(tool));
            }

            Changed();
        }

        private void Wheel(double x, double y, int wheel)
        {
            if (_dragKey != null || wheel == 0) return;
            for (var index = Keys.Length - 1; index >= 0; index--)
            {
                var key = Keys[index];
                if (!Inside(Frame(key), x, y)) continue;
                if (Selected != key) Version++;
                Selected = key;
                if (!_sizes.TryGetValue(key, out var size)) return;
                var step = Array.FindIndex(SizeTools, entry => entry.Size == size) + Math.Sign(wheel);
                if (step < 0 || step >= SizeTools.Length) return;
                SetSize(key, SizeTools[step].Size);
                Changed();
                return;
            }
        }

        private static string SizeOf(EditorTool tool)
        {
            foreach (var entry in SizeTools)
            {
                if (entry.Tool == tool) return entry.Size;
            }

            return MalcoPreferenceValues.IconMedium;
        }

        private void SetSize(string key, string size)
        {
            var layout = _working[key].ToMutable();
            layout.Width = MalcoPreferenceValues.ResizeForIconSize(layout.Width, _sizes[key], size);
            layout.Height = MalcoPreferenceValues.ResizeForIconSize(layout.Height, _sizes[key], size);
            layout.UpdateRelativeSize(WidgetLayout.CanvasWidth, WidgetLayout.CanvasHeight);
            _working[key] = new WidgetLayoutSnapshot(layout);
            _sizes[key] = size;
        }

        private void Changed()
        {
            LayoutVersion++;
            Version++;
        }

        private void Store(string key, double x, double y, double width, double height) =>
            Store(key, _working[key].ToMutable(), x, y, width, height);

        private void StoreSize(string key, WidgetRect from, double width, double height)
        {
            var scale = Scale;
            width = Math.Max(HudWidgetLayoutPolicy.MinimumWidth(key) * scale, Math.Min(width, RenderWidth - SceneTokens.WidgetEdge - from.X));
            height = Math.Max(HudWidgetLayoutPolicy.MinimumHeight(key) * scale, Math.Min(height, RenderHeight - SceneTokens.WidgetEdge - from.Y));
            var layout = _working[key].ToMutable();
            layout.Width = width / scale;
            layout.Height = height / scale;
            layout.UpdateRelativeSize(WidgetLayout.CanvasWidth, WidgetLayout.CanvasHeight);
            Store(key, layout, from.X, from.Y, width, height);
        }

        private void Store(string key, WidgetLayout layout, double x, double y, double width, double height)
        {
            x = Math.Min(Math.Max(SceneTokens.WidgetEdge, x), RenderWidth - width - SceneTokens.WidgetEdge);
            y = Math.Min(Math.Max(SceneTokens.WidgetEdge, y), RenderHeight - height - SceneTokens.WidgetEdge);
            layout.XRatio = x / RenderWidth;
            layout.YRatio = y / RenderHeight;
            layout.HasRelativeBounds = true;
            layout.X = layout.XRatio * WidgetLayout.CanvasWidth;
            layout.Y = layout.YRatio * WidgetLayout.CanvasHeight;
            var entry = new WidgetLayoutSnapshot(layout);
            if (Same(entry, _working[key])) return;
            _working[key] = entry;
            Changed();
        }

        private double SnapSpan(double start, double length, int extent, bool horizontal)
        {
            var distance = SceneTokens.EditorSnapDistance * Scale;
            foreach (var target in Targets(extent, horizontal))
            {
                if (Math.Abs(start - target) <= distance) return target;
                if (Math.Abs(start + length - target) <= distance) return target - length;
            }

            return start;
        }

        private IEnumerable<double> Targets(int extent, bool horizontal)
        {
            yield return SceneTokens.WidgetEdge;
            yield return extent - SceneTokens.WidgetEdge;
            if (!horizontal && ConsoleTop > 0d) yield return ConsoleTop;
        }

        private EditorTool ToolAt(double x, double y)
        {
            for (var tool = EditorTool.Toggle; tool <= EditorTool.Large; tool++)
            {
                var rect = ToolRect(tool);
                if (!rect.IsEmpty && Inside(rect, x, y)) return tool;
            }

            return EditorTool.None;
        }

        private EditorButton ButtonAt(double x, double y)
        {
            if (Inside(ButtonRect(EditorButton.Done), x, y)) return EditorButton.Done;
            if (Inside(ButtonRect(EditorButton.Cancel), x, y)) return EditorButton.Cancel;
            if (Inside(ButtonRect(EditorButton.Defaults), x, y)) return EditorButton.Defaults;
            return EditorButton.None;
        }

        private static bool Point(in BwrInput input, out double x, out double y)
        {
            x = input.RenderX;
            y = input.RenderY;
            return !float.IsNaN(input.RenderX) && !float.IsNaN(input.RenderY);
        }

        private static bool Inside(WidgetRect rect, double x, double y) =>
            x >= rect.X && x < rect.Right && y >= rect.Y && y < rect.Bottom;

        private static WidgetLayoutSnapshot Entry(HudLayoutSnapshot layout, string key)
        {
            if (layout.Widgets.TryGetValue(key, out var entry)) return entry;
            var definition = HudWidgetRegistry.Find(key);
            var widget = new WidgetLayout { Enabled = definition.EnabledByDefault, X = definition.X, Y = definition.Y, Width = definition.Width, Height = definition.Height };
            widget.UpdateRelativeBounds(WidgetLayout.CanvasWidth, WidgetLayout.CanvasHeight);
            return new WidgetLayoutSnapshot(widget);
        }

        private static bool Same(in WidgetLayoutSnapshot a, in WidgetLayoutSnapshot b) =>
            a.X == b.X && a.Y == b.Y && a.Width == b.Width && a.Height == b.Height &&
            a.HasRelativeBounds == b.HasRelativeBounds && a.XRatio == b.XRatio && a.YRatio == b.YRatio &&
            a.WidthRatio == b.WidthRatio && a.HeightRatio == b.HeightRatio;
    }
}
