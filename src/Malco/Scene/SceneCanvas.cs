using System;
using BwrApi.Native;

namespace Malco.Scene
{
    internal enum DisplayId
    {
        Workers = 1,
        Units = 2,
        Buildings = 3,
        CompletedUpgrades = 4,
        AvailableUpgrades = 5,
        UpgradeWarnings = 6,
        CommandLines = 7,
        MineralWorkers = 8,
        GasWorkers = 9,
        UnitOverlays = 10,
        SelectionAbility = 11,
        LayoutEditor = 12,
        Notice = 13,
        AttackBars = 14,
        SelectionEffects = 15
    }

    internal enum TextShadow
    {
        None,
        Drop,
        Glow
    }

    internal enum IconArt
    {
        Shaded,
        Silhouette
    }

    internal interface ISceneResources
    {
        uint Font(double pixelSize, int weight);

        uint CommandIcon(int frame, IconArt art);

        int TextWidth(ReadOnlySpan<byte> utf8, uint font, double pixelSize);
    }

    internal readonly struct Placement
    {
        private Placement(BwrShapeCoordinates coordinates, BwrShapeTarget target, ulong targetId, float targetX, float targetY, int anchorX, int anchorY, BwrDrawLayer layer, BwrTargetEdge edge = BwrTargetEdge.None, float spanX = 0f, float spanY = 0f, uint nameOffset = 0, uint nameLength = 0)
        {
            Coordinates = coordinates;
            Target = target;
            TargetId = targetId;
            TargetX = targetX;
            TargetY = targetY;
            AnchorX = anchorX;
            AnchorY = anchorY;
            Layer = layer;
            Edge = edge;
            SpanX = spanX;
            SpanY = spanY;
            NameOffset = nameOffset;
            NameLength = nameLength;
        }

        public BwrShapeCoordinates Coordinates { get; }
        public BwrShapeTarget Target { get; }
        public ulong TargetId { get; }
        public float TargetX { get; }
        public float TargetY { get; }
        public int AnchorX { get; }
        public int AnchorY { get; }
        public BwrDrawLayer Layer { get; }
        public BwrTargetEdge Edge { get; }
        public float SpanX { get; }
        public float SpanY { get; }
        public uint NameOffset { get; }
        public uint NameLength { get; }

        public static Placement Screen(BwrDrawLayer layer) =>
            new Placement(BwrShapeCoordinates.Screen, BwrShapeTarget.None, 0, 0f, 0f, 0, 0, layer);

        public static Placement OnScreen(float shareX, float shareY, BwrDrawLayer layer) =>
            new Placement(BwrShapeCoordinates.Screen, BwrShapeTarget.Screen, 0, shareX, shareY, 0, 0, layer);

        public static Placement Map(BwrDrawLayer layer) =>
            new Placement(BwrShapeCoordinates.Map, BwrShapeTarget.None, 0, 0f, 0f, 0, 0, layer);

        public static Placement MapPoint(int mapX, int mapY, BwrDrawLayer layer) =>
            new Placement(BwrShapeCoordinates.MapAnchor, BwrShapeTarget.None, 0, 0f, 0f, mapX, mapY, layer);

        public static Placement Unit(ulong unitId, float shareX, float shareY, BwrDrawLayer layer) =>
            new Placement(BwrShapeCoordinates.Screen, BwrShapeTarget.Unit, unitId, shareX, shareY, 0, 0, layer);

        public static Placement Control(ulong controlId, uint nameOffset, uint nameLength, float shareX, float shareY, BwrDrawLayer layer) =>
            new Placement(BwrShapeCoordinates.Screen, BwrShapeTarget.Control, controlId, shareX, shareY, 0, 0, layer, BwrTargetEdge.None, 0f, 0f, nameOffset, nameLength);

        public Placement Spanning(float spanX, float spanY) =>
            new Placement(Coordinates, Target, TargetId, TargetX, TargetY, AnchorX, AnchorY, Layer, Edge, spanX, spanY, NameOffset, NameLength);
    }

    internal readonly struct TextStyle
    {
        public TextStyle(double size, int weight, uint color, TextShadow shadow, BwrTextAlign align = BwrTextAlign.Left, BwrTextVAlign valign = BwrTextVAlign.Top, int wrapWidth = 0)
        {
            Size = size;
            Weight = weight;
            Color = color;
            Shadow = shadow;
            Align = align;
            Valign = valign;
            WrapWidth = wrapWidth;
        }

        public double Size { get; }
        public int Weight { get; }
        public uint Color { get; }
        public TextShadow Shadow { get; }
        public BwrTextAlign Align { get; }
        public BwrTextVAlign Valign { get; }
        public int WrapWidth { get; }

        public TextStyle At(BwrTextAlign align, BwrTextVAlign valign, int wrapWidth = 0) =>
            new TextStyle(Size, Weight, Color, Shadow, align, valign, wrapWidth);

        public TextStyle WithColor(uint color) => new TextStyle(Size, Weight, color, Shadow, Align, Valign, WrapWidth);

        public TextStyle WithSize(double size) => new TextStyle(size, Weight, Color, Shadow, Align, Valign, WrapWidth);
    }

    internal sealed class SceneCanvas
    {
        private static readonly int[] OutlineX = { -1, 0, 1, -1, 1, -1, 0, 1 };
        private static readonly int[] OutlineY = { -1, -1, -1, 0, 0, 1, 1, 1 };

        public SceneCanvas(ShapeList shapes, ISceneResources resources)
        {
            Shapes = shapes;
            Resources = resources;
        }

        public ShapeList Shapes { get; set; }
        public ISceneResources Resources { get; }
        public double Scale { get; set; } = 1d;
        public bool Still { get; set; }

        public int S(double logical) => (int)Math.Round(logical * Scale);

        public static uint Key(DisplayId display, ulong entity, int part)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                hash = (hash ^ (ulong)display) * 1099511628211UL;
                hash = (hash ^ entity) * 1099511628211UL;
                hash = (hash ^ (ulong)(uint)part) * 1099511628211UL;
                var key = (uint)(hash ^ (hash >> 32));
                return key == 0 ? 1u : key;
            }
        }

        public void Box(uint key, in Placement place, int x, int y, int width, int height, uint fill, uint border = 0, int stroke = 0, int radius = 0)
        {
            if (fill != 0)
            {
                ref BwrShape shape = ref Start(BwrShapeKind.Box, key, place);
                shape.Solid = 1;
                shape.X1 = x;
                shape.Y1 = y;
                shape.X2 = x + width;
                shape.Y2 = y + height;
                shape.Color = fill;
                shape.Radius = radius;
            }

            if (border != 0)
            {
                ref BwrShape edge = ref Start(BwrShapeKind.Box, key ^ 0x9E3779B9u, place);
                edge.X1 = x;
                edge.Y1 = y;
                edge.X2 = x + width;
                edge.Y2 = y + height;
                edge.Color = border;
                edge.Stroke = Math.Max(1, stroke);
                edge.Radius = radius;
            }
        }

        public void Circle(uint key, in Placement place, int x, int y, int radius, uint color, bool solid, int stroke = 1)
        {
            ref BwrShape shape = ref Start(BwrShapeKind.Circle, key, place);
            shape.Solid = solid ? (byte)1 : (byte)0;
            shape.X1 = x;
            shape.Y1 = y;
            shape.Extra1 = Math.Max(1, radius);
            shape.Color = color;
            if (!solid) shape.Stroke = Math.Max(1, stroke);
        }

        public ref BwrShape Last => ref Shapes[Shapes.Count - 1];

        public void Fade(int firstShape, ushort milliseconds = SceneTokens.FadeMs)
        {
            if (Still) return;
            for (var index = firstShape; index < Shapes.Count; index++)
            {
                ref BwrShape shape = ref Shapes[index];
                shape.Duration = milliseconds;
                shape.Ease = BwrEase.Out;
                shape.EnterAlpha = 0;
            }
        }

        public Placement ControlSlot(string screen, int controlId, float shareX, float shareY, BwrDrawLayer layer)
        {
            var offset = Shapes.AddName(screen, out var length);
            return Placement.Control(unchecked((ulong)(long)controlId), offset, length, shareX, shareY, layer);
        }

        public void Ellipse(uint key, in Placement place, int x, int y, int radiusX, int radiusY, uint color, int stroke, int dash = 0, int gap = 0)
        {
            ref BwrShape shape = ref Start(BwrShapeKind.Ellipse, key, place);
            shape.X1 = x;
            shape.Y1 = y;
            shape.Extra1 = radiusX;
            shape.Extra2 = radiusY;
            shape.Color = color;
            shape.Stroke = Math.Max(1, stroke);
            shape.Dash = dash;
            shape.Gap = gap;
        }

        public void Triangle(uint key, in Placement place, int x1, int y1, int x2, int y2, int x3, int y3, uint color)
        {
            ref BwrShape shape = ref Start(BwrShapeKind.Triangle, key, place);
            shape.Solid = 1;
            shape.X1 = x1;
            shape.Y1 = y1;
            shape.X2 = x2;
            shape.Y2 = y2;
            shape.Extra1 = x3;
            shape.Extra2 = y3;
            shape.Color = color;
        }

        public void Line(uint key, in Placement place, int x1, int y1, int x2, int y2, uint color, int stroke, int dash, int gap)
        {
            ref BwrShape shape = ref Start(BwrShapeKind.Line, key, place);
            shape.X1 = x1;
            shape.Y1 = y1;
            shape.X2 = x2;
            shape.Y2 = y2;
            shape.Color = color;
            shape.Stroke = Math.Max(1, stroke);
            shape.Dash = dash;
            shape.Gap = gap;
        }

        public bool Icon(uint key, in Placement place, int frame, int x, int y, int width, int height, uint color, uint silhouette)
        {
            var image = Resources.CommandIcon(frame, IconArt.Shaded);
            if (image == 0) return false;
            var mask = silhouette == 0 ? 0u : Resources.CommandIcon(frame, IconArt.Silhouette);
            if (mask != 0) Sprite(key ^ 0x85EBCA6Bu, place, mask, x, y, width, height, silhouette);
            Sprite(key, place, image, x, y, width, height, color);
            return true;
        }

        public bool OutlinedIcon(uint key, in Placement place, int frame, int x, int y, int width, int height, uint color, uint silhouette)
        {
            var mask = Resources.CommandIcon(frame, IconArt.Silhouette);
            if (mask != 0) Outline(key + 16u, place, mask, x, y, width, height, 1);
            return Icon(key, place, frame, x, y, width, height, color, silhouette);
        }

        public bool MapIcon(uint key, in Placement place, int frame, int x, int y, int width, int height)
        {
            var mask = Resources.CommandIcon(frame, IconArt.Silhouette);
            if (mask == 0) return false;

            // A silhouette's coverage is the art's brightness, so its dim parts let the ground through: the art's own
            // solid shape goes under it dark, and three passes bring the bright parts out solid.
            var art = Resources.CommandIcon(frame, IconArt.Shaded);
            if (art != 0)
            {
                Outline(key, place, art, x, y, width, height, Math.Max(1, S(SceneTokens.MapIconOutlineWidth)));
                Sprite(key + 9u, place, art, x, y, width, height, SceneTokens.MapIconOutline);
            }

            Sprite(key, place, mask, x, y, width, height, SceneTokens.MapIcon);
            Sprite(key ^ 0x85EBCA6Bu, place, mask, x, y, width, height, SceneTokens.MapIcon);
            Sprite(key ^ 0xC2B2AE35u, place, mask, x, y, width, height, SceneTokens.MapIcon);
            return true;
        }

        private void Outline(uint key, in Placement place, uint image, int x, int y, int width, int height, int reach)
        {
            for (var index = 0; index < OutlineX.Length; index++)
            {
                Sprite(key + (uint)index + 1u, place, image, x + OutlineX[index] * reach, y + OutlineY[index] * reach, width, height, SceneTokens.MapIconOutline);
            }
        }

        public int TextWidth(in TextStyle style)
        {
            var size = PixelSize(style);
            return Resources.TextWidth(Shapes.PendingText, Resources.Font(size, style.Weight), size);
        }

        // Fonts come in half-pixel steps, so text is measured at the size it is drawn with.
        private double PixelSize(in TextStyle style) => Math.Round(style.Size * Scale * 2d) / 2d;

        public int LineHeight(in TextStyle style) => (int)Math.Ceiling(style.Size * Scale * 1.33d);

        public void Text(uint key, in Placement place, int x, int y, in TextStyle style, int maxLines = 0)
        {
            var size = PixelSize(style);
            ref BwrShape shape = ref Start(BwrShapeKind.Text, key, place);
            shape.X1 = x;
            shape.Y1 = y;
            shape.Color = style.Color;
            shape.Font = Resources.Font(size, style.Weight);
            // bwrapi refuses the whole list when a text without a font fills a font's columns.
            if (shape.Font == 0)
            {
                Shapes.EndText(ref shape);
                return;
            }

            shape.Align = style.Align;
            shape.Valign = style.Valign;
            shape.WrapWidth = style.WrapWidth;
            shape.MaxLines = (ushort)maxLines;
            if (style.Shadow != TextShadow.None)
            {
                shape.Outline = Math.Max(1, S(SceneTokens.TextOutline));
                shape.OutlineColor = SceneTokens.TextShadow;
                if (style.Shadow == TextShadow.Drop)
                {
                    shape.ShadowX = Math.Max(1, S(SceneTokens.TextDrop));
                    shape.ShadowY = shape.ShadowX;
                    shape.ShadowColor = SceneTokens.TextShadow;
                }
                else
                {
                    shape.ShadowBlur = Math.Max(1, S(SceneTokens.TextHalo));
                    shape.ShadowColor = SceneTokens.Glow;
                }
            }

            Shapes.EndText(ref shape);
        }

        private void Sprite(uint key, in Placement place, uint image, int x, int y, int width, int height, uint color)
        {
            ref BwrShape shape = ref Start(BwrShapeKind.Sprite, key, place);
            shape.Image = image;
            shape.X1 = x;
            shape.Y1 = y;
            shape.X2 = x + width;
            shape.Y2 = y + height;
            shape.Color = color;
        }

        private ref BwrShape Start(BwrShapeKind kind, uint key, in Placement place)
        {
            ref BwrShape shape = ref Shapes.Add();
            shape.Kind = kind;
            shape.Coordinates = place.Coordinates;
            shape.Layer = place.Layer;
            shape.Key = key == 0 ? 1u : key;
            if (place.Coordinates == BwrShapeCoordinates.MapAnchor)
            {
                shape.AnchorX = place.AnchorX;
                shape.AnchorY = place.AnchorY;
            }

            if (place.Target != BwrShapeTarget.None)
            {
                shape.Target = place.Target;
                shape.TargetId = place.TargetId;
                shape.TargetX = place.TargetX;
                shape.TargetY = place.TargetY;
                shape.SpanX = place.SpanX;
                shape.SpanY = place.SpanY;
                shape.TargetEdge = place.Edge;
                shape.TargetNameOffset = place.NameOffset;
                shape.TargetNameLen = place.NameLength;
            }

            return ref shape;
        }
    }
}
