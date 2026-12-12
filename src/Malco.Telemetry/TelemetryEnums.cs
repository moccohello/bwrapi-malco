namespace Malco.Telemetry
{
    public enum TelemetryRunMode
    {
        Installed,
        Development
    }

    public enum TelemetryGameBits
    {
        X64,
        X86,
        Unknown
    }

    public enum TelemetryMatchKind
    {
        Game,
        Replay,
        Observer
    }

    public enum TelemetryAttachFailure
    {
        ElevationMismatch,
        UnsupportedGameBuild,
        ForeignDllPresent,
        InjectionFailed,
        Timeout,
        Other
    }

    public enum TelemetryErrorKind
    {
        ReconnectedAfterDisconnect,
        RenderFailed,
        SettingsSaveFailed,
        UnhandledException,
        AbiMismatch,
        Other
    }

    public enum TelemetryUpdateResult
    {
        Success,
        Cancelled,
        NetworkFailed,
        VerificationFailed,
        SaveFailed,
        RolledBack
    }

    public enum TelemetryFeature
    {
        Workers,
        Units,
        Buildings,
        Upgrades,
        AvailableUpgrades,
        UpgradeCompletionWarnings,
        BuildingRallyLines,
        UnitCommandLines,
        MineralWorkers,
        GasWorkers,
        TransportCargo,
        LarvaCountdown,
        MorphTargetIcons,
        SpellTimers,
        BurrowedUnitIcons,
        TargetHighlight,
        SelectionAbility
    }

    internal static class TelemetryNames
    {
        private static readonly string[] Features =
        {
            "workers", "units", "buildings", "upgrades", "available-upgrades",
            "upgrade-completion-warnings", "building-rally-lines", "unit-command-lines",
            "mineral-workers", "gas-workers", "transport-cargo",
            "larva-countdown", "morph-target-icons", "spell-timers", "burrowed-unit-icons",
            "target-highlight", "selection-ability"
        };

        internal const int ErrorKindCount = 6;

        public static string Of(TelemetryRunMode value) => value switch
        {
            TelemetryRunMode.Installed => "installed",
            TelemetryRunMode.Development => "development",
            _ => null
        };

        public static string Of(TelemetryGameBits value) => value switch
        {
            TelemetryGameBits.X64 => "x64",
            TelemetryGameBits.X86 => "x86",
            TelemetryGameBits.Unknown => "unknown",
            _ => null
        };

        public static string Of(TelemetryMatchKind value) => value switch
        {
            TelemetryMatchKind.Game => "game",
            TelemetryMatchKind.Replay => "replay",
            TelemetryMatchKind.Observer => "observer",
            _ => null
        };

        public static string Of(TelemetryAttachFailure value) => value switch
        {
            TelemetryAttachFailure.ElevationMismatch => "elevation_mismatch",
            TelemetryAttachFailure.UnsupportedGameBuild => "unsupported_game_build",
            TelemetryAttachFailure.ForeignDllPresent => "foreign_dll_present",
            TelemetryAttachFailure.InjectionFailed => "injection_failed",
            TelemetryAttachFailure.Timeout => "timeout",
            TelemetryAttachFailure.Other => "other",
            _ => null
        };

        public static string Of(TelemetryErrorKind value) => value switch
        {
            TelemetryErrorKind.ReconnectedAfterDisconnect => "reconnected_after_disconnect",
            TelemetryErrorKind.RenderFailed => "render_failed",
            TelemetryErrorKind.SettingsSaveFailed => "settings_save_failed",
            TelemetryErrorKind.UnhandledException => "unhandled_exception",
            TelemetryErrorKind.AbiMismatch => "abi_mismatch",
            TelemetryErrorKind.Other => "other",
            _ => null
        };

        public static string Of(TelemetryUpdateResult value) => value switch
        {
            TelemetryUpdateResult.Success => "success",
            TelemetryUpdateResult.Cancelled => "cancelled",
            TelemetryUpdateResult.NetworkFailed => "network_failed",
            TelemetryUpdateResult.VerificationFailed => "verification_failed",
            TelemetryUpdateResult.SaveFailed => "save_failed",
            TelemetryUpdateResult.RolledBack => "rolled_back",
            _ => null
        };

        public static string Of(TelemetryFeature value)
        {
            var index = (int)value;
            return index >= 0 && index < Features.Length ? Features[index] : null;
        }

        public static string AttachTime(System.TimeSpan elapsed)
        {
            var seconds = elapsed.TotalSeconds;
            if (seconds < 1) return "lt_1s";
            if (seconds < 3) return "1_3s";
            if (seconds < 10) return "3_10s";
            if (seconds < 30) return "10_30s";
            return "ge_30s";
        }
    }
}
