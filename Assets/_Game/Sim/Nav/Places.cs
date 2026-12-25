using System;
using System.Collections.Generic;

namespace Emberveil.Sim
{
    public enum PlaceKind { Lair, LairDoor, Door, Hill, Room, Forest, River, Lane }

    /// <summary>A named spot with a job, and the true walking distance from it to everywhere.</summary>
    public sealed class Place
    {
        public readonly string Name;
        public readonly PlaceKind Kind;
        public readonly Vec2 Center;
        /// <summary>The lane this place opens to, or -1.</summary>
        public readonly int Lane;
        /// <summary>The only tide in which it can be walked through, or -1 for both.</summary>
        public readonly int Phase;

        const ushort Unreachable = ushort.MaxValue;
        readonly ushort[][] _walk = new ushort[2][];

        public Place(string name, PlaceKind kind, Vec2 center, int lane = -1, int phase = -1)
        {
            (Name, Kind, Center, Lane, Phase) = (name, kind, center, lane, phase);
        }

        public Place Mirrored() => new Place(Name, Kind, new Vec2(-Center.X, Center.Y), Lane, Phase);
        public bool IsOpen(int phase) => Phase < 0 || Phase == phase;

        /// <summary>Metres to walk between this place and a point during a tide, or infinity if there is no way.</summary>
        public float WalkFrom(Vec2 p, int phase)
        {
            int cell = MapGrid.IndexOf(p);
            if (cell < 0) return float.PositiveInfinity;
            ushort d = _walk[phase][cell];
            return d == Unreachable ? float.PositiveInfinity : d * 0.1f;
        }

        /// <summary>Spreads outward over all ground from the centre, like water, in tenths of a metre.</summary>
        internal void Measure(int phase, List<int>[] ring)
        {
            var walk = new ushort[MapGrid.Width * MapGrid.Height];
            for (int i = 0; i < walk.Length; i++) walk[i] = Unreachable;
            _walk[phase] = walk;
            int source = MapGrid.IndexOf(Center);
            if (MapGrid.KindOf(source, phase) != GroundKind.Floor) return;
            walk[source] = 0;
            ring[0].Add(source);
            for (int d = 0, empty = 0; empty < ring.Length; d++)
            {
                List<int> cells = ring[d % ring.Length];
                empty = cells.Count == 0 ? empty + 1 : 0;
                for (int n = 0; n < cells.Count; n++)
                {
                    int cell = cells[n];
                    if (walk[cell] != d) continue;
                    int x = cell % MapGrid.Width, y = cell / MapGrid.Width;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= MapGrid.Width || ny >= MapGrid.Height) continue;
                        int next = ny * MapGrid.Width + nx;
                        bool diagonal = dx != 0 && dy != 0;
                        if (MapGrid.KindOf(next, phase) != GroundKind.Floor) continue;
                        if (diagonal && (MapGrid.KindOf(y * MapGrid.Width + nx, phase) != GroundKind.Floor || MapGrid.KindOf(ny * MapGrid.Width + x, phase) != GroundKind.Floor)) continue;
                        int reached = d + (diagonal ? 14 : 10);
                        if (reached >= walk[next]) continue;
                        walk[next] = (ushort)reached;
                        ring[reached % ring.Length].Add(next);
                    }
                }
                cells.Clear();
            }
        }
    }

    /// <summary>All named places of both sides, measured once and shared by every match.</summary>
    public static class Places
    {
        public static readonly Place[] MawDoors = Both(MapData.MawDoors), CourtDoors = Both(MapData.CourtDoors), All = Both(MapData.Places);
        public static readonly Place Maw = Array.Find(All, p => p.Center.Equals(MapLayout.BossPosition)), Court = Array.Find(All, p => p.Center.Equals(MapLayout.ShrinePosition));

        /// <summary>The ground on both sides of every dash spot: a side and the one across the wall follow each other.</summary>
        public static readonly Place[] DashSides = SidesOf(MapLayout.DashSpots);

        static Places()
        {
            var ring = new List<int>[15];
            for (int i = 0; i < ring.Length; i++) ring[i] = new List<int>();
            foreach (var group in new[] { MawDoors, CourtDoors, All, DashSides })
                foreach (var place in group)
                    for (int phase = 0; phase < 2; phase++) place.Measure(phase, ring);
        }

        public static Place[] DoorsOf(Place lair) => lair == Maw ? MawDoors : CourtDoors;

        /// <summary>The named place closest to a point as the crow flies, for words such as "at the Vault".</summary>
        public static Place Near(Vec2 p)
        {
            Place best = All[0];
            foreach (var place in All) if (Vec2.SqrDistance(place.Center, p) < Vec2.SqrDistance(best.Center, p)) best = place;
            return best;
        }

        static Place[] SidesOf(Capsule[] spots)
        {
            var sides = new Place[spots.Length * 2];
            for (int i = 0; i < sides.Length; i++) sides[i] = new Place("a thin wall", PlaceKind.Door, i % 2 == 0 ? spots[i / 2].A : spots[i / 2].B);
            return sides;
        }

        static Place[] Both(Place[] dawn)
        {
            var all = new List<Place>(dawn);
            foreach (var place in dawn) if (place.Center.X != 0f) all.Add(place.Mirrored());
            return all.ToArray();
        }
    }
}
