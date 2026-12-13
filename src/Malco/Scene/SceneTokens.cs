namespace Malco.Scene
{
    internal static class SceneTokens
    {
        public const string FontFamily = "Segoe UI";
        public const int Regular = 400;
        public const int SemiBold = 600;
        public const int Bold = 700;

        public const double NarrowestWidth = WidgetLayout.CanvasHeight * 4d / 3d;
        public const double MinimumScale = 0.5d;
        public const double MaximumScale = 3d;

        public static readonly uint Text = Rgba(243, 246, 248);
        public static readonly uint Muted = Rgba(168, 179, 187);
        public static readonly uint Amber = Rgba(225, 185, 79);
        public static readonly uint ChipBackground = Rgba(10, 16, 22, 184);
        public static readonly uint ChipBorder = Rgba(255, 255, 255, 34);
        public static readonly uint ProgressTrack = Rgba(255, 255, 255, 70);
        public static readonly uint ClassicGreen = Rgba(14, 227, 21);
        public static readonly uint TextShadow = Rgba(0, 0, 0, 217);
        public static readonly uint Glow = Rgba(0, 0, 0, 255);
        public const double TextOutline = 1d;
        public const double TextDrop = 1d;
        public const double TextHalo = 4d;
        public const ushort FadeMs = 150;

        public static readonly uint HudIcon = Rgba(255, 255, 255, 170);
        public static readonly uint IconSilhouette = Rgba(236, 240, 244);
        public static readonly uint BlockedIcon = Rgba(92, 96, 100, 235);
        public static readonly uint ReadyIcon = Rgba(255, 232, 120, 235);
        public static readonly uint ReadySilhouette = Rgba(252, 216, 72);
        public static readonly uint IdleWorkerMark = Rgba(255, 48, 40);
        public static readonly uint GasShort = Rgba(255, 138, 128);

        public static readonly uint MapIcon = Rgba(246, 248, 250);
        public static readonly uint MapIconOutline = Rgba(10, 8, 12, 235);
        public const double MapIconOutlineWidth = 0.75d;

        public static readonly uint PatrolLine = Rgba(82, 155, 255, 225);
        public static readonly uint AttackLine = Rgba(255, 53, 53);
        public static readonly uint ResourceLine = Rgba(144, 238, 144);
        public static readonly uint SpellLine = Rgba(255, 216, 77);
        public static readonly uint DefaultLine = Rgba(255, 255, 255);
        public const double LineOpacity = 0.44d;
        public const double LineRingOpacity = 0.46d;
        public const byte LineRingFillAlpha = 48;

        public const double CornerRadius = 1d;
        public const double TileMargin = Malco.Configuration.Models.MalcoPreferenceValues.IconTileMargin;
        public const double UnitIconFill = 1.2d;
        public const double UpgradeIconFill = 0.96d;
        public const double TileCountShare = 0.25d;
        public const double TileCountMin = 8d;
        public const double TileCountMax = 10d;
        public const double TileCountInset = 2d;

        public const double ResourceBadgeWidth = 52d;
        public const double ResourceBadgeHeight = 24d;
        public const double ResourceFontSize = 15d;
        public const double GasLift = 12d;
        public const double MineralLift = 16d;

        public const double WorkerFontSize = 19d;
        public const double WorkerIcon = 22d;
        public static readonly uint WorkerIconColor = Rgba(255, 255, 255);
        public const double WorkerValueGap = 5d;
        public const double WorkerItemGap = 8d;
        public const double WorkerMarkSize = 14d;
        public const double OverlayFontSize = 11d;
        public const double OverlayCountSize = 10d;
        public const double BurrowIcon = 16d;
        public const double MorphIcon = 20d;
        public const double CargoIcon = 16d;
        public const double EffectIcon = 14d;
        public const double AbilityReady = 6d;

        public const double WarningIcon = 34d;
        public const double WarningRowHeight = 44d;
        public const double WarningGap = 3d;
        public const double WarningPad = 4d;
        public const double WarningCountdownSize = 16d;
        public const double WarningCountdownLine = 18d;
        public const double WarningNameSize = 12d;
        public const double WarningNameMinSize = 9d;
        public const double WarningBarHeight = 4d;

        public static readonly uint EnergyText = Rgba(236, 236, 244);
        public static readonly uint AbilityReadyDot = Rgba(255, 244, 196);
        public static readonly uint AbilityDotOutline = Rgba(10, 8, 12, 235);

        public const double SelectionEnergySize = 10d;
        public const double SelectionEnergyLift = 3d;
        public const double SelectionDotInset = 7d;
        public const double SelectionDotRadius = 3d;
        public const double SelectionEffectIcon = 11d;
        public const double SelectionEffectGap = 1d;
        public const int SelectionSlotEffects = 2;

        public const double WidgetEdge = 8d;

        public static readonly uint EditorFrame = Rgba(255, 255, 255, 200);
        public static readonly uint EditorFrameHidden = Rgba(255, 255, 255, 90);
        public const double EditorHiddenOpacity = 0.4d;
        public static readonly uint EditorBar = Rgba(8, 14, 20, 245);
        public static readonly uint GameButtonFill = Rgba(0, 0, 0, 230);
        public static readonly uint GameButtonBorder = Rgba(108, 0, 0);
        public static readonly uint GameButtonBorderHover = Rgba(214, 14, 0);
        public static readonly uint GameButtonText = Rgba(76, 196, 40);
        public static readonly uint GameButtonTextHover = Rgba(180, 252, 116);
        public static readonly uint EditorBand = Rgba(0, 0, 0, 150);
        public static readonly uint EditorTagSelected = Rgba(120, 88, 20, 235);
        public const double EditorLabelSize = 12d;
        public const double EditorHintSize = 13d;
        public const double EditorBarPad = 8d;
        public const double EditorBarWidth = 444d;
        public const double ConsoleArtTop = 348d / 480d;
        public const double EditorButtonLabelSize = 12d;
        public const double EditorLabelInset = 4d;
        public const double EditorTagPad = 3d;
        public const double EditorSnapDistance = 4d;
        public const double EditorGripSize = 12d;
        public const double EditorEdgeReach = 4d;
        public static readonly uint EditorGrip = Rgba(255, 255, 255, 120);
        public static readonly uint EditorGripLit = Rgba(255, 214, 110);
        public const double EditorButtonWidth = 132d;
        public const double EditorButtonHeight = 30d;
        public const double EditorButtonGap = 8d;
        public const double EditorToolHeight = 24d;
        public const double EditorToggleWidth = 96d;
        public const double EditorSizeWidth = 52d;
        public const double EditorToolGap = 4d;
        public const double NoticePadX = 16d;
        public const double NoticePadY = 6d;
        public const double NoticeSize = 17d;
        public const double NoticeTop = 12d;

        public const int TintLevels = 16;
        public const float TintRedFactor = 1.3f;
        public const float TintOtherFactor = 0.45f;
        public const long TargetFadeInMs = 300;
        public const long TargetFadeOutMs = 300;
        public static readonly uint AttackBar = Rgba(255, 58, 48, 235);
        public static readonly uint AttackBarHalo = Rgba(255, 36, 28, 96);
        public const double AttackBarSide = 5d;
        public const double AttackBarTop = 3d;
        public const double AttackBarHeight = 2d;
        public const double AttackBarGlow = 2d;
        public const int SelectionSlots = 12;
        public const int SelectionFirstControl = 33;
        public const string SelectionScreen = "StatData";
        public const int SelectionSingleControl = -7;
        public const float SelectionSingleX = 0.5f;
        public const float SelectionSingleY = 0f;

        public static uint Rgba(byte red, byte green, byte blue, byte alpha = 255) =>
            red | ((uint)green << 8) | ((uint)blue << 16) | ((uint)alpha << 24);

        public static uint WithOpacity(uint color, double opacity)
        {
            var alpha = (uint)System.Math.Round((color >> 24) * opacity);
            return (color & 0x00FFFFFFu) | (alpha << 24);
        }
    }
}
