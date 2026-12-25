using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Emberveil.Sim.Tests
{
    /// <summary>What bots know and how they work together.</summary>
    public class BrainTests
    {
        static MatchSim Match(int seed, BotLevel level = BotLevel.Normal) =>
            new MatchSim(new MatchConfig { Seed = seed, BotLevels = new[] { level, level } });

        static void RunTo(MatchSim sim, float time) { while (sim.Time < time && sim.Winner < 0) sim.Step(); }

        [TestCase(0)]
        [TestCase(1)]
        public void PlacesAreOnGroundAndKnowTheTrueWalk(int phase)
        {
            var grid = new NavGrid { Phase = phase };
            var path = new List<Vec2>();
            foreach (var place in Places.All.Concat(Places.MawDoors).Concat(Places.CourtDoors))
            {
                if (!place.IsOpen(phase)) continue;
                Assert.IsTrue(grid.IsWalkable(place.Center), $"{place.Name} at {place.Center} is not on ground");
                foreach (var from in new[] { MapLayout.SpawnPoint(0), MapLayout.SpawnPoint(1), new Vec2(0f, 41f) })
                {
                    Assert.IsTrue(grid.FindPath(from, place.Center, path), $"no way to {place.Name}");
                    float walk = 0f;
                    Vec2 at = from;
                    foreach (var p in path) { walk += Vec2.Distance(at, p); at = p; }
                    Assert.AreEqual(walk, place.WalkFrom(from, phase), walk * 0.1f + 2f, $"{place.Name} from {from}");
                }
            }
        }

        [Test]
        public void ClosedDoorsCannotBeWalkedThrough()
        {
            foreach (var door in Places.MawDoors.Concat(Places.CourtDoors).Where(d => d.Phase >= 0))
            {
                Assert.IsFalse(float.IsInfinity(door.WalkFrom(MapLayout.SpawnPoint(0), door.Phase)), $"{door.Name} should be open");
                Assert.IsTrue(float.IsInfinity(door.WalkFrom(MapLayout.SpawnPoint(0), 1 - door.Phase)), $"{door.Name} should be closed");
            }
        }

        /// <summary>Plays the same match twice, changes a hidden hero in one of them, and expects the other team not to notice.</summary>
        [Test]
        public void BotsDoNotReadWhatTheyCannotSee()
        {
            int compared = 0;
            for (int i = 0; i < 8; i++)
            {
                MatchSim a = Match(40 + i), b = Match(40 + i);
                // Teams look around every third step, and the next one is such a step.
                int steps = 3 * (500 + i * 41) - 1;
                for (int n = 0; n < steps; n++) { a.Step(); b.Step(); }
                foreach (var spy in b.Heroes.Where(h => h.Team == 1 && h.Alive && !h.VisibleTo[0]))
                {
                    spy.Hp = spy.Stats.Health * 0.1f;
                    spy.Mana = 0f;
                    spy.Position = MapLayout.SpawnPoint(1) + new Vec2(0f, spy.HeroSlot - 7);
                    compared++;
                }
                a.Step();
                b.Step();
                foreach (var place in Places.All) Assert.AreEqual(a.BelievedDanger(0, place.Center), b.BelievedDanger(0, place.Center), $"Dawn knows more about {place.Name} than it saw");
                foreach (var hero in a.Heroes.Where(h => h.Team == 0))
                {
                    Unit twin = b.Heroes[hero.HeroSlot];
                    Assert.AreEqual(a.IntentOf(hero), b.IntentOf(twin), $"{hero.Hero.Name} changed plans");
                    Assert.AreEqual(hero.Input.Move, twin.Input.Move, $"{hero.Hero.Name} changed course");
                }
            }
            Assert.Greater(compared, 12, "too few hidden heroes to tell");
        }

        [Test]
        public void TeamsGatherBeforeTheCourtOpens()
        {
            int gathered = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var sim = Match(seed);
                RunTo(sim, MatchSim.FirstShiftAt - 1f);
                for (int team = 0; team < 2; team++)
                    if (sim.Heroes.Count(h => h.Alive && h.Team == team && Vec2.Distance(h.Position, MapLayout.ShrinePosition) < 18f) >= 2) gathered++;
            }
            Assert.GreaterOrEqual(gathered, 4, "at least half of the teams should be waiting at the door");
        }

        [Test]
        public void ATeamAgreesOnOneThingAtATime()
        {
            var sim = Match(7);
            int calls = 0;
            bool Together(string intent) => intent == "Court" || intent == "Maw" || intent == "Push" || intent == "Defend" || intent == "Hunt";
            while (sim.Time < 360f)
            {
                sim.Step();
                calls += sim.Events.Count(e => e.Type == SimEventType.TeamCall);
                if (sim.Time % 1f > MatchSim.Dt) continue;
                for (int team = 0; team < 2; team++)
                {
                    var intents = sim.Heroes.Where(h => h.Team == team && h.Alive).Select(sim.IntentOf).Where(Together).Distinct().ToList();
                    Assert.LessOrEqual(intents.Count, 1, string.Join(" and ", intents));
                }
            }
            Assert.Greater(calls, 6);
            Assert.Less(calls, 6 * 2 * 12, "teams change their mind too often");
        }
    }
}
