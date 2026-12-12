using System;
using System.Collections.Generic;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene
{
    internal sealed class LayoutSample
    {
        private const int SampleWorkers = 24;
        private const int SampleIdle = 2;
        private static readonly double[] FinishingSeconds = { 2.2d, 3.4d, 4.6d };

        private GameSnapshot _sample;

        public GameSnapshot For(GameSnapshot game)
        {
            var race = game.Race == Race.Unknown ? Race.Terran : game.Race;
            if (_sample != null && _sample.Race == race && _sample.LocalPlayerId == game.LocalPlayerId) return _sample;
            _sample = Build(game, race, Math.Max(0, game.LocalPlayerId));
            return _sample;
        }

        private static GameSnapshot Build(GameSnapshot game, Race race, int player)
        {
            var units = new List<UnitCount>();
            var count = 0;
            foreach (var unit in TechTreeCatalog.GetDisplayUnits(race))
            {
                if (BwapiBroodWarTables.IsWorkerUnitId(unit.UnitId)) continue;
                var item = unit.ToUnitCount();
                item.Count = 1 + count++ % 4 * 3;
                units.Add(item);
            }

            var buildings = new List<UnitCount>();
            var completed = new List<UpgradeState>();
            var available = new List<UpgradeState>();
            var researches = new List<TechTreeItem>();
            foreach (var branch in TechTreeCatalog.GetRaceCatalog(race).Branches)
            {
                buildings.Add(branch.Building.ToUnitCount());
                foreach (var research in branch.Items)
                {
                    if (!research.SupportsAvailableAlert) continue;
                    researches.Add(research);
                    var maxLevel = game.MaxLevelOf(research.UpgradeIndex);
                    var done = research.ToUpgradeState(maxLevel);
                    done.IsComplete = true;
                    done.Level = done.MaxLevel;
                    completed.Add(done);
                    var open = research.ToUpgradeState(maxLevel);
                    open.IsAvailable = true;
                    available.Add(open);
                }
            }

            for (var index = 0; index < FinishingSeconds.Length && index < researches.Count; index++)
            {
                var running = researches[index].ToUpgradeState(game.MaxLevelOf(researches[index].UpgradeIndex));
                running.IsInProgress = true;
                running.SecondsRemainingPrecise = FinishingSeconds[index];
                running.SecondsRemaining = (int)Math.Ceiling(FinishingSeconds[index]);
                running.ProgressPercent = 100d - 10d * (index + 1);
                completed.Add(running);
            }

            return new GameSnapshot(true, race, player, SampleWorkers, SampleIdle,
                units, buildings, null, null, completed, available, null)
            {
                UpgradeMaxRepeats = game.UpgradeMaxRepeats,
                TechEnergyCost = game.TechEnergyCost,
                UnitTypes = game.UnitTypes
            };
        }
    }
}
