using System.Collections.Generic;

namespace Emberveil.Sim
{
    public struct Capsule
    {
        public Vec2 A, B;
        public float Radius;
        public Capsule(Vec2 a, Vec2 b, float radius) { A = a; B = b; Radius = radius; }
        public bool Contains(Vec2 p) => Vec2.DistanceToSegment(p, A, B) <= Radius;
    }

    public struct Disc
    {
        public Vec2 Center;
        public float Radius;
        public Disc(Vec2 center, float radius) { Center = center; Radius = radius; }
        public bool Contains(Vec2 p) => Vec2.SqrDistance(p, Center) <= Radius * Radius;
    }

    /// <summary>A sky-bridge. Phase -1 is always out; 0 or 1 is out only during that tide.</summary>
    public struct Bridge
    {
        public Capsule Span;
        public int Phase;
        public Bridge(Vec2 a, Vec2 b, int phase) { Span = new Capsule(a, b, MapLayout.BridgeHalfWidth); Phase = phase; }
        public bool IsOpen(int phase) => Phase < 0 || Phase == phase;
    }

    /// <summary>
    /// The Shattered Isles. Team 0 (Dawn) holds the west, team 1 (Dusk) the east, and the map mirrors
    /// across X = 0. Three lanes arc between the bases with floating forest isles in the gaps.
    /// </summary>
    public static class MapLayout
    {
        public const float HalfWidth = 80f, HalfHeight = 48f;
        public const float LaneHalfWidth = 5.5f, BridgeHalfWidth = 2.6f, BaseRadius = 15f;
        public const int LaneCount = 3, North = 0, Middle = 1, South = 2;

        static readonly Vec2[][] Lanes =
        {
            new[] { V(-62, 0), V(-50, 21), V(-26, 33), V(0, 35), V(26, 33), V(50, 21), V(62, 0) },
            new[] { V(-62, 0), V(-30, 0), V(0, 0), V(30, 0), V(62, 0) },
            new[] { V(-62, 0), V(-50, -21), V(-26, -33), V(0, -35), V(26, -33), V(50, -21), V(62, 0) },
        };

        public static readonly Disc[] Isles =
        {
            new Disc(V(-30, 16.5f), 7.2f), new Disc(V(30, 16.5f), 7.2f),
            new Disc(V(-30, -16.5f), 7.2f), new Disc(V(30, -16.5f), 7.2f),
            new Disc(V(0, 18), 8.2f), new Disc(V(0, -18), 8.2f),
        };

        public static readonly Bridge[] Bridges = BuildBridges();

        /// <summary>Brush patches: units inside are hidden from enemies outside.</summary>
        public static readonly Disc[] Brush =
        {
            new Disc(V(-12, 38), 2.4f), new Disc(V(12, 38), 2.4f),
            new Disc(V(-12, -38), 2.4f), new Disc(V(12, -38), 2.4f),
            new Disc(V(-10, 3.6f), 2.2f), new Disc(V(10, 3.6f), 2.2f),
            new Disc(V(-10, -3.6f), 2.2f), new Disc(V(10, -3.6f), 2.2f),
            new Disc(V(-25, 18), 2.4f), new Disc(V(25, 18), 2.4f),
            new Disc(V(-25, -18), 2.4f), new Disc(V(25, -18), 2.4f),
        };

        /// <summary>Forest camp positions. The two centre isles hold the boss and the shrine keeper.</summary>
        public static readonly Vec2[] Camps =
        {
            V(-32, 15), V(32, 15), V(-32, -15), V(32, -15),
        };

        public static readonly Vec2 BossPosition = V(0, 18);
        public static readonly Vec2 ShrinePosition = V(0, -18);

        public static Vec2 Mirror(Vec2 p, int team) => team == 0 ? p : new Vec2(-p.X, p.Y);
        public static Vec2 SpawnPoint(int team) => Mirror(V(-71, 0), team);
        public static Vec2 CorePosition(int team) => Mirror(V(-64, 0), team);
        public static Vec2 GuardianPosition(int team) => Mirror(V(-54, 0), team);

        /// <summary>Tier 0 is the outer tower, tier 1 the inner tower.</summary>
        public static Vec2 TowerPosition(int team, int lane, int tier)
        {
            Vec2 p;
            if (lane == Middle) p = tier == 0 ? V(-19, 0) : V(-38, 0);
            else
            {
                p = tier == 0 ? V(-22, 33.6f) : V(-44, 24);
                if (lane == South) p.Y = -p.Y;
            }
            return Mirror(p, team);
        }

        /// <summary>Lane waypoints ordered from the given team's base to the enemy's.</summary>
        public static Vec2[] LanePath(int team, int lane)
        {
            var path = (Vec2[])Lanes[lane].Clone();
            if (team == 1) System.Array.Reverse(path);
            return path;
        }

        public static bool IsGround(Vec2 p, int phase)
        {
            for (int t = 0; t < 2; t++)
                if (new Disc(Mirror(V(-62, 0), t), BaseRadius).Contains(p)) return true;

            foreach (var lane in Lanes)
                for (int i = 0; i + 1 < lane.Length; i++)
                    if (Vec2.DistanceToSegment(p, lane[i], lane[i + 1]) <= LaneHalfWidth) return true;

            foreach (var isle in Isles)
                if (isle.Contains(p)) return true;

            foreach (var bridge in Bridges)
                if (bridge.IsOpen(phase) && bridge.Span.Contains(p)) return true;

            return false;
        }

        /// <summary>
        /// Signed distance to the edge of the fixed isles, ignoring bridges: negative inside, positive over the gap.
        /// </summary>
        public static float DistanceToIsles(Vec2 p)
        {
            float best = float.MaxValue;
            for (int t = 0; t < 2; t++) best = System.Math.Min(best, Vec2.Distance(p, Mirror(V(-62, 0), t)) - BaseRadius);
            for (int lane = 0; lane < Lanes.Length; lane++) best = System.Math.Min(best, DistanceToLane(p, lane) - LaneHalfWidth);
            foreach (var isle in Isles) best = System.Math.Min(best, Vec2.Distance(p, isle.Center) - isle.Radius);
            return best;
        }

        public static float DistanceToLane(Vec2 p, int lane)
        {
            float best = float.MaxValue;
            var path = Lanes[lane];
            for (int i = 0; i + 1 < path.Length; i++) best = System.Math.Min(best, Vec2.DistanceToSegment(p, path[i], path[i + 1]));
            return best;
        }

        public static int BrushAt(Vec2 p)
        {
            for (int i = 0; i < Brush.Length; i++) if (Brush[i].Contains(p)) return i;
            return -1;
        }

        static Bridge[] BuildBridges()
        {
            var list = new List<Bridge>();
            foreach (float x in new[] { -30f, 30f })
            {
                // Side isles always connect to the middle lane and to their outer lane.
                list.Add(new Bridge(V(x, 4), V(x, 11), -1));
                list.Add(new Bridge(V(x, 22), V(x, 29), -1));
                list.Add(new Bridge(V(x, -4), V(x, -11), -1));
                list.Add(new Bridge(V(x, -22), V(x, -29), -1));
            }
            // Centre isles always connect to their outer lane.
            list.Add(new Bridge(V(0, 25), V(0, 32), -1));
            list.Add(new Bridge(V(0, -25), V(0, -32), -1));

            // Tide 0: the north isle opens to the side isles, the south isle opens to the middle lane.
            list.Add(new Bridge(V(-24, 17), V(-7, 18), 0));
            list.Add(new Bridge(V(24, 17), V(7, 18), 0));
            list.Add(new Bridge(V(0, -4), V(0, -11), 0));

            // Tide 1: the reverse.
            list.Add(new Bridge(V(-24, -17), V(-7, -18), 1));
            list.Add(new Bridge(V(24, -17), V(7, -18), 1));
            list.Add(new Bridge(V(0, 4), V(0, 11), 1));
            return list.ToArray();
        }

        static Vec2 V(float x, float y) => new Vec2(x, y);
    }
}
