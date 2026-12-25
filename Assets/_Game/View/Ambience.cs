using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// What the map sounds like where the camera looks: wind in the northern leaves, water between the halves, dripping stone in
    /// the south, a hum in the bases, breath in the Maw and thin wind at the rim. By night crickets and an owl take over from the birds.
    /// </summary>
    public static class Ambience
    {
        static readonly string[] Names = { "amb_forest", "amb_ruin", "amb_river", "amb_base", "amb_maw", "amb_rim", "amb_night" };
        static readonly float[] Levels = new float[7];
        static float _wait, _next = 4f;

        /// <summary>How strong each place is at a point, 0 to 1, in the order of <see cref="Names"/>.</summary>
        public static void Weigh(Vec2 at, bool night, float[] levels)
        {
            float inland = Mathf.InverseLerp(76f, 58f, Mathf.Abs(at.X)), north = Mathf.InverseLerp(1f, 14f, at.Y), south = Mathf.InverseLerp(-3f, -14f, at.Y);
            float maw = Mathf.InverseLerp(20f, 6f, Vec2.Distance(at, MapLayout.BossPosition)), water = 0f, rim = 0f;
            for (int i = 0; i < 24; i++)
            {
                float turn = i % 8 * Mathf.PI / 4f, reach = 1f + i / 8 * 5f;
                Vec2 p = at + new Vec2(Mathf.Cos(turn), Mathf.Sin(turn)) * reach;
                float near = 1f - reach / 16f;
                if (MapLayout.LevelAt(p) < 0) water = Mathf.Max(water, near);
                if (MapGrid.IndexOf(p) < 0 || MapGrid.KindOf(MapGrid.IndexOf(p), 0) == GroundKind.Void) rim = Mathf.Max(rim, near);
            }
            levels[0] = Mathf.Max(north, 0.35f * (1f - south)) * inland * (1f - 0.5f * maw);     // a little wind in the open lane as well
            levels[1] = south * inland;
            levels[2] = water;
            levels[3] = Mathf.InverseLerp(48f, 60f, Mathf.Abs(at.X));
            levels[4] = maw;
            levels[5] = rim;
            levels[6] = night ? inland * (0.45f + 0.55f * north) * (1f - maw) : 0f;
        }

        /// <summary>Called every frame of a match with the spot the camera looks at.</summary>
        public static void Hear(Vector3 focus, bool night, float dt)
        {
            _next -= dt;
            if (_next <= 0f)
            {
                _next = Random.Range(3.5f, 8f);
                float forest = Levels[0], ruin = Levels[1], pan = Random.Range(-0.6f, 0.6f);
                if (Random.value < ruin * 0.8f) Sfx.Far("drip", 0.20f, pan);
                else if (Random.value < 0.3f + forest * 0.6f && Levels[4] < 0.4f) { if (!night) Sfx.Far("bird_" + Random.Range(1, 4), 0.14f, pan); else if (Random.value < 0.35f) Sfx.Far("owl", 0.18f, pan); }
            }
            _wait -= dt;
            if (_wait > 0f) return;
            _wait = 0.25f;
            Weigh(new Vec2(focus.x, focus.z), night, Levels);
            Sfx.Place(Names[0], Levels[0] * 0.30f);
            Sfx.Place(Names[1], Levels[1] * 0.30f);
            Sfx.Place(Names[2], Levels[2] * 0.26f);
            Sfx.Place(Names[3], Levels[3] * 0.24f);
            Sfx.Place(Names[4], Levels[4] * 0.42f);
            Sfx.Place(Names[5], Levels[5] * 0.20f);
            Sfx.Place(Names[6], Levels[6] * 0.16f);
        }

        /// <summary>Menus have only their music.</summary>
        public static void Hush() { foreach (string name in Names) Sfx.Place(name, 0f); _wait = 0f; }
    }
}
