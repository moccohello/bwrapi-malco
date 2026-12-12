using System;
using System.Collections.Generic;
using System.Linq;
using Malco.Data;

namespace Malco.Models
{
    internal sealed class UnitAbilityDefinition
    {
        public UnitAbilityDefinition(int techId, string name, bool usesEnergy, bool requiresResearch = true)
        {
            TechId = techId;
            Name = name ?? string.Empty;
            UsesEnergy = usesEnergy;
            RequiresResearch = requiresResearch;
            Mode = "tech:" + techId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public int TechId { get; }
        public string Name { get; }
        public bool UsesEnergy { get; }
        public bool RequiresResearch { get; }
        public string Mode { get; }
    }

    internal sealed class SpellcasterDefinition
    {
        public SpellcasterDefinition(Race race, int unitId, params UnitAbilityDefinition[] abilities)
        {
            Race = race;
            UnitId = unitId;
            Name = BwapiBroodWarTables.GetUnitName(unitId);
            Abilities = Array.AsReadOnly(abilities ?? Array.Empty<UnitAbilityDefinition>());
        }

        public Race Race { get; }
        public int UnitId { get; }
        public string Name { get; }
        public IReadOnlyList<UnitAbilityDefinition> Abilities { get; }
    }

    internal static class AbilityCatalog
    {
        public const int TerranNuclearMissileUnitId = 14;

        private static readonly SpellcasterDefinition[] Definitions = new[]
        {
            new SpellcasterDefinition(Race.Terran, 1,
                new UnitAbilityDefinition(1, "Lockdown", true),
                new UnitAbilityDefinition(10, "Personnel Cloaking", true),
                new UnitAbilityDefinition(45, "Nuclear Strike", false, false)),
            new SpellcasterDefinition(Race.Terran, 2,
                new UnitAbilityDefinition(3, "Spider Mines", false)),
            new SpellcasterDefinition(Race.Terran, 8,
                new UnitAbilityDefinition(9, "Cloaking Field", true)),
            new SpellcasterDefinition(Race.Terran, 9,
                new UnitAbilityDefinition(6, "Defensive Matrix", true, false),
                new UnitAbilityDefinition(2, "EMP Shockwave", true),
                new UnitAbilityDefinition(7, "Irradiate", true)),
            new SpellcasterDefinition(Race.Terran, 12,
                new UnitAbilityDefinition(8, "Yamato Gun", true)),
            new SpellcasterDefinition(Race.Terran, 34,
                new UnitAbilityDefinition(24, "Restoration", true),
                new UnitAbilityDefinition(30, "Optical Flare", true)),
            new SpellcasterDefinition(Race.Terran, 107,
                new UnitAbilityDefinition(4, "Scanner Sweep", true, false)),
            new SpellcasterDefinition(Race.Zerg, 45,
                new UnitAbilityDefinition(13, "Spawn Broodlings", true),
                new UnitAbilityDefinition(17, "Ensnare", true),
                new UnitAbilityDefinition(18, "Parasite", true, false)),
            new SpellcasterDefinition(Race.Zerg, 46,
                new UnitAbilityDefinition(14, "Dark Swarm", true, false),
                new UnitAbilityDefinition(15, "Plague", true)),
            new SpellcasterDefinition(Race.Protoss, 60,
                new UnitAbilityDefinition(25, "Disruption Web", true)),
            new SpellcasterDefinition(Race.Protoss, 63,
                new UnitAbilityDefinition(29, "Feedback", true, false),
                new UnitAbilityDefinition(27, "Mind Control", true),
                new UnitAbilityDefinition(31, "Maelstrom", true)),
            new SpellcasterDefinition(Race.Protoss, 67,
                new UnitAbilityDefinition(19, "Psionic Storm", true),
                new UnitAbilityDefinition(20, "Hallucination", true)),
            new SpellcasterDefinition(Race.Protoss, 71,
                new UnitAbilityDefinition(21, "Recall", true),
                new UnitAbilityDefinition(22, "Stasis Field", true))
        };

        public static IEnumerable<SpellcasterDefinition> ForRace(Race race) =>
            Definitions.Where(item => item.Race == race);

        public static SpellcasterDefinition Find(int unitId)
        {
            for (var index = 0; index < Definitions.Length; index++)
            {
                if (Definitions[index].UnitId == unitId) return Definitions[index];
            }

            return null;
        }
    }
}
