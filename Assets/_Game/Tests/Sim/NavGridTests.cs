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
            var goals = new List<Vec2>(MapLayout.Camps) { MapLayout.BossPosition, MapLayout.ShrinePosition };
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

        [Test]
        public void ShiftingBridgesChangeTheShortestRoute()
        {
            var grid = new NavGrid();
            var middle = new Vec2(0, 0);

            grid.Phase = 0;
            Assert.IsTrue(grid.FindPath(middle, MapLayout.BossPosition, _path));
            float closed = Length(middle, _path);

            grid.Phase = 1;
            Assert.IsTrue(grid.FindPath(middle, MapLayout.BossPosition, _path));
            float open = Length(middle, _path);

            Assert.Less(open, 20f);
            Assert.Greater(closed, open * 2f);
        }
    }
}
