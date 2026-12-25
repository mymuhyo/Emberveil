using System.Collections.Generic;
using System.Linq;
using Emberveil.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>Masonry and rock: towers laid stone by stone, the columns of the chasm, springs, shore rocks and drifting mist.</summary>
    public static partial class WorldBuilder
    {
        // ---- Towers ------------------------------------------------------------------------

        /// <summary>One ring of cut stones. <paramref name="radius"/> is the outer face, <paramref name="top"/> how far it leans in.</summary>
        static void Course(PropMesh kit, float radius, float y, float height, float depth, int count, float turn, Color tint, float moss, float over = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (turn + i * 360f / count) * Mathf.Deg2Rad, middle = radius - depth * 0.5f;
                float width = 2f * radius * Mathf.Sin(Mathf.PI / count) - 0.03f + over;
                kit.Block(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * middle, y + height * 0.5f, Mathf.Sin(a) * middle), Quaternion.Euler(Next(-0.8f, 0.8f), 90f - a * Mathf.Rad2Deg + Next(-1f, 1f), 0f), Vector3.one),
                    new Vector3(width, height - 0.015f, depth), Mathf.Min(0.07f, height * 0.18f), _random.Next(), tint * Next(0.93f, 1.07f), moss);
            }
        }

        static void Bronze(PropMesh kit, float angle, float radius, float y, Vector3 size, float lean = 0f)
        {
            float a = angle * Mathf.Deg2Rad;
            kit.Block(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius), Quaternion.Euler(0f, 90f - angle, 0f) * Quaternion.Euler(lean, 0f, 0f), Vector3.one), size, 0.05f, 3, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
        }

        /// <summary>A curved stone claw on a bronze foot, bending out and back in over the crystal.</summary>
        static void Claw(PropMesh kit, float angle, float radius, float y, float height, float thick, float inward)
        {
            float a = angle * Mathf.Deg2Rad;
            var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var path = new Vector3[7];
            for (int i = 0; i < path.Length; i++) { float t = i / 6f; path[i] = side * (radius + thick * 1.5f * Mathf.Sin(t * Mathf.PI * 0.85f) - inward * t * t) + Vector3.up * (y + height * t); }
            kit.Limb(path, thick * 1.12f, thick * 0.30f, 6, 0f, new Color(1.55f, 1.42f, 1.32f), 0f, PropMesh.Masonry);
            Bronze(kit, angle, radius + thick * 0.35f, y + height * 0.10f, new Vector3(thick * 1.5f, height * 0.10f, thick * 1.55f), 6f);
        }

        /// <summary>A tower: three broad steps, a narrowing shaft with ribs and bronze bands, a wide crown and claws around the crystal.</summary>
        static (PropMesh, MeshKit) Keep(float scale, int claws, int courses)
        {
            var kit = new PropMesh(); var cloth = new MeshKit();
            float s = scale, y = 0f;
            Color low = PaleStone * 0.86f, stone = PaleStone;
            Course(kit, 1.95f * s, -0.1f, 0.50f * s, 0.62f * s, 10, 0f, low, 0.42f); y = 0.36f * s;
            Course(kit, 1.62f * s, y, 0.40f * s, 0.55f * s, 10, 18f, low * 1.06f, 0.30f); y += 0.40f * s;
            Course(kit, 1.36f * s, y, 0.34f * s, 0.5f * s, 8, 0f, stone, 0.16f); y += 0.34f * s;
            float foot = y;
            for (int i = 0; i < courses; i++) { Course(kit, Mathf.Lerp(1.12f, 0.90f, i / (courses - 1f)) * s, y, 0.35f * s, 0.4f * s, 8, i % 2 * 22.5f, stone, 0f, 0.05f); y += 0.35f * s; }
            for (int i = 0; i < claws; i++)
            {
                float angle = i * 360f / claws + 45f, a = angle * Mathf.Deg2Rad;
                // Ribs climb the shaft under every claw.
                for (int k = 0; k < 4; k++)
                {
                    float t = k / 3f, r = Mathf.Lerp(1.26f, 0.98f, t) * s;
                    kit.Block(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * r, foot + (0.18f + k * 0.44f) * s, Mathf.Sin(a) * r), Quaternion.Euler(0f, 90f - angle, 0f) * Quaternion.Euler(-7f, 0f, 0f), Vector3.one), new Vector3(0.40f, 0.44f, 0.40f - 0.04f * k) * s, 0.06f, i * 4 + k, stone * 1.06f, k == 0 ? 0.3f : 0f);
                }
                foreach (float up in new[] { 0.42f, 1.18f }) Bronze(kit, angle, Mathf.Lerp(1.30f, 1.10f, up) * s, foot + up * s, new Vector3(0.50f, 0.14f, 0.46f) * s);
                Bronze(kit, angle, 1.27f * s, y + 0.20f * s, new Vector3(0.36f, 0.50f, 0.24f) * s, 6f);
                Bronze(kit, angle, 1.43f * s, y + 0.24f * s, new Vector3(0.18f, 0.18f, 0.10f) * s, 6f);
                Claw(kit, angle, 1.12f * s, y + 0.40f * s, 1.45f * s, 0.32f * s, 0.78f * s);
                Banner(cloth, Around(-(angle + 180f / claws)) * Matrix4x4.Translate(new Vector3(1.16f * s, 0f, 0f)), 0.52f * s, y - 0.06f * s, y - 1.15f * s, 0.10f);
            }
            for (int i = 0; i < 8; i++) foreach (float up in new[] { 0.42f, 1.18f }) Bronze(kit, i * 45f + 22.5f, (Mathf.Lerp(1.13f, 0.98f, up) - 0.05f) * s, foot + up * s, new Vector3(0.88f, 0.10f, 0.16f) * s);
            // A dark filling inside, so a stone that breaks off never shows an empty shell.
            kit.Column(new Vector3(0f, y + 0.1f * s, 0f), 0.80f * s, 1.9f * s, y, 8, 0f, PaleStone * 0.34f, PropMesh.Masonry, 0f);
            Course(kit, 1.12f * s, y, 0.18f * s, 0.6f * s, 8, 0f, low, 0f, 0.05f);
            Course(kit, 1.36f * s, y + 0.18f * s, 0.34f * s, 0.46f * s, 8, 22.5f, stone * 1.08f, 0.12f);
            kit.Column(new Vector3(0f, y + 0.36f * s, 0f), 1.0f * s, 2f * s, 0.3f, 8, 22.5f, PaleStone * 0.7f, PropMesh.Slab, 0f);
            Course(kit, 0.52f * s, y + 0.34f * s, 0.24f * s, 0.4f * s, 6, 0f, stone, 0f);
            return (kit, cloth);
        }

        /// <summary>The Core of a base: a stepped floor and six great claws of stone that hold the crystal.</summary>
        static (PropMesh, MeshKit) Heart()
        {
            var kit = new PropMesh(); var cloth = new MeshKit();
            Course(kit, 3.72f, -0.12f, 0.40f, 0.85f, 18, 0f, PaleStone * 0.86f, 0.40f);
            Course(kit, 3.08f, 0.24f, 0.32f, 0.75f, 14, 9f, PaleStone * 0.95f, 0.22f);
            kit.Column(new Vector3(0f, 0.50f, 0f), 2.5f, 5f, 0.4f, 14, 0f, PaleStone * 0.82f, PropMesh.Slab, 0.12f);
            Course(kit, 1.55f, 0.50f, 0.36f, 0.6f, 10, 0f, PaleStone, 0f);
            Course(kit, 1.24f, 0.84f, 0.30f, 0.6f, 8, 0f, PaleStone * 1.05f, 0f);
            for (int i = 0; i < 24; i++) Bronze(kit, i * 15f, 2.36f, 0.54f, new Vector3(0.60f, 0.08f, 0.14f));
            for (int i = 0; i < 8; i++) Bronze(kit, i * 45f + 22.5f, 1.0f, 1.16f, new Vector3(0.78f, 0.12f, 0.24f));
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f + 30f, a = angle * Mathf.Deg2Rad;
                kit.Block(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 2.85f, 0.72f, Mathf.Sin(a) * 2.85f), Quaternion.Euler(0f, 90f - angle, 0f), Vector3.one), new Vector3(0.95f, 0.9f, 0.95f), 0.10f, i + 2, PaleStone, 0.35f);
                kit.Block(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 2.85f, 1.24f, Mathf.Sin(a) * 2.85f), Quaternion.Euler(0f, 90f - angle, 0f), Vector3.one), new Vector3(0.78f, 0.3f, 0.78f), 0.07f, i + 5, PaleStone * 1.08f, 0f);
                Claw(kit, angle, 2.78f, 1.36f, 3.1f, 0.36f, 1.7f);
                Banner(cloth, Around(-angle) * Matrix4x4.Translate(new Vector3(3.36f, 0f, 0f)), 0.52f, 1.2f, 0.42f, 0.05f);
            }
            return (kit, cloth);
        }

        // ---- The chasm and the southern rim --------------------------------------------------

        /// <summary>Where springs break out of the rock above the chasm, seen from the middle of the boss island.</summary>
        static readonly float[] Springs = { 57f, 123f };

        /// <summary>How far from the boss the chasm's outer lip is in one direction.</summary>
        static float Lip(Vector2 way, bool island = false)
        {
            Vector2 boss = V2(MapLayout.BossPosition);
            if (island) { for (float r = 5f; r < 9f; r += 0.05f) if (Edge(boss + way * r) > 0f) return r; return 6.6f; }
            for (float r = 12.5f; r > 8f; r -= 0.05f) if (Edge(boss + way * r) > 0f) return r;
            return 10.4f;
        }

        /// <summary>Square columns of rock along every rim that faces the player, broken off at different heights. The chasm has its own.</summary>
        static void BuildCrags()
        {
            void Crag(Vector2 lip, Vector2 toGap, float width, float sink, bool mossy)
            {
                float ground = GroundHeight.At(lip.x - toGap.x, lip.y - toGap.y), yaw = Mathf.Atan2(toGap.x, toGap.y) * Mathf.Rad2Deg + Next(-7f, 7f);
                for (int step = 0; step < 2; step++)
                {
                    if (step == 1 && _random.NextDouble() < 0.35) break;
                    float tall = Next(3.2f, 5.5f), top = ground + (step == 0 ? sink : sink - Next(0.7f, 1.9f)), deep = Next(0.9f, 1.25f);
                    Vector2 p = lip + toGap * (step == 0 ? Next(-0.30f, -0.12f) : Next(0.28f, 0.55f));
                    Color tint = Grey() * (step == 0 ? 1.12f : 0.9f); tint.a = step == 0 ? 0.95f : 0.75f;
                    _low.At(p).Block(Matrix4x4.TRS(new Vector3(p.x, top - tall * 0.5f, p.y), Quaternion.Euler(Next(-3f, 3f), yaw, Next(-3f, 3f)), Vector3.one), new Vector3(width * Next(0.85f, 1.0f), tall, deep), 0.12f, _random.Next(100), tint, mossy ? Next(0.45f, 0.85f) : 0.2f, PropMesh.Cliff);
                }
            }
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 60000; attempt++)
            {
                var p = new Vector2(Next(-MapLayout.HalfWidth, MapLayout.HalfWidth), Next(-MapLayout.HalfHeight, 4f));
                if (Mathf.Abs(Edge(p)) > 0.12f || Outward(p).y > -0.15f || AtMaw(p) || AtDrain(p, 1.75f) || spots.Any(s => (s - p).sqrMagnitude < 1.45f)) continue;
                spots.Add(p);
                Crag(p, Outward(p), Next(1.0f, 1.7f), Next(-0.35f, 0.10f), true);
            }
        }

        /// <summary>Water that breaks out between boulders and falls into the chasm.</summary>
        static void Spring(PropMesh mesh, Vector2 lip, Vector2 way, float width, float forward, float above = 0.16f)
        {
            float top = GroundHeight.At(lip.x, lip.y) + above;
            float[] drop = { 0f, 0.02f, 0.22f, 0.9f, 2.2f, 4.2f, 7f, 10f }, inward = { -0.5f, 0.35f, 0.80f, 1.10f, 1.32f, 1.50f, 1.62f, 1.70f };
            for (int k = 1; k < inward.Length; k++) inward[k] += forward;
            var across = new Vector2(-way.y, way.x);
            const int columns = 8;
            int first = -1;
            for (int i = 0; i <= columns; i++)
            {
                float side = (i / (float)columns - 0.5f) * width;
                for (int k = 0; k < drop.Length; k++)
                {
                    float spread = 1f + 0.05f * drop[k] - 0.25f * (k == 0 ? 1f : 0f);
                    Vector2 p = lip + across * (side * spread) + way * (inward[k] - Mathf.Abs(side) * 0.12f);
                    int at = mesh.Add(new Vector3(p.x, top - drop[k], p.y), new Vector3(way.x, 0.3f, way.y).normalized, new Vector4(side * 0.9f + forward * 3f, drop[k], 0f, 0f), new Color(1f, Mathf.Abs(side) * 2f / width, 0f));
                    if (first < 0) first = at;
                }
            }
            int rows = drop.Length;
            for (int i = 0; i < columns; i++)
                for (int k = 0; k + 1 < rows; k++) { int a = first + i * rows + k, b = a + rows; mesh.Triangle(a, b, b + 1); mesh.Triangle(a, b + 1, a + 1); }
        }

        /// <summary>Stones and reeds along the water's edge, and boulders around the springs.</summary>
        static void BuildShore()
        {
            Vector2 boss = V2(MapLayout.BossPosition);
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 9000; attempt++)
            {
                var p = new Vector2(Next(-13f, 13f), Next(-MapLayout.HalfHeight, 26f));
                float y = GroundHeight.At(p.x, p.y);
                if (y > -0.40f || y < -0.86f || LaneDistance(p) < 5.2f || Edge(p) > -0.2f || WallDistance(p) < 0.35f || Vector2.Distance(p, V2(MapLayout.ShrinePosition)) < 6f) continue;
                if (spots.Any(s => (s - p).sqrMagnitude < 1.7f) || _random.NextDouble() < 0.25) continue;
                spots.Add(p);
                int count = 1 + _random.Next(3);
                for (int i = 0; i < count; i++)
                {
                    float s = Next(0.16f, 0.42f) * (i == 0 ? 1f : 0.6f);
                    Vector2 q = p + new Vector2(Next(-0.5f, 0.5f), Next(-0.5f, 0.5f)) * (i == 0 ? 0f : 1f);
                    _low.At(q).Boulder(Ground(q, s * 0.4f), new Vector3(s * 1.25f, s * 0.8f, s), _random, PropMesh.Cliff, 0.45f, Grey() * 1.05f, 12);
                }
            }
            foreach (float angle in Springs)
                for (int side = -1; side <= 1; side++)
                {
                    float a = angle * Mathf.Deg2Rad;
                    var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var across = new Vector2(-way.y, way.x);
                    Vector2 p = boss + way * (Lip(way) + (side == 0 ? 1.25f : 0.5f)) + across * (side * 1.55f);
                    _stone.At(p).Boulder(Ground(p, 0.18f), new Vector3(0.75f, side == 0 ? 0.62f : 0.7f, 0.7f), _random, PropMesh.Cliff, 0.8f, Grey(), 15);
                    if (side != 0) Bush(p + across * (side * 0.8f), 0.42f, 0);
                }
        }

        /// <summary>Clusters of glowing mushrooms at the foot of the northern walls. They matter most at night.</summary>
        static void BuildMushrooms(Transform root)
        {
            var kit = new MeshKit();
            var spots = new List<Vector2>();
            Color stem = new Color(0.72f, 0.80f, 0.86f);
            for (int attempt = 0; attempt < 12000 && spots.Count < 90; attempt++)
            {
                var p = new Vector2(Next(-60f, 60f), Next(7f, 38f));
                float wall = WallDistance(p);
                if (wall < 0.05f || wall > 0.45f || GroundHeight.At(p.x, p.y) < -0.3f || LaneDistance(p) < 5f || spots.Any(s => (s - p).sqrMagnitude < 9f)) continue;
                spots.Add(p);
                Color cap = _random.Next(3) == 0 ? new Color(0.72f, 0.45f, 1f) : new Color(0.30f, 0.92f, 0.90f);
                for (int i = 0, count = _random.Next(3, 6); i < count; i++)
                {
                    Vector2 q = p + new Vector2(Next(-0.35f, 0.35f), Next(-0.35f, 0.35f));
                    float s = Next(0.6f, 1.25f);
                    kit.Transform = Matrix4x4.TRS(Ground(q), Quaternion.Euler(Next(-10f, 10f), Next(0f, 360f), Next(-10f, 10f)), Vector3.one * s);
                    kit.Prism(5, 0.045f, 0.035f, -0.05f, 0.26f, stem, 0f, false);
                    kit.Prism(7, 0.17f, 0.12f, 0.22f, 0.31f, cap, 0f, false);
                    kit.Prism(7, 0.12f, 0.03f, 0.31f, 0.37f, cap, 0f);
                }
            }
            var go = Spawn(root, "Mushrooms", Save(kit.Build("scene_mushrooms"), "scene_mushrooms"), VertexMaterial("Mushroom", Color.white, 0.4f, new Color(0.05f, 0.42f, 0.46f)), true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- Undergrowth and debris ----------------------------------------------------------

        /// <summary>Ferns, roots and stumps in the wood; ivy, fallen columns and rubble in the ruins. All of it is low or hugs a wall.</summary>
        static void BuildUndergrowth()
        {
            Color fernDark = new Color(0.02f, 0.055f, 0.03f), fernLight = new Color(0.13f, 0.27f, 0.10f);
            void Fern(Vector2 p, float size)
            {
                float turn = Next(0f, 6.28f), tone = Next(0.8f, 1.25f);
                int fronds = _random.Next(7, 11);
                for (int i = 0; i < fronds; i++)
                {
                    float a = turn + i * 6.283f / fronds + Next(-0.2f, 0.2f);
                    _blades.At(p).Blade(Ground(p, -0.02f), size * Next(0.45f, 0.75f), size * 0.34f, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * Next(0.8f, 1.1f), fernDark, fernLight * tone, 0.6f);
                }
            }
            foreach (var wall in MapLayout.Walls)
            {
                Vector2 a = V2(wall.A), b = V2(wall.B), along = (b - a).sqrMagnitude > 0.01f ? (b - a).normalized : Vector2.right, across = new Vector2(-along.y, along.x);
                float half = wall.Radius - MapLayout.WallInset, length = Vector2.Distance(a, b);
                bool north = wall.A.Y > 0f;
                for (float u = Next(0f, 1f); u < length; u += north ? Next(0.9f, 2.0f) : Next(1.3f, 3.2f))
                {
                    float side = _random.Next(2) * 2 - 1;
                    Vector2 foot = a + along * u + across * (side * (half + Next(0.12f, 0.34f)));
                    if (GroundHeight.At(foot.x, foot.y) < -0.35f) continue;
                    if (north)
                    {
                        if (_random.NextDouble() < 0.72) Fern(foot, Next(0.5f, 0.85f));
                        else Root(a + along * u + across * (side * half * 0.8f), across * side + along * Next(-0.8f, 0.8f), Next(0.9f, 1.7f));
                    }
                    else
                    {
                        // Ivy spills over the caps and down one side.
                        if (_random.NextDouble() > 0.62) continue;
                        Vector2 q = a + along * u + across * (side * (half + 0.02f));
                        for (int k = 0; k < 3; k++) { Vector2 r = q + along * Next(-0.45f, 0.45f); _tufts.At(r).Leaves(Ground(r, 1.28f - k * 0.38f), 0.26f - 0.03f * k, Ground(q, 0.6f), 6, _random, new Color(0.10f, 0.12f, 0.08f), new Color(0.50f, 0.46f, 0.20f), 0.05f); }
                    }
                }
            }
            // Broken columns lie where halls once stood.
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 5000 && spots.Count < 26; attempt++)
            {
                var p = new Vector2(Next(-44f, 44f), Next(-38f, -9f));
                float wall = WallDistance(p);
                if (wall < 0.35f || wall > 1.1f || LaneDistance(p) < 6.2f || GroundHeight.At(p.x, p.y) < -0.9f || !IsFloor(p) || spots.Any(s => (s - p).sqrMagnitude < 36f)) continue;
                spots.Add(p);
                Drum(p, Next(0.26f, 0.34f), Next(0.5f, 0.95f));
                for (int i = 0; i < 3; i++) Rubble(p + new Vector2(Next(-0.7f, 0.7f), Next(-0.5f, 0.5f)), 0f, Next(0.10f, 0.20f), PaleStone);
            }
        }

        /// <summary>A root that leaves a wall, bends and sinks into the ground.</summary>
        static void Root(Vector2 from, Vector2 way, float length)
        {
            way = way.normalized;
            var side = new Vector2(-way.y, way.x);
            float bend = Next(-0.35f, 0.35f);
            var path = new Vector3[6];
            for (int i = 0; i < path.Length; i++) { float t = i / 5f; path[i] = Ground(from + way * (length * t) + side * (Mathf.Sin(t * 4f) * bend), Mathf.Lerp(0.42f, -0.06f, Mathf.Sqrt(t))); }
            _low.At(from).Limb(path, 0.15f, 0.045f, 6, 0f, Color.white, 0.35f);
        }

        /// <summary>One piece of a fallen column.</summary>
        static void Drum(Vector2 p, float radius, float length)
        {
            float a = Next(0f, 6.28f);
            var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            const int sides = 9;
            var kit = _stone.At(p);
            for (int i = 0; i < sides; i++)
            {
                float t = i * Mathf.PI * 2f / sides;
                Vector3 centre = Ground(p, radius * 0.8f), out_ = new Vector3(-way.y * Mathf.Cos(t), Mathf.Sin(t), way.x * Mathf.Cos(t));
                kit.Block(Matrix4x4.TRS(centre + out_ * (radius * 0.72f), Quaternion.LookRotation(out_, new Vector3(way.x, 0f, way.y)), Vector3.one), new Vector3(radius * 0.72f, length, radius * 0.56f), 0.03f, i, PaleStone * Next(0.92f, 1.05f), 0.35f);
            }
            kit.Block(Matrix4x4.TRS(Ground(p, radius * 0.8f), Quaternion.LookRotation(Vector3.up, new Vector3(way.x, 0f, way.y)), Vector3.one), new Vector3(radius * 1.1f, length * 0.94f, radius * 1.1f), 0.03f, 2, PaleStone * 0.85f, 0f);
        }

        /// <summary>Broken ledges with old trees behind the northern rim, so the arena ends in a wood and not in a line.</summary>
        static void BuildTerraces()
        {
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 9000; attempt++)
            {
                var p = new Vector2(Next(-MapLayout.HalfWidth, MapLayout.HalfWidth), Next(0f, MapLayout.HalfHeight + 6f));
                float edge = Edge(p);
                if (edge < 1.6f || edge > 5.5f || Outward(p).y < 0.35f || AtMaw(p) || AtColossus(p, 5f) || spots.Any(s => (s - p).sqrMagnitude < 21f)) continue;
                spots.Add(p);
                float size = Next(1.9f, 2.9f), y = -Next(0.7f, 1.9f) - edge * 0.25f;
                var kit = _low.At(p);
                kit.Boulder(new Vector3(p.x, y - size * 0.42f, p.y), new Vector3(size * 1.15f, size * 0.55f, size), _random, PropMesh.Cliff, 1f, Grey(), 17);
                kit.Boulder(new Vector3(p.x + Next(-0.3f, 0.3f), y - size * 1.35f, p.y), new Vector3(size * 0.85f, size * 1.4f, size * 0.8f), _random, PropMesh.Cliff, 0f, Grey() * 0.85f, 15);
                float mood = Mathf.PerlinNoise(p.x * 0.05f + 11f, p.y * 0.05f + 5f) + p.x * 0.004f;
                Tree(p, Next(1.15f, 1.6f), mood < 0.32f ? 1 : mood > 0.68f ? 2 : 0, false, y + 0.1f);
                for (int i = 0; i < 3; i++) { float a = Next(0f, 6.28f); Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * 0.75f; _tufts.At(q).Leaves(new Vector3(q.x, y + 0.2f, q.y), Next(0.5f, 0.8f), new Vector3(q.x, y - 0.3f, q.y), 16, _random, LeafDark[0], LeafLight[0], 0.1f); }
            }
        }

        // ---- Mist and light ----------------------------------------------------------------

        /// <summary>Thin cloud along the rims, and shafts of sun in the northern wood.</summary>
        static void BuildMist(Transform world)
        {
            var mist = new PropMesh();
            void Disc(Vector3 center, float inner, float outer, Color color)
            {
                const int sides = 28;
                float[] radius = { inner, Mathf.Lerp(inner, outer, 0.35f), Mathf.Lerp(inner, outer, 0.7f), outer }, alpha = { inner > 0f ? 0.6f : 1f, 1f, 0.7f, 0f };
                int first = -1;
                for (int i = 0; i <= sides; i++)
                    for (int k = 0; k < 4; k++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        int at = mist.Add(center + new Vector3(Mathf.Cos(a) * radius[k], 0f, Mathf.Sin(a) * radius[k]), Vector3.up, Vector4.zero, new Color(color.r, color.g, color.b, color.a * alpha[k]));
                        if (first < 0) first = at;
                    }
                for (int i = 0; i < sides; i++) for (int k = 0; k < 3; k++) { int a = first + i * 4 + k, b = a + 4; mist.Triangle(a, a + 1, b + 1); mist.Triangle(a, b + 1, b); }
            }
            var random = _random;
            _random = new System.Random(29);
            for (int i = 0; i < 46; i++)
            {
                float a = i / 46f * Mathf.PI * 2f;
                var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float r = 20f;
                while (r < 100f && Edge(way * r) < 0f) r += 0.5f;
                Vector2 p = way * (r + Next(2f, 5f));
                Disc(new Vector3(p.x, Next(-5.5f, -3.2f), p.y), 0f, Next(6f, 10f), new Color(0.90f, 0.80f, 0.94f, Next(0.35f, 0.65f)));
            }
            _random = random;
            Quiet(Spawn(world, "Mist", Save(mist.Build("mist"), "mist"), Material("Mist", "Emberveil/Mist", m => { m.SetTexture("_Map", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/clouds.png")); m.SetFloat("_Shaft", 0f); }), false));

            // Shafts lean along the sun and face the camera, which never turns.
            var shafts = new PropMesh();
            Vector3 fall = Quaternion.Euler(SunTurn) * Vector3.forward, back = -fall, across = Vector3.Cross(back, new Vector3(0f, 0.8f, -0.6f)).normalized;
            _random = new System.Random(17);
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 4000 && spots.Count < 34; attempt++)
            {
                var p = new Vector2(Next(-56f, 56f), Next(11f, 34f));
                if (LaneDistance(p) < 6f || !IsFloor(p) || AtMaw(p) || spots.Any(s => Vector2.Distance(s, p) < 6.5f)) continue;
                spots.Add(p);
                Shaft(p, 1f, 1f);
            }
            // Three broad ones stand in the open sky above the Maw.
            foreach (var p in new[] { new Vector2(-8.2f, 30.5f), new Vector2(-3.5f, 27f), new Vector2(7.5f, 31f) }) Shaft(p, 1.5f, 0.75f);
            void Shaft(Vector2 p, float broad, float bright)
            {
                for (int k = 0; k < 2; k++)
                {
                    Vector3 foot = Ground(p + new Vector2(Next(-1f, 1f), Next(-0.6f, 0.6f)), -0.1f);
                    float width = Next(1.0f, 2.4f) * broad, length = Next(9f, 13f), phase = Next(0f, 6f), strength = Next(0.3f, 0.7f) * bright;
                    int i = -1;
                    for (int j = 0; j < 4; j++)
                    {
                        float side = j == 0 || j == 3 ? -1f : 1f, up = j < 2 ? 0f : 1f;
                        int at = shafts.Add(foot + across * (side * width * (1f - 0.25f * up)) + back * (length * up), Vector3.up, new Vector4(side * 0.5f + 0.5f, up, phase, 0f), new Color(1f, 0.80f, 0.42f, strength));
                        if (i < 0) i = at;
                    }
                    shafts.Triangle(i, i + 2, i + 1); shafts.Triangle(i, i + 3, i + 2);
                }
            }
            _random = random;
            Quiet(Spawn(world, "Sun Shafts", Save(shafts.Build("shafts"), "shafts"), Material("SunShafts", "Emberveil/Mist", m => { m.SetFloat("_Shaft", 1f); m.renderQueue = 3010; }), false));

            static void Quiet(GameObject go) { var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
        }

        /// <summary>Petals and pollen that drift by day, fireflies that glow by night. The shader moves them, so they cost no script time.</summary>
        static void BuildMotes(Transform world)
        {
            _random = new System.Random(41);
            var kit = new PropMesh();
            for (int i = 0; i < 1500; i++)
            {
                var p = new Vector2(Next(-MapLayout.HalfWidth, MapLayout.HalfWidth), Next(-MapLayout.HalfHeight, MapLayout.HalfHeight));
                bool fly = i % 2 == 0;
                if (fly && (p.y < 6f || LaneDistance(p) < 5f) && _random.NextDouble() < 0.8) continue;
                Vector3 at = Ground(p, fly ? Next(0.5f, 1.8f) : Next(0.6f, 4f));
                Color color = fly ? new Color(1f, 0.82f, 0.32f) : p.x + Next(-20f, 20f) < 0f ? new Color(1f, 0.70f, 0.80f) : new Color(1f, 0.74f, 0.36f);
                int first = -1;
                for (int k = 0; k < 4; k++)
                {
                    int v = kit.Add(at, Vector3.up, new Vector4(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f, Next(0f, 0.01f) + i * 0.618f, fly ? 1f : 0f), color);
                    if (first < 0) first = v;
                }
                kit.Triangle(first, first + 2, first + 1); kit.Triangle(first, first + 3, first + 2);
            }
            var go = Spawn(world, "Motes", Save(kit.Build("motes"), "motes"), Material("Motes", "Emberveil/Motes", _ => { }), false);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>The sun stands behind the left shoulder of the far side, so forms get a bright edge and long shadows toward the player.</summary>
        static readonly Vector3 SunTurn = new Vector3(46f, 118f, 0f);
    }
}
