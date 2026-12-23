using System;
using System.Collections.Generic;

namespace Emberveil.Sim
{
    /// <summary>Walkability grid for both bridge tides, with A* pathfinding. One instance per match.</summary>
    public sealed class NavGrid
    {
        public const float CellSize = 1f;
        const float Diagonal = 1.41421356f;

        public readonly int Width, Height;
        readonly bool[][] _ground = new bool[2][];

        // Search buffers, reused between searches. A cell's data is valid only when its stamp matches.
        readonly float[] _cost, _priority;
        readonly int[] _parent, _stamp, _heap, _heapIndex;
        readonly bool[] _closed;
        int _search, _heapCount;

        /// <summary>The bridge tide currently in force.</summary>
        public int Phase { get; set; }

        public NavGrid()
        {
            Width = (int)(MapLayout.HalfWidth * 2 / CellSize);
            Height = (int)(MapLayout.HalfHeight * 2 / CellSize);
            int n = Width * Height;
            for (int phase = 0; phase < 2; phase++)
            {
                _ground[phase] = new bool[n];
                for (int i = 0; i < n; i++) _ground[phase][i] = MapLayout.IsGround(CenterOf(i), phase);
            }
            _cost = new float[n]; _priority = new float[n]; _parent = new int[n];
            _stamp = new int[n]; _heap = new int[n]; _heapIndex = new int[n]; _closed = new bool[n];
        }

        public Vec2 CenterOf(int index) => new Vec2(
            (index % Width + 0.5f) * CellSize - MapLayout.HalfWidth,
            (index / Width + 0.5f) * CellSize - MapLayout.HalfHeight);

        int IndexOf(Vec2 p)
        {
            int x = (int)Math.Floor((p.X + MapLayout.HalfWidth) / CellSize);
            int y = (int)Math.Floor((p.Y + MapLayout.HalfHeight) / CellSize);
            return x < 0 || y < 0 || x >= Width || y >= Height ? -1 : y * Width + x;
        }

        public bool IsWalkable(Vec2 p) => IsWalkable(p, Phase);

        public bool IsWalkable(Vec2 p, int phase)
        {
            int i = IndexOf(p);
            return i >= 0 && _ground[phase][i];
        }

        public bool HasLineOfWalk(Vec2 a, Vec2 b)
        {
            float distance = Vec2.Distance(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(distance / (CellSize * 0.4f)));
            for (int i = 0; i <= steps; i++)
                if (!IsWalkable(Vec2.Lerp(a, b, i / (float)steps))) return false;
            return true;
        }

        /// <summary>Moves toward the target point, sliding along edges instead of leaving the ground.</summary>
        public Vec2 Slide(Vec2 from, Vec2 to)
        {
            if (IsWalkable(to)) return to;
            var alongX = new Vec2(to.X, from.Y);
            var alongY = new Vec2(from.X, to.Y);
            bool okX = IsWalkable(alongX), okY = IsWalkable(alongY);
            if (okX && okY) return Math.Abs(to.X - from.X) > Math.Abs(to.Y - from.Y) ? alongX : alongY;
            if (okX) return alongX;
            return okY ? alongY : from;
        }

        public Vec2 NearestWalkable(Vec2 p)
        {
            if (IsWalkable(p)) return p;
            var ground = _ground[Phase];
            float best = float.MaxValue;
            Vec2 result = p;
            for (int i = 0; i < ground.Length; i++)
            {
                if (!ground[i]) continue;
                Vec2 c = CenterOf(i);
                float d = Vec2.SqrDistance(c, p);
                if (d < best) { best = d; result = c; }
            }
            return result;
        }

        /// <summary>Fills <paramref name="path"/> with the waypoints after the start. Returns false if unreachable.</summary>
        public bool FindPath(Vec2 start, Vec2 goal, List<Vec2> path)
        {
            path.Clear();
            start = NearestWalkable(start);
            goal = NearestWalkable(goal);
            if (HasLineOfWalk(start, goal)) { path.Add(goal); return true; }

            int source = IndexOf(start), target = IndexOf(goal);
            var ground = _ground[Phase];
            _search++;
            _heapCount = 0;
            Touch(source);
            _cost[source] = 0f;
            _priority[source] = Heuristic(source, target);
            Push(source);

            while (_heapCount > 0)
            {
                int current = Pop();
                if (current == target) { BuildPath(source, target, start, goal, path); return true; }
                _closed[current] = true;
                int cx = current % Width, cy = current / Width;

                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                    int next = ny * Width + nx;
                    if (!ground[next]) continue;
                    bool diagonal = dx != 0 && dy != 0;
                    if (diagonal && (!ground[cy * Width + nx] || !ground[ny * Width + cx])) continue;

                    Touch(next);
                    if (_closed[next]) continue;
                    float cost = _cost[current] + (diagonal ? Diagonal : 1f);
                    if (cost >= _cost[next]) continue;
                    _cost[next] = cost;
                    _parent[next] = current;
                    _priority[next] = cost + Heuristic(next, target);
                    if (_heapIndex[next] < 0) Push(next); else SiftUp(_heapIndex[next]);
                }
            }
            return false;
        }

        float Heuristic(int a, int b)
        {
            int dx = Math.Abs(a % Width - b % Width), dy = Math.Abs(a / Width - b / Width);
            return Math.Max(dx, dy) + (Diagonal - 1f) * Math.Min(dx, dy);
        }

        void Touch(int i)
        {
            if (_stamp[i] == _search) return;
            _stamp[i] = _search;
            _cost[i] = float.MaxValue;
            _closed[i] = false;
            _heapIndex[i] = -1;
            _parent[i] = -1;
        }

        void BuildPath(int source, int target, Vec2 start, Vec2 goal, List<Vec2> path)
        {
            for (int i = target; i != source; i = _parent[i]) path.Add(CenterOf(i));
            path.Reverse();
            path[path.Count - 1] = goal;

            // Keep only the corners: skip every waypoint that can be walked past in a straight line.
            Vec2 anchor = start;
            int write = 0;
            for (int read = 0; read < path.Count; read++)
            {
                if (read + 1 < path.Count && HasLineOfWalk(anchor, path[read + 1])) continue;
                anchor = path[read];
                path[write++] = anchor;
            }
            path.RemoveRange(write, path.Count - write);
        }

        void Push(int cell)
        {
            _heap[_heapCount] = cell;
            _heapIndex[cell] = _heapCount;
            SiftUp(_heapCount++);
        }

        int Pop()
        {
            int top = _heap[0];
            _heapIndex[top] = -1;
            if (--_heapCount > 0)
            {
                _heap[0] = _heap[_heapCount];
                _heapIndex[_heap[0]] = 0;
                SiftDown(0);
            }
            return top;
        }

        void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (_priority[_heap[parent]] <= _priority[_heap[i]]) return;
                Swap(i, parent);
                i = parent;
            }
        }

        void SiftDown(int i)
        {
            while (true)
            {
                int left = i * 2 + 1, right = left + 1, best = i;
                if (left < _heapCount && _priority[_heap[left]] < _priority[_heap[best]]) best = left;
                if (right < _heapCount && _priority[_heap[right]] < _priority[_heap[best]]) best = right;
                if (best == i) return;
                Swap(i, best);
                i = best;
            }
        }

        void Swap(int a, int b)
        {
            (_heap[a], _heap[b]) = (_heap[b], _heap[a]);
            _heapIndex[_heap[a]] = a;
            _heapIndex[_heap[b]] = b;
        }
    }
}
