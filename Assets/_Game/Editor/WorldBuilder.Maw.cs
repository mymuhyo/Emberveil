using System.Collections.Generic;
using System.Linq;
using Emberveil.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>The Maw: a carved island inside a ring of cliffs over whirling cloud, where the boss sleeps.</summary>
    public static partial class WorldBuilder
    {
        static Vector2 MawHeart => V2(MapLayout.BossPosition);
        static readonly Color MawStone = new Color(0.72f, 0.86f, 1.00f), MawFloor = new Color(0.60f, 0.75f, 0.90f), MawPillar = new Color(1.10f, 1.24f, 1.38f);
        /// <summary>Directions of the four standing stones around the island, seen from its middle.</summary>
        static readonly float[] Standing = { 150f, 30f, 218f, 322f };

        static readonly List<Vector3> CrystalGlow = new();

        static Vector2 Way(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        static bool AtCrossing(Vector2 p, float room) => MapLayout.Bridges.Any(b => Vec2.DistanceToSegment(ToMap(p), b.Span.A, b.Span.B) < room);
        static bool AtSpring(float angle, float room) => Springs.Any(s => Mathf.Abs(Mathf.DeltaAngle(s, angle)) < room);

        static void BuildMaw(Transform world)
        {
            var random = _random;
            _random = new System.Random(53);
            var root = Child(world, "Maw");
            var view = root.gameObject.AddComponent<MawView>();
            Material rock = RockMaterial();
            var stone = new PropMesh(); var leaves = new PropMesh();
            Color dark = new Color(0.055f, 0.075f, 0.040f), light = new Color(0.165f, 0.205f, 0.075f);

            MawCliffs(stone, leaves, dark, light);
            Spawn(root, "Cliffs", Save(stone.Build("maw_cliffs"), "maw_cliffs"), rock, true);
            stone = new PropMesh();
            MawPaving(root, stone);
            Spawn(root, "Floor", Save(stone.Build("maw_floor"), "maw_floor"), rock, true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Roots of the northern wood hang over the edge.
            stone = new PropMesh();
            for (float angle = -14f; angle < 200f; angle += Next(8f, 17f))
            {
                if (AtSpring(angle, 11f)) continue;
                Vector2 way = Way(angle), lip = MawHeart + way * Lip(way);
                if (AtCrossing(lip, 2.9f)) continue;
                MawRoot(stone, lip, -way, Next(1.8f, 4.6f), Next(0.13f, 0.22f));
                if (_random.NextDouble() < 0.6) MawRoot(stone, lip + new Vector2(-way.y, way.x) * Next(-0.7f, 0.7f), -way, Next(1.0f, 2.4f), Next(0.07f, 0.12f));
            }
            Spawn(root, "Roots", Save(stone.Build("maw_roots"), "maw_roots"), rock, true);
            Spawn(root, "Ivy", Save(leaves.Build("maw_ivy"), "maw_ivy"), LeafMaterial("Leaves", 0f), true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            MawCrystals(root);
            view.Use(MawStandingStones(root, rock), MawDrift(root, rock), UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/cloudsea.png"));
            MawClouds(root);
            _random = random;
        }

        // ---- Rock --------------------------------------------------------------------------

        /// <summary>Broad square columns, broken into steps that go down into the cloud.</summary>
        static void MawCliffs(PropMesh stone, PropMesh ivy, Color dark, Color light)
        {
            for (int ring = 0; ring < 2; ring++)
            {
                bool island = ring == 1;
                float radius = island ? 6.6f : 10.3f;
                for (float angle = 0f; angle < 359f;)
                {
                    float width = Next(1.15f, 2.15f), step = width / radius * Mathf.Rad2Deg;
                    if (angle + step > 352f) { step = 360f - angle; width = step * Mathf.Deg2Rad * radius; }
                    float middle = angle + step * 0.5f;
                    angle += step;
                    Vector2 way = Way(middle), lip = MawHeart + way * Lip(way, island), toGap = island ? way : -way, across = new Vector2(-way.y, way.x);
                    float ground = GroundHeight.At(lip.x - toGap.x, lip.y - toGap.y), yaw = Mathf.Atan2(toGap.x, toGap.y) * Mathf.Rad2Deg;
                    bool crossing = AtCrossing(lip, 2.4f), river = !island && GroundHeight.At(lip.x + way.x, lip.y + way.y) < WaterLevel, spring = !island && AtSpring(middle, 8f);
                    float out_ = -0.32f, top = ground + (crossing || spring ? -0.45f : river ? -0.16f : Next(-0.10f, 0.20f));
                    bool far = !island && way.y > 0.25f;
                    // The far wall faces the camera: fewer steps there, so its tall faces show.
                    int ranks = 1 + (_random.NextDouble() < (far ? 0.45 : 0.85) ? 1 : 0) + (_random.NextDouble() < (far ? 0.1 : 0.5) ? 1 : 0);
                    for (int rank = 0; rank < ranks; rank++)
                    {
                        float deep = Next(1.15f, 1.5f), tall = Next(6.0f, 8.0f), wide = width * (rank == 0 ? Next(0.93f, 1.0f) : Next(0.60f, 0.90f));
                        Vector2 p = lip + toGap * out_ + across * (rank == 0 ? 0f : Next(-0.25f, 0.25f) * width);
                        Color tint = MawStone * Next(0.88f, 1.10f); tint.a = rank == 0 ? 0.95f : rank == 1 ? 0.82f : 0.68f;
                        float moss = crossing ? 0.2f : rank == 0 ? (island ? Next(0.35f, 0.75f) : Next(0.80f, 1.0f)) : Next(0.05f, 0.45f);
                        stone.Block(Matrix4x4.TRS(new Vector3(p.x, top - tall * 0.5f, p.y), Quaternion.Euler(Next(-2f, 2f), yaw + Next(-5f, 5f), Next(-2f, 2f)), Vector3.one), new Vector3(wide, tall, deep), 0.10f, _random.Next(100), tint, moss, PropMesh.Cliff);
                        // A thin slab split off the top keeps the outline from looking like a row of boxes.
                        if (rank < 2 && !crossing && !river && _random.NextDouble() < 0.45)
                            stone.Block(Matrix4x4.TRS(new Vector3(p.x, top + 0.02f, p.y) + new Vector3(across.x, 0f, across.y) * Next(-0.2f, 0.2f), Quaternion.Euler(Next(-4f, 4f), yaw + Next(-14f, 14f), Next(-4f, 4f)), Vector3.one), new Vector3(wide * Next(0.45f, 0.75f), 0.34f, deep * Next(0.6f, 0.85f)), 0.08f, _random.Next(100), tint * 1.06f, moss, PropMesh.Cliff);
                        out_ += Next(0.62f, 0.85f);
                        top -= rank == 0 ? Next(0.55f, 1.9f) : Next(1.0f, 2.4f);
                    }
                    if (crossing || river) continue;
                    // Ivy and grass spill over the lip.
                    if (_random.NextDouble() < (island ? 0.45 : 0.6))
                        for (int k = 0, count = _random.Next(2, 5); k < count; k++)
                        {
                            Vector2 q = lip + toGap * (0.30f + 0.10f * k) + across * Next(-0.4f, 0.4f) * width;
                            ivy.Leaves(new Vector3(q.x, ground + 0.08f - 0.42f * k, q.y), 0.36f - 0.05f * k, new Vector3(lip.x, ground - 0.6f, lip.y), 7, _random, dark, light, 0.06f);
                        }
                }
            }
            // Boulders split the river where it reaches the edge.
            for (float angle = 200f; angle < 341f; angle += Next(6f, 12f))
            {
                Vector2 way = Way(angle), p = MawHeart + way * (RiverLip(way) + Next(-0.1f, 0.5f));
                if (AtCrossing(p, 2.9f) || GroundHeight.At(p.x + way.x, p.y + way.y) > WaterLevel) continue;
                float s = Next(0.28f, 0.62f);
                stone.Boulder(new Vector3(p.x, WaterLevel - s * 0.05f, p.y), new Vector3(s * 1.2f, s * 0.85f, s), _random, PropMesh.Cliff, 0.55f, MawStone, 14);
                if (_random.NextDouble() < 0.5) stone.Boulder(new Vector3(p.x + way.x * 0.7f, WaterLevel - 0.05f, p.y + way.y * 0.7f), new Vector3(s * 0.6f, s * 0.5f, s * 0.5f), _random, PropMesh.Cliff, 0.3f, MawStone, 12);
            }
        }

        /// <summary>Where the river tips over the edge. The line wanders, because water wears stone unevenly.</summary>
        static float RiverLip(Vector2 way) => 10.35f + 0.9f * (Mathf.PerlinNoise(way.x * 4.2f + 31f, way.y * 4.2f + 12f) - 0.5f);

        /// <summary>A root that crosses the ground, bends over the lip and hangs down the wall.</summary>
        static void MawRoot(PropMesh wood, Vector2 lip, Vector2 toGap, float drop, float thick)
        {
            var across = new Vector2(-toGap.y, toGap.x);
            float sway = Next(-0.7f, 0.7f), ground = GroundHeight.At(lip.x - toGap.x, lip.y - toGap.y);
            var path = new List<Vector3>();
            for (int i = 0; i < 4; i++) { float t = i / 3f; Vector2 p = lip - toGap * Mathf.Lerp(1.7f, 0.1f, t) + across * (sway * (1f - t) + Mathf.Sin(t * 5f) * 0.12f); path.Add(Ground(p, Mathf.Lerp(-0.05f, 0.26f, t))); }
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 5f;
                Vector2 p = lip + toGap * (0.62f + 0.25f * Mathf.Sin(t * 2.6f)) + across * (Mathf.Sin(t * 4.2f + sway * 5f) * 0.26f);
                path.Add(new Vector3(p.x, ground + 0.12f - drop * t, p.y));
            }
            wood.Limb(path, thick, thick * 0.22f, 6, 0f, new Color(1.05f, 0.95f, 0.85f), 0.25f);
        }

        // ---- Floor -------------------------------------------------------------------------

        /// <summary>The dial: rings of cut stone with channels of light between them. The outer channel is a clock for the boss.</summary>
        static void MawPaving(Transform root, PropMesh stone)
        {
            Vector3 middle = Ground(MawHeart, 0.045f);
            void Lay(float inner, float outer, int count, float turn, float lost, float moss)
            {
                float each = 360f / count, gap = 0.035f / outer * Mathf.Rad2Deg;
                for (int i = 0; i < count; i++)
                {
                    float from = turn + i * each, to = from + each;
                    Vector2 far = MawHeart + Way((from + to) * 0.5f) * outer;
                    if (_random.NextDouble() < lost || Edge(far) > -0.10f || AtCrossing(far, 0.4f) && outer > 5.6f) continue;
                    // Joints that carry a ray of light are wider.
                    float left = Mathf.Abs(Mathf.DeltaAngle(from * 8f, 0f)) < 1f && inner > 2f ? 0.075f / outer * Mathf.Rad2Deg : gap, right = Mathf.Abs(Mathf.DeltaAngle(to * 8f, 0f)) < 1f && inner > 2f ? 0.075f / outer * Mathf.Rad2Deg : gap;
                    float sunk = Next(0f, 0.022f);
                    stone.Tile(middle + Vector3.down * sunk, inner, outer, from + left, to - right, 0.05f, 0.07f, _random.Next(), MawFloor * Next(0.86f, 1.08f), moss * Next(0.4f, 1.3f));
                }
            }
            Lay(0.02f, 0.98f, 6, 0f, 0f, 0f);
            Lay(1.03f, 2.18f, 10, 9f, 0f, 0.05f);
            Lay(2.40f, 3.66f, 16, 0f, 0f, 0.10f);
            Lay(3.71f, 5.06f, 24, 0f, 0f, 0.16f);
            Lay(5.32f, 6.30f, 28, 5f, 0.14f, 0.55f);

            var lines = new PropMesh();
            Vector3 low = middle + Vector3.down * 0.028f;
            void Channel(float inner, float outer, float kind, int sides)
            {
                for (int i = 0; i < sides; i++)
                {
                    int first = -1;
                    for (int k = 0; k < 4; k++)
                    {
                        float t = (i + (k == 1 || k == 2 ? 1f : 0f)) / sides, radius = k < 2 ? inner : outer;
                        // The clock starts at the bridge, where most heroes come in.
                        Vector2 way = Way(270f - 360f * t);
                        int at = lines.Add(low + new Vector3(way.x * radius, 0f, way.y * radius), Vector3.up, new Vector4(t, kind, radius, k < 2 ? 0f : 1f), Color.white);
                        if (first < 0) first = at;
                    }
                    lines.Triangle(first, first + 2, first + 1); lines.Triangle(first, first + 3, first + 2);
                }
            }
            Channel(5.03f, 5.35f, 0f, 96);
            Channel(2.15f, 2.43f, 1f, 48);
            for (int i = 0; i < 8; i++)
            {
                Vector2 way = Way(i * 45f), across = new Vector2(-way.y, way.x) * 0.085f;
                int a = -1;
                foreach (var (r, s) in new[] { (2.40f, -1f), (2.40f, 1f), (5.08f, 1f), (5.08f, -1f) })
                {
                    int at = lines.Add(low + new Vector3(way.x * r + across.x * s, 0.002f, way.y * r + across.y * s), Vector3.up, new Vector4(0f, 1f, r, s * 0.5f + 0.5f), Color.white);
                    if (a < 0) a = at;
                }
                lines.Triangle(a, a + 1, a + 2); lines.Triangle(a, a + 2, a + 3);
            }
            Spawn(root, "Dial", Save(lines.Build("maw_dial"), "maw_dial"), Material("Dial", "Emberveil/Dial", _ => { }), true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- Standing stones, crystals and drifting rocks ----------------------------------

        /// <summary>Four old stones on spurs of rock. One after another they light up while the boss gathers strength.</summary>
        static Renderer[] MawStandingStones(Transform root, Material rock)
        {
            var body = new PropMesh();
            var runes = new Renderer[Standing.Length];
            Material glow = VertexMaterial("MawRune", Color.white, 0.2f, Palette.Frost * 0.5f);
            for (int i = 0; i < Standing.Length; i++)
            {
                bool north = i < 2;
                Vector2 way = Way(Standing[i]), p = MawHeart + way * (Lip(way, true) + 0.42f);
                float ground = GroundHeight.At(MawHeart.x, MawHeart.y), height = north ? 3.7f : 1.75f, wide = north ? 1.45f : 1.15f, yaw = way.x > 0f ? -14f : 14f;
                body.Block(Matrix4x4.TRS(new Vector3(p.x, ground - 3.1f, p.y), Quaternion.Euler(0f, 90f - Standing[i], 0f), Vector3.one), new Vector3(2.3f, 6.1f, 1.8f), 0.14f, i + 3, MawStone, 0.8f, PropMesh.Cliff);
                Matrix4x4 place = Matrix4x4.TRS(new Vector3(p.x, ground - 0.15f, p.y), Quaternion.Euler(north ? 4f : 0f, yaw, way.x > 0f ? -4f : 4f), Vector3.one);
                body.Block(place * Matrix4x4.Translate(new Vector3(0f, height * 0.36f, 0f)), new Vector3(wide, height * 0.76f, 0.72f), 0.17f, i, MawPillar, 0.30f, PropMesh.Cliff);
                body.Block(place * Matrix4x4.TRS(new Vector3(0.04f, height * 0.84f, 0f), Quaternion.Euler(0f, 0f, 7f), Vector3.one), new Vector3(wide * 0.80f, height * 0.36f, 0.64f), 0.19f, i + 5, MawPillar * 1.05f, 0.85f, PropMesh.Cliff);
                body.Block(place * Matrix4x4.TRS(new Vector3(wide * 0.62f, 0.18f, 0.05f), Quaternion.Euler(8f, 30f, -12f), Vector3.one), new Vector3(0.42f, 0.6f, 0.36f), 0.1f, i + 8, MawStone, 0.7f, PropMesh.Cliff);
                // The mark faces the camera: a diamond with an eye, on a line.
                var mark = new MeshKit();
                float size = north ? 0.40f : 0.29f;
                mark.Transform = place * Matrix4x4.TRS(new Vector3(0f, height * 0.50f, -0.37f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one);
                mark.Hoop(4, size, size + 0.10f, 0f, 0.02f, Color.white);
                mark.Hoop(8, 0f, size * 0.36f, 0f, 0.02f, Color.white);
                mark.Transform = place * Matrix4x4.Translate(new Vector3(0f, height * 0.50f, -0.37f));
                foreach (float s in new[] { -1f, 1f }) mark.Box(new Vector3(0f, s * (size + 0.32f), 0f), new Vector3(0.09f, 0.36f, 0.03f), Color.white);
                runes[i] = Spawn(root, "Standing Rune " + i, Save(mark.Build("maw_rune_" + i), "maw_rune_" + i), glow, false).GetComponent<MeshRenderer>();
                runes[i].shadowCastingMode = ShadowCastingMode.Off;
            }
            Spawn(root, "Standing Stones", Save(body.Build("maw_stones"), "maw_stones"), rock, true);
            return runes;
        }

        /// <summary>Crystals like those on the boss's back grow out of the walls.</summary>
        static void MawCrystals(Transform root)
        {
            CrystalGlow.Clear();
            MeshKit violet = new MeshKit(), blue = new MeshKit();
            foreach (var (angle, island) in new[] { (44f, false), (80f, false), (101f, false), (136f, false), (196f, false), (344f, false), (207f, true), (238f, true), (302f, true), (333f, true), (170f, true), (10f, true) })
            {
                Vector2 way = Way(angle + Next(-3f, 3f)), toGap = island ? way : -way, p = MawHeart + way * Lip(way, island) + toGap * Next(0.55f, 0.95f);
                float y = GroundHeight.At(MawHeart.x, MawHeart.y) - Next(0.9f, 2.3f);
                CrystalGlow.Add(new Vector3(p.x + toGap.x * 0.4f, y + 0.4f, p.y + toGap.y * 0.4f));
                for (int i = 0, count = _random.Next(4, 7); i < count; i++)
                {
                    MeshKit kit = i % 3 == 2 ? blue : violet;
                    float size = i == 0 ? Next(1.15f, 1.6f) : Next(0.5f, 1.0f);
                    Vector3 lean = new Vector3(toGap.x, 0f, toGap.y) * Next(0.35f, 0.9f) + Vector3.up + new Vector3(-way.y, 0f, way.x) * Next(-0.8f, 0.8f);
                    kit.Transform = Matrix4x4.TRS(new Vector3(p.x, y, p.y) + new Vector3(-way.y, 0f, way.x) * Next(-0.35f, 0.35f), Quaternion.FromToRotation(Vector3.up, lean) * Quaternion.Euler(0f, Next(0f, 360f), 0f), Vector3.one * size);
                    kit.Crystal(6, 0.20f, -0.25f, 0.72f, 1.05f, Color.white);
                }
            }
            // Lamps of the same crystal on the ends of the stone bridge.
            foreach (var bridge in MapLayout.Bridges)
            {
                if (bridge.Phase >= 0) continue;
                Vector2 a = V2(bridge.Span.A), along = (V2(bridge.Span.B) - a).normalized;
                foreach (Vector2 end in new[] { a + along * RailFrom, V2(bridge.Span.B) - along * RailShort })
                    foreach (float side in new[] { -1f, 1f })
                    {
                        blue.Transform = Matrix4x4.TRS(Ground(end + new Vector2(-along.y, along.x) * side * RailSide, 1.42f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 0.62f);
                        blue.Crystal(6, 0.24f, -0.10f, 0.42f, 0.92f, Color.white);
                    }
            }
            foreach (var (kit, name, color, light) in new[] { (violet, "maw_violet", new Color(0.72f, 0.26f, 1f), new Color(1.1f, 0.35f, 1.5f)), (blue, "maw_blue", new Color(0.25f, 0.80f, 1f), new Color(0.2f, 1.1f, 1.5f)) })
                Spawn(root, name, Save(kit.Build(name), name), Material(name == "maw_blue" ? "MawBlue" : "MawViolet", "Emberveil/Crystal", m => { m.SetColor("_BaseColor", color); m.SetColor("_Emission", light); }), true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Broken pieces that never finished falling. MawView lets them drift.</summary>
        static Transform[] MawDrift(Transform root, Material rock)
        {
            var pieces = new List<Transform>();
            foreach (var (angle, radius, y, size) in new[] { (205f, 8.4f, -1.5f, 0.55f), (232f, 8.9f, -2.6f, 0.38f), (337f, 8.5f, -1.7f, 0.62f), (312f, 8.8f, -2.9f, 0.36f), (158f, 8.6f, -1.9f, 0.42f), (24f, 8.5f, -2.2f, 0.46f), (246f, 8.3f, -3.3f, 0.5f), (293f, 8.4f, -3.5f, 0.44f) })
            {
                var mesh = new PropMesh();
                mesh.Boulder(Vector3.zero, new Vector3(size, size * 1.15f, size * 0.85f), _random, PropMesh.Cliff, 0.35f, MawStone, 14, 3.5f);
                mesh.Boulder(new Vector3(size * 1.3f, -size * 0.5f, size * 0.2f), Vector3.one * size * 0.32f, _random, PropMesh.Cliff, 0f, MawStone, 11, 3f);
                string file = "maw_drift_" + pieces.Count;
                var piece = Spawn(root, file, Save(mesh.Build(file), file), rock, false).transform;
                Vector2 p = MawHeart + Way(angle) * radius;
                piece.position = new Vector3(p.x, y, p.y);
                pieces.Add(piece);
            }
            return pieces.ToArray();
        }

        // ---- Cloud and spray ---------------------------------------------------------------

        static void MawClouds(Transform root)
        {
            var mesh = new PropMesh();
            const int sides = 72;
            // From the bottom up, because clear things are drawn in the order they are written.
            foreach (var (y, layer, strength) in new[] { (-7.6f, 0f, 1f), (-6.6f, 1f, 0.95f), (-5.3f, 2f, 0.92f), (-3.9f, 3f, 0.30f) })
            {
                float[] radius = { 5.4f, 6.8f, 8.4f, 10.2f, 12.6f }, fade = layer > 2f ? new[] { 0f, 0.7f, 1f, 0.7f, 0f } : new[] { 1f, 1f, 1f, 1f, 1f };
                int first = -1, rows = radius.Length;
                for (int i = 0; i <= sides; i++)
                    for (int k = 0; k < rows; k++)
                    {
                        Vector2 p = MawHeart + Way(i * 360f / sides) * radius[k];
                        int at = mesh.Add(new Vector3(p.x, y, p.y), Vector3.up, new Vector4(0f, 0f, layer, 0f), new Color(1f, 1f, 1f, strength * fade[k]));
                        if (first < 0) first = at;
                    }
                for (int i = 0; i < sides; i++) for (int k = 0; k + 1 < rows; k++) { int a = first + i * rows + k, b = a + rows; mesh.Triangle(a, a + 1, b + 1); mesh.Triangle(a, b + 1, b); }
            }
            // Spray stands facing the camera, which never turns.
            Vector3 right = Vector3.right, up = Quaternion.Euler(53f, 0f, 0f) * Vector3.up;
            void Spray(Vector3 at, float wide, float high, float strength, Color color)
            {
                int first = -1;
                float phase = Next(0f, 1f);
                for (int k = 0; k < 4; k++)
                {
                    float x = k == 0 || k == 3 ? -1f : 1f, y = k < 2 ? -1f : 1f;
                    int v = mesh.Add(at + right * (x * wide) + up * (y * high), Vector3.up, new Vector4(x, y, phase, 1f), new Color(color.r, color.g, color.b, strength));
                    if (first < 0) first = v;
                }
                mesh.Triangle(first, first + 2, first + 1); mesh.Triangle(first, first + 3, first + 2);
            }
            var white = new Color(0.93f, 0.95f, 1f); var haze = new Color(0.84f, 0.74f, 0.98f);
            foreach (float angle in Springs)
            {
                Vector2 way = Way(angle), foot = MawHeart + way * (Lip(way) - 1.35f);
                for (int i = 0; i < 4; i++) Spray(new Vector3(foot.x + Next(-0.9f, 0.9f), Next(-4.6f, -3.1f), foot.y + Next(-0.3f, 0.2f)), Next(1.2f, 1.8f), Next(0.9f, 1.4f), Next(0.35f, 0.6f), white);
            }
            for (float angle = 212f; angle < 330f; angle += 13f)
            {
                Vector2 way = Way(angle), foot = MawHeart + way * 9.0f;
                if (AtCrossing(foot, 2.2f)) continue;
                Spray(new Vector3(foot.x, Next(-3.9f, -2.6f), foot.y), Next(1.1f, 1.7f), Next(0.8f, 1.2f), Next(0.10f, 0.20f), white);
            }
            for (int i = 0; i < 6; i++) { Vector2 p = MawHeart + Way(i * 60f + Next(-10f, 10f)) * Next(8f, 9.2f); Spray(new Vector3(p.x, Next(-3.6f, -2.2f), p.y), Next(1.6f, 2.4f), Next(0.7f, 1.1f), Next(0.05f, 0.10f), haze); }
            foreach (Vector3 at in CrystalGlow) Spray(at, 1.2f, 1.0f, 0.20f, new Color(0.95f, 0.45f, 1.30f));
            var cloud = Spawn(root, "Cloud", Save(mesh.Build("maw_cloud"), "maw_cloud"), Material("MawCloud", "Emberveil/Maw", _ => { }), false).GetComponent<MeshRenderer>();
            cloud.shadowCastingMode = ShadowCastingMode.Off;
            cloud.receiveShadows = false;
        }

        // ---- Bridge ------------------------------------------------------------------------

        /// <summary>Where the balustrades stand: beside the slabs, from the bank to the rim of the island.</summary>
        const float RailSide = 2.26f, RailFrom = 0.35f, RailShort = 0.75f;

        /// <summary>The bridge that never moves: worn slabs on an arch, between balustrades with a lamp on every end.</summary>
        static void BuildStoneBridge(Transform root)
        {
            var kit = new PropMesh(); var shade = new MeshKit();
            foreach (var bridge in MapLayout.Bridges)
            {
                if (bridge.Phase >= 0) continue;
                Vector2 a = V2(bridge.Span.A), b = V2(bridge.Span.B), along = (b - a).normalized, across = new Vector2(-along.y, along.x);
                float length = Vector2.Distance(a, b), rail = length - RailFrom - RailShort, yaw = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg;
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                float Slope(Vector2 p, float reach) => -Mathf.Atan((GroundHeight.At(p.x + along.x * reach, p.y + along.y * reach) - GroundHeight.At(p.x - along.x * reach, p.y - along.y * reach)) / (2f * reach)) * Mathf.Rad2Deg;
                int row = 0;
                for (float u = 0.2f; u < length; u += 0.86f, row++)
                {
                    // Slabs of uneven width, never with joints in one line.
                    float[] cuts = row % 2 == 0 ? new[] { -2.04f, -0.72f, 0.66f, 2.04f } : new[] { -2.04f, -1.28f, 0.10f, 1.30f, 2.04f };
                    // A dark bed below, so nothing shines through the joints.
                    Vector2 bed = a + along * u;
                    kit.Block(Matrix4x4.TRS(Ground(bed, -0.36f), turn * Quaternion.Euler(Slope(bed, 0.4f), 0f, 0f), Vector3.one), new Vector3(4.3f, 0.5f, 0.95f), 0.05f, row, MawStone * 0.42f, 0.35f, PropMesh.Cliff);
                    for (int k = 0; k + 1 < cuts.Length; k++)
                    {
                        Vector2 p = a + along * u + across * ((cuts[k] + cuts[k + 1]) * 0.5f);
                        kit.Block(Matrix4x4.TRS(Ground(p, -0.15f + Next(-0.018f, 0.016f)), turn * Quaternion.Euler(Slope(p, 0.4f), 0f, 0f), Vector3.one), new Vector3(cuts[k + 1] - cuts[k] - 0.04f, 0.42f, 0.83f), 0.055f, _random.Next(), MawStone * Next(0.86f, 1.02f), 0.24f);
                    }
                }
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2 Rail(float u) => a + along * (RailFrom + u) + across * (side * RailSide);
                    // Small pillars are too thin for the shadow map, so one plain wall casts the shadow of the whole rail.
                    for (int i = 0; i < 6; i++)
                    {
                        Vector2 p = Rail(rail * (i + 0.5f) / 6f);
                        shade.Transform = Matrix4x4.TRS(Ground(p, 0.28f), turn * Quaternion.Euler(Slope(p, 0.5f), 0f, 0f), Vector3.one);
                        shade.Box(Vector3.zero, new Vector3(0.50f, 0.90f, rail / 6f + 0.3f), Color.white);
                    }
                    // Kerb, small pillars and a broad handrail.
                    const int bays = 3;
                    for (int i = 0; i <= bays; i++)
                    {
                        Vector2 p = Rail(rail * i / bays);
                        bool end = i == 0 || i == bays;
                        float tall = end ? 1.15f : 0.86f, wide = end ? 0.64f : 0.44f;
                        kit.Block(Matrix4x4.TRS(Ground(p, tall * 0.5f - 0.35f), turn, Vector3.one), new Vector3(wide, tall + 0.7f, wide), 0.06f, i + 3, MawStone * 1.0f, 0.22f);
                        kit.Block(Matrix4x4.TRS(Ground(p, -0.02f), turn, Vector3.one), new Vector3(wide + 0.18f, 0.34f, wide + 0.18f), 0.06f, i + 1, MawStone * 0.9f, 0.55f);
                        kit.Block(Matrix4x4.TRS(Ground(p, tall + 0.07f), turn, Vector3.one), new Vector3(wide + 0.20f, 0.20f, wide + 0.20f), 0.06f, i, MawStone * 1.1f, 0.6f);
                        if (end) kit.Block(Matrix4x4.TRS(Ground(p, tall + 0.22f), turn, Vector3.one), new Vector3(wide * 0.66f, 0.16f, wide * 0.66f), 0.05f, i + 2, MawStone * 0.62f, 0.15f);
                        if (i == bays) continue;
                        float from = rail * i / bays + 0.30f, to = rail * (i + 1) / bays - 0.30f;
                        Vector2 q = Rail((from + to) * 0.5f);
                        Quaternion lean = turn * Quaternion.Euler(Slope(q, (to - from) * 0.5f), 0f, 0f);
                        kit.Block(Matrix4x4.TRS(Ground(q, 0.74f), lean, Vector3.one), new Vector3(0.38f, 0.18f, to - from + 0.12f), 0.06f, i + 6, MawStone * 1.08f, 0.5f);
                        kit.Block(Matrix4x4.TRS(Ground(q, 0.02f), lean, Vector3.one), new Vector3(0.40f, 0.30f, to - from + 0.12f), 0.06f, i + 9, MawStone * 0.92f, 0.4f);
                        for (float u = from + 0.22f; u < to; u += 0.40f)
                        {
                            Vector2 s = Rail(u);
                            kit.Block(Matrix4x4.TRS(Ground(s, 0.42f), turn * Quaternion.Euler(0f, 45f, 0f), Vector3.one), new Vector3(0.19f, 0.50f, 0.19f), 0.05f, _random.Next(), MawStone * 0.98f, 0f);
                        }
                    }
                    // The arch below, stone by stone.
                    const int stones = 11;
                    for (int i = 0; i < stones; i++)
                    {
                        float t = (i + 0.5f) / stones, bend = Mathf.PI * t;
                        Vector2 p = Rail(Mathf.Lerp(1.5f, length - 0.6f, t)) - across * (side * 0.18f);
                        kit.Block(Matrix4x4.TRS(new Vector3(p.x, GroundHeight.At(p.x, p.y) - 2.5f + 1.95f * Mathf.Sin(bend), p.y), turn * Quaternion.Euler(-Mathf.Cos(bend) * 58f, 0f, 0f), Vector3.one), new Vector3(0.52f, 0.62f, (length - 2f) / stones + 0.22f), 0.06f, i, MawStone * 0.94f, 0.1f);
                    }
                }
            }
            Spawn(root, "Stone Bridge", Save(kit.Build("scene_bridge"), "scene_bridge"), RockMaterial(), true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Spawn(root, "Stone Bridge Shadow", Save(shade.Build("scene_bridge_shadow"), "scene_bridge_shadow"), RockMaterial(), true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
    }
}
