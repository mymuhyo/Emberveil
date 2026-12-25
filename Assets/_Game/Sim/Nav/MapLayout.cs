using System;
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

    /// <summary>An upright rectangle, given by its centre and half sizes.</summary>
    public struct Box
    {
        public Vec2 Center;
        public float HalfWidth, HalfHeight;
        public Box(Vec2 center, float halfWidth, float halfHeight) { Center = center; HalfWidth = halfWidth; HalfHeight = halfHeight; }

        /// <summary>Distance outside the rectangle, or 0 inside.</summary>
        public float Distance(Vec2 p)
        {
            float x = Math.Max(0f, Math.Abs(p.X - Center.X) - HalfWidth), y = Math.Max(0f, Math.Abs(p.Y - Center.Y) - HalfHeight);
            return (float)Math.Sqrt(x * x + y * y);
        }
    }

    /// <summary>A round hill with a rocky ledge all around, open only at two ramps. Angles are in degrees from east.</summary>
    public struct Hill
    {
        public const float LedgeOffset = 0.4f, LedgeHalfWidth = 0.8f, RampHalfAngle = 21f;

        public Vec2 Center;
        public float Radius, RampA, RampB;
        public Hill(Vec2 center, float radius, float rampA, float rampB) { Center = center; Radius = radius; RampA = rampA; RampB = rampB; }

        /// <summary>Degrees from a point to the edge of the nearest ramp: negative on a ramp, positive beside it.</summary>
        public float AngleToRamp(Vec2 p)
        {
            float angle = (float)(Math.Atan2(p.Y - Center.Y, p.X - Center.X) * 180.0 / Math.PI);
            return Math.Min(Turn(angle, RampA), Turn(angle, RampB)) - RampHalfAngle;
        }

        public bool IsLedge(Vec2 p) => Math.Abs(Vec2.Distance(p, Center) - Radius - LedgeOffset) <= LedgeHalfWidth && AngleToRamp(p) > 0f;

        static float Turn(float a, float b)
        {
            float d = Math.Abs(a - b) % 360f;
            return d > 180f ? 360f - d : d;
        }
    }

    /// <summary>A bridge or a gate. Phase -1 is always open; 0 (Day) or 1 (Night) is open only during that tide.</summary>
    public struct Bridge
    {
        public Capsule Span;
        public int Phase;
        public Bridge(Vec2 a, Vec2 b, int phase, float halfWidth = MapLayout.BridgeHalfWidth) { Span = new Capsule(a, b, halfWidth); Phase = phase; }
        public bool IsOpen(int phase) => Phase < 0 || Phase == phase;
    }

    /// <summary>A pack of two small beasts, one large beast, or the elder with the blessing.</summary>
    public enum CampKind : byte { Pack, Lone, Elder }

    public struct CampSpot
    {
        public Vec2 Center;
        public CampKind Kind;
        public CampSpot(Vec2 center, CampKind kind) { Center = center; Kind = kind; }
    }

    public enum SpotKind : byte { Stone, Spring, Rune }

    public struct SpotSite
    {
        public SpotKind Kind;
        public Vec2 Center;
        public SpotSite(SpotKind kind, Vec2 center) { Kind = kind; Center = center; }
    }

    /// <summary>What a spot is made of. Only floor can be walked on, and only walls stop sight.</summary>
    public enum GroundKind : byte { Void, Floor, Wall, Ledge, Chasm }

    /// <summary>
    /// The Shattered Isles, answered from <see cref="MapData"/>. Team 0 (Dawn) holds the west, team 1 (Dusk) the east,
    /// and the map mirrors across X = 0: every question about a point is asked on Dawn's side.
    /// </summary>
    public static class MapLayout
    {
        public const float HalfWidth = 88f, HalfHeight = 56f;
        public const float LaneHalfWidth = 5.5f, BridgeHalfWidth = 2f, BaseRadius = 15.5f;
        public const int LaneCount = 3, North = 0, Middle = 1, South = 2;

        /// <summary>How far the hills rise above the lanes and the river lies below them.</summary>
        public const float HillHeight = 1.5f, RiverDepth = 1f, IslandHeight = -0.2f, ShrineFloor = -0.5f;
        /// <summary>
        /// The bases stand on a terrace. Its low wall stops feet but not eyes looking down, and is open only where a lane climbs in.
        /// </summary>
        public const float TerraceHeight = 1.2f, TerraceWall = 1.6f, GateHalfWidth = 4.2f, RampLength = 5f, ParapetHeight = 0.7f;
        /// <summary>How wide the banks of the river are.</summary>
        const float BankWidth = 3.2f;

        /// <summary>
        /// Walls look slimmer than the ground they block, so nobody sinks into them. They also stay low: the camera looks
        /// from the south, so a taller wall would hide a hero standing behind it. Only thick blocks rise higher, in their middle.
        /// </summary>
        public const float WallInset = 0.45f, WallHeight = 1.4f, WallCrown = 1.5f;

        /// <summary>The thickest wall a dash can go through, and how wide a marked spot is to each side.</summary>
        public const float MaxDashWall = 2.5f, DashSpotHalfWidth = 1.5f;

        public static readonly Capsule[] Walls = Both(MapData.Walls);
        /// <summary>Where a dash goes through a wall. A and B are the ground on its two sides.</summary>
        public static readonly Capsule[] DashSpots = Both(MapData.DashSpots);
        public static readonly Bridge[] Bridges = Both(MapData.Bridges);
        public static readonly Bridge[] Gates = Both(MapData.Gates);
        public static readonly Hill[] Hills = Both(MapData.Hills);

        /// <summary>Brush patches: units inside are hidden from enemies outside.</summary>
        public static readonly Disc[] Brush = Both(MapData.Brush);

        /// <summary>Forest camps, Dawn's half first. The boss and the shrine keeper have their own places.</summary>
        public static readonly CampSpot[] Camps = Both(MapData.Camps, c => new CampSpot(Flip(c.Center), c.Kind), c => c.Center.X == 0f);
        public static readonly SpotSite[] Spots = Both(MapData.Spots, s => new SpotSite(s.Kind, Flip(s.Center)), s => s.Center.X == 0f);

        public static readonly Vec2 BossPosition = MapData.Boss;
        public static readonly Vec2 ShrinePosition = MapData.Shrine;

        public static Vec2 Mirror(Vec2 p, int team) => team == 0 ? p : new Vec2(-p.X, p.Y);
        public static Vec2 BasePosition(int team) => Mirror(MapData.Base, team);
        public static Vec2 SpawnPoint(int team) => Mirror(MapData.Spawn, team);
        public static Vec2 CorePosition(int team) => Mirror(MapData.Core, team);
        public static Vec2 GuardianPosition(int team) => Mirror(MapData.Guardian, team);

        /// <summary>Tier 0 is the outer tower, tier 1 the inner tower.</summary>
        public static Vec2 TowerPosition(int team, int lane, int tier) => Mirror(MapData.Towers[lane][tier], team);

        /// <summary>Lane waypoints ordered from the given team's base to the enemy's.</summary>
        public static Vec2[] LanePath(int team, int lane)
        {
            Vec2[] half = MapData.Lanes[lane];
            var path = new Vec2[half.Length * 2 - 1];
            for (int i = 0; i < half.Length; i++)
            {
                path[i] = Mirror(half[i], team);
                path[path.Length - 1 - i] = Mirror(half[i], 1 - team);
            }
            return path;
        }

        // ---- Ground ------------------------------------------------------------------------

        public static bool IsGround(Vec2 p, int phase) => KindAt(p, phase) == GroundKind.Floor;

        /// <summary>What is at a point during a tide. Lanes and bases are always clear, whatever overlaps them, except for the wall around a base.</summary>
        public static GroundKind KindAt(Vec2 p, int phase)
        {
            p = Fold(p);
            if (OnParapet(p)) return GroundKind.Ledge;
            if (InBase(p) || OnLane(p)) return GroundKind.Floor;
            if (!InsideLanes(p)) return GroundKind.Void;
            foreach (var gate in MapData.Gates)
                if (gate.Span.Contains(p)) return gate.IsOpen(phase) ? GroundKind.Floor : GroundKind.Wall;
            foreach (var wall in MapData.Walls)
                if (wall.Contains(p)) return GroundKind.Wall;
            foreach (var hill in MapData.Hills)
                if (hill.IsLedge(p)) return GroundKind.Ledge;
            if (!InChasm(p)) return GroundKind.Floor;
            foreach (var bridge in MapData.Bridges)
                if (bridge.IsOpen(phase) && bridge.Span.Contains(p)) return GroundKind.Floor;
            return GroundKind.Chasm;
        }

        public static bool InBase(Vec2 p) => Vec2.Distance(Fold(p), MapData.Base) <= BaseRadius;

        /// <summary>True on the low wall around a base.</summary>
        public static bool OnParapet(Vec2 p)
        {
            float d = Vec2.Distance(Fold(p), MapData.Base);
            return d <= BaseRadius && d > BaseRadius - TerraceWall && DistanceToLanes(p) > GateHalfWidth;
        }

        /// <summary>Distance to the centre line of the nearest lane.</summary>
        public static float DistanceToLanes(Vec2 p) => Math.Min(DistanceToLane(p, North), Math.Min(DistanceToLane(p, Middle), DistanceToLane(p, South)));

        public static bool OnLane(Vec2 p)
        {
            for (int lane = 0; lane < LaneCount; lane++) if (DistanceToLane(p, lane) <= LaneHalfWidth) return true;
            return false;
        }

        public static bool InChasm(Vec2 p)
        {
            p = Fold(p);
            return MapData.MawChasm.Contains(p) && !MapData.MawIsland.Contains(p);
        }

        /// <summary>
        /// Signed distance to the edge of the land, ignoring bridges: negative on land, positive over the clouds or the chasm.
        /// </summary>
        public static float DistanceToEdge(Vec2 p)
        {
            p = Fold(p);
            float outer = Math.Min(DistanceToLane(p, North), DistanceToLane(p, South));
            float land = InsideLanes(p) ? -outer - LaneHalfWidth : outer - LaneHalfWidth;
            land = Math.Min(land, Math.Min(DistanceToLane(p, Middle) - LaneHalfWidth, Vec2.Distance(p, MapData.Base) - BaseRadius));
            float chasm = Math.Max(Vec2.Distance(p, MapData.MawChasm.Center) - MapData.MawChasm.Radius,
                MapData.MawIsland.Radius - Vec2.Distance(p, MapData.MawIsland.Center));
            return Math.Max(land, -chasm);
        }

        public static float DistanceToLane(Vec2 p, int lane)
        {
            p = Fold(p);
            float best = float.MaxValue;
            Vec2[] path = MapData.Lanes[lane];
            for (int i = 0; i + 1 < path.Length; i++) best = Math.Min(best, Vec2.DistanceToSegment(p, path[i], path[i + 1]));
            return best;
        }

        public static bool OnDashSpot(Vec2 p)
        {
            foreach (var spot in DashSpots) if (spot.Contains(p)) return true;
            return false;
        }

        public static int BrushAt(Vec2 p)
        {
            for (int i = 0; i < Brush.Length; i++) if (Brush[i].Contains(p)) return i;
            return -1;
        }

        // ---- Heights -----------------------------------------------------------------------

        /// <summary>The level that decides who can see whom: 1 on a hill or in a base, -1 in the river and the Maw, 0 everywhere else.</summary>
        public static int LevelAt(Vec2 p)
        {
            p = Fold(p);
            if (InBase(p)) return 1;
            foreach (var hill in MapData.Hills) if (Vec2.Distance(p, hill.Center) <= hill.Radius) return 1;
            return DistanceToLowland(p) <= 0f && !OnLane(p) ? -1 : 0;
        }

        /// <summary>Height of the ground in metres, for the eye only. Over a chasm it is the height of a bridge there.</summary>
        public static float HeightAt(Vec2 p)
        {
            p = Fold(p);
            foreach (var hill in MapData.Hills)
            {
                float d = Vec2.Distance(p, hill.Center) - hill.Radius;
                if (d > 3f) continue;
                // Steep behind the ledge, a gentle slope on a ramp.
                float steep = Smooth(0f, 12f, hill.AngleToRamp(p));
                return HillHeight * (1f - Smooth(-1.5f + 1.2f * steep, 3f - 2.6f * steep, d));
            }
            float terrace = TerraceAt(p);
            if (terrace > 0f) return terrace;
            // The island of the Maw stays dry, and bridges climb to it.
            float fromBoss = Vec2.Distance(p, MapData.Boss), over = Smooth(MapData.MawIsland.Radius - 0.4f, MapData.MawChasm.Radius + 0.4f, fromBoss);
            if (over <= 0f) return IslandHeight;
            float lane = float.MaxValue;
            for (int i = 0; i < LaneCount; i++) lane = Math.Min(lane, DistanceToLane(p, i));
            // Banks wander a little, because rivers do not run along rulers.
            float bank = 0.7f * (float)(Math.Sin(p.Y * 0.47 + 1.3) + 0.7 * Math.Sin(p.Y * 0.83 + 0.4)), low = float.MaxValue;
            foreach (var box in MapData.Lowlands) low = Math.Min(low, Math.Max(Math.Abs(p.X - box.Center.X) - box.HalfWidth, Math.Abs(p.Y - box.Center.Y) - box.HalfHeight));
            float curve = 0.55f * (float)Math.Sin(p.X * 0.62 + 0.8);
            float land = -RiverDepth * (1f - Smooth(-0.6f, BankWidth - 0.6f, low + bank)) * Smooth(0f, BankWidth, lane - LaneHalfWidth + curve);
            // The shrine stands on a round floor just above the water.
            land += (ShrineFloor - land) * (1f - Smooth(4.2f, 5.6f, Vec2.Distance(p, MapData.Shrine)));
            return IslandHeight + (land - IslandHeight) * over;
        }

        /// <summary>The raised ground of a base: a gentle ramp on each lane, a steep foot below its wall everywhere else.</summary>
        static float TerraceAt(Vec2 p)
        {
            float d = Vec2.Distance(p, MapData.Base);
            if (d > BaseRadius + RampLength) return 0f;
            float steep = Smooth(GateHalfWidth, GateHalfWidth + 1.8f, DistanceToLanes(p));
            bool inside = InsideLanes(p);
            // On the side of the clouds nothing lies below the wall, so the ground keeps its height to the edge.
            float from = BaseRadius + (inside ? 0f : 0.9f * steep), to = BaseRadius + (inside ? RampLength + (0.6f - RampLength) * steep : RampLength);
            return TerraceHeight * (1f - Smooth(from, to, d));
        }

        /// <summary>How high a wall stands above its ground, this far in from its visible side.</summary>
        public static float WallTop(float depth) => depth < 0f ? 0f : WallHeight + Math.Min(WallCrown, Math.Max(0f, depth - 0.9f) * 0.9f);

        static float DistanceToLowland(Vec2 p)
        {
            float best = Math.Max(0f, Vec2.Distance(p, MapData.MawIsland.Center) - MapData.MawIsland.Radius);
            foreach (var box in MapData.Lowlands) best = Math.Min(best, box.Distance(p));
            return best;
        }

        static float Smooth(float from, float to, float value)
        {
            float t = Math.Max(0f, Math.Min(1f, (value - from) / (to - from)));
            return t * t * (3f - 2f * t);
        }

        // ---- Mirroring ---------------------------------------------------------------------

        static Vec2 Fold(Vec2 p) => p.X <= 0f ? p : new Vec2(-p.X, p.Y);

        /// <summary>True between the north and the south lane. Expects a folded point.</summary>
        static bool InsideLanes(Vec2 p)
        {
            bool inside = false;
            Vec2[] north = MapData.Lanes[North], south = MapData.Lanes[South];
            for (int i = 0; i + 1 < north.Length; i++) inside ^= CrossesAbove(p, north[i], north[i + 1]);
            bool below = false;
            for (int i = 0; i + 1 < south.Length; i++) below ^= CrossesAbove(p, south[i], south[i + 1]);
            return inside && !below;
        }

        /// <summary>True if the line straight up from a point meets the segment.</summary>
        static bool CrossesAbove(Vec2 p, Vec2 a, Vec2 b) =>
            a.X < p.X != b.X < p.X && a.Y + (b.Y - a.Y) * (p.X - a.X) / (b.X - a.X) > p.Y;

        static T[] Both<T>(T[] dawn, Func<T, T> flip, Func<T, bool> centred)
        {
            var all = new List<T>(dawn);
            foreach (var shape in dawn) if (!centred(shape)) all.Add(flip(shape));
            return all.ToArray();
        }

        static Vec2 Flip(Vec2 p) => new Vec2(-p.X, p.Y);
        static bool OnAxis(Vec2 a, Vec2 b) => a.X + b.X == 0f;

        static Vec2[] Both(Vec2[] dawn) => Both(dawn, Flip, p => p.X == 0f);
        static Disc[] Both(Disc[] dawn) => Both(dawn, d => new Disc(Flip(d.Center), d.Radius), d => d.Center.X == 0f);
        static Capsule[] Both(Capsule[] dawn) => Both(dawn, c => new Capsule(Flip(c.A), Flip(c.B), c.Radius), c => OnAxis(c.A, c.B));
        static Hill[] Both(Hill[] dawn) => Both(dawn, h => new Hill(Flip(h.Center), h.Radius, 180f - h.RampA, 180f - h.RampB), h => h.Center.X == 0f);
        static Bridge[] Both(Bridge[] dawn) => Both(dawn, b => new Bridge(Flip(b.Span.A), Flip(b.Span.B), b.Phase, b.Span.Radius), b => OnAxis(b.Span.A, b.Span.B));
    }
}
