using System.Collections.Generic;
using System.Linq;
using Emberveil.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>What a player remembers a place by: statues, broken halls, door stones, falls at the edge. All of it stands on walls or outside the walkable map.</summary>
    public static partial class WorldBuilder
    {
        /// <summary>Things tall enough to cover a hero. Their stone opens up for the hero behind them.</summary>
        static Squares _tall;

        /// <summary>Where colossal statues stand outside the map. Trees leave room around them.</summary>
        static readonly Vector2[] Colossi = { new(-84.2f, 8.4f), new(-84.2f, -8.4f), new(84.2f, 8.4f), new(84.2f, -8.4f), new(-10.5f, 50.2f), new(10.5f, 50.2f) };

        /// <summary>Old drains let the water of the Sunken Court out through the southern cliff.</summary>
        static readonly float[] Drains = { -36f, -7.5f, 7.5f, 36f };

        static bool AtDrain(Vector2 p, float room) => p.y < -30f && Drains.Any(x => Mathf.Abs(p.x - x) < room);

        static bool AtColossus(Vector2 p, float room) => Colossi.Any(c => Vector2.Distance(c, p) < room);

        /// <summary>The point where the ground ends south of a place.</summary>
        static Vector2 SouthLip(float x)
        {
            for (float y = -30f; y > -MapLayout.HalfHeight; y -= 0.05f) if (Edge(new Vector2(x, y)) > 0f) return new Vector2(x, y);
            return new Vector2(x, -45f);
        }

        static void BuildDress()
        {
            var random = _random;
            _random = new System.Random(71);
            Statues.Clear();
            BuildColossi();
            BuildCourtHall();
            BuildVaultHall();
            BuildFallenGiant();
            BuildDoors();
            BuildColonnade();
            BuildForestTrees();
            BuildDrains();
            _random = random;
        }

        // ---- Statues -----------------------------------------------------------------------

        static readonly List<(Mesh Mesh, Material[] Stone)> Statues = new();

        /// <summary>
        /// A hero of the game carved in stone, held in one moment of a movement. Only the part between <paramref name="low"/> and
        /// <paramref name="high"/> is left, in metres of the hero before it is scaled; the breaks run at a slant.
        /// </summary>
        static void Statue(string hero, string clip, float time, Matrix4x4 place, Color tint, float low = -99f, float high = 99f, bool armed = true)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Resources/Characters/{hero}.prefab"));
            var pose = AssetDatabase.LoadAllAssetsAtPath(HeroBaker.ClipsPath(hero)).OfType<AnimationClip>().FirstOrDefault(c => c.name.EndsWith("/" + clip)) ?? throw new System.InvalidOperationException($"{hero} has no movement called {clip}");
            pose.SampleAnimation(go, time * pose.length);
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var tangents = new List<Vector4>(); var sheet = new List<Vector2>(); var colors = new List<Color>();
            var parts = new List<List<int>>(); var stone = new List<Material>();
            Matrix4x4 back = place.inverse;
            void Carve(Mesh mesh, string painting, Matrix4x4 matrix)
            {
                Vector3[] p = mesh.vertices, n = mesh.normals; Vector4[] t = mesh.tangents; Vector2[] uv = mesh.uv; int[] triangles = mesh.triangles;
                int first = points.Count;
                var up = new float[p.Length];
                for (int i = 0; i < p.Length; i++)
                {
                    points.Add(matrix.MultiplyPoint3x4(p[i])); normals.Add(matrix.MultiplyVector(n[i]).normalized); sheet.Add(uv[i]);
                    Vector3 along = matrix.MultiplyVector(t[i]).normalized;
                    tangents.Add(new Vector4(along.x, along.y, along.z, t[i].w));
                    Vector3 local = back.MultiplyPoint3x4(points[first + i]);
                    up[i] = local.y + local.x * 0.3f + 0.08f * Mathf.Sin(local.z * 9f + local.x * 5f);
                    colors.Add(new Color(tint.r, tint.g, tint.b, Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((local.y - Mathf.Max(low, 0f)) / 0.7f))));
                }
                var kept = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float middle = (up[triangles[i]] + up[triangles[i + 1]] + up[triangles[i + 2]]) / 3f;
                    if (middle < low || middle > high) continue;
                    for (int k = 0; k < 3; k++) kept.Add(first + triangles[i + k]);
                }
                if (kept.Count == 0) return;
                parts.Add(kept);
                stone.Add(Material("Statue_" + painting, "Emberveil/Statue", m =>
                {
                    foreach (var (slot, kind) in new[] { ("_BaseMap", "color"), ("_DetailMap", "normal"), ("_MaskMap", "mask") })
                        m.SetTexture(slot, AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroImporter.Source}{painting}_{kind}.png"));
                }));
            }
            foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                Carve(mesh, hero, place * skin.transform.localToWorldMatrix);
                Object.DestroyImmediate(mesh);
            }
            if (armed) foreach (var held in go.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = CharacterBaker.Simplified(Object.Instantiate(held.sharedMesh), 900);
                Carve(mesh, held.name, place * held.transform.localToWorldMatrix);
                Object.DestroyImmediate(mesh);
            }
            Object.DestroyImmediate(go);
            var made = new Mesh { name = "statue_" + Statues.Count };
            made.SetVertices(points); made.SetNormals(normals); made.SetTangents(tangents); made.SetUVs(0, sheet); made.SetColors(colors);
            made.subMeshCount = parts.Count;
            for (int i = 0; i < parts.Count; i++) made.SetTriangles(parts[i], i);
            made.Optimize();
            made.RecalculateBounds();
            Statues.Add((made, stone.ToArray()));
        }

        /// <summary>Square courses of a pedestal, from the ground up. Returns the height of its top.</summary>
        static float Pedestal(PropMesh kit, Vector2 p, float y, float yaw, float wide, params float[] courses)
        {
            for (int i = 0; i < courses.Length; i++)
            {
                float size = wide * (i == 0 ? 1.16f : i == courses.Length - 1 ? 1.08f : 1f);
                kit.Block(Matrix4x4.TRS(new Vector3(p.x, y + courses[i] * 0.5f, p.y), Quaternion.Euler(0f, yaw + Next(-1f, 1f), 0f), Vector3.one), new Vector3(size, courses[i] - 0.02f, size), 0.09f, i * 3 + 1, PaleStone * Next(0.88f, 1.02f), i == 0 ? 0.7f : 0.25f);
                y += courses[i];
            }
            return y;
        }

        /// <summary>Guardians many times the size of a hero look over both bases and over the Maw, on rocks that rise out of the cloud.</summary>
        static void BuildColossi()
        {
            for (int i = 0; i < Colossi.Length; i++)
            {
                Vector2 p = Colossi[i];
                bool maw = i >= 4;
                var kit = _tall.At(p);
                float ground = maw ? -0.6f : 0.2f, wide = maw ? 3.1f : 3.3f;
                Vector2 toward = maw ? new Vector2(0f, 24f) - p : new Vector2(p.x < 0f ? -40f : 40f, p.y * 0.2f - 14f) - p;
                float yaw = Mathf.Atan2(toward.x, toward.y) * Mathf.Rad2Deg;
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 72f + Next(-10f, 10f), r = k == 0 ? 0f : 1.55f, tall = Next(7f, 10f), top = ground - (k == 0 ? 0f : Next(0.4f, 1.8f));
                    kit.Block(Matrix4x4.TRS(new Vector3(p.x + Mathf.Cos(a * Mathf.Deg2Rad) * r, top - tall * 0.5f, p.y + Mathf.Sin(a * Mathf.Deg2Rad) * r), Quaternion.Euler(Next(-2f, 2f), yaw + Next(-9f, 9f), Next(-2f, 2f)), Vector3.one), new Vector3(k == 0 ? 3.9f : 2.3f, tall, k == 0 ? 3.9f : 2.3f), 0.16f, k * 7, Grey() * (k == 0 ? 1.05f : 0.92f), 0.8f, PropMesh.Cliff);
                }
                float stand = Pedestal(kit, p, ground - 0.1f, yaw, wide, 0.7f, 0.62f, 0.34f);
                for (int k = 0; k < 4; k++) kit.Block(Matrix4x4.TRS(new Vector3(p.x, ground + 0.92f, p.y), Quaternion.Euler(0f, yaw + k * 90f, 0f), Vector3.one) * Matrix4x4.Translate(new Vector3(0f, 0f, wide * 0.5f)), new Vector3(wide * 0.62f, 0.34f, 0.10f), 0.04f, 3, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
                var (hero, clip, time) = maw ? (i == 4 ? ("ilyra", "Ranged_Magic_Raise", 0.45f) : ("tamsin", "Ranged_Bow_Idle", 0.2f)) : p.x < 0f ? (p.y > 0f ? ("orrin", "Melee_Block", 0.6f) : ("brakka", "Melee_2H_Idle", 0.3f)) : (p.y > 0f ? ("brakka", "Melee_2H_Idle", 0.3f) : ("orrin", "Melee_Block", 0.6f));
                Color tint = maw ? new Color(0.78f, 0.90f, 1f) : p.x < 0f ? new Color(1f, 0.90f, 0.76f) : new Color(0.74f, 0.72f, 0.95f);
                Statue(hero, clip, time, Matrix4x4.TRS(new Vector3(p.x, stand - 0.03f, p.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * (maw ? 2.5f : 2.9f)), tint);
                for (int k = 0; k < 3; k++) { float a = Next(0f, 6.28f); _tufts.At(p).Leaves(new Vector3(p.x + Mathf.Cos(a) * 1.8f, ground + 0.1f, p.y + Mathf.Sin(a) * 1.8f), Next(0.4f, 0.6f), new Vector3(p.x, ground - 0.4f, p.y), 9, _random, LeafDark[0], LeafLight[0], 0.08f); }
            }
        }

        // ---- Ruins of the south --------------------------------------------------------------

        /// <summary>A fluted column. A broken one ends in a ragged slant.</summary>
        static void Fluted(PropMesh kit, Vector3 foot, float radius, float height, bool whole, Color tint, float moss)
        {
            var place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, Next(-4f, 4f), 0f), Vector3.one);
            kit.Block(place * Matrix4x4.Translate(new Vector3(0f, 0.13f, 0f)), new Vector3(radius * 2.7f, 0.28f, radius * 2.7f), 0.06f, _random.Next(), tint * 0.96f, 0.5f);
            kit.Shaft(foot + Vector3.up * 0.26f, radius, height - 0.26f - (whole ? 0.42f : 0f), 9, whole ? 0f : radius * 0.9f, tint, moss, _random);
            if (!whole) return;
            kit.Block(place * Matrix4x4.Translate(new Vector3(0f, height - 0.33f, 0f)), new Vector3(radius * 2.25f, 0.2f, radius * 2.25f), 0.05f, 3, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
            kit.Block(place * Matrix4x4.Translate(new Vector3(0f, height - 0.12f, 0f)), new Vector3(radius * 2.9f, 0.26f, radius * 2.9f), 0.07f, _random.Next(), tint * 1.06f, 0.6f);
        }

        /// <summary>Stones of a half circle that stands upright between two points at the same height. A broken arch misses the stones from <paramref name="from"/> to <paramref name="to"/>.</summary>
        static void Arch(PropMesh kit, Vector3 a, Vector3 b, float thick, float deep, Color tint, float from = 2f, float to = 2f)
        {
            Vector3 middle = (a + b) * 0.5f, along = (b - a).normalized;
            float radius = Vector3.Distance(a, b) * 0.5f;
            int count = Mathf.Max(7, Mathf.RoundToInt(radius * Mathf.PI / 0.52f) | 1);
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count, turn = Mathf.PI * t;
                if (t > from && t < to) continue;
                bool key = i == count / 2;
                Vector3 out_ = -along * Mathf.Cos(turn) + Vector3.up * Mathf.Sin(turn), side = Vector3.Cross(out_, Vector3.Cross(along, Vector3.up).normalized);
                kit.Block(Matrix4x4.TRS(middle + out_ * (radius + thick * (key ? 0.62f : 0.5f)), Quaternion.LookRotation(Vector3.Cross(side, out_), out_), Vector3.one), new Vector3(radius * Mathf.PI / count + 0.05f, thick * (key ? 1.35f : 1f), deep * (key ? 1.15f : Next(0.95f, 1.04f))), 0.06f, _random.Next(), tint * Next(0.92f, 1.06f), 0.45f);
            }
        }

        /// <summary>The Sunken Court was a hall once. Columns and part of its arcade still stand on the far wall, and two guardians on the pillars.</summary>
        static void BuildCourtHall()
        {
            Vector2 heart = V2(MapLayout.ShrinePosition);
            const float top = 1.02f, north = -14f;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 On(float x, float y) => new Vector3(s * x, y, north);
                var kit = _tall.At(new Vector2(s * 6f, north));
                Fluted(kit, On(8f, top), 0.40f, 3.3f, true, OldStone, 0.2f);
                Fluted(kit, On(5.5f, top), 0.40f, s < 0f ? 3.3f : 1.5f, s < 0f, OldStone, 0.2f);
                Arch(kit, On(7.72f, top + 3.3f), On(5.78f, top + 3.3f), 0.42f, 0.66f, OldStone, s < 0f ? 2f : 0.42f, 2f);
                if (s < 0f) kit.Block(Matrix4x4.TRS(On(6.75f, top + 4.86f), Quaternion.Euler(0f, 0f, 1.5f), Vector3.one), new Vector3(3.5f, 0.32f, 0.78f), 0.07f, 4, OldStone * 1.05f, 0.95f);
                // The west wall goes down in steps, as if the sea had bitten into it.
                Fluted(_tall.At(new Vector2(s * 8f, -18f)), new Vector3(s * 8f, top, -17.7f), 0.38f, s < 0f ? 1.1f : 2.2f, false, OldStone, 0.35f);
                foreach (var (x, y, tall) in new[] { (8f, -26.2f, 0.7f), (8f, -30f, 0.55f) }) Fluted(_tall.At(new Vector2(s * x, y)), new Vector3(s * x, top, y), 0.38f, tall, false, OldStone, 0.6f);

                // Guardians of the hall: whole on one far pillar, broken on the other.
                Vector2 p = new Vector2(s * 4f, -18f);
                float yaw = 180f + s * 22f;
                Statue(s < 0f ? "ilyra" : "orrin", s < 0f ? "Idle_B" : "Melee_Block", 0.3f, Matrix4x4.TRS(Ground(p, 1.60f), Quaternion.Euler(0f, yaw, 0f), Vector3.one * 1.12f), new Color(0.80f, 0.92f, 0.95f), -99f, s < 0f ? 99f : 1.15f);
            }
            Shading.Add(new Vector4(heart.x, heart.y, 0.1f, 0.1f));
        }

        /// <summary>The Vault keeps the niche of its healer: an arch between two columns behind the spring.</summary>
        static void BuildVaultHall()
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 p = new Vector2(s * 21f, -14f);
                var kit = _tall.At(p);
                const float top = 1.02f;
                Vector3 On(float x, float y) => new Vector3(p.x + s * x, y, p.y);
                Fluted(kit, On(-1.55f, top), 0.34f, 2.1f, true, PaleStone, 0.15f);
                Fluted(kit, On(1.55f, top), 0.34f, 2.1f, true, PaleStone, 0.15f);
                Arch(kit, On(-1.35f, top + 2.1f), On(1.35f, top + 2.1f), 0.40f, 0.62f, PaleStone);
                float stand = Pedestal(kit, p, top - 0.05f, 0f, 0.95f, 0.30f, 0.22f);
                Statue("ilyra", "Ranged_Magic_Raise", 0.4f, Matrix4x4.TRS(new Vector3(p.x, stand - 0.02f, p.y), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 0.98f), new Color(1f, 0.95f, 0.88f));
                foreach (var (x, y, tall, whole) in new[] { (-25f, -14f, 1.7f, false), (-17f, -14f, 0.9f, false), (-25f, -26f, 0.5f, false), (-17f, -26f, 0.6f, false), (-25f, -17.2f, 0.8f, false), (-25f, -22.9f, 0.7f, false) })
                    Fluted(_tall.At(new Vector2(-s * x, y)), new Vector3(-s * x, top, y), 0.34f, tall, whole, PaleStone, 0.4f);
            }
        }

        /// <summary>In the fallen hall only the head and shoulders of a giant are left, sunk into the stones it broke.</summary>
        static void BuildFallenGiant()
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 p = new Vector2(s * 33.75f, -17f);
                const float size = 3.1f, from = 1.0f;
                Quaternion turn = Quaternion.Euler(0f, 180f - s * 14f, 0f) * Quaternion.Euler(-24f, 0f, s * 9f);
                Statue("orrin", "Idle_A", 0.1f, Matrix4x4.TRS(new Vector3(p.x, 1.0f, p.y - 0.2f) - turn * Vector3.up * (from * size), turn, Vector3.one * size), new Color(1f, 0.92f, 0.82f), from, armed: false);
                for (int i = 0; i < 12; i++) Rubble(p + new Vector2(Next(-3.4f, 3.4f), Next(1.55f, 1.9f) * (i % 2 == 0 ? 1f : -1f)), 0f, Next(0.2f, 0.42f), PaleStone);
                Shading.Add(new Vector4(p.x, p.y, 1.9f, 2.6f));
            }
        }

        /// <summary>Broken columns of a long arcade stand on the wall south of the middle lane.</summary>
        static void BuildColonnade()
        {
            foreach (float s in new[] { -1f, 1f })
                foreach (var (x, tall) in new[] { (21.6f, 2.0f), (18.6f, 0.8f), (15.6f, 1.6f), (12.6f, 1.05f), (9.9f, 2.0f) })
                    Fluted(_tall.At(new Vector2(s * x, -8f)), new Vector3(s * x, 1.0f, -8f), 0.36f, tall, false, PaleStone, 0.35f);
        }

        // ---- Doors ---------------------------------------------------------------------------

        /// <summary>
        /// Pairs of stones that mark every way between a lane and the wild, so a door is seen from far away. The north has standing stones
        /// with a rune, the south has pillars with a lamp and the colours of the side they belong to.
        /// </summary>
        static readonly (Vector2 At, Vector2 To)[] Doors =
        {
            (new Vector2(-45.5f, 8.2f), new Vector2(-36.5f, 8f)), (new Vector2(-26f, 8f), new Vector2(-17.5f, 8.3f)), (new Vector2(-42f, 23.1f), new Vector2(-34f, 27.5f)), (new Vector2(-24.5f, 31.6f), new Vector2(-15.8f, 33f)),
            (new Vector2(-46f, -8.2f), new Vector2(-38f, -8f)), (new Vector2(-30.5f, -8f), new Vector2(-22.9f, -8f)), (new Vector2(-45.3f, -22.3f), new Vector2(-39f, -26.1f)), (new Vector2(-30.2f, -31.3f), new Vector2(-20.4f, -32.2f)),
        };

        static readonly MeshKit _doorRunes = new(), _doorLamps = new();
        static readonly MeshKit[] _doorCloth = { new(), new() };

        static void BuildDoors()
        {
            _doorRunes.Clear(); _doorLamps.Clear(); foreach (var cloth in _doorCloth) cloth.Clear();
            for (int team = 0; team < 2; team++)
                foreach (var door in Doors)
                    foreach (bool first in new[] { true, false })
                    {
                        Vector2 a = first ? door.At : door.To, b = first ? door.To : door.At;
                        if (team == 1) { a.x = -a.x; b.x = -b.x; }
                        // The post stands on the end of its wall.
                        Vector2 p = a + (a - b).normalized * 0.05f;
                        if (a.y > 0f) DoorStone(p, b); else DoorPillar(p, b, team);
                    }
        }

        static void DoorStone(Vector2 p, Vector2 other)
        {
            var kit = _tall.At(p);
            float tall = Next(2.5f, 3.0f), lean = other.x > p.x ? 4f : -4f;
            Matrix4x4 place = Matrix4x4.TRS(Ground(p, -0.1f), Quaternion.Euler(3f, Next(-12f, 12f), lean), Vector3.one);
            kit.Block(place * Matrix4x4.Translate(new Vector3(0f, tall * 0.36f, 0f)), new Vector3(1.02f, tall * 0.76f, 0.66f), 0.15f, _random.Next(9), MawPillar, 0.35f, PropMesh.Cliff);
            kit.Block(place * Matrix4x4.TRS(new Vector3(0.03f, tall * 0.84f, 0f), Quaternion.Euler(0f, 0f, Next(-9f, 9f)), Vector3.one), new Vector3(0.80f, tall * 0.36f, 0.58f), 0.17f, _random.Next(9), MawPillar * 1.05f, 0.9f, PropMesh.Cliff);
            _doorRunes.Transform = place * Matrix4x4.TRS(new Vector3(0f, tall * 0.55f, -0.345f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one);
            _doorRunes.Hoop(3, 0.22f, 0.29f, 0f, 0.02f, Color.white);
            _doorRunes.Hoop(8, 0f, 0.07f, 0f, 0.02f, Color.white);
            _doorRunes.Transform = place * Matrix4x4.Translate(new Vector3(0f, tall * 0.55f - 0.52f, -0.345f));
            _doorRunes.Box(Vector3.zero, new Vector3(0.07f, 0.34f, 0.03f), Color.white);
            Shading.Add(new Vector4(p.x, p.y, 0.7f, 2.2f));
        }

        static void DoorPillar(Vector2 p, Vector2 other, int team)
        {
            var kit = _tall.At(p);
            Matrix4x4 place = Matrix4x4.TRS(Ground(p), Quaternion.Euler(0f, Next(-3f, 3f), 0f), Vector3.one);
            Matrix4x4 Up(float y) => place * Matrix4x4.Translate(new Vector3(0f, y, 0f));
            kit.Block(Up(0.3f), new Vector3(1.60f, 0.9f, 1.60f), 0.10f, 1, PaleStone * 0.86f, 0.55f);
            kit.Block(Up(1.05f), new Vector3(1.18f, 0.72f, 1.18f), 0.08f, 6, PaleStone * 0.95f, 0.2f);
            kit.Block(Up(1.72f), new Vector3(1.04f, 0.66f, 1.04f), 0.08f, 2, PaleStone * 1.02f, 0f);
            kit.Block(Up(2.10f), new Vector3(1.14f, 0.12f, 1.14f), 0.04f, 4, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
            kit.Block(Up(2.28f), new Vector3(1.34f, 0.24f, 1.34f), 0.07f, 9, PaleStone * 1.08f, 0.55f);
            // The colours of a side hang toward the player on both posts, and a small lamp stands on top.
            Banner(_doorCloth[team], place * Matrix4x4.TRS(new Vector3(0f, 0f, -0.56f), Quaternion.Euler(0f, 90f, 0f), Vector3.one), 0.62f, 2.06f, 0.92f, 0.03f);
            for (int k = 0; k < 4; k++) kit.Block(Up(2.58f) * Matrix4x4.TRS(new Vector3(k % 2 == 0 ? 0.26f : -0.26f, 0f, k < 2 ? 0.26f : -0.26f), Quaternion.identity, Vector3.one), new Vector3(0.09f, 0.42f, 0.09f), 0.025f, k, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
            kit.Block(Up(2.85f), new Vector3(0.80f, 0.13f, 0.80f), 0.05f, 5, PaleStone * 1.05f, 0.35f);
            kit.Block(Up(2.98f), new Vector3(0.46f, 0.16f, 0.46f), 0.06f, 8, PaleStone * 1.1f, 0.2f);
            _doorLamps.Transform = Up(2.42f);
            _doorLamps.Crystal(6, 0.15f, 0f, 0.14f, 0.36f, Color.white);
            Shading.Add(new Vector4(p.x, p.y, 0.8f, 2.2f));
        }

        // ---- The north and the edge --------------------------------------------------------

        /// <summary>Trees grow out of the walls of the Highwood. Their crowns open for heroes behind them.</summary>
        static void BuildForestTrees()
        {
            foreach (float s in new[] { -1f, 1f })
                foreach (var (x, y, size, season) in new[] { (-49.4f, 9.0f, 0.86f, 0), (-33.2f, 8.1f, 0.90f, 1), (-28.4f, 8.2f, 0.72f, 0), (-13.4f, 8.8f, 0.80f, 0), (-46.4f, 20.6f, 0.90f, 0), (-30.6f, 29.0f, 0.95f, 1), (-27.2f, 30.4f, 0.70f, 0) })
                    Tree(new Vector2(-s * x, y), size, season, true);
        }

        /// <summary>Mouths of old drains in the southern cliff, each under an arch of its own.</summary>
        static void BuildDrains()
        {
            foreach (float x in Drains)
            {
                Vector2 lip = SouthLip(x), way = Outward(lip), across = new Vector2(-way.y, way.x);
                var kit = _low.At(lip);
                float yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
                Vector3 P(float side, float y, float out_) { Vector2 q = lip + across * side + way * out_; return new Vector3(q.x, y, q.y); }
                kit.Block(Matrix4x4.TRS(P(0f, -2.4f, -0.55f), Quaternion.Euler(0f, yaw, 0f), Vector3.one), new Vector3(2.6f, 4.6f, 0.9f), 0.05f, 2, Color.white * 0.16f, 0f, PropMesh.Cliff);
                foreach (float s in new[] { -1f, 1f })
                    for (int k = 0; k < 4; k++) kit.Block(Matrix4x4.TRS(P(s * 1.32f, -1.55f - k * 0.72f, 0.05f), Quaternion.Euler(0f, yaw + Next(-2f, 2f), 0f), Vector3.one), new Vector3(0.74f, 0.70f, 0.95f), 0.08f, _random.Next(), PaleStone * Next(0.72f, 0.9f), 0.6f);
                Arch(kit, P(-0.95f, -1.2f, 0.08f), P(0.95f, -1.2f, 0.08f), 0.44f, 1.0f, PaleStone * 0.92f);
                kit.Block(Matrix4x4.TRS(P(0f, -1.92f, 0.10f), Quaternion.Euler(0f, yaw, 0f), Vector3.one), new Vector3(1.9f, 0.3f, 1.2f), 0.06f, 7, PaleStone * 0.7f, 0.9f);
            }
        }

        /// <summary>The falls out of the drains, and thin jets that feed the Sunken Court from its far wall.</summary>
        static void DressWater(PropMesh water)
        {
            foreach (float x in Drains)
            {
                Vector2 lip = SouthLip(x), way = Outward(lip);
                Spring(water, lip + way * 0.12f, way, 1.75f, 0f, -1.72f - GroundHeight.At(lip.x, lip.y));
                Spring(water, lip + way * 0.12f + new Vector2(-way.y, way.x) * 0.2f, way, 0.9f, 0.2f, -1.70f - GroundHeight.At(lip.x, lip.y));
            }
            foreach (float x in new[] { -6.75f, -4.2f, 4.2f, 6.75f })
            {
                float[] drop = { 0f, 0.03f, 0.16f, 0.44f, 0.90f, 1.42f }, reach = { -0.1f, 0.14f, 0.32f, 0.47f, 0.60f, 0.68f };
                int[] left = new int[6], right = new int[6];
                for (int k = 0; k < 6; k++)
                    foreach (bool west in new[] { true, false })
                        (west ? left : right)[k] = water.Add(new Vector3(x + (west ? -1f : 1f) * (0.20f + 0.05f * k), 0.76f - drop[k], -14.62f - reach[k]), new Vector3(0f, 0.3f, -1f).normalized, new Vector4((west ? -0.2f : 0.2f) + x, drop[k], 0f, 0f), new Color(1f, west ? 0.2f : 0.8f, 0f));
                for (int k = 0; k < 5; k++) { water.Triangle(left[k], left[k + 1], right[k + 1]); water.Triangle(left[k], right[k + 1], right[k]); water.Triangle(left[k], right[k + 1], left[k + 1]); water.Triangle(left[k], right[k], right[k + 1]); }
            }
        }

        /// <summary>Runes, lamps and cloth of the doors, bronze mouths of the jets, and lilies on still water.</summary>
        static void BuildDressing(Transform world)
        {
            var random = _random;
            _random = new System.Random(83);
            var root = Child(world, "Dressing");
            void Quiet(string name, Mesh mesh, Material material) => Spawn(root, name, Save(mesh, name), material, true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Quiet("door_runes", _doorRunes.Build("door_runes"), VertexMaterial("DoorRune", new Color(0.30f, 0.85f, 1f), 0.2f, new Color(0.14f, 0.75f, 1f) * 1.1f));
            Quiet("door_lamps", _doorLamps.Build("door_lamps"), VertexMaterial("Lamp", Color.white, 0f, Palette.Ember * 1.5f));
            for (int team = 0; team < 2; team++) Spawn(root, "door_cloth_" + team, Save(_doorCloth[team].Build("door_cloth_" + team), "door_cloth_" + team), ClothMaterial("BaseCloth" + team, Palette.Team(team) * 0.9f), true);

            for (int i = 0; i < Statues.Count; i++)
            {
                var go = Spawn(root, "statue_" + i, Save(Statues[i].Mesh, "statue_" + i), Statues[i].Stone[0], true);
                go.GetComponent<MeshRenderer>().sharedMaterials = Statues[i].Stone;
            }

            var mouths = new PropMesh();
            foreach (float x in new[] { -6.75f, -4.2f, 4.2f, 6.75f })
            {
                mouths.Block(Matrix4x4.TRS(new Vector3(x, 0.66f, -14.66f), Quaternion.identity, Vector3.one), new Vector3(0.78f, 0.62f, 0.18f), 0.06f, 2, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
                mouths.Block(Matrix4x4.TRS(new Vector3(x, 0.70f, -14.82f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one), new Vector3(0.48f, 0.12f, 0.34f), 0.04f, 3, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
            }
            Quiet("court_mouths", mouths.Build("court_mouths"), RockMaterial());

            var lilies = new MeshKit();
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 9000 && spots.Count < 30; attempt++)
            {
                var p = new Vector2(Next(-8f, 8f), Next(-31f, 11.5f));
                if (GroundHeight.At(p.x, p.y) > WaterLevel - 0.12f || LaneDistance(p) < 5f || WallDistance(p) < 0.4f || WallDistance(p) > 2.6f && _random.NextDouble() < 0.9 || Vector2.Distance(p, V2(MapLayout.ShrinePosition)) < 5.4f) continue;
                if (spots.Any(s => (s - p).sqrMagnitude < 2.2f)) continue;
                spots.Add(p);
                for (int i = 0, count = _random.Next(3, 7); i < count; i++)
                {
                    Vector2 q = p + new Vector2(Next(-0.7f, 0.7f), Next(-0.7f, 0.7f));
                    if (GroundHeight.At(q.x, q.y) > WaterLevel - 0.1f) continue;
                    float size = Next(0.16f, 0.32f), turn = Next(0f, 360f);
                    lilies.Transform = Matrix4x4.TRS(new Vector3(q.x, WaterLevel + 0.018f + i * 0.004f, q.y), Quaternion.Euler(Next(-3f, 3f), turn, Next(-3f, 3f)), Vector3.one * size);
                    lilies.Hoop(10, 0f, 1f, 0f, 0.05f, new Color(0.16f, 0.34f, 0.12f) * Next(0.8f, 1.25f), 0f, 325f);
                    if (i > 0 || _random.NextDouble() < 0.35) continue;
                    Color petal = _random.Next(3) == 0 ? new Color(1f, 0.93f, 0.85f) : new Color(1f, 0.62f, 0.78f);
                    for (int k = 0; k < 6; k++)
                    {
                        lilies.Transform = Matrix4x4.TRS(new Vector3(q.x, WaterLevel + 0.05f, q.y), Quaternion.Euler(0f, turn + k * 60f, 0f) * Quaternion.Euler(0f, 0f, -42f), Vector3.one);
                        lilies.Crystal(4, 0.055f, 0f, 0.14f, 0.27f, petal);
                    }
                    lilies.Transform = Matrix4x4.Translate(new Vector3(q.x, WaterLevel + 0.06f, q.y));
                    lilies.Crystal(5, 0.05f, 0f, 0.06f, 0.12f, new Color(1f, 0.82f, 0.25f));
                }
            }
            Quiet("lilies", lilies.Build("lilies"), VertexMaterial("Lily", Color.white, 0.25f));
            _random = random;
        }
    }
}
