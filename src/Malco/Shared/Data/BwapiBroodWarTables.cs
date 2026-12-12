using System;

namespace Malco.Data
{
    internal static class BwapiBroodWarTables
    {
        public const int UpgradeTypeLastDataIndex = 60;

        public const int TechTypeLastDataIndex = 45;

        private static readonly string[] UpgradeTypeNames =
        {
            "Terran_Infantry_Armor",
            "Terran_Vehicle_Plating",
            "Terran_Ship_Plating",
            "Zerg_Carapace",
            "Zerg_Flyer_Carapace",
            "Protoss_Ground_Armor",
            "Protoss_Air_Armor",
            "Terran_Infantry_Weapons",
            "Terran_Vehicle_Weapons",
            "Terran_Ship_Weapons",
            "Zerg_Melee_Attacks",
            "Zerg_Missile_Attacks",
            "Zerg_Flyer_Attacks",
            "Protoss_Ground_Weapons",
            "Protoss_Air_Weapons",
            "Protoss_Plasma_Shields",
            "U_238_Shells",
            "Ion_Thrusters",
            "Unused_Upgrade_18",
            "Titan_Reactor",
            "Ocular_Implants",
            "Moebius_Reactor",
            "Apollo_Reactor",
            "Colossus_Reactor",
            "Ventral_Sacs",
            "Antennae",
            "Pneumatized_Carapace",
            "Metabolic_Boost",
            "Adrenal_Glands",
            "Muscular_Augments",
            "Grooved_Spines",
            "Gamete_Meiosis",
            "Metasynaptic_Node",
            "Singularity_Charge",
            "Leg_Enhancements",
            "Scarab_Damage",
            "Reaver_Capacity",
            "Gravitic_Drive",
            "Sensor_Array",
            "Gravitic_Boosters",
            "Khaydarin_Amulet",
            "Apial_Sensors",
            "Gravitic_Thrusters",
            "Carrier_Capacity",
            "Khaydarin_Core",
            "Unused_Upgrade_45",
            "Unused_Upgrade_46",
            "Argus_Jewel",
            "Unused_Upgrade_48",
            "Argus_Talisman",
            "Unused_Upgrade_50",
            "Caduceus_Reactor",
            "Chitinous_Plating",
            "Anabolic_Synthesis",
            "Charon_Boosters",
            "Unused_Upgrade_55",
            "Unused_Upgrade_56",
            "Unused_Upgrade_57",
            "Unused_Upgrade_58",
            "Unused_Upgrade_59",
            "Upgrade_60"
        };

        private static readonly string[] TechTypeNames =
        {
            "Stim_Packs",
            "Lockdown",
            "EMP_Shockwave",
            "Spider_Mines",
            "Scanner_Sweep",
            "Tank_Siege_Mode",
            "Defensive_Matrix",
            "Irradiate",
            "Yamato_Gun",
            "Cloaking_Field",
            "Personnel_Cloaking",
            "Burrowing",
            "Infestation",
            "Spawn_Broodlings",
            "Dark_Swarm",
            "Plague",
            "Consume",
            "Ensnare",
            "Parasite",
            "Psionic_Storm",
            "Hallucination",
            "Recall",
            "Stasis_Field",
            "Archon_Warp",
            "Restoration",
            "Disruption_Web",
            "Unused_26",
            "Mind_Control",
            "Dark_Archon_Meld",
            "Feedback",
            "Optical_Flare",
            "Maelstrom",
            "Lurker_Aspect",
            "Unused_33",
            "Healing",
            "Unused_Tech_35",
            "Unused_Tech_36",
            "Unused_Tech_37",
            "Unused_Tech_38",
            "Unused_Tech_39",
            "Unused_Tech_40",
            "Unused_Tech_41",
            "Unused_Tech_42",
            "Unused_Tech_43",
            "None",
            "Nuclear_Strike"
        };

        private static readonly System.Collections.Generic.Dictionary<int, string> UnitTypes =
            new System.Collections.Generic.Dictionary<int, string>
            {
                { 0, "Marine" },
                { 1, "Ghost" },
                { 2, "Vulture" },
                { 3, "Goliath" },
                { 4, "Goliath Turret" },
                { 5, "Siege Tank" },
                { 6, "Siege Tank Turret" },
                { 7, "SCV" },
                { 8, "Wraith" },
                { 9, "Science Vessel" },
                { 10, "Gui Montag" },
                { 11, "Dropship" },
                { 12, "Battlecruiser" },
                { 13, "Spider Mine" },
                { 30, "Siege Tank" },
                { 31, "Siege Tank Turret" },
                { 32, "Firebat" },
                { 34, "Medic" },
                { 35, "Larva" },
                { 36, "Egg" },
                { 37, "Zergling" },
                { 38, "Hydralisk" },
                { 39, "Ultralisk" },
                { 40, "Broodling" },
                { 41, "Drone" },
                { 42, "Overlord" },
                { 43, "Mutalisk" },
                { 44, "Guardian" },
                { 45, "Queen" },
                { 46, "Defiler" },
                { 47, "Scourge" },
                { 50, "Infested Terran" },
                { 58, "Valkyrie" },
                { 59, "Cocoon" },
                { 60, "Corsair" },
                { 61, "Dark Templar" },
                { 62, "Devourer" },
                { 63, "Dark Archon" },
                { 64, "Probe" },
                { 65, "Zealot" },
                { 66, "Dragoon" },
                { 67, "High Templar" },
                { 68, "Archon" },
                { 69, "Shuttle" },
                { 70, "Scout" },
                { 71, "Arbiter" },
                { 72, "Carrier" },
                { 83, "Reaver" },
                { 84, "Observer" },
                { 97, "Lurker Egg" },
                { 103, "Lurker" },
                { 106, "Command Center" },
                { 107, "Comsat Station" },
                { 108, "Nuclear Silo" },
                { 109, "Supply Depot" },
                { 110, "Refinery" },
                { 111, "Barracks" },
                { 112, "Academy" },
                { 113, "Factory" },
                { 114, "Starport" },
                { 115, "Control Tower" },
                { 116, "Science Facility" },
                { 117, "Covert Ops" },
                { 118, "Physics Lab" },
                { 120, "Machine Shop" },
                { 122, "Engineering Bay" },
                { 123, "Armory" },
                { 124, "Missile Turret" },
                { 125, "Bunker" },
                { 130, "Infested Command Center" },
                { 131, "Hatchery" },
                { 132, "Lair" },
                { 133, "Hive" },
                { 134, "Nydus Canal" },
                { 135, "Hydralisk Den" },
                { 136, "Defiler Mound" },
                { 137, "Greater Spire" },
                { 138, "Queen's Nest" },
                { 139, "Evolution Chamber" },
                { 140, "Ultralisk Cavern" },
                { 141, "Spire" },
                { 142, "Spawning Pool" },
                { 143, "Creep Colony" },
                { 144, "Spore Colony" },
                { 146, "Sunken Colony" },
                { 149, "Extractor" },
                { 154, "Nexus" },
                { 155, "Robotics Facility" },
                { 156, "Pylon" },
                { 157, "Assimilator" },
                { 159, "Observatory" },
                { 160, "Gateway" },
                { 162, "Photon Cannon" },
                { 163, "Citadel of Adun" },
                { 164, "Cybernetics Core" },
                { 165, "Templar Archives" },
                { 166, "Forge" },
                { 167, "Stargate" },
                { 169, "Fleet Beacon" },
                { 170, "Arbiter Tribunal" },
                { 171, "Robotics Support Bay" },
                { 172, "Shield Battery" }
            };

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> UnknownUnitTypes =
            new System.Collections.Concurrent.ConcurrentDictionary<int, string>();

        public static string GetUnitName(int unitTypeId)
        {
            string info;
            if (UnitTypes.TryGetValue(unitTypeId, out info)) return info;
            if (UnknownUnitTypes.TryGetValue(unitTypeId, out info)) return info;
            info = "Unit " + unitTypeId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (UnknownUnitTypes.Count < 1024) UnknownUnitTypes[unitTypeId] = info;
            return info;
        }

        public static bool IsWorkerUnitId(int unitTypeId) =>
            unitTypeId is UnitIds.Scv or UnitIds.Drone or UnitIds.Probe;

        public static int CountedUnitType(int unitTypeId)
        {
            switch (unitTypeId)
            {
                case UnitIds.EdmundDukeSieged: return UnitIds.EdmundDuke;
                case UnitIds.SiegeTankSieged: return UnitIds.SiegeTank;
                case UnitIds.MutaliskCocoon: return UnitIds.Mutalisk;
                case UnitIds.LurkerEgg: return UnitIds.Hydralisk;
                default: return unitTypeId;
            }
        }

        public static double CalculateProgressPercent(int totalFrames, int remainingFrames)
        {
            if (totalFrames <= 0 || remainingFrames < 0)
            {
                return -1d;
            }

            return Math.Min(100d, Math.Max(0d, (totalFrames - remainingFrames) * 100d / totalFrames));
        }

        public static bool TryGetUpgradeIndex(string upgradeTypeName, out int index)
        {
            index = -1;
            if (string.IsNullOrEmpty(upgradeTypeName))
            {
                return false;
            }

            for (var i = 0; i < UpgradeTypeNames.Length; i++)
            {
                if (string.Equals(UpgradeTypeNames[i], upgradeTypeName, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    return true;
                }
            }

            return false;
        }

        public static bool TryGetTechIndex(string techTypeName, out int index)
        {
            index = -1;
            if (string.IsNullOrEmpty(techTypeName))
            {
                return false;
            }

            for (var i = 0; i < TechTypeNames.Length; i++)
            {
                if (string.Equals(TechTypeNames[i], techTypeName, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    return true;
                }
            }

            return false;
        }

        public static string GetUpgradeTypeName(int index)
        {
            if (index < 0 || index >= UpgradeTypeNames.Length)
            {
                return "?";
            }

            return UpgradeTypeNames[index];
        }

        public static string ResearchName(TechTreeItemKind kind, int id) =>
            kind == TechTreeItemKind.Upgrade ? GetUpgradeTypeName(id)
            : kind == TechTreeItemKind.Tech ? GetTechTypeName(id)
            : GetUnitName(id);

        public static string GetTechTypeName(int index)
        {
            if (index < 0 || index >= TechTypeNames.Length)
            {
                return "?";
            }

            return TechTypeNames[index];
        }
    }
}
