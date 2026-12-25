using System;
using System.Collections.Generic;

namespace Emberveil.Sim
{
    /// <summary>What a team sees of the whole map at one moment, for drawing the fog. It follows the same rules as units do.</summary>
    public sealed class SightMap
    {
        /// <summary>Hidden is out of sight. Grass is in sight, but someone standing in it would not be noticed.</summary>
        public const byte Hidden = 0, Grass = 1, Seen = 2;

        public readonly byte[] Cells = new byte[MapGrid.Width * MapGrid.Height];
        // Towers and watch stones never move, so what they see is only worked out again after something changed.
        readonly byte[] _still = new byte[MapGrid.Width * MapGrid.Height];
        int _known = -1;

        static readonly int[] BrushOf = FindBrush();

        static int[] FindBrush()
        {
            var brush = new int[MapGrid.Width * MapGrid.Height];
            for (int i = 0; i < brush.Length; i++) brush[i] = MapLayout.BrushAt(MapGrid.CenterOf(i));
            return brush;
        }

        /// <summary>One unit that looks. Most stand still while they fight, so what they see is kept until they move.</summary>
        sealed class Eye
        {
            public Vec2 Place;
            public float Range;
            public int Brush, Phase, Turn;
            public bool Kept;
            public readonly List<int> Sees = new List<int>();   // cell * 4 + value
        }

        readonly Dictionary<int, Eye> _eyes = new Dictionary<int, Eye>();
        readonly List<Eye> _moving = new List<Eye>();
        readonly List<int> _gone = new List<int>();
        readonly Stack<Eye> _spare = new Stack<Eye>();
        int _turn;

        /// <summary>Forgets the last match.</summary>
        public void Clear() { _known = -1; _turn++; Forget(); }

        /// <summary>Drops everyone who did not look this time.</summary>
        void Forget()
        {
            _gone.Clear();
            foreach (var pair in _eyes) if (pair.Value.Turn != _turn) _gone.Add(pair.Key);
            foreach (int id in _gone) { _spare.Push(_eyes[id]); _eyes.Remove(id); }
        }

        public void Look(MatchSim sim, int team)
        {
            int phase = sim.Nav.Phase, state = phase * 2 + team + 4;
            foreach (var u in sim.Units) if (u.IsStructure && u.Team == team && u.Alive) state = state * 31 + u.Id;
            foreach (var stone in sim.Spots) if (stone.Kind == SpotKind.Stone) state = state * 31 + stone.Owner + 2;
            state &= int.MaxValue;
            if (state != _known)
            {
                _known = state;
                Array.Clear(_still, 0, _still.Length);
                foreach (var u in sim.Units) if (u.IsStructure && u.Team == team && u.Alive) Fill(_still, u.Position, sim.SightRange(u), u.Brush, phase);
                foreach (var stone in sim.Spots) if (stone.Kind == SpotKind.Stone && stone.Owner == team) Fill(_still, stone.Position, MatchSim.StoneSight, -1, phase);
            }
            Array.Copy(_still, Cells, Cells.Length);
            _turn++;
            _moving.Clear();
            foreach (var u in sim.Units)
            {
                if (u.IsStructure || u.Team != team || !u.Alive) continue;
                float range = sim.SightRange(u);
                bool known = _eyes.TryGetValue(u.Id, out var eye);
                if (!known) _eyes[u.Id] = eye = _spare.Count > 0 ? _spare.Pop() : new Eye();
                eye.Turn = _turn;
                if (known && eye.Place.Equals(u.Position) && eye.Range == range && eye.Brush == u.Brush && eye.Phase == phase)
                {
                    if (!eye.Kept) { eye.Kept = true; eye.Sees.Clear(); Fill(null, eye.Place, range, eye.Brush, phase, eye.Sees); }
                    foreach (int seen in eye.Sees) if (Cells[seen >> 2] < (seen & 3)) Cells[seen >> 2] = (byte)(seen & 3);
                    continue;
                }
                (eye.Place, eye.Range, eye.Brush, eye.Phase, eye.Kept) = (u.Position, range, u.Brush, phase, false);
                _moving.Add(eye);
            }
            // Those on the move come last, because they skip whatever someone else already sees.
            foreach (var eye in _moving) Fill(Cells, eye.Place, eye.Range, eye.Brush, phase);
            Forget();
        }

        /// <summary>Marks what one eye sees in <paramref name="cells"/>, or lists all of it in <paramref name="list"/>.</summary>
        static void Fill(byte[] cells, Vec2 eye, float range, int brush, int phase, List<int> list = null)
        {
            int left = Math.Max(0, (int)(eye.X - range + MapLayout.HalfWidth)), right = Math.Min(MapGrid.Width - 1, (int)(eye.X + range + MapLayout.HalfWidth));
            int low = Math.Max(0, (int)(eye.Y - range + MapLayout.HalfHeight)), high = Math.Min(MapGrid.Height - 1, (int)(eye.Y + range + MapLayout.HalfHeight));
            for (int y = low; y <= high; y++)
                for (int x = left; x <= right; x++)
                {
                    int cell = y * MapGrid.Width + x;
                    byte value = BrushOf[cell] >= 0 && BrushOf[cell] != brush ? Grass : Seen;
                    if (list == null && cells[cell] >= value) continue;
                    Vec2 at = MapGrid.CenterOf(cell);
                    if (Vec2.SqrDistance(eye, at) <= range * range && MapGrid.HasSight(eye, at, phase)) { if (list != null) list.Add(cell * 4 + value); else cells[cell] = value; }
                }
        }
    }
}
