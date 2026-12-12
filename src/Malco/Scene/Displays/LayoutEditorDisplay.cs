using System;
using BwrApi.Native;
using Malco.Localization;
using Malco.Panel;

namespace Malco.Scene.Displays
{
    internal sealed class LayoutEditorDisplay
    {
        public void Panel(SceneInput input, SceneCanvas canvas, int index)
        {
            var editor = input.Editor;
            var place = Placement.Screen(BwrDrawLayer.Console);
            var name = new TextStyle(SceneTokens.EditorLabelSize, SceneTokens.SemiBold, SceneTokens.Text, TextShadow.None, BwrTextAlign.Left, BwrTextVAlign.Middle);
            var tagHeight = editor.TagHeight;
            var inset = canvas.S(SceneTokens.EditorLabelInset);
            var key = LayoutEditor.Keys[index];
            editor.Frame(key, out var tagY);
            var rect = editor.Rect(key);
            if (rect.IsEmpty) return;
            var enabled = editor.IsEnabled(key);
            var selected = editor.Selected == key;
            var id = (ulong)index;
            var frame = selected ? SceneTokens.Amber : enabled ? SceneTokens.EditorFrame : SceneTokens.EditorFrameHidden;
            canvas.Box(SceneCanvas.Key(DisplayId.LayoutEditor, id, 1), place, rect.X, rect.Y, rect.Width, rect.Height, 0u, frame, selected ? 2 : 1);
            Grip(canvas, editor, place, key, id, selected ? 2 : 1, selected ? SceneTokens.Amber : enabled ? SceneTokens.EditorGrip : SceneTokens.EditorFrameHidden);

            canvas.Shapes.BeginText();
            canvas.Shapes.Write(UiText.Get(PanelCatalog.Find(key).Title));
            if (!enabled) canvas.Shapes.Write(" · ").Write(UiText.Get("Off"));
            var tagWidth = Math.Min(rect.Width, canvas.TextWidth(name) + 2 * inset);
            canvas.Shapes.DiscardText();
            canvas.Box(SceneCanvas.Key(DisplayId.LayoutEditor, id, 2), place, rect.X, tagY, tagWidth, tagHeight,
                selected ? SceneTokens.EditorTagSelected : SceneTokens.EditorBar, 0, 0, canvas.S(SceneTokens.CornerRadius));
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(UiText.Get(PanelCatalog.Find(key).Title));
            if (!enabled) canvas.Shapes.Write(" · ").Write(UiText.Get("Off"));
            canvas.Text(SceneCanvas.Key(DisplayId.LayoutEditor, id, 3), place, rect.X + inset, tagY + tagHeight / 2,
                (enabled ? name : name.WithColor(SceneTokens.Muted)).At(BwrTextAlign.Left, BwrTextVAlign.Middle, tagWidth - 2 * inset), 1);
        }

        private static void Grip(SceneCanvas canvas, LayoutEditor editor, in Placement place, string key, ulong id, int stroke, uint color)
        {
            var rect = editor.Rect(key);
            var lit = editor.Gripped == key;
            var size = canvas.S(SceneTokens.EditorGripSize);
            var right = rect.Right - stroke;
            var bottom = rect.Bottom - stroke;
            canvas.Triangle(SceneCanvas.Key(DisplayId.LayoutEditor, id, 4), place, right - size, bottom, right, bottom - size, right, bottom,
                lit ? SceneTokens.EditorGripLit : color);
            if (!lit || editor.Grip == EditorGrab.Corner) return;
            if (editor.Grip == EditorGrab.Right)
                canvas.Box(SceneCanvas.Key(DisplayId.LayoutEditor, id, 5), place, right, rect.Y, stroke, rect.Height, SceneTokens.EditorGripLit);
            else
                canvas.Box(SceneCanvas.Key(DisplayId.LayoutEditor, id, 5), place, rect.X, bottom, rect.Width, stroke, SceneTokens.EditorGripLit);
        }

        public void Controls(SceneInput input, SceneCanvas canvas)
        {
            var editor = input.Editor;
            var place = Placement.Screen(BwrDrawLayer.Console);
            var bar = editor.BarRect();
            canvas.Box(SceneCanvas.Key(DisplayId.LayoutEditor, 14, 1), place, bar.X, bar.Y, bar.Width, bar.Height, SceneTokens.EditorBand);
            var pad = canvas.S(SceneTokens.EditorBarPad);
            var hint = new TextStyle(SceneTokens.EditorHintSize, SceneTokens.Regular, SceneTokens.Text, TextShadow.Drop, BwrTextAlign.Center, BwrTextVAlign.Middle);
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(UiText.Get("Drag a panel to move it. Turn the wheel over it to change its icon size."));
            canvas.Text(SceneCanvas.Key(DisplayId.LayoutEditor, 13, 1), place, bar.X + bar.Width / 2, bar.Y + pad + editor.HintLine / 2, hint, 2);
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(UiText.Get("Drag a corner or edge to resize. Arrows move it; Shift+Arrows resize it."));
            canvas.Text(SceneCanvas.Key(DisplayId.LayoutEditor, 13, 2), place, bar.X + bar.Width / 2, bar.Y + pad + editor.HintLine * 3 / 2, hint, 2);
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(UiText.Get("Click a panel to show its on and off buttons. Esc cancels."));
            canvas.Text(SceneCanvas.Key(DisplayId.LayoutEditor, 13, 3), place, bar.X + bar.Width / 2, bar.Y + pad + editor.HintLine * 5 / 2, hint, 2);
            Button(canvas, editor, place, EditorButton.Done, "Done", 10);
            Button(canvas, editor, place, EditorButton.Cancel, "Cancel", 11);
            Button(canvas, editor, place, EditorButton.Defaults, "Default layout", 12);
            Tools(canvas, editor, place);
        }

        private static void Tools(SceneCanvas canvas, LayoutEditor editor, in Placement place)
        {
            var key = editor.Selected;
            for (var tool = EditorTool.Toggle; tool <= EditorTool.Large; tool++)
            {
                var rect = editor.ToolRect(tool);
                if (rect.IsEmpty) continue;
                var lit = editor.HoveredTool == tool || tool != EditorTool.Toggle && editor.IsCurrentSize(key, tool);
                GameButton(canvas, place, rect, 20UL + (ulong)tool, UiText.Get(ToolLabel(editor, key, tool)), SceneTokens.EditorLabelSize, lit);
            }
        }

        private static void GameButton(SceneCanvas canvas, in Placement place, WidgetRect rect, ulong id, string label, double size, bool lit)
        {
            var stroke = Math.Max(1, canvas.S(1d));
            canvas.Box(SceneCanvas.Key(DisplayId.LayoutEditor, id, 1), place, rect.X, rect.Y, rect.Width, rect.Height,
                SceneTokens.GameButtonFill, lit ? SceneTokens.GameButtonBorderHover : SceneTokens.GameButtonBorder, stroke, canvas.S(SceneTokens.CornerRadius));
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(label);
            canvas.Text(SceneCanvas.Key(DisplayId.LayoutEditor, id, 2), place, rect.X + rect.Width / 2, rect.Y + rect.Height / 2,
                new TextStyle(size, SceneTokens.SemiBold, lit ? SceneTokens.GameButtonTextHover : SceneTokens.GameButtonText, TextShadow.None, BwrTextAlign.Center, BwrTextVAlign.Middle));
        }

        private static string ToolLabel(LayoutEditor editor, string key, EditorTool tool)
        {
            switch (tool)
            {
                case EditorTool.Toggle:
                    return editor.IsEnabled(key) ? "Turn off" : "Turn on";
                case EditorTool.Small:
                    return "Small";
                case EditorTool.Medium:
                    return "Medium";
                default:
                    return "Large";
            }
        }

        private static void Button(SceneCanvas canvas, LayoutEditor editor, in Placement place, EditorButton button, string label, ulong id) =>
            GameButton(canvas, place, editor.ButtonRect(button), id, UiText.Get(label), SceneTokens.EditorButtonLabelSize, editor.Hovered == button);
    }
}
