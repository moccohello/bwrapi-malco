using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Malco.Configuration;
using Malco.Configuration.Models;
using Malco.Link;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class GameStartContractTests
    {
        [Fact]
        public void TheChoiceIsOnUntilSavedOff()
        {
            var directory = Path.Combine(Path.GetTempPath(), "malco-game-start-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, "hud-layout.json");
                var store = new HudLayoutFileStore(path);
                Assert.Equal(LayoutSaveStatus.Saved, store.Save(HudLayoutSnapshot.FromLayout(HudLayoutConfig.CreateDefault())).Status);
                var saved = File.ReadAllText(path);
                var before = Regex.Replace(saved, ",?\\s*\"StartStarCraft\":\\s*true", string.Empty);
                Assert.NotEqual(saved, before);
                File.WriteAllText(path, before);
                var loaded = store.Load();
                Assert.Equal(LayoutLoadStatus.Loaded, loaded.Status);
                Assert.True(loaded.Layout.StartStarCraft);

                loaded.Layout.StartStarCraft = false;
                Assert.Equal(LayoutSaveStatus.Saved, store.Save(HudLayoutSnapshot.FromLayout(loaded.Layout)).Status);
                Assert.False(store.Load().Layout.StartStarCraft);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Fact]
        public void AsksAtOnceThenEveryFiveSecondsSixTimesInAll()
        {
            var asked = new List<long>();
            long now = 0;
            var start = GameStart.Once(() =>
            {
                asked.Add(now);
                return true;
            });

            for (now = 1000; now <= 61000; now += 1000) start.GameMissing(now);

            Assert.Equal(new long[] { 1000, 6000, 11000, 16000, 21000, 26000 }, asked);
        }

        [Fact]
        public void AGameThatWasSeenIsNotAskedForAgain()
        {
            var asks = 0;
            var start = GameStart.Once(() =>
            {
                asks++;
                return true;
            });

            start.GameMissing(1000);
            start.GameSeen();
            start.GameMissing(100000);

            Assert.Equal(1, asks);
        }

        [Fact]
        public void AnAskThatCannotBeMadeIsTheLast()
        {
            var asks = 0;
            var start = GameStart.Once(() =>
            {
                asks++;
                return false;
            });

            start.GameMissing(1000);
            start.GameMissing(100000);

            Assert.Equal(1, asks);
        }
    }
}
