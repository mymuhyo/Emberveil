using System;
using System.Linq;
using NUnit.Framework;

namespace Emberveil.Sim.Tests
{
    /// <summary>Watch stones, springs, runes, forest camps and the raised bases.</summary>
    public class SpotTests
    {
        const int Orrin = 0, Tamsin = 4;

        /// <summary>One hand-driven hero for Dawn and one for Dusk who only stands where the test puts them.</summary>
        static MatchSim Duel(int mine = Tamsin, int theirs = Orrin)
        {
            var sim = new MatchSim(new MatchConfig { Teams = new[] { new[] { mine }, new[] { theirs } }, PlayerSlot = 0 });
            sim.Heroes[1].Input.Move = Vec2.Zero;
            return sim;
        }

        /// <summary>Runs while holding both heroes at their places, or anywhere far away.</summary>
        static void Hold(MatchSim sim, float seconds, Vec2? dawn, Vec2? dusk, Action each = null)
        {
            for (int i = 0; i < seconds / MatchSim.Dt; i++)
            {
                sim.Heroes[0].Position = dawn ?? MapLayout.SpawnPoint(0);
                sim.Heroes[1].Position = dusk ?? MapLayout.SpawnPoint(1);
                sim.Step();
                each?.Invoke();
            }
        }

        static Spot First(MatchSim sim, SpotKind kind) => sim.Spots.First(s => s.Kind == kind && s.Position.X <= 0f);
        static Vec2 Beside(Spot spot, float gap = 1.5f) => spot.Position + new Vec2(0f, -gap);
        static bool Has(Unit u, BuffKind kind) => u.Buffs.Any(b => b.Kind == kind);

        [Test]
        public void SpotsAndCampsAreTheSameForBothSides()
        {
            Assert.AreEqual(12, MapLayout.Camps.Length);
            foreach (var camp in MapLayout.Camps)
                Assert.IsTrue(MapLayout.Camps.Any(c => c.Kind == camp.Kind && Vec2.Distance(c.Center, new Vec2(-camp.Center.X, camp.Center.Y)) < 0.01f), $"the camp at {camp.Center} has no twin");
            foreach (var spot in MapLayout.Spots)
                Assert.IsTrue(MapLayout.Spots.Any(s => s.Kind == spot.Kind && Vec2.Distance(s.Center, new Vec2(-spot.Center.X, spot.Center.Y)) < 0.01f), $"the {spot.Kind} at {spot.Center} has no twin");
        }

        // ---- Watch stones ------------------------------------------------------------------

        [Test]
        public void AStoneTurnsForWhoeverStandsBesideItAndThenHoldsForAWhile()
        {
            var sim = Duel();
            Spot stone = First(sim, SpotKind.Stone);
            Hold(sim, MatchSim.StoneTime * 0.6f, Beside(stone), null);
            Assert.AreEqual(-1, stone.Owner, "turned too early");
            Hold(sim, MatchSim.StoneTime * 0.6f, Beside(stone), null);
            Assert.AreEqual(0, stone.Owner);
            Hold(sim, MatchSim.StoneTime * 3f, null, Beside(stone));
            Assert.AreEqual(0, stone.Owner, "a fresh light should hold");
            Hold(sim, MatchSim.StoneSeal, null, null);
            Hold(sim, MatchSim.StoneTime * 1.2f, null, Beside(stone));
            Assert.AreEqual(1, stone.Owner);
        }

        [Test]
        public void AStoneWaitsWhileBothSidesStandAtIt()
        {
            var sim = Duel();
            Spot stone = First(sim, SpotKind.Stone);
            Hold(sim, MatchSim.StoneTime * 2f, Beside(stone), Beside(stone, -1.5f), () => { foreach (var h in sim.Heroes) h.Hp = h.Stats.Health; });
            Assert.AreEqual(-1, stone.Owner);
        }

        [Test]
        public void AStoneSeesForItsTeamButNotIntoTallGrass()
        {
            var sim = Duel();
            Spot stone = First(sim, SpotKind.Stone);
            Vec2 open = Enumerable.Range(0, 72).Select(i => stone.Position + new Vec2((float)Math.Cos(i * Math.PI / 36), (float)Math.Sin(i * Math.PI / 36)) * 7f)
                .First(p => sim.Nav.IsWalkable(p) && MapLayout.BrushAt(p) < 0 && MapGrid.HasSight(stone.Position, p, sim.Nav.Phase));
            Hold(sim, 1f, null, open);
            Assert.IsFalse(sim.Heroes[1].VisibleTo[0], "nobody looks there yet");
            Hold(sim, MatchSim.StoneTime * 1.2f, Beside(stone), null);
            Hold(sim, 1f, null, open);
            Assert.IsTrue(sim.Heroes[1].VisibleTo[0], "the stone should show it");
            Assert.IsTrue(sim.Watches(0, open));
            var grass = MapLayout.Brush.First(g => Vec2.Distance(g.Center, stone.Position) < MatchSim.StoneSight && g.Center.X < 0f);
            Hold(sim, 1f, null, grass.Center);
            Assert.IsFalse(sim.Heroes[1].VisibleTo[0], "tall grass should hide from stones");
        }

        // ---- Springs -----------------------------------------------------------------------

        [Test]
        public void ASpringHealsOnceAndFillsAgain()
        {
            var sim = Duel();
            Spot spring = First(sim, SpotKind.Spring);
            Unit u = sim.Heroes[0];
            Hold(sim, 1f, spring.Position, null);
            Assert.LessOrEqual(spring.ReadyAt, sim.Time, "a healthy hero should not use it up");
            u.Hp = u.Stats.Health * 0.3f;
            Hold(sim, 0.5f, spring.Position, null);
            Assert.Greater(u.HpFraction, 0.5f);
            float after = u.HpFraction;
            Hold(sim, 2f, spring.Position, null);
            Assert.Less(u.HpFraction, after + 0.08f, "it should be empty now");
            Hold(sim, MatchSim.SpringTime, null, null);
            Assert.LessOrEqual(spring.ReadyAt, sim.Time, "it should be full again");
        }

        [Test]
        public void ATeamOnlyKnowsASpringIsEmptyAfterLooking()
        {
            var sim = Duel();
            Spot spring = First(sim, SpotKind.Spring);
            Unit thief = sim.Heroes[1];
            thief.Hp = thief.Stats.Health * 0.3f;
            Hold(sim, 0.5f, null, spring.Position);
            Assert.Greater(spring.ReadyAt, sim.Time);
            Assert.AreEqual(spring.ReadyAt, spring.KnownReadyAt[1]);
            Assert.LessOrEqual(spring.KnownReadyAt[0], sim.Time, "Dawn was not there");
            Hold(sim, 0.5f, spring.Position + new Vec2(1f, 0f), null);
            Assert.AreEqual(spring.ReadyAt, spring.KnownReadyAt[0], "Dawn stands before the empty basin");
        }

        // ---- Runes -------------------------------------------------------------------------

        [Test]
        public void RunesRiseWithTheTideAndGoToWhoeverTouchesThemFirst()
        {
            var seen = new System.Collections.Generic.HashSet<RuneKind>();
            for (int seed = 1; seed < 9; seed++)
            {
                var sim = new MatchSim(new MatchConfig { Seed = seed, Teams = new[] { new[] { Tamsin }, new[] { Orrin } }, PlayerSlot = 0 });
                Spot rune = First(sim, SpotKind.Rune);
                Unit u = sim.Heroes[0];
                Assert.Greater(rune.ReadyAt, sim.Time, "no rune before the first tide");
                int risen = 0;
                while (rune.ReadyAt > sim.Time) { Hold(sim, 0.2f, null, null, () => risen += sim.Events.Count(e => e.Type == SimEventType.RuneRise)); }
                Assert.AreEqual(2, risen);
                Assert.IsFalse(rune.KnowsRune[0], "nobody has looked yet");
                u.Mana = 1f;
                float gold = u.Gold;
                Hold(sim, 0.2f, rune.Position, null);
                seen.Add(rune.Rune);
                Assert.Greater(rune.ReadyAt, sim.Time, "it should be taken");
                Assert.Greater(u.Gold, gold + 40f);
                switch (rune.Rune)
                {
                    case RuneKind.Swift: Assert.IsTrue(Has(u, BuffKind.Speed)); break;
                    case RuneKind.Fury: Assert.IsTrue(Has(u, BuffKind.Might)); break;
                    case RuneKind.Ward: Assert.IsTrue(Has(u, BuffKind.Shield)); break;
                    default: Assert.Greater(u.Mana, u.Stats.Mana * 0.95f); break;
                }
            }
            Assert.Greater(seen.Count, 2, "tides should bring different runes");
        }

        // ---- Forest camps ------------------------------------------------------------------

        static Unit[] Beasts(MatchSim sim, CampKind kind)
        {
            Vec2 home = MapLayout.Camps.First(c => c.Kind == kind && c.Center.X < 0f).Center;
            return sim.Units.Where(u => u.Alive && u.Kind == UnitKind.Camp && Vec2.Distance(u.Position, home) < 4f).ToArray();
        }

        [Test]
        public void PacksComeInPairsAndWakeTogether()
        {
            var sim = Duel();
            Hold(sim, 60f, null, null);
            Unit[] pack = Beasts(sim, CampKind.Pack);
            Assert.AreEqual(2, pack.Length);
            Assert.AreEqual(1, Beasts(sim, CampKind.Lone).Length);
            Assert.AreEqual(1, Beasts(sim, CampKind.Elder).Length);
            Unit u = sim.Heroes[0];
            Vec2 stand = pack[0].Position + new Vec2(-3f, 0f);
            var angry = new System.Collections.Generic.HashSet<int>();
            Hold(sim, 6f, stand, null, () =>
            {
                u.Input.Attack = true; u.Hp = u.Stats.Health;
                foreach (var e in sim.Events) if (e.Type == SimEventType.Damage && e.Target == u.Id) angry.Add(e.Source);
            });
            Assert.AreEqual(2, angry.Count, "both beasts should fight back");
        }

        [Test]
        public void TheEldersBlessingBurnsAndPassesToTheVictor()
        {
            var sim = Duel(Tamsin, Orrin);
            Hold(sim, 55f, null, null);
            Unit a = sim.Heroes[0], b = sim.Heroes[1], elder = Beasts(sim, CampKind.Elder)[0];
            Vec2 stand = elder.Position + new Vec2(-3f, 0f);
            elder.Hp = 5f;
            for (int i = 0; i < 200 && elder.Alive; i++) Hold(sim, MatchSim.Dt, stand, null, () => { a.Input.Attack = true; a.Hp = a.Stats.Health; });
            Assert.IsTrue(Has(a, BuffKind.Blessing), "the elder should bless whoever defeats it");

            bool burned = false;
            Hold(sim, 3f, new Vec2(-2f, 0f), new Vec2(2f, 0f), () => { a.Input.Attack = true; burned |= Has(b, BuffKind.Burn) && Has(b, BuffKind.Slow); });
            Assert.IsTrue(burned, "blessed hits should burn and slow");

            b.Hp = b.Stats.Health;
            for (int i = 0; i < 400 && a.Alive; i++) Hold(sim, MatchSim.Dt, new Vec2(-1f, 0f), new Vec2(1f, 0f), () => { a.Input.Attack = false; a.Hp = Math.Min(a.Hp, 5f); b.Hp = b.Stats.Health; b.Input.Attack = true; });
            Assert.IsFalse(a.Alive, "the fight never ended");
            Assert.IsTrue(Has(b, BuffKind.Blessing), "the victor should take the blessing over");
        }

        // ---- Bases and night ---------------------------------------------------------------

        [Test]
        public void BasesAreRaisedAndOnlyOpenAtTheirGates()
        {
            for (int team = 0; team < 2; team++)
            {
                Vec2 home = MapLayout.BasePosition(team);
                Assert.AreEqual(MapLayout.TerraceHeight, MapLayout.HeightAt(home), 0.01f);
                int open = 0, closed = 0;
                bool was = false;
                for (int i = 0; i <= 720; i++)
                {
                    double a = i * Math.PI / 360;
                    Vec2 p = home + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * (MapLayout.BaseRadius - MapLayout.TerraceWall * 0.5f);
                    bool gate = MapLayout.DistanceToLanes(p) < MapLayout.GateHalfWidth - 1f, walkable = MapLayout.KindAt(p, 0) == GroundKind.Floor;
                    if (gate) Assert.IsTrue(walkable, $"the gate at {p} is shut");
                    if (MapLayout.DistanceToLanes(p) > MapLayout.GateHalfWidth + 1f) { Assert.IsFalse(walkable, $"the wall at {p} is open"); closed++; }
                    if (i > 0 && gate && !was) open++;
                    was = gate;
                }
                Assert.AreEqual(3, open, "one gate for each lane");
                Assert.Greater(closed, 400);
            }
        }

        [TestCase(40f)]
        [TestCase(260f)]
        public void TheFogShowsExactlyWhatATeamSees(float after)
        {
            var sim = new MatchSim(new MatchConfig { Seed = 5 });
            while (sim.Time < after) sim.Step();
            var map = new SightMap();
            for (int team = 0; team < 2; team++)
            {
                map.Look(sim, team);
                int seen = 0, grass = 0;
                for (int cell = 0; cell < map.Cells.Length; cell++)
                {
                    Vec2 at = MapGrid.CenterOf(cell);
                    Assert.AreEqual(sim.Sees(team, at, -1, false), map.Cells[cell] != SightMap.Hidden, $"team {team} at {at.X}, {at.Y}");
                    Assert.AreEqual(sim.Sees(team, at, MapLayout.BrushAt(at), false), map.Cells[cell] == SightMap.Seen, $"someone hiding from team {team} at {at.X}, {at.Y}");
                    if (map.Cells[cell] != SightMap.Hidden) seen++;
                    if (map.Cells[cell] == SightMap.Grass) grass++;
                }
                Assert.Greater(seen, 1500);
                Assert.Less(seen, map.Cells.Length * 3 / 4);
                Assert.Greater(grass, 0);
            }
        }

        [Test]
        public void TheFogRemembersOnlyWhatIsStillTrue()
        {
            // Across a change of the tide, with fights, deaths and new minions.
            var sim = new MatchSim(new MatchConfig { Seed = 9 });
            while (sim.Time < 105f) sim.Step();
            var kept = new SightMap();
            int phase = sim.Nav.Phase;
            while (sim.Time < 135f)
            {
                for (int i = 0; i < 3; i++) sim.Step();
                kept.Look(sim, 0);
                var fresh = new SightMap();
                fresh.Look(sim, 0);
                CollectionAssert.AreEqual(fresh.Cells, kept.Cells, $"after {sim.Time} s");
            }
            Assert.AreNotEqual(phase, sim.Nav.Phase);
        }

        [Test]
        public void HeroesSeeLessFarAtNight()
        {
            var sim = Duel();
            Vec2 at = new Vec2(-6f, 0f), far = at + new Vec2(12f, 0f);
            Hold(sim, 0.5f, at, far);
            Assert.IsTrue(sim.Heroes[1].VisibleTo[0], "by day");
            while (sim.Nav.Phase == 0) Hold(sim, 0.5f, null, null);
            Assert.IsFalse(sim.Watches(0, far));
            Hold(sim, 0.5f, at, far);
            Assert.IsFalse(sim.Watches(0, far), "by night");
        }
    }
}
