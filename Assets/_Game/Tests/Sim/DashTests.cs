using System;
using System.Linq;
using NUnit.Framework;

namespace Emberveil.Sim.Tests
{
    /// <summary>Dashes go through walls up to 2.5 m thick, at marked spots only.</summary>
    public class DashTests
    {
        const int Orrin = 0, Brakka = 1, Sable = 2, Tamsin = 4;

        static MatchSim Duel(int mine, int player = 0) =>
            new MatchSim(new MatchConfig { Teams = new[] { new[] { mine }, new[] { Orrin } }, PlayerSlot = player });

        static bool IsWall(Vec2 p, int phase) => MapGrid.KindOf(MapGrid.IndexOf(p), phase) == GroundKind.Wall;

        /// <summary>Uses the hero's own dash from a point and returns where it lands.</summary>
        static Vec2 Dash(int hero, Vec2 from, Vec2 aim, int phase = 0)
        {
            var sim = Duel(hero);
            Unit u = sim.Heroes[0];
            u.Level = 4;
            sim.Nav.Phase = phase;
            u.Position = from;
            int slot = Array.FindIndex(u.Hero.Abilities, a => a.Kind == AbilityKind.Dash);
            u.Input.CastSlot = slot;
            u.Input.Aim = aim;
            for (int i = 0; i < 30; i++)
            {
                sim.Step();
                if (sim.Events.Any(e => e.Type == SimEventType.DashEnd && e.Source == u.Id)) return u.Position;
            }
            throw new AssertionException("the dash never ended");
        }

        [Test]
        public void EveryMarkedSpotCrossesOneThinWallBetweenOpenGround()
        {
            Assert.IsNotEmpty(MapLayout.DashSpots);
            foreach (var spot in MapLayout.DashSpots)
                for (int phase = 0; phase < 2; phase++)
                {
                    Assert.IsTrue(MapLayout.IsGround(spot.A, phase) && MapLayout.IsGround(spot.B, phase), $"{spot.A} to {spot.B} does not join open ground");
                    float thick = 0f, length = Vec2.Distance(spot.A, spot.B);
                    for (float d = 0f; d < length; d += 0.05f) if (MapLayout.KindAt(Vec2.Lerp(spot.A, spot.B, d / length), phase) == GroundKind.Wall) thick += 0.05f;
                    Assert.Greater(thick, 1f, $"no wall between {spot.A} and {spot.B}");
                    Assert.LessOrEqual(thick, MapLayout.MaxDashWall, $"the wall between {spot.A} and {spot.B} is too thick");
                }
        }

        [Test]
        public void DashSpotsMirrorBetweenTeams()
        {
            foreach (var spot in MapLayout.DashSpots)
                Assert.IsTrue(MapLayout.DashSpots.Any(s => s.A.Equals(new Vec2(-spot.A.X, spot.A.Y)) && s.B.Equals(new Vec2(-spot.B.X, spot.B.Y))), $"{spot.A}");
        }

        [TestCase(Brakka)]
        [TestCase(Sable)]
        [TestCase(Tamsin)]
        public void EveryDashGetsThroughAtEveryMarkedSpotBothWays(int hero)
        {
            foreach (var spot in MapLayout.DashSpots)
                foreach (var (from, to) in new[] { (spot.A, spot.B), (spot.B, spot.A) })
                    Assert.Less(Vec2.Distance(Dash(hero, from, to - from), to), 0.6f, $"from {from} to {to}");
        }

        [Test]
        public void AWallStopsADashEverywhereElse()
        {
            // The same thin wall of the Vault, but beside the marked spot.
            Vec2 end = Dash(Brakka, new Vec2(-23.5f, -12f), new Vec2(0f, -5f));
            Assert.Greater(end.Y, -13.5f, "through the Vault's wall beside the spot");
            // A thick wall of the middle lane.
            end = Dash(Brakka, new Vec2(-31f, 6f), new Vec2(0f, 6f));
            Assert.Less(end.Y, 8f, "through a thick wall");
            Assert.Greater(end.Y, 6f, "it should still reach the wall");
        }

        [Test]
        public void NoDashFromAnywhereCrossesAnUnmarkedWall()
        {
            var random = new Random(5);
            var grid = new NavGrid();
            int crossed = 0, stopped = 0;
            for (int i = 0; i < 60000; i++)
            {
                grid.Phase = i % 2;
                var from = new Vec2((float)random.NextDouble() * 120f - 60f, (float)random.NextDouble() * 90f - 45f);
                if (!grid.IsWalkable(from)) continue;
                double angle = random.NextDouble() * Math.PI * 2;
                var way = new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle));
                Vec2 end = grid.DashEnd(from, way, 6.5f);
                Assert.IsTrue(grid.IsWalkable(end), $"{end} is not on ground");
                float flown = Vec2.Distance(from, end), wall = 0f, unmarked = 0f;
                for (float d = 0f; d < flown; d += 0.05f)
                {
                    Vec2 p = from + way * d;
                    if (!IsWall(p, grid.Phase)) continue;
                    wall += 0.05f;
                    if (!MapLayout.OnDashSpot(p)) unmarked += 0.05f;
                }
                // The rule looks every 0.1 m, so it may brush the corner of a wall by about that much.
                Assert.LessOrEqual(unmarked, 0.21f, $"from {from} to {end} through an unmarked wall");
                Assert.LessOrEqual(wall, MapLayout.MaxDashWall + 0.15f, $"from {from} to {end}");
                if (wall > 0.2f) crossed++;
                if (flown < 6f) stopped++;
            }
            Assert.Greater(crossed, 20, "no dash crossed a marked spot");
            Assert.Greater(stopped, 1000);
        }

        [Test]
        public void AClosedGateStopsADashAndAnOpenOneDoesNot()
        {
            Vec2 from = new Vec2(0f, -11.5f), aim = new Vec2(0f, -5f);
            Assert.Greater(Dash(Brakka, from, aim, 0).Y, -13.5f, "through the closed gate");
            Assert.Less(Dash(Brakka, from, aim, 1).Y, -16f, "the open gate stopped it");
        }

        [Test]
        public void ADashStillCrossesTheChasm()
        {
            // At night no bridge joins the forest to the island of the Maw.
            Vec2 bank = new Vec2(-10.8f, 24f);
            Assert.Greater(Dash(Brakka, bank, new Vec2(6.5f, 0f), 1).X, -6.3f);
        }

        /// <summary>A bot north of the Vault goes for someone inside, too far away to leap at, through the wall instead of around to a door.</summary>
        [TestCase(BotLevel.Hard, true)]
        [TestCase(BotLevel.Easy, false)]
        public void BotsTakeTheShortWayThroughAMarkedSpot(BotLevel level, bool expected)
        {
            var sim = new MatchSim(new MatchConfig { Teams = new[] { new[] { Orrin }, new[] { Brakka } }, PlayerSlot = 0, BotLevels = new[] { level, level } });
            Unit prey = sim.Heroes[0], bot = sim.Heroes[1];
            bot.Position = new Vec2(21f, -11f);
            bool crossed = false;
            for (int i = 0; i < 45 && !crossed; i++)
            {
                prey.Position = new Vec2(21f, -21.5f);
                prey.Hp = prey.Stats.Health * 0.5f;
                prey.VisibleTo[1] = true;
                sim.Step();
                crossed = sim.Events.Any(e => e.Type == SimEventType.DashEnd && e.Source == bot.Id) && bot.Position.Y < -14.5f;
            }
            Assert.AreEqual(expected, crossed);
        }

        [Test]
        public void BotsDoNotLeapAtSomeoneBehindAnUnmarkedWall()
        {
            var sim = new MatchSim(new MatchConfig { Teams = new[] { new[] { Orrin }, new[] { Brakka } }, PlayerSlot = 0, BotLevels = new[] { BotLevel.Hard, BotLevel.Hard } });
            Unit prey = sim.Heroes[0], bot = sim.Heroes[1];
            for (int i = 0; i < 90; i++)
            {
                // Seen, close enough for the leap, and on the other side of a thick wall.
                prey.Position = new Vec2(31f, 5.8f);
                bot.Position = new Vec2(31f, 10.2f);
                prey.VisibleTo[1] = true;
                sim.Step();
                Assert.IsFalse(sim.Events.Any(e => e.Type == SimEventType.Cast && e.Source == bot.Id && e.Index == 0), "leapt at the wall");
            }
        }
    }
}
