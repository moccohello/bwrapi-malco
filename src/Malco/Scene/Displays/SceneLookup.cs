using System;
using System.Collections.Generic;
using System.Globalization;
using Malco.Data;
using Malco.Localization;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal sealed class SceneLookup
    {
        private readonly Dictionary<(int Races, string Key), int> _order = new Dictionary<(int, string), int>();
        private readonly Dictionary<int, string> _unitKeys = new Dictionary<int, string>();

        private readonly Dictionary<int, string> _buildingKeys = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _stateKeys = new Dictionary<int, string>();
        private readonly Dictionary<(int Code, int Level), string> _names = new Dictionary<(int, int), string>();
        private readonly HashSet<(Race Race, TechTreeItemKind Kind)> _requested = new HashSet<(Race, TechTreeItemKind)>();
        private string _language;
        private IReadOnlyList<Race> _races = new[] { Race.Unknown };

        public int RaceSignature { get; private set; }

        public void Prepare(GameSnapshot snapshot)
        {
            if (!string.Equals(_language, UiText.CurrentLanguage, StringComparison.Ordinal))
            {
                _language = UiText.CurrentLanguage;
                _names.Clear();
            }

            _races = snapshot.Races;
            var signature = 0;
            for (var index = 0; index < _races.Count; index++) signature = signature * 5 + (int)_races[index] + 1;
            RaceSignature = signature;
        }

        public int Order(string key)
        {
            int order;
            if (_order.TryGetValue((RaceSignature, key), out order)) return order;
            order = TechTreeCatalog.GetDisplayOrder(_races, key);
            _order[(RaceSignature, key)] = order;
            return order;
        }

        public string UnitKey(int unitId) => Cached(_unitKeys, unitId, TechTreeItem.UnitKey);

        public string BuildingKey(int unitId) => Cached(_buildingKeys, unitId, TechTreeItem.BuildingKey);

        public string StateKey(UpgradeState state)
        {
            var code = state.Code;
            if (_stateKeys.TryGetValue(code, out var key)) return key;
            key = state.Kind == TechTreeItemKind.Upgrade ? TechTreeItem.UpgradeKey(state.Id)
                : state.Kind == TechTreeItemKind.Tech ? TechTreeItem.TechKey(state.Id)
                : TechTreeItem.UnitKey(state.Id);
            _stateKeys[code] = key;
            return key;
        }

        public string UpgradeName(UpgradeState state)
        {
            var level = state.ShowsLevel ? state.Level : 0;
            if (_names.TryGetValue((state.Code, level), out var name)) return name;
            var typeName = BwapiBroodWarTables.ResearchName(state.Kind, state.Id);
            name = UiText.GameName(state.Kind == TechTreeItemKind.Unit ? "Morph " + typeName : typeName);
            if (level > 0) name += " +" + level.ToString(CultureInfo.InvariantCulture);
            _names[(state.Code, level)] = name;
            return name;
        }

        public void RequestIcons(SceneInput input, ISceneResources resources)
        {
            for (var index = 0; index < _races.Count; index++)
            {
                var race = _races[index];
                if (race == Race.Unknown) continue;
                RequestIcons(race, TechTreeItemKind.Unit, null, resources);
                RequestIcons(race, TechTreeItemKind.Upgrade, input.UpgradeIcons, resources);
                RequestIcons(race, TechTreeItemKind.Tech, input.TechIcons, resources);
            }
        }

        public void ForgetIcons() => _requested.Clear();

        private void RequestIcons(Race race, TechTreeItemKind kind, ushort[] icons, ISceneResources resources)
        {
            if ((kind != TechTreeItemKind.Unit && icons == null) || !_requested.Add((race, kind))) return;
            if (kind == TechTreeItemKind.Unit)
            {
                foreach (var unit in TechTreeCatalog.GetDisplayUnits(race)) Request(resources, unit.UnitId);
            }

            foreach (var branch in TechTreeCatalog.GetRaceCatalog(race).Branches)
            {
                if (kind == TechTreeItemKind.Unit) Request(resources, branch.Building.UnitId);
                foreach (var item in branch.Items)
                {
                    if (item.Kind != kind) continue;
                    Request(resources, kind == TechTreeItemKind.Unit ? item.UnitId
                        : kind == TechTreeItemKind.Upgrade ? Icon(icons, item.UpgradeIndex)
                        : Icon(icons, item.TechIndex));
                }
            }
        }

        private static void Request(ISceneResources resources, int frame)
        {
            resources.CommandIcon(frame, IconArt.Shaded);
            resources.CommandIcon(frame, IconArt.Silhouette);
        }

        public static int IconFrame(UpgradeState state, SceneInput input) => state.Kind switch
        {
            TechTreeItemKind.Upgrade => Icon(input.UpgradeIcons, state.Id),
            TechTreeItemKind.Tech => Icon(input.TechIcons, state.Id),
            _ => state.Id
        };

        public static int EffectIconFrame(UnitEffect effect, SceneInput input) => Icon(input.TechIcons, effect.Tech);

        private static int Icon(ushort[] icons, int id) =>
            icons != null && id >= 0 && id < icons.Length ? icons[id] : -1;

        private static string Cached(Dictionary<int, string> cache, int id, Func<int, string> create)
        {
            string value;
            if (cache.TryGetValue(id, out value)) return value;
            value = create(id);
            cache[id] = value;
            return value;
        }
    }
}
