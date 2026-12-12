using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Malco.Configuration.Models;
using Malco.Diagnostics;
using Malco.Link;
using Malco.Localization;
using Malco.Models;
using Malco.Settings;
using Malco.Settings.Contracts;
using Malco.Shell;
using Malco.Updates;

namespace Malco.Panel
{
    internal interface IPanelLink
    {
        MatchState State { get; }

        Race Race { get; }

        bool BeginLayoutEdit();

        bool TakeOpenRequest();

        void SetScreenOpen(bool open);
    }

    internal sealed class PanelApp
    {
        public PanelApp(string version, Func<UpdateStatus> update, Action installUpdate)
        {
            Version = version;
            Update = update;
            InstallUpdate = installUpdate;
        }

        public string Version { get; }
        public Func<UpdateStatus> Update { get; }
        public Action InstallUpdate { get; }
    }

    internal readonly struct PanelResponse
    {
        public PanelResponse(int status, string type, byte[] body)
        {
            Status = status;
            Type = type;
            Body = body ?? Array.Empty<byte>();
        }

        public int Status { get; }
        public string Type { get; }
        public byte[] Body { get; }

        public static PanelResponse Empty(int status) => new PanelResponse(status, null, null);
    }

    internal sealed class PanelSite
    {
        private const string Json = "application/json; charset=utf-8";
        private static readonly Lazy<byte[]> Script = new Lazy<byte[]>(LoadScript);

        private readonly SettingsHub _hub;
        private readonly PanelApp _app;
        private readonly IPanelLink _link;

        public PanelSite(SettingsHub hub, PanelApp app, IPanelLink link)
        {
            _hub = hub;
            _app = app;
            _link = link;
        }

        public PanelResponse Handle(string method, string path, IReadOnlyDictionary<string, string> query, byte[] body)
        {
            switch (method + " " + path)
            {
                case "GET tab.js":
                    return new PanelResponse(200, "application/javascript; charset=utf-8", ScriptWithText());
                case "GET state":
                    if (query.TryGetValue("locale", out var locale)) _hub.FollowGameLocale(locale);
                    return State(query.ContainsKey("open"));
                case "GET icons":
                    var icons = PanelIcons.Load();
                    return icons == null ? PanelResponse.Empty(204) : new PanelResponse(200, "application/octet-stream", icons);
                case "GET picture":
                    var picture = query.TryGetValue("id", out var feature) ? PanelPictures.Load(feature) : null;
                    return picture == null ? PanelResponse.Empty(404) : new PanelResponse(200, "image/jpeg", picture);
                case "POST set":
                    return Parse(body, Set);
                case "POST action":
                    return Parse(body, Act);
                case "POST log":
                    AppLog.Warn("settings tab: " + Encoding.UTF8.GetString(body).ReplaceLineEndings(" "));
                    return PanelResponse.Empty(204);
                default:
                    return PanelResponse.Empty(404);
            }
        }

        private PanelResponse Parse(byte[] body, Func<JsonElement, bool> run)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.ValueKind != JsonValueKind.Object || !run(document.RootElement)) return PanelResponse.Empty(400);
            }
            catch (Exception error) when (error is JsonException || error is InvalidOperationException || error is FormatException)
            {
                return PanelResponse.Empty(400);
            }

            return State(false);
        }

        private bool Set(JsonElement request)
        {
            var kind = Text(request, "kind");
            var key = Text(request, "key");
            if (!request.TryGetProperty("value", out var value)) return false;
            switch (kind)
            {
                case "hud-visible":
                    _hub.SetHudVisible(value.GetBoolean());
                    return true;
                case "widget":
                case "flag":
                    return Change(PanelCatalog.SwitchEdit(kind, key, value.GetBoolean()));
                case "worker-style":
                    return Change(SettingsEdit.SetWorkerCountStyle(value.GetString()));
                case "icon-size":
                    return Change(SettingsEdit.SetIconSize(key, value.GetString()));
                case "countdown":
                    return Change(SettingsEdit.SetCompletionCountdownSeconds(value.GetInt32()));
                case "language":
                    return Change(SettingsEdit.SetLanguage(value.GetString()));
                case "start-game":
                    return Change(SettingsEdit.SetStarCraftStart(value.GetBoolean()));
                case "ability":
                    return Change(SettingsEdit.SetAbilityDisplayMode(key, value.GetString()));
                case "ability-place":
                    return Change(SettingsEdit.SetAbilityDisplayPlace(value.GetString()));
                case "target-place":
                    return Change(SettingsEdit.SetTargetHighlightPlace(value.GetString()));
                case PanelCatalog.ItemShown:
                case PanelCatalog.ItemAvailable:
                case PanelCatalog.ItemCompletion:
                    return Change(PanelCatalog.ItemEdit(kind, Keys(request), value.GetBoolean()));
                case PanelCatalog.SpellTimer:
                case PanelCatalog.BurrowedUnit:
                    return Change(PanelCatalog.ListEdits(kind, Keys(request), value.GetBoolean()));
                default:
                    return false;
            }
        }

        private bool Act(JsonElement request)
        {
            switch (Text(request, "name"))
            {
                case "edit":
                    return _link.BeginLayoutEdit();
                case "reset":
                    _hub.SetHudVisible(true);
                    _hub.Apply(SettingsEdit.ResetToDefaults());
                    return true;
                case "screen":
                    if (!request.TryGetProperty("open", out var open)) return false;
                    _link.SetScreenOpen(open.GetBoolean());
                    return true;
                case "update":
                    if (_app.InstallUpdate == null || _app.Update().Kind != UpdateKind.Optional) return false;
                    _app.InstallUpdate();
                    return true;
                default:
                    return false;
            }
        }

        private bool Change(SettingsEdit edit)
        {
            if (edit == null || !edit.HasTarget) return false;
            _hub.Apply(edit);
            return true;
        }

        private bool Change(SettingsEdit[] edits)
        {
            if (edits == null || edits.Length == 0) return false;
            foreach (var edit in edits)
            {
                if (edit == null || !edit.HasTarget) return false;
            }

            _hub.Apply(edits);
            return true;
        }

        private PanelResponse State(bool takeOpen)
        {
            var layout = _hub.Snapshot;
            var state = _link.State;
            var buffer = new MemoryStream();
            using (var w = new Utf8JsonWriter(buffer))
            {
                w.WriteStartObject();
                w.WriteString("lang", layout.Language);
                WriteText(w);
                WriteStatus(w, state);
                if (takeOpen && _link.TakeOpenRequest()) w.WriteBoolean("open", true);
                w.WriteBoolean("match", state.Phase == LinkPhase.InMatch);
                w.WriteNumber("race", PanelCatalog.RaceIndex(_link.Race));
                w.WriteBoolean("icons", PanelIcons.Ready);
                WriteGeneral(w, layout);
                PanelCatalog.WriteCategories(w, layout);
                WriteActions(w, state);
                w.WriteEndObject();
            }

            return new PanelResponse(200, Json, buffer.ToArray());
        }

        private static void WriteText(Utf8JsonWriter w)
        {
            w.WriteStartObject("text");
            WriteTextEntries(w);
            w.WriteEndObject();
        }

        private static void WriteTextEntries(Utf8JsonWriter w)
        {
            w.WriteString("tab", "Malco");
            w.WriteString("hotkey", "M");
            w.WriteString("generalKey", "G");
            w.WriteString("closeKey", "O");
            Text(w, "title", "Malco settings");
            Text(w, "open", "Open Malco settings");
            Text(w, "close", "Close");
            Text(w, "back", "Back");
            Text(w, "search", "Find a display, unit, or upgrade");
            Text(w, "noMatch", "No matches.");
            Text(w, "iconsLoading", "Preparing icons.");
            Text(w, "all", "All");
            Text(w, "general", "General");
            Text(w, "allOn", "All on");
            Text(w, "allOff", "All off");
            Text(w, "reset", "Restore defaults");
            Text(w, "resetTitle", "Restore all Malco settings?");
            Text(w, "resetBody", "All Malco settings go back to how they were at first.");
            Text(w, "resetConfirm", "Restore Malco settings");
            Text(w, "cancel", "Cancel");
            Text(w, "language", "Language");
            Text(w, "paneLanguage", "Malco language");
            Text(w, "hudVisible", "Show HUD");
            Text(w, "hudVisibleHint", "Turning this off hides every display until Malco starts again.");
            Text(w, "startGame", "Start StarCraft with Malco");
            Text(w, "startGameHint", "When StarCraft is not running as Malco starts, Malco asks Battle.net to start it.");
            Text(w, "featureOff", "Off, so these do not show.");
            Text(w, "offline", "Malco is not responding. Trying again.");
        }

        private static void Text(Utf8JsonWriter w, string name, string english) => w.WriteString(name, UiText.Get(english));

        private static byte[] ScriptWithText()
        {
            var buffer = new MemoryStream();
            buffer.Write(Encoding.ASCII.GetBytes("window.__malcoText="));
            using (var w = new Utf8JsonWriter(buffer))
            {
                w.WriteStartObject();
                WriteTextEntries(w);
                w.WriteEndObject();
            }

            buffer.Write(Encoding.ASCII.GetBytes(";\n"));
            buffer.Write(Script.Value);
            return buffer.ToArray();
        }

        private void WriteStatus(Utf8JsonWriter w, MatchState state)
        {
            w.WriteString("status", "Malco " + _app.Version + "  ·  " + StatusText.Title(state));
            var update = _app.Update();
            if (update.Kind == UpdateKind.None) return;
            w.WriteStartObject("update");
            if (update.Kind == UpdateKind.Optional && _app.InstallUpdate != null)
            {
                w.WriteString("label", string.Format(UiText.Get("Install update ({0})"), update.Version));
                w.WriteString("action", "update");
            }
            else
            {
                w.WriteString("label", update.Kind == UpdateKind.Required ? UiText.Get("A required update is available. It installs after the match") : "Malco " + update.Version);
            }

            w.WriteEndObject();
        }

        private void WriteGeneral(Utf8JsonWriter w, HudLayoutSnapshot layout)
        {
            w.WriteStartObject("hud");
            PanelCatalog.Set(w, "hud-visible", null);
            w.WriteBoolean("value", _hub.HudVisible);
            w.WriteEndObject();
            w.WriteStartObject("start");
            PanelCatalog.Set(w, "start-game", null);
            w.WriteBoolean("value", layout.StartStarCraft);
            w.WriteEndObject();
            w.WritePropertyName("language");
            PanelCatalog.Choice(w, null, "language", null, layout.Language,
                (MalcoPreferenceValues.English, "English"),
                (MalcoPreferenceValues.Korean, "한국어"));
        }

        private void WriteActions(Utf8JsonWriter w, MatchState state)
        {
            w.WriteStartArray("actions");
            var canEdit = state.Phase == LinkPhase.InMatch;
            Button(w, UiText.Get("Edit HUD layout"), "edit", "H", canEdit ? null : UiText.Get("Available during a match or replay."));
            w.WriteEndArray();
        }

        private static void Button(Utf8JsonWriter w, string label, string action, string hotkey, string disabledReason)
        {
            w.WriteStartObject();
            w.WriteString("label", label);
            w.WriteString("action", action);
            w.WriteString("hotkey", hotkey);
            if (disabledReason != null) w.WriteString("disabled", disabledReason);
            w.WriteEndObject();
        }

        private static string Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static string[] Keys(JsonElement request)
        {
            if (!request.TryGetProperty("keys", out var keys) || keys.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
            var result = new string[keys.GetArrayLength()];
            var index = 0;
            foreach (var key in keys.EnumerateArray()) result[index++] = key.GetString();
            return result;
        }

        private static byte[] LoadScript()
        {
            using var stream = typeof(PanelSite).Assembly.GetManifestResourceStream("Malco.Panel.tab.js");
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }
    }
}
