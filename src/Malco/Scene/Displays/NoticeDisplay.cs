using BwrApi.Native;

namespace Malco.Scene.Displays
{
    internal static class NoticeDisplay
    {
        public static void Build(SceneCanvas canvas, string text)
        {
            var first = canvas.Shapes.Count;
            var place = Placement.OnScreen(0.5f, 0f, BwrDrawLayer.Console);
            var style = new TextStyle(SceneTokens.NoticeSize, SceneTokens.SemiBold, SceneTokens.Text, TextShadow.Drop, BwrTextAlign.Center, BwrTextVAlign.Middle);
            var padX = canvas.S(SceneTokens.NoticePadX);
            var padY = canvas.S(SceneTokens.NoticePadY);
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(text);
            var width = canvas.TextWidth(style) + 2 * padX;
            canvas.Shapes.DiscardText();
            var height = canvas.LineHeight(style) + 2 * padY;
            var top = canvas.S(SceneTokens.NoticeTop);
            canvas.Box(SceneCanvas.Key(DisplayId.Notice, 0, 1), place, -width / 2, top, width, height, SceneTokens.EditorBand, 0, 0, canvas.S(SceneTokens.CornerRadius));
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(text);
            canvas.Text(SceneCanvas.Key(DisplayId.Notice, 0, 2), place, 0, top + height / 2, style);
            canvas.Fade(first);
        }
    }
}
