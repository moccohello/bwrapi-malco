using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using BwrApi.Native;
using Malco.Configuration;
using Malco.Link;
using Malco.Models;
using Malco.Panel;
using Malco.Scene;
using Malco.Settings;
using Malco.Settings.Contracts;
using Malco.Settings.Controller;
using Malco.Updates;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class SettingsTabContractTests : IDisposable
    {
        private static readonly HttpClient Http = new HttpClient();
        private readonly string _path = Path.Combine(Path.GetTempPath(), "malco-tab-" + Guid.NewGuid().ToString("N") + ".json");
        private readonly HudLayoutFileStore _store;
        private readonly SettingsHub _hub;
        private readonly PanelServer _server;
        private readonly IdleLink _link = new IdleLink();

        public SettingsTabContractTests()
        {
            _store = new HudLayoutFileStore(_path);
            var controller = new SettingsController(HudLayoutConfig.CreateDefault());
            _hub = new SettingsHub(controller, _store, null, true);
            _server = new PanelServer(new PanelSite(_hub, new PanelApp("1.0.0", () => UpdateStatus.None, null), _link));
        }

        public void Dispose()
        {
            _server.Dispose();
            foreach (var file in new[] { _path, _path + ".tmp", _path + ".bak" })
            {
                if (File.Exists(file)) File.Delete(file);
            }
        }

        [Fact]
        public async Task SetRequestAppliesAndSaves()
        {
            var response = await Post("set", "{\"kind\":\"widget\",\"key\":\"workers\",\"value\":false}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(_hub.Snapshot.Widgets[HudWidgetRegistry.Workers].Enabled);
            Assert.False(new HudLayoutFileStore(_path).Load().Layout.Widgets[HudWidgetRegistry.Workers].Enabled);

            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"item-shown\",\"keys\":[\"unit:0\",\"unit:1\"],\"value\":false}")).StatusCode);
            var saved = new HudLayoutFileStore(_path).Load().Layout;
            Assert.False(saved.IsItemShown("unit:0"));
            Assert.False(saved.IsItemShown("unit:1"));

            Assert.Equal(HttpStatusCode.BadRequest, (await Post("set", "{\"kind\":\"nothing\",\"value\":true}")).StatusCode);
        }

        [Fact]
        public async Task ListsAndPlaceSetTheNewValues()
        {
            var storm = PanelCatalog.SpellKey("Psionic Storm");
            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"spell-timer\",\"keys\":[\"" + storm + "\"],\"value\":false}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"burrowed-unit\",\"keys\":[\"unit:41\",\"unit:103\"],\"value\":false}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"ability-place\",\"value\":\"both\"}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"countdown\",\"value\":10}")).StatusCode);
            var layout = _hub.Snapshot;
            Assert.Contains("Psionic Storm", layout.HiddenSpellTimers);
            Assert.Equal(new[] { 41, 103 }, layout.HiddenBurrowedUnitIds.OrderBy(id => id));
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.AbilityPlaceBoth, layout.AbilityDisplayPlace);
            Assert.Equal(10, layout.CompletionCountdownSeconds);

            Assert.Equal(HttpStatusCode.BadRequest, (await Post("set", "{\"kind\":\"burrowed-unit\",\"keys\":[\"unit:0\"],\"value\":false}")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post("set", "{\"kind\":\"spell-timer\",\"keys\":[\"tech:0\"],\"value\":false}")).StatusCode);

            using var state = await State("state", null);
            var countdown = Option(state, HudWidgetRegistry.UpgradeCompletionWarnings, "range");
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.CompletionWholeProgressSeconds, countdown.GetProperty("max").GetInt32());
            Assert.False(string.IsNullOrEmpty(countdown.GetProperty("last").GetString()));
        }

        [Fact]
        public async Task EveryHotkeyIsOneUniqueKey()
        {
            using var state = await State("state", null);
            var text = state.RootElement.GetProperty("text");
            var keys = state.RootElement.GetProperty("categories").EnumerateArray().Select(category => category.GetProperty("hotkey").GetString())
                .Concat(state.RootElement.GetProperty("actions").EnumerateArray().Select(action => action.GetProperty("hotkey").GetString()))
                .Concat(new[] { text.GetProperty("generalKey").GetString(), text.GetProperty("closeKey").GetString() }).ToArray();
            Assert.All(keys, key => Assert.Equal(1, key.Length));
            Assert.Equal(keys.Length, keys.Distinct().Count());
        }

        [Fact]
        public async Task ScreenNoticeReachesTheLink()
        {
            Assert.Equal(HttpStatusCode.OK, (await Post("action", "{\"name\":\"screen\",\"open\":true}")).StatusCode);
            Assert.True(_link.ScreenOpen);
            Assert.Equal(HttpStatusCode.OK, (await Post("action", "{\"name\":\"screen\",\"open\":false}")).StatusCode);
            Assert.False(_link.ScreenOpen);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post("action", "{\"name\":\"screen\"}")).StatusCode);
        }

        [Fact]
        public async Task StateCarriesEveryFeatureAndOption()
        {
            using var state = JsonDocument.Parse(await (await Get("state")).Content.ReadAsStringAsync());
            var sets = new HashSet<string>();
            var actions = new HashSet<string>();
            Collect(state.RootElement, sets, actions);

            foreach (var widget in HudWidgetRegistry.EditorFeatures()) Assert.Contains("widget:" + widget.Key, sets);
            foreach (var kind in new[] { "worker-style", "countdown", "language", "hud-visible", "start-game", "item-shown", "item-available", "item-completion", "ability-place", "target-place", "spell-timer", "burrowed-unit" })
            {
                Assert.Contains(sets, set => set.StartsWith(kind + ":", StringComparison.Ordinal));
            }

            foreach (var race in new[] { Race.Terran, Race.Zerg, Race.Protoss })
            {
                foreach (var unit in AbilityCatalog.ForRace(race)) Assert.Contains("ability:unit:" + unit.UnitId, sets);
            }

            Assert.Contains("edit", actions);
        }

        [Fact]
        public async Task OnlyUnitsWithEnergyOfferTheEnergyNumber()
        {
            using var state = await State("state", null);
            var energy = Configuration.Models.MalcoPreferenceValues.AbilityEnergy;
            var modes = Option(state, "abilities", "modes");
            Assert.Contains(energy, modes.GetProperty("words").EnumerateArray().Select(word => word.GetString()));
            var offers = new Dictionary<string, bool>();
            foreach (var race in modes.GetProperty("races").EnumerateArray())
            foreach (var unit in race.GetProperty("units").EnumerateArray())
            {
                offers[unit.GetProperty("set").GetProperty("key").GetString()] =
                    unit.GetProperty("choices").EnumerateArray().Any(choice => choice[0].GetString() == energy);
            }

            Assert.False(offers["unit:2"]);
            Assert.DoesNotContain("unit:5", offers.Keys);
            Assert.True(offers["unit:1"]);
            Assert.True(offers["unit:12"]);
        }

        [Fact]
        public async Task AUnitCanShowSeveralAbilitiesAndHiddenClearsThem()
        {
            var ghost = AbilityCatalog.Find(1);
            var lastTech = ghost.Abilities[ghost.Abilities.Count - 1].Mode;
            var firstTech = ghost.Abilities[0].Mode;
            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"ability\",\"key\":\"unit:1\",\"value\":\"" + lastTech + ",energy," + firstTech + "\"}")).StatusCode);
            Assert.Equal("energy," + firstTech + "," + lastTech, await AbilityValue("unit:1"));

            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"ability\",\"key\":\"unit:1\",\"value\":\"hidden\"}")).StatusCode);
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.AbilityHidden, await AbilityValue("unit:1"));
        }

        private async Task<string> AbilityValue(string key)
        {
            using var state = await State("state", null);
            foreach (var race in Option(state, "abilities", "modes").GetProperty("races").EnumerateArray())
            foreach (var unit in race.GetProperty("units").EnumerateArray())
            {
                if (unit.GetProperty("set").GetProperty("key").GetString() == key) return unit.GetProperty("value").GetString();
            }

            return null;
        }

        [Fact]
        public async Task EveryAbilityChoiceHasANameAndAnIconInTheCache()
        {
            using var state = await State("state", null);
            var modes = Option(state, "abilities", "modes");
            var count = 0;
            foreach (var race in modes.GetProperty("races").EnumerateArray())
            foreach (var unit in race.GetProperty("units").EnumerateArray())
            foreach (var choice in unit.GetProperty("choices").EnumerateArray())
            {
                if (choice.GetArrayLength() < 3) continue;
                Assert.False(string.IsNullOrWhiteSpace(choice[1].GetString()));
                Assert.Contains(choice[2].GetString(), PanelIcons.Keys);
                count++;
            }

            Assert.Equal(AbilityCatalog.ForRace(Race.Terran).Concat(AbilityCatalog.ForRace(Race.Zerg)).Concat(AbilityCatalog.ForRace(Race.Protoss))
                .Sum(unit => unit.Abilities.Count), count);
        }

        [Fact]
        public async Task ResetRestoresEveryDefaultAndShowsTheHud()
        {
            await Post("set", "{\"kind\":\"widget\",\"key\":\"workers\",\"value\":false}");
            await Post("set", "{\"kind\":\"icon-size\",\"key\":\"units\",\"value\":\"large\"}");
            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"icon-size\",\"key\":\"burrowed-unit-icons\",\"value\":\"small\"}")).StatusCode);
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.IconSmall, _hub.Snapshot.BurrowedIconSize);
            await Post("set", "{\"kind\":\"ability\",\"key\":\"unit:1\",\"value\":\"energy\"}");
            await Post("set", "{\"kind\":\"flag\",\"key\":\"spell-timers\",\"value\":false}");
            await Post("set", "{\"kind\":\"hud-visible\",\"value\":false}");
            await Post("set", "{\"kind\":\"start-game\",\"value\":false}");
            Assert.False(_hub.Snapshot.StartStarCraft);
            Assert.Equal(HttpStatusCode.OK, (await Post("set", "{\"kind\":\"target-place\",\"value\":\"both\"}")).StatusCode);
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.AbilityPlaceBoth, _hub.Snapshot.TargetHighlightPlace);

            Assert.Equal(HttpStatusCode.OK, (await Post("action", "{\"name\":\"reset\"}")).StatusCode);
            var defaults = Configuration.Models.HudLayoutSnapshot.FromLayout(HudLayoutConfig.CreateDefault());
            var layout = _hub.Snapshot;
            Assert.True(layout.Widgets[HudWidgetRegistry.Workers].Enabled);
            Assert.Equal(defaults.UnitIconSize, layout.UnitIconSize);
            Assert.True(layout.ShowSpellTimers);
            Assert.Equal(defaults.TargetHighlightPlace, layout.TargetHighlightPlace);
            Assert.Equal(defaults.BurrowedIconSize, layout.BurrowedIconSize);
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.AbilityModeFor(1, defaults.AbilityDisplayModes.TryGetValue("unit:1", out var mode) ? mode : null),
                await AbilityValue("unit:1"));
            Assert.True(_hub.HudVisible);
            Assert.True(layout.StartStarCraft);
        }

        [Fact]
        public async Task EachUnitHasOneTile()
        {
            using var state = await State("state", null);
            var tiles = new List<string>();
            foreach (var category in state.RootElement.GetProperty("categories").EnumerateArray())
            foreach (var feature in category.GetProperty("features").EnumerateArray())
            {
                if (feature.GetProperty("id").GetString() != HudWidgetRegistry.Units) continue;
                foreach (var race in feature.GetProperty("options")[1].GetProperty("races").EnumerateArray())
                foreach (var group in race.GetProperty("groups").EnumerateArray())
                foreach (var item in group.GetProperty("items").EnumerateArray()) tiles.Add(item[0].GetString());
            }

            Assert.Contains("unit:5", tiles);
            Assert.Contains("unit:68", tiles);
            Assert.Contains("unit:63", tiles);

            Assert.DoesNotContain("unit:30", tiles);
            Assert.Equal(tiles.Count, tiles.Distinct().Count());
        }

        [Fact]
        public async Task IconsComeFromTheCache()
        {
            var atlas = PanelIcons.Pack(2, 1, new[] { new KeyValuePair<string, byte[]>("unit:0", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }) });
            PanelIcons.Save(atlas);
            try
            {
                var body = await (await Get("icons")).Content.ReadAsByteArrayAsync();
                var length = BitConverter.ToInt32(body, 0);
                using var head = JsonDocument.Parse(body.AsMemory(4, length));
                Assert.Equal("unit:0", head.RootElement.GetProperty("keys")[0].GetString());
                Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, body.Skip(4 + length).ToArray());
            }
            finally
            {
                File.Delete(PanelIcons.CachePath);
            }
        }

        private static JsonElement Option(JsonDocument state, string featureId, string type)
        {
            foreach (var category in state.RootElement.GetProperty("categories").EnumerateArray())
            foreach (var feature in category.GetProperty("features").EnumerateArray())
            {
                if (feature.GetProperty("id").GetString() != featureId) continue;
                foreach (var option in feature.GetProperty("options").EnumerateArray())
                {
                    if (option.GetProperty("type").GetString() == type) return option.Clone();
                }
            }

            throw new InvalidOperationException(featureId + " has no " + type);
        }

        private async Task<JsonDocument> State(string path, string body)
        {
            var response = body == null ? await Get(path) : await Post(path, body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task TheTabScriptIsServed()
        {
            Assert.Equal(HttpStatusCode.OK, (await Get("tab.js")).StatusCode);
        }

        [Fact]
        public void DragFollowsThePointerPixelForPixel()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Units);
            Mouse(editor, BwrInputKind.MouseDown, start.X + 20, start.Y + 20);
            Mouse(editor, BwrInputKind.MouseMove, start.X + 20 + 100, start.Y + 20);
            Assert.Equal(start.X + 100, editor.Rect(HudWidgetRegistry.Units).X);
            Mouse(editor, BwrInputKind.MouseMove, start.X + 20 + 101, start.Y + 20 + 1);
            Mouse(editor, BwrInputKind.MouseUp, start.X + 20 + 101, start.Y + 20 + 1);

            var moved = editor.Rect(HudWidgetRegistry.Units);
            Assert.Equal(start.X + 101, moved.X);
            Assert.Equal(start.Width, moved.Width);
            var edit = Assert.Single(editor.Edits());
            Assert.Equal(HudWidgetRegistry.Units, edit.Key);
            Assert.Equal(SettingsEditKind.SetWidgetBounds, edit.Kind);
        }

        [Fact]
        public void DraggingAcrossAnotherPanelKeepsTheGrabOffset()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Units);
            var other = editor.Rect(HudWidgetRegistry.Buildings);
            var snap = (int)Math.Ceiling(SceneTokens.EditorSnapDistance * editor.Scale);
            Mouse(editor, BwrInputKind.MouseDown, start.X + 20, start.Y + 20);
            for (var dx = 1; dx <= 650; dx++)
            {
                Mouse(editor, BwrInputKind.MouseMove, start.X + 20 + dx, start.Y + 20);
                Assert.InRange(editor.Rect(HudWidgetRegistry.Units).X - (start.X + dx), -snap, snap);
            }

            Mouse(editor, BwrInputKind.MouseUp, start.X + 20 + 650, start.Y + 20);
            Assert.Equal(start.X + 650, editor.Rect(HudWidgetRegistry.Units).X);
            Assert.Equal(other, editor.Rect(HudWidgetRegistry.Buildings));
        }

        [Fact]
        public void DragNearTheEdgeSnapsToIt()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Units);
            var x = start.X + 10;
            var y = start.Y + 10;
            Mouse(editor, BwrInputKind.MouseDown, x, y);
            var targetLeft = 1280 - 8 - start.Width - 3;
            Mouse(editor, BwrInputKind.MouseUp, x + targetLeft - start.X, y);
            Assert.Equal(1280 - 8, editor.Rect(HudWidgetRegistry.Units).Right);
        }

        [Fact]
        public void CornerDragResizesWithTheTopLeftFixed()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            Mouse(editor, BwrInputKind.MouseDown, start.Right - 2, start.Bottom - 2);
            Mouse(editor, BwrInputKind.MouseMove, start.Right - 2 + 31, start.Bottom - 2 + 50);
            Mouse(editor, BwrInputKind.MouseUp, start.Right - 2 + 31, start.Bottom - 2 + 50);

            var resized = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.Equal(start.X, resized.X);
            Assert.Equal(start.Y, resized.Y);
            Assert.Equal(start.Width + 31, resized.Width);
            Assert.Equal(start.Height + 50, resized.Height);
            var edit = Assert.Single(editor.Edits());
            Assert.Equal(SettingsEditKind.SetWidgetBounds, edit.Kind);
        }

        [Fact]
        public void EdgeDragChangesOneSideOnly()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            var middle = start.Y + start.Height / 2;
            Mouse(editor, BwrInputKind.MouseDown, start.Right - 1, middle);
            Mouse(editor, BwrInputKind.MouseUp, start.Right - 1 + 60, middle + 40);

            var resized = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.Equal(start.X, resized.X);
            Assert.Equal(start.Width + 60, resized.Width);
            Assert.Equal(start.Height, resized.Height);
        }

        [Fact]
        public void ResizeStopsAtTheMinimum()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            Mouse(editor, BwrInputKind.MouseDown, start.Right - 2, start.Bottom - 2);
            Mouse(editor, BwrInputKind.MouseUp, start.X + 1, start.Y + 1);

            var resized = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.Equal(start.X, resized.X);
            Assert.Equal(start.Y, resized.Y);
            Assert.Equal((int)Math.Round(HudWidgetLayoutPolicy.MinimumWidth(HudWidgetRegistry.Buildings) * editor.Scale), resized.Width);
            Assert.Equal((int)Math.Round(HudWidgetLayoutPolicy.MinimumHeight(HudWidgetRegistry.Buildings) * editor.Scale), resized.Height);
        }

        [Fact]
        public void ArrowsMoveAndShiftArrowsResizeTheSelectedPanel()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            Click(editor, start);
            Key(editor, 0x27, true);
            Key(editor, 0x28, true);
            Key(editor, 0x28, true);
            var resized = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.Equal(start.X, resized.X);
            Assert.Equal(start.Width + 1, resized.Width);
            Assert.Equal(start.Height + 2, resized.Height);

            Key(editor, 0x27, false);
            Key(editor, 0x28, false);
            var moved = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.Equal(start.X + 1, moved.X);
            Assert.Equal(start.Y + 1, moved.Y);
            Assert.Equal(resized.Width, moved.Width);
            Assert.Equal(LayoutEditResult.Editing, editor.Result);
        }

        [Fact]
        public void WheelStepsTheIconSizeAndTheFrameFollows()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            var input = Input(BwrInputKind.MouseWheel, start.X + 5, start.Y + 5);
            input.Wheel = 120;
            editor.Handle(in input);

            Assert.True(editor.IsCurrentSize(HudWidgetRegistry.Buildings, EditorTool.Large));
            var grown = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.True(grown.Width > start.Width && grown.Height > start.Height);
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.IconLarge, editor.Layout().BuildingIconSize);

            editor.Handle(in input);
            Assert.Equal(grown.Width, editor.Rect(HudWidgetRegistry.Buildings).Width);

            input.Wheel = -120;
            editor.Handle(in input);
            editor.Handle(in input);
            Assert.True(editor.IsCurrentSize(HudWidgetRegistry.Buildings, EditorTool.Small));
            Assert.True(editor.Rect(HudWidgetRegistry.Buildings).Width < start.Width);

            var workers = editor.Rect(HudWidgetRegistry.Workers);
            var wheel = Input(BwrInputKind.MouseWheel, workers.X + 5, workers.Y + 5);
            wheel.Wheel = 120;
            editor.Handle(in wheel);
            Assert.Equal(workers.Width, editor.Rect(HudWidgetRegistry.Workers).Width);
        }

        [Fact]
        public void EscapeCancelsWithoutEdits()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Units);
            Mouse(editor, BwrInputKind.MouseDown, start.X + 5, start.Y + 5);
            Mouse(editor, BwrInputKind.MouseUp, start.X + 105, start.Y + 105);
            var key = Input(BwrInputKind.KeyDown, 0, 0);
            key.Key = 0x1B;
            editor.Handle(in key);
            Assert.Equal(LayoutEditResult.Cancelled, editor.Result);
        }

        [Fact]
        public void ToolbarButtonsFinishOrRestore()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Units);
            Mouse(editor, BwrInputKind.MouseDown, start.X + 5, start.Y + 5);
            Mouse(editor, BwrInputKind.MouseUp, start.X + 205, start.Y + 105);
            var buildings = editor.Rect(HudWidgetRegistry.Buildings);
            Mouse(editor, BwrInputKind.MouseDown, buildings.Right - 2, buildings.Bottom - 2);
            Mouse(editor, BwrInputKind.MouseUp, buildings.Right + 38, buildings.Bottom + 28);
            Assert.NotEqual(buildings.Width, editor.Rect(HudWidgetRegistry.Buildings).Width);
            Click(editor, editor.ButtonRect(EditorButton.Defaults));
            Assert.Empty(editor.Edits());
            Click(editor, editor.ButtonRect(EditorButton.Done));
            Assert.Equal(LayoutEditResult.Done, editor.Result);
        }

        [Fact]
        public void SelectedPanelTurnsOffAndChangesIconSizeInPlace()
        {
            var editor = Editor();
            Assert.True(editor.ToolRect(EditorTool.Toggle).IsEmpty);
            Click(editor, editor.Rect(HudWidgetRegistry.AvailableUpgrades));
            Click(editor, editor.ToolRect(EditorTool.Toggle));
            Click(editor, editor.ToolRect(EditorTool.Large));
            Assert.False(editor.IsEnabled(HudWidgetRegistry.AvailableUpgrades));
            Assert.True(editor.IsCurrentSize(HudWidgetRegistry.AvailableUpgrades, EditorTool.Large));
            Assert.Equal(Configuration.Models.MalcoPreferenceValues.IconLarge, editor.Layout().AvailableUpgradeIconSize);

            var edits = editor.Edits();
            Assert.Contains(edits, edit => edit.Kind == SettingsEditKind.SetWidgetEnabled && edit.Key == HudWidgetRegistry.AvailableUpgrades && !edit.BooleanValue);
            Assert.Contains(edits, edit => edit.Kind == SettingsEditKind.SetIconSize && edit.Key == HudWidgetRegistry.AvailableUpgrades && edit.StringValue == Configuration.Models.MalcoPreferenceValues.IconLarge);
            Assert.Contains(edits, edit => edit.Kind == SettingsEditKind.SetWidgetBounds && edit.Key == HudWidgetRegistry.AvailableUpgrades &&
                                           edit.Bounds.Width > HudWidgetRegistry.AvailableUpgradesWidget.Width);

            Click(editor, editor.Rect(HudWidgetRegistry.Workers));
            Assert.False(editor.ToolRect(EditorTool.Toggle).IsEmpty);
            Assert.True(editor.ToolRect(EditorTool.Small).IsEmpty);
        }

        [Fact]
        public void PanelsTheUserLeavesNeverMoveAndTheGameDrawsThemWhereTheEditorDoes()
        {
            var layout = HudLayoutConfig.CreateDefault();
            foreach (var key in LayoutEditor.Keys) layout.Widgets[key].Enabled = true;
            var editor = new LayoutEditor(Configuration.Models.HudLayoutSnapshot.FromLayout(layout));
            editor.Resize(960, 720, 574);
            var before = LayoutEditor.Keys.ToDictionary(key => key, key => editor.Rect(key));

            var units = before[HudWidgetRegistry.Units];
            Mouse(editor, BwrInputKind.MouseDown, units.X + 20, units.Y + 20);
            Mouse(editor, BwrInputKind.MouseUp, units.X + 20, units.Y + 220);
            Click(editor, editor.Rect(HudWidgetRegistry.Units));
            Click(editor, editor.ToolRect(EditorTool.Large));
            var buildings = before[HudWidgetRegistry.Buildings];
            Mouse(editor, BwrInputKind.MouseDown, buildings.X + 20, buildings.Y + 20);
            Mouse(editor, BwrInputKind.MouseUp, buildings.X + 20, buildings.Y + 300);

            var game = new SceneInput
            {
                Settings = new SceneSettings(true, editor.Layout()),
                RenderWidth = 960,
                RenderHeight = 720,
                ConsoleTop = 574,
            };
            foreach (var key in LayoutEditor.Keys)
            {
                var shown = editor.Rect(key);
                if (key != HudWidgetRegistry.Units && key != HudWidgetRegistry.Buildings) Assert.Equal(before[key], shown);
                Assert.True(WidgetPlacement.TryPlace(game, key, out var drawn));
                Assert.Equal((shown.X, shown.Y, shown.Width, shown.Height), (drawn.X, drawn.Y, drawn.Width, drawn.Height));
            }
        }

        [Fact]
        public void DefaultLayoutRestoresPlaceSizeIconSizeAndOnOffOfEveryPanel()
        {
            var fresh = Editor();
            var editor = Editor();
            Click(editor, editor.Rect(HudWidgetRegistry.Upgrades));
            Click(editor, editor.ToolRect(EditorTool.Toggle));
            Click(editor, editor.ToolRect(EditorTool.Large));
            var upgrades = editor.Rect(HudWidgetRegistry.Upgrades);
            Mouse(editor, BwrInputKind.MouseDown, upgrades.X + 10, upgrades.Y + 10);
            Mouse(editor, BwrInputKind.MouseUp, upgrades.X + 210, upgrades.Y + 110);
            Click(editor, editor.Rect(HudWidgetRegistry.Workers));
            Click(editor, editor.ToolRect(EditorTool.Toggle));

            Click(editor, editor.ButtonRect(EditorButton.Defaults));

            Assert.Empty(editor.Edits());
            foreach (var key in LayoutEditor.Keys)
            {
                Assert.Equal(fresh.Rect(key), editor.Rect(key));
                Assert.Equal(fresh.IsEnabled(key), editor.IsEnabled(key));
            }
        }

        [Fact]
        public void HeldArrowKeysSpeedUpAndStartOverAfterRelease()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            Click(editor, start);
            Key(editor, 0x27, false);
            for (var repeat = 0; repeat < 20; repeat++)
            {
                var held = new BwrInput { Kind = BwrInputKind.KeyDown, Key = 0x27, Repeat = 1 };
                editor.Handle(in held);
            }

            var fast = editor.Rect(HudWidgetRegistry.Buildings).X - start.X;
            Assert.True(fast > 21, "held keys move further than one pixel each");
            var up = new BwrInput { Kind = BwrInputKind.KeyUp, Key = 0x27 };
            editor.Handle(in up);
            Key(editor, 0x27, false);
            Assert.Equal(start.X + fast + 1, editor.Rect(HudWidgetRegistry.Buildings).X);
        }

        [Fact]
        public void OneTapOfAnArrowMovesOrResizesOnePixel()
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            Click(editor, start);
            var up = new BwrInput { Kind = BwrInputKind.KeyUp, Key = 0x27 };

            Key(editor, 0x27, false);
            editor.Handle(in up);
            Assert.Equal(start.X + 1, editor.Rect(HudWidgetRegistry.Buildings).X);

            Key(editor, 0x28, true);
            Assert.Equal(start.Height + 1, editor.Rect(HudWidgetRegistry.Buildings).Height);
            Assert.Equal(start.Y, editor.Rect(HudWidgetRegistry.Buildings).Y);
        }

        [Theory]
        [InlineData(-3)]
        [InlineData(-1)]
        [InlineData(0)]
        [InlineData(3)]
        public void TheRightAndBottomEdgesGrabAFewPixelsEitherSideOfTheLine(int offset)
        {
            var editor = Editor();
            var start = editor.Rect(HudWidgetRegistry.Buildings);
            var middleX = start.X + start.Width / 2;
            Mouse(editor, BwrInputKind.MouseDown, middleX, start.Bottom - 1 + offset);
            Mouse(editor, BwrInputKind.MouseUp, middleX + 30, start.Bottom - 1 + offset + 20);
            var bottom = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.Equal((start.X, start.Y, start.Width, start.Height + 20), (bottom.X, bottom.Y, bottom.Width, bottom.Height));

            var middleY = bottom.Y + bottom.Height / 2;
            Mouse(editor, BwrInputKind.MouseDown, bottom.Right - 1 + offset, middleY);
            Mouse(editor, BwrInputKind.MouseUp, bottom.Right - 1 + offset + 20, middleY + 30);
            var right = editor.Rect(HudWidgetRegistry.Buildings);
            Assert.Equal((bottom.X, bottom.Y, bottom.Width + 20, bottom.Height), (right.X, right.Y, right.Width, right.Height));

            Mouse(editor, BwrInputKind.MouseDown, right.X + 1, middleY);
            Mouse(editor, BwrInputKind.MouseUp, right.X + 21, middleY);
            Assert.Equal((right.X + 20, right.Width), (editor.Rect(HudWidgetRegistry.Buildings).X, editor.Rect(HudWidgetRegistry.Buildings).Width));
        }

        private static LayoutEditor Editor()
        {
            var editor = new LayoutEditor(Configuration.Models.HudLayoutSnapshot.FromLayout(HudLayoutConfig.CreateDefault()));
            editor.Resize(1280, 720, 574);
            return editor;
        }

        private static void Click(LayoutEditor editor, WidgetRect rect)
        {
            Mouse(editor, BwrInputKind.MouseDown, rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            Mouse(editor, BwrInputKind.MouseUp, rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        }

        private static void Mouse(LayoutEditor editor, BwrInputKind kind, int x, int y)
        {
            var input = Input(kind, x, y);
            editor.Handle(in input);
        }

        private static void Key(LayoutEditor editor, uint key, bool shift)
        {
            var input = new BwrInput { Kind = BwrInputKind.KeyDown, Key = key, Modifiers = shift ? (uint)BwrKeyAction.Shift : 0u };
            editor.Handle(in input);
        }

        private static BwrInput Input(BwrInputKind kind, int x, int y) =>
            new BwrInput { Kind = kind, Button = BwrButton.Left, RenderX = x, RenderY = y };

        private static void Collect(JsonElement element, HashSet<string> sets, HashSet<string> actions)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray()) Collect(item, sets, actions);
                return;
            }

            if (element.ValueKind != JsonValueKind.Object) return;
            if (element.TryGetProperty("set", out var set))
            {
                var key = set.TryGetProperty("key", out var value) ? value.GetString() : string.Empty;
                sets.Add(set.GetProperty("kind").GetString() + ":" + key);
            }

            if (element.TryGetProperty("action", out var action) && action.ValueKind == JsonValueKind.String) actions.Add(action.GetString());
            foreach (var property in element.EnumerateObject()) Collect(property.Value, sets, actions);
        }

        private Task<HttpResponseMessage> Get(string path) => Http.GetAsync(_server.BaseUrl + path);

        private Task<HttpResponseMessage> Post(string path, string body) =>
            Http.PostAsync(_server.BaseUrl + path, new StringContent(body, Encoding.UTF8, "text/plain"));

        private sealed class IdleLink : IPanelLink
        {
            public MatchState State => MatchState.NoGame;

            public Race Race => Race.Unknown;

            public bool BeginLayoutEdit() => false;

            public bool TakeOpenRequest() => false;

            public bool ScreenOpen { get; private set; }

            public void SetScreenOpen(bool open) => ScreenOpen = open;
        }
    }
}
