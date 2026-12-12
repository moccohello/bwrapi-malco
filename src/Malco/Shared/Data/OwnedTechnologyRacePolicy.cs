using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal static class OwnedTechnologyRacePolicy
    {
        private static readonly Race[] OtherRaceOrder = { Race.Zerg, Race.Protoss, Race.Terran };

        internal static int Bit(Race race) => 1 << (int)race;

        internal static void Resolve(Race primaryRace, int ownedRaces, List<Race> races)
        {
            races.Clear();
            AddRace(races, primaryRace);
            foreach (var race in OtherRaceOrder)
            {
                if ((ownedRaces & Bit(race)) != 0) AddRace(races, race);
            }

            if (races.Count == 0)
            {
                races.Add(Race.Unknown);
            }
        }

        private static void AddRace(List<Race> races, Race race)
        {
            if ((race == Race.Terran || race == Race.Zerg || race == Race.Protoss) &&
                !races.Contains(race))
            {
                races.Add(race);
            }
        }
    }
}
