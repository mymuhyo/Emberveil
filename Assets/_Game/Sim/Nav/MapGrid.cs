using System;

namespace Emberveil.Sim
{
    /// <summary>The map sampled once into square cells. Walking and sight read it, and every match shares it.</summary>
    public static class MapGrid
    {
        public const float CellSize = 1f;
        const float SightStep = 0.7f;
        /// <summary>Within this distance a height difference hides nobody, so heroes at the edge of a slope see each other.</summary>
        const float ArmsLength = 3f;

        public static readonly int Width = (int)(MapLayout.HalfWidth * 2 / CellSize), Height = (int)(MapLayout.HalfHeight * 2 / CellSize);

        static readonly GroundKind[][] Kinds = { Sample(p => MapLayout.KindAt(p, 0)), Sample(p => MapLayout.KindAt(p, 1)) };
        static readonly int[] Levels = Sample(MapLayout.LevelAt);

        static T[] Sample<T>(Func<Vec2, T> at)
        {
            var cells = new T[Width * Height];
            for (int i = 0; i < cells.Length; i++) cells[i] = at(CenterOf(i));
            return cells;
        }

        public static Vec2 CenterOf(int index) => new Vec2(
            (index % Width + 0.5f) * CellSize - MapLayout.HalfWidth,
            (index / Width + 0.5f) * CellSize - MapLayout.HalfHeight);

        /// <summary>The cell under a point, or -1 outside the map.</summary>
        public static int IndexOf(Vec2 p)
        {
            int x = (int)Math.Floor((p.X + MapLayout.HalfWidth) / CellSize);
            int y = (int)Math.Floor((p.Y + MapLayout.HalfHeight) / CellSize);
            return x < 0 || y < 0 || x >= Width || y >= Height ? -1 : y * Width + x;
        }

        public static GroundKind KindOf(int index, int phase) => Kinds[phase][index];

        static readonly int Lowest = Min(Levels), Highest = -Min(Array.ConvertAll(Levels, level => -level));
        /// <summary>For each tide and eye level: how many sight steps can be skipped from a cell because nothing that blocks is closer. 0 blocks.</summary>
        static readonly byte[][][] Strides = { FindStrides(0), FindStrides(1) };

        static int Min(int[] values) { int min = values[0]; foreach (int v in values) min = Math.Min(min, v); return min; }

        static byte[][] FindStrides(int phase)
        {
            var all = new byte[Highest - Lowest + 1][];
            for (int level = Lowest; level <= Highest; level++)
            {
                // Distance in cells, also across corners, to the nearest wall or ground above the eye. Two sweeps are enough.
                var away = new int[Width * Height];
                for (int i = 0; i < away.Length; i++) away[i] = Kinds[phase][i] == GroundKind.Wall || Levels[i] > level ? 0 : 60;
                for (int i = 0; i < away.Length; i++) Closer(away, i, -1);
                for (int i = away.Length - 1; i >= 0; i--) Closer(away, i, 1);
                var strides = all[level - Lowest] = new byte[away.Length];
                // A walk shorter than this many cells minus one cannot reach what blocks. The small margin keeps rounding out of it.
                for (int i = 0; i < away.Length; i++) strides[i] = away[i] == 0 ? (byte)0 : (byte)(1 + (int)((away[i] - 1) / (SightStep + 0.001f)));
            }
            return all;
        }

        static void Closer(int[] away, int cell, int side)
        {
            int x = cell % Width, y = cell / Width;
            void Try(int nx, int ny) { if (nx >= 0 && ny >= 0 && nx < Width && ny < Height) away[cell] = Math.Min(away[cell], away[ny * Width + nx] + 1); }
            Try(x + side, y); Try(x - 1, y + side); Try(x, y + side); Try(x + 1, y + side);
        }

        /// <summary>
        /// Whether someone standing at one point can see another. Walls stop the view, and so does ground above the
        /// viewer: from a hill you see down, from the river you do not see up.
        /// </summary>
        public static bool HasSight(Vec2 from, Vec2 to, int phase)
        {
            int start = IndexOf(from), level = start < 0 ? 0 : Levels[start];
            float distance = Vec2.Distance(from, to);
            bool near = distance <= ArmsLength;
            int steps = (int)(distance / SightStep) + 1;
            // From the highest level only walls block, which is also the rule within arm's length.
            byte[] strides = Strides[phase][(near ? Highest : level) - Lowest];
            for (int i = 1; i < steps;)
            {
                int cell = IndexOf(Vec2.Lerp(from, to, i / (float)steps));
                if (cell < 0) { i++; continue; }
                if (strides[cell] == 0) return false;
                i += strides[cell];
            }
            // Someone on the first metre of a wall can be seen, but nobody above the viewer.
            int end = IndexOf(Vec2.Lerp(from, to, 1f));
            return near || end < 0 || Levels[end] <= level;
        }
    }
}
