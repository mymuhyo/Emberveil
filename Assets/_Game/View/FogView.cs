using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// Fog of war. Ground the player's team cannot see turns dusky, both in the world and on the small map. The picture
    /// holds how unseen each square metre is; it follows the truth a moment later, so edges drift instead of jumping.
    /// </summary>
    public sealed class FogView
    {
        const float Every = 0.1f, Speed = 3.2f;
        const byte Unseen = 255, Grass = 120;

        /// <summary>One pixel for each cell of the map: how unseen it is, in the alpha channel.</summary>
        public static Texture2D Picture { get; private set; }

        static readonly int Map = Shader.PropertyToID("_EvFogMap"), Strength = Shader.PropertyToID("_EvFog");
        const int Width = (int)MapLayout.HalfWidth * 2, Height = (int)MapLayout.HalfHeight * 2;

        readonly SightMap _sight = new SightMap();
        readonly byte[] _shown = new byte[Width * Height], _goal = new byte[Width * Height], _half = new byte[Width * Height];
        float _wait;
        bool _fresh, _moving;

        /// <summary>No fog: menus, and matches the player only watches.</summary>
        public static void Lift()
        {
            Shader.SetGlobalFloat(Strength, 0f);
            Shader.SetGlobalTexture(Map, Texture2D.blackTexture);
        }

        public void Begin()
        {
            Lift();
            _sight.Clear();
            _wait = 0f;
            _fresh = true;
        }

        /// <summary>Called every frame of a match.</summary>
        public void Show(MatchSim sim, int team, float dt)
        {
            if (team < 0) return;
            _wait -= dt;
            if (_wait <= 0f || _fresh) { _wait = Every; Look(sim, team); }
            if (_fresh)
            {
                _fresh = false;
                System.Array.Copy(_goal, _shown, _shown.Length);
                _moving = true;
                if (Picture == null) Picture = new Texture2D(Width, Height, TextureFormat.Alpha8, false, true) { name = "Fog", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                Shader.SetGlobalTexture(Map, Picture);
                Shader.SetGlobalFloat(Strength, 1f);
            }
            if (!_moving) return;
            int step = Mathf.Max(1, Mathf.RoundToInt(dt * Speed * 255f));
            bool moving = false;
            for (int i = 0; i < _shown.Length; i++)
            {
                int away = _goal[i] - _shown[i];
                if (away == 0) continue;
                moving = true;
                _shown[i] = (byte)(_shown[i] + (away > step ? step : away < -step ? -step : away));
            }
            _moving = moving;
            Picture.SetPixelData(_shown, 0);
            Picture.Apply(false);
        }

        static readonly int[][] Walls = { FindWalls(0), FindWalls(1) };

        static int[] FindWalls(int phase)
        {
            var walls = new System.Collections.Generic.List<int>();
            for (int i = Width + 1; i < Width * Height - Width - 1; i++) if (MapGrid.KindOf(i, phase) == GroundKind.Wall) walls.Add(i);
            return walls.ToArray();
        }

        static bool Lit(byte[] cells, int i, int step) => cells[i] != SightMap.Hidden && cells[i] != step;

        void Look(MatchSim sim, int team)
        {
            _sight.Look(sim, team);
            byte[] cells = _sight.Cells;
            // Sight ends on the first metre of a wall. The next two belong to the same stones, so they are lit as well.
            for (byte step = 3; step <= 4; step++)
                foreach (int i in Walls[sim.Nav.Phase])
                    if (cells[i] == SightMap.Hidden && (Lit(cells, i - 1, step) || Lit(cells, i + 1, step) || Lit(cells, i - Width, step) || Lit(cells, i + Width, step))) cells[i] = step;
            for (int i = 0; i < cells.Length; i++) _goal[i] = cells[i] == SightMap.Hidden ? Unseen : cells[i] == SightMap.Grass ? Grass : (byte)0;
            Soften(_goal, _half, 1);
            Soften(_half, _goal, Width);
            _moving = true;
        }

        /// <summary>Blurs along one direction, two cells to each side.</summary>
        static void Soften(byte[] from, byte[] to, int next)
        {
            int last = from.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                int a = i - 2 * next, b = i - next, c = i + next, d = i + 2 * next;
                if (a < 0) { a = i; if (b < 0) b = i; }
                if (d > last) { d = i; if (c > last) c = i; }
                to[i] = (byte)((from[a] + 4 * from[b] + 6 * from[i] + 4 * from[c] + from[d]) >> 4);
            }
        }
    }
}
