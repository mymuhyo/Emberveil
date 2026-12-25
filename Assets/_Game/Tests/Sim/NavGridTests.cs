using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Emberveil.Sim.Tests
{
    public class NavGridTests
    {
        readonly List<Vec2> _path = new List<Vec2>();

        static float Length(Vec2 start, List<Vec2> path)
        {
            float total = 0f;
            foreach (var p in path) { total += Vec2.Distance(start, p); start = p; }
            return total;
        }

        [TestCase(0)]
        [TestCase(1)]
        public void MapMirrorsBetweenTeams(int phase)
        {
            var grid = new NavGrid();
            for (float x = 0.5f; x < MapLayout.HalfWidth; x++)
            for (float y = -MapLayout.HalfHeight + 0.5f; y < MapLayout.HalfHeight; y++)
                Assert.AreEqual(grid.IsWalkable(new Vec2(x, y), phase), grid.IsWalkable(new Vec2(-x, y), phase), $"({x}, {y})");
        }

        [TestCase(0)]
        [TestCase(1)]
        public void EveryObjectiveIsReachableFromBothBases(int phase)
        {
            var grid = new NavGrid { Phase = phase };
            var goals = new List<Vec2> { MapLayout.BossPosition, MapLayout.ShrinePosition };
            foreach (var camp in MapLayout.Camps) goals.Add(camp.Center);
            foreach (var spot in MapLayout.Spots) goals.Add(spot.Center);
            for (int team = 0; team < 2; team++)
            {
                goals.Add(MapLayout.CorePosition(team));
                goals.Add(MapLayout.GuardianPosition(team));
                for (int lane = 0; lane < MapLayout.LaneCount; lane++)
                    for (int tier = 0; tier < 2; tier++) goals.Add(MapLayout.TowerPosition(team, lane, tier));
            }
            for (int team = 0; team < 2; team++)
                foreach (var goal in goals)
                {
                    Assert.IsTrue(grid.IsWalkable(goal), $"{goal} is not on ground");
                    Assert.IsTrue(grid.FindPath(MapLayout.SpawnPoint(team), goal, _path), $"team {team} cannot reach {goal}");
                }
        }

        [Test]
        public void PathsStayOnGround()
        {
            var grid = new NavGrid();
            Vec2 at = MapLayout.SpawnPoint(0);
            Assert.IsTrue(grid.FindPath(at, MapLayout.BossPosition, _path));
            foreach (var p in _path) { Assert.IsTrue(grid.HasLineOfWalk(at, p)); at = p; }
        }

        [TestCase(0f, 41f, 0f, 24f, 1, TestName = "The Maw opens to the north lane by Night")]
        [TestCase(-14f, 24f, 0f, 24f, 0, TestName = "The Maw opens to the forest by Day")]
        [TestCase(0f, 0f, 0f, -22f, 1, TestName = "The Sunken Court opens to the middle lane by Night")]
        [TestCase(0f, -39f, 0f, -22f, 0, TestName = "The Sunken Court opens to the south lane by Day")]
        public void EachTideOpensItsOwnWayIn(float x, float y, float goalX, float goalY, int openPhase)
        {
            Vec2 from = new Vec2(x, y), goal = new Vec2(goalX, goalY);
            var grid = new NavGrid { Phase = openPhase };
            Assert.IsTrue(grid.FindPath(from, goal, _path));
            float open = Length(from, _path);
            grid.Phase = 1 - openPhase;
            Assert.IsTrue(grid.FindPath(from, goal, _path));
            Assert.Less(open, Vec2.Distance(from, goal) + 4f, "the open way should be nearly straight");
            Assert.Greater(Length(from, _path), open * 1.25f, "the closed way should cost a detour");
        }

        [TestCase(0)]
        [TestCase(1)]
        public void NoGroundIsSealedOff(int phase)
        {
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            void Visit(int cell) { if (cell >= 0 && MapGrid.KindOf(cell, phase) == GroundKind.Floor && seen.Add(cell)) queue.Enqueue(cell); }
            Visit(MapGrid.IndexOf(MapLayout.SpawnPoint(0)));
            while (queue.Count > 0)
            {
                Vec2 at = MapGrid.CenterOf(queue.Dequeue());
                foreach (var step in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) }) Visit(MapGrid.IndexOf(at + step));
            }
            for (int i = 0; i < MapGrid.Width * MapGrid.Height; i++)
                Assert.IsTrue(MapGrid.KindOf(i, phase) != GroundKind.Floor || seen.Contains(i), $"{MapGrid.CenterOf(i)} cannot be reached");
        }

        /// <summary>What the player sees of a wall must be solid, or heroes would walk through it.</summary>
        [Test]
        public void NobodyCanWalkThroughAVisibleWall()
        {
            var grid = new NavGrid();
            foreach (var wall in MapLayout.Walls)
                for (float x = Math.Min(wall.A.X, wall.B.X) - 4f; x < Math.Max(wall.A.X, wall.B.X) + 4f; x += 0.25f)
                for (float y = Math.Min(wall.A.Y, wall.B.Y) - 4f; y < Math.Max(wall.A.Y, wall.B.Y) + 4f; y += 0.25f)
                {
                    var p = new Vec2(x, y);
                    // One cell is a metre wide, so its corners may reach a hand's width into the wall.
                    if (Vec2.DistanceToSegment(p, wall.A, wall.B) > wall.Radius - MapLayout.WallInset - 0.3f) continue;
                    for (int phase = 0; phase < 2; phase++) Assert.IsFalse(grid.IsWalkable(p, phase), $"{p} is inside a wall");
                }
        }

        /// <summary>The camera looks north and down at 53 degrees, so whatever stands south of a hero may cover them.</summary>
        [Test]
        public void NothingHidesAHeroFromTheCamera()
        {
            const float chest = 1.2f, body = 0.6f;
            float slope = (float)Math.Tan(53.0 * Math.PI / 180.0);
            for (int i = 0; i < MapGrid.Width * MapGrid.Height; i++)
            {
                if (MapGrid.KindOf(i, 0) != GroundKind.Floor && MapGrid.KindOf(i, 1) != GroundKind.Floor) continue;
                Vec2 hero = MapGrid.CenterOf(i);
                float eye = MapLayout.HeightAt(hero) + chest;
                for (float back = body; back < 5f; back += 0.2f)
                {
                    var p = new Vec2(hero.X, hero.Y - back);
                    float top = MapLayout.HeightAt(p), wall = MapLayout.OnParapet(p) ? MapLayout.ParapetHeight : 0f;
                    foreach (var w in MapLayout.Walls) wall = Math.Max(wall, MapLayout.WallTop(w.Radius - MapLayout.WallInset - Vec2.DistanceToSegment(p, w.A, w.B)));
                    foreach (var g in MapLayout.Gates) wall = Math.Max(wall, MapLayout.WallTop(g.Span.Radius - MapLayout.WallInset - Vec2.DistanceToSegment(p, g.Span.A, g.Span.B)));
                    Assert.Less(top + wall, eye + back * slope, $"a hero at {hero} is hidden by what stands at {p}");
                }
            }
        }

        // ---- Sight -------------------------------------------------------------------------

        static bool Sees(float x, float y, float toX, float toY, int phase = 0) => MapGrid.HasSight(new Vec2(x, y), new Vec2(toX, toY), phase);

        /// <summary>The rule of sight, walked step by step without any shortcut.</summary>
        static bool Walk(Vec2 from, Vec2 to, int phase)
        {
            int level = MapLayout.LevelAt(MapGrid.CenterOf(MapGrid.IndexOf(from)));
            float distance = Vec2.Distance(from, to);
            int steps = (int)(distance / 0.7f) + 1;
            for (int i = 1; i <= steps; i++)
            {
                int cell = MapGrid.IndexOf(Vec2.Lerp(from, to, i / (float)steps));
                if (distance > 3f && MapLayout.LevelAt(MapGrid.CenterOf(cell)) > level) return false;
                if (i < steps && MapGrid.KindOf(cell, phase) == GroundKind.Wall) return false;
            }
            return true;
        }

        [Test]
        public void SightSkipsOpenGroundWithoutMissingAnything()
        {
            var random = new Random(3);
            float Between(float half) => ((float)random.NextDouble() * 2f - 1f) * (half - 0.01f);
            int seen = 0, tries = 60000;
            for (int i = 0; i < tries; i++)
            {
                var from = new Vec2(Between(MapLayout.HalfWidth), Between(MapLayout.HalfHeight));
                // Half of them look at the middle of a cell, as the fog does.
                var to = new Vec2(Math.Clamp(from.X + Between(14f), -87.9f, 87.9f), Math.Clamp(from.Y + Between(14f), -55.9f, 55.9f));
                if (i % 2 == 0) to = MapGrid.CenterOf(MapGrid.IndexOf(to));
                bool expected = Walk(from, to, i / 2 % 2);
                Assert.AreEqual(expected, MapGrid.HasSight(from, to, i / 2 % 2), $"from {from.X}, {from.Y} to {to.X}, {to.Y}");
                if (expected) seen++;
            }
            Assert.Greater(seen, tries / 5);
            Assert.Less(seen, tries * 4 / 5);
        }

        [Test]
        public void WallsStopSightAndDoorsDoNot()
        {
            Assert.IsFalse(Sees(-31f, 5f, -31f, 11f), "through the wall beside the middle lane");
            Assert.IsFalse(Sees(-31f, 11f, -31f, 5f), "and back");
            Assert.IsTrue(Sees(-22f, 4f, -22f, 10f), "through the Mid Door");
        }

        [Test]
        public void HighGroundSeesDownAndIsNotSeenFromBelow()
        {
            Vec2 hill = MapLayout.Hills[0].Center;
            Assert.AreEqual(1, MapLayout.LevelAt(hill));
            Assert.IsTrue(Sees(hill.X, hill.Y, hill.X - 9f, hill.Y), "from the hill into the forest");
            Assert.IsFalse(Sees(hill.X - 9f, hill.Y, hill.X, hill.Y), "from the forest up the hill");
            Assert.IsTrue(Sees(hill.X - 6.5f, hill.Y, hill.X - 4f, hill.Y), "two heroes meeting on the ramp");
        }

        [Test]
        public void TheRiverLiesBelowTheLane()
        {
            Assert.AreEqual((0, -1), (MapLayout.LevelAt(new Vec2(0f, 0f)), MapLayout.LevelAt(new Vec2(4f, 9f))));
            Assert.IsTrue(Sees(4f, 1f, 4f, 9f), "from the lane into the river");
            Assert.IsFalse(Sees(4f, 9f, 4f, 1f), "from the river up to the lane");
        }

        [Test]
        public void TheChasmStopsFeetButNotEyes()
        {
            var grid = new NavGrid { Phase = 1 };
            Vec2 bank = new Vec2(-12f, 24f), island = new Vec2(-4f, 24f);
            Assert.IsFalse(grid.HasLineOfWalk(bank, island));
            Assert.IsTrue(MapGrid.HasSight(bank, island, 1));
        }

        [Test]
        public void ClosedGatesStopSight()
        {
            Assert.IsTrue(Sees(0f, -10f, 0f, -18f, 1), "through the open gate");
            Assert.IsFalse(Sees(0f, -10f, 0f, -18f, 0), "through the closed gate");
        }
    }
}
