using System.Collections.Generic;
using System.Linq;
using Emberveil.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>Everything that grows or was built: ruins, boulders, trees, tall grass, bridges, gates and water. All of it follows the map rules.</summary>
    public static partial class WorldBuilder
    {
        // ---- Pieces ------------------------------------------------------------------------

        /// <summary>Scenery cut into squares, so the camera only draws the squares it sees.</summary>
        sealed class Squares
        {
            readonly float _size;
            readonly Dictionary<Vector2Int, PropMesh> _all = new();
            readonly PropMesh _only;
            public Squares(float size, PropMesh only = null) { _size = size; _only = only; }
            public PropMesh At(Vector2 p)
            {
                if (_only != null) return _only;
                var cell = new Vector2Int(Mathf.FloorToInt(p.x / _size), Mathf.FloorToInt(p.y / _size));
                return _all.TryGetValue(cell, out var mesh) ? mesh : _all[cell] = new PropMesh();
            }
            public List<MeshRenderer> Spawn(Transform parent, string name, Material material, bool shadows)
            {
                var pieces = new List<MeshRenderer>();
                foreach (var mesh in _all.Values)
                {
                    string file = "scene_" + name + "_" + pieces.Count;
                    var piece = WorldBuilder.Spawn(parent, file, Save(mesh.Build(file), file), material, true).GetComponent<MeshRenderer>();
                    if (!shadows) piece.shadowCastingMode = ShadowCastingMode.Off;
                    pieces.Add(piece);
                }
                return pieces;
            }
        }

        /// <summary>Round things that darken the ground near them: x, z, radius, height.</summary>
        static readonly List<Vector4> Shading = new();
        /// <summary>Walls, big rocks and trees cast shadows. Low things rely on the baked shade of the ground, which costs nothing.</summary>
        static Squares _stone, _low, _leaves, _tufts, _crowns, _blades;
        static System.Random _random;

        static float Next(float a, float b) => a + (float)_random.NextDouble() * (b - a);
        static Vector2 V2(Vec2 p) => new Vector2(p.X, p.Y);
        static Vec2 ToMap(Vector2 p) => new Vec2(p.x, p.y);
        static float Fbm(Vector2 p, float scale, float seed) => Mathf.PerlinNoise(p.x * scale + seed, p.y * scale + seed * 1.7f) * 0.65f + Mathf.PerlinNoise(p.x * scale * 2.3f + seed * 3f, p.y * scale * 2.3f + seed) * 0.35f;

        static float LaneDistance(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < MapLayout.LaneCount; i++) best = Mathf.Min(best, MapLayout.DistanceToLane(ToMap(p), i));
            return best;
        }

        /// <summary>Distance to the visible side of the nearest wall, negative inside it.</summary>
        static float WallDistance(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (var wall in MapLayout.Walls) best = Mathf.Min(best, Vec2.DistanceToSegment(ToMap(p), wall.A, wall.B) - wall.Radius + MapLayout.WallInset);
            return best;
        }

        static Material RockMaterial() => Material("Rock", "Emberveil/Rock", m => { m.SetFloat("_Bump", 1f); m.SetColor("_Emission", Color.black); });
        static Material LeafMaterial(string name, float fade) => Material(name, "Emberveil/Foliage", m =>
        {
            m.SetTexture("_Leaves", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/leaves.png"));
            m.SetFloat("_Cutout", 1f); m.EnableKeyword("_CUTOUT"); m.SetFloat("_Through", 0.40f); m.SetFloat("_Fade", fade);
        });

        static void BuildScenery(Transform world)
        {
            _random = new System.Random(11);
            Shading.Clear();
            Oaks.Clear();
            _stone = new Squares(24f); _low = new Squares(24f); _leaves = new Squares(24f); _tufts = new Squares(24f); _crowns = new Squares(24f); _blades = new Squares(16f); _tall = new Squares(24f);
            foreach (var wall in MapLayout.Walls) if (wall.A.Y > 0f) Wild(wall); else Ruin(wall);
            foreach (var hill in MapLayout.Hills) HillRocks(hill);
            BuildBaseWalls();
            BuildDress();
            BuildRim();
            BuildCrags();
            BuildShore();
            BuildTerraces();
            BuildUndergrowth();
            BuildCurbs();
            BuildGrass();
            var root = Child(world, "Scenery");
            _stone.Spawn(root, "stone", RockMaterial(), true);
            _tall.Spawn(root, "tall", Material("RockTall", "Emberveil/Rock", m => { m.SetFloat("_Bump", 1f); m.SetFloat("_Clears", 1f); m.EnableKeyword("_CLEARS"); }), true);
            var small = _low.Spawn(root, "low", RockMaterial(), false);
            _leaves.Spawn(root, "leaves", LeafMaterial("Leaves", 0f), true);
            small.AddRange(_tufts.Spawn(root, "tufts", LeafMaterial("Leaves", 0f), false));
            _crowns.Spawn(root, "crowns", LeafMaterial("Crowns", 1f), true);
            _blades.Spawn(root, "grass", Material("Blades", "Emberveil/Foliage", m => { m.SetFloat("_Cutout", 0f); m.DisableKeyword("_CUTOUT"); m.SetFloat("_Through", 0.16f); m.SetFloat("_Fade", 0f); }), false);
            BuildOaks(root);
            BuildStoneBridge(root);
            BuildMushrooms(root);
            world.gameObject.AddComponent<UltraDetail>().Use(BuildMeadow(root), small.ToArray());
        }

        // ---- Walls -------------------------------------------------------------------------

        static readonly Color PaleStone = new Color(1f, 0.97f, 0.93f), OldStone = new Color(0.86f, 0.90f, 0.94f);

        /// <summary>A ruined wall of real blocks. Missing capstones and small shifts show its age, its height never changes what it hides.</summary>
        static void Ruin(Capsule wall)
        {
            Vector2 a = V2(wall.A), b = V2(wall.B), along = (b - a).sqrMagnitude > 0.01f ? (b - a).normalized : Vector2.right, across = new Vector2(-along.y, along.x);
            float half = wall.Radius - MapLayout.WallInset, length = Vector2.Distance(a, b);
            bool court = Mathf.Abs(a.x) < 9f;
            Color tint = court ? OldStone : PaleStone;
            if (length < 0.01f) { Pillar(a, half, tint); return; }

            float[] rows = { 0.55f, 0.48f, 0.37f };
            int wide = half > 1.4f ? 2 : 1;
            float start = -half * 0.75f, end = length + half * 0.75f;
            for (int lane = 0; lane < wide; lane++)
            {
                float width = 2f * half / wide, shift = wide == 1 ? 0f : (lane - 0.5f) * width, bottom = -0.35f;
                for (int row = 0; row < 3 + (wide - 1); row++)
                {
                    bool cap = row == 2;
                    float height = row < 3 ? rows[row] : 0.45f;
                    if (row == 0) height += 0.35f;
                    for (float u = start + (row % 2) * -0.01f; u < end - 0.05f;)
                    {
                        float size = Next(0.95f, 1.75f);
                        if (end - u - size < 0.7f) size = end - u;
                        float middle = u + size * 0.5f;
                        u += size;
                        Vector2 p = a + along * middle + across * (shift + Next(-0.04f, 0.04f));
                        // The top row has gaps, and only thick ruins carry a fourth one, near their middle.
                        if (cap && wide == 1 && _random.NextDouble() < 0.14) { if (_random.NextDouble() < 0.6) Rubble(p, bottom + Next(0.02f, 0.10f), 0.22f, tint); continue; }
                        if (row == 3 && (middle < half || middle > length - half * 0.2f || _random.NextDouble() < 0.35)) continue;
                        float over = cap ? 0.10f : row == 0 ? 0.06f : 0f;
                        var size3 = new Vector3(size - 0.035f, height - 0.02f, width + over - (wide > 1 ? 0.03f : 0f));
                        var turn = Quaternion.Euler(Next(-1.2f, 1.2f), -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg + Next(-2.2f, 2.2f), Next(-1.2f, 1.2f));
                        Color color = tint * Next(0.88f, 1.08f); color.a = Mathf.Lerp(0.72f, 1f, row / 2f);
                        _stone.At(p).Block(Matrix4x4.TRS(Ground(p, bottom + height * 0.5f), turn, Vector3.one), size3, cap ? 0.10f : 0.08f, _random.Next(), color, cap || row == 3 ? Next(0.25f, 0.75f) : 0.12f);
                    }
                    bottom += height;
                }
            }
            // Fallen pieces and plants gather at the foot.
            for (float u = 0f; u < length; u += Next(1.6f, 3.4f))
            {
                float side = _random.Next(2) * 2 - 1;
                Vector2 p = a + along * u + across * (side * (half + Next(0.02f, 0.22f)));
                if (_random.NextDouble() < 0.55) Rubble(p, 0f, Next(0.14f, 0.30f), tint);
                else if (GroundHeight.At(p.x, p.y) > -0.4f) Bush(p, Next(0.28f, 0.42f), 0);
            }
        }

        static void Rubble(Vector2 p, float above, float size, Color tint) =>
            _low.At(p).Boulder(Ground(p, above + size * 0.45f), new Vector3(size * 1.2f, size * 0.8f, size), _random, PropMesh.Masonry, 0.3f, tint * Next(0.85f, 1.02f), 9, 7f);

        static void Pillar(Vector2 p, float radius, Color tint)
        {
            var kit = _stone.At(p);
            float turn = Next(0f, 90f);
            kit.Block(Matrix4x4.TRS(Ground(p, 0.02f), Quaternion.Euler(0f, 8f, 0f), Vector3.one), new Vector3(radius * 2.3f, 0.62f, radius * 2.3f), 0.09f, 1, tint, 0.35f);
            float y = 0.32f;
            for (int i = 0; i < 3; i++)
            {
                float height = i == 2 ? 0.34f : 0.5f, r = radius * (i == 2 ? 1.06f : 0.94f);
                for (int k = 0; k < 8; k++)
                {
                    float a = (turn + i * 19f + k * 45f) * Mathf.Deg2Rad;
                    var side = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    kit.Block(Matrix4x4.TRS(Ground(p + side * (r * 0.62f), y + height * 0.5f), Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f), Vector3.one), new Vector3(r * 0.80f, height - 0.02f, r * 0.72f), 0.05f, i * 3 + k, tint * (0.95f + 0.05f * i), i == 2 ? 0.5f : 0.1f);
                }
                kit.Block(Matrix4x4.TRS(Ground(p, y + height * 0.5f - 0.02f), Quaternion.Euler(0f, turn, 0f), Vector3.one), new Vector3(r * 1.1f, height, r * 1.1f), 0.04f, 4, tint * 0.9f, 0.6f);
                y += height;
            }
            Shading.Add(new Vector4(p.x, p.y, radius, 1.4f));
        }

        /// <summary>A wall of the northern wood: mossy boulders, a fallen trunk and bushes, packed so tight that nobody passes.</summary>
        static void Wild(Capsule wall)
        {
            Vector2 a = V2(wall.A), b = V2(wall.B), along = (b - a).sqrMagnitude > 0.01f ? (b - a).normalized : Vector2.right, across = new Vector2(-along.y, along.x);
            float half = wall.Radius - MapLayout.WallInset, length = Vector2.Distance(a, b);
            if (half > 2f) { Grove((a + b) * 0.5f, half); return; }
            for (float u = -half * 0.25f; u < length + half * 0.3f; u += Next(0.85f, 1.25f))
            {
                Vector2 p = a + along * Mathf.Min(u, length + half * 0.2f) + across * Next(-0.12f, 0.12f);
                float tall = Next(0.78f, 1.08f);
                _stone.At(p).Boulder(Ground(p, tall * 0.32f), new Vector3(half * Next(0.92f, 1.08f), tall, half * Next(0.88f, 1.02f)), _random, PropMesh.Cliff, Next(0.55f, 0.95f), Grey(), 16);
                if (_random.NextDouble() < 0.5)
                {
                    Vector2 q = p + across * ((_random.Next(2) * 2 - 1) * half * 0.8f);
                    float s = Next(0.28f, 0.46f);
                    _stone.At(q).Boulder(Ground(q, s * 0.3f), new Vector3(s * 1.1f, s * 0.85f, s), _random, PropMesh.Cliff, 0.5f, Grey(), 11);
                }
                if (_random.NextDouble() < 0.62) Bush(p + across * Next(-0.4f, 0.4f), Next(0.42f, 0.62f), 0, Next(0.62f, 0.95f));
                if (_random.NextDouble() < 0.45) Bush(p + across * ((_random.Next(2) * 2 - 1) * (half + 0.05f)), Next(0.30f, 0.46f), _random.NextDouble() < 0.2 ? 1 : 0);
            }
            if (length < 5.5f) return;
            // A fallen trunk lies over the stones.
            float from = Next(0.1f, 0.3f) * length, to = from + Mathf.Min(length * 0.6f, 5.5f);
            var path = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                Vector2 p = a + along * Mathf.Lerp(from, to, t) + across * (Mathf.Lerp(-0.35f, 0.35f, t) + Mathf.Sin(t * 5f) * 0.08f);
                path.Add(Ground(p, 1.02f + 0.12f * Mathf.Sin(t * 3f)));
            }
            _stone.At(a + along * (from + to) * 0.5f).Limb(path, 0.40f, 0.26f, 9, 0.7f, Color.white, 0.75f);
        }

        static Color Grey() { float t = Next(0.90f, 1.12f); return new Color(t * 0.98f, t, t * 1.02f, 1f); }

        /// <summary>The Elder Grove: old trees on a knot of roots and rock. Their crowns open for heroes behind them.</summary>
        static void Grove(Vector2 center, float radius)
        {
            for (int i = 0; i < 11; i++)
            {
                float a = i / 11f * Mathf.PI * 2f, s = Next(0.65f, 0.95f);
                Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius - s * 0.85f);
                _stone.At(p).Boulder(Ground(p, 0.25f), new Vector3(s * 1.15f, s, s), _random, PropMesh.Cliff, 0.85f, Grey(), 15);
                if (i % 2 == 0) Bush(p + (center - p).normalized * 0.3f, Next(0.5f, 0.7f), 0, 0.5f);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = center + new Vector2(Mathf.Cos(i * 1.57f + 0.4f), Mathf.Sin(i * 1.57f + 0.4f)) * radius * 0.42f;
                _stone.At(p).Boulder(Ground(p, 0.45f), new Vector3(1.15f, 0.95f, 1.1f), _random, PropMesh.Cliff, 1f, Grey(), 13);
            }
            Oaks.Add((center + new Vector2(0.1f, 0.35f), Next(0f, 360f), 0.35f));
            Shading.Add(new Vector4(center.x, center.y, 0.9f, 2.5f));
            Shading.Add(new Vector4(center.x, center.y, 2.6f, 1.1f));
            Shading.Add(new Vector4(center.x, center.y, radius * 0.9f, 1.6f));
        }

        /// <summary>Old oaks: place, turn and height of the foot above the ground.</summary>
        static readonly List<(Vector2 at, float turn, float above)> Oaks = new();

        /// <summary>The generated oak from Art/Heroes. It uses the leaf shader, so its crown sways and opens for heroes behind it.</summary>
        static void BuildOaks(Transform root)
        {
            Mesh mesh = HeroImporter.Read("oak").Mesh;
            Vector3[] points = mesh.vertices; Vector2[] sheet = mesh.uv;
            var uv = new Vector4[points.Length]; var tint = new Color[points.Length];
            float tall = mesh.bounds.max.y;
            for (int i = 0; i < points.Length; i++)
            {
                float up = Mathf.InverseLerp(tall * 0.42f, tall, points[i].y);
                uv[i] = new Vector4(sheet[i].x, sheet[i].y, points[i].y, up * 0.05f);
                float shade = Mathf.Lerp(0.62f, 1f, points[i].y / tall);
                // The painting is dark, the meadow is sunny.
                Color light = Color.Lerp(new Color(0.95f, 0.88f, 0.80f), new Color(1.75f, 1.45f, 0.80f), Mathf.Clamp01(up * 2.5f));
                tint[i] = new Color(light.r, light.g, light.b, shade);
            }
            mesh.boneWeights = null; mesh.bindposes = null; mesh.tangents = null; mesh.uv2 = null;
            mesh.SetUVs(0, uv);
            mesh.colors = tint;
            mesh = Save(mesh, "scene_oak");
            var material = Material("Oak", "Emberveil/Foliage", m =>
            {
                m.SetTexture("_Leaves", HeroImporter.Texture("oak_color", true, false));
                m.SetFloat("_Cutout", 1f); m.EnableKeyword("_CUTOUT"); m.SetFloat("_Through", 0.3f); m.SetFloat("_Fade", 1f);
            });
            foreach (var oak in Oaks)
            {
                var tree = Spawn(root, "oak", mesh, material, true).transform;
                tree.SetPositionAndRotation(Ground(oak.at, oak.above), Quaternion.Euler(0f, oak.turn, 0f));
            }
        }

        static void HillRocks(Hill hill)
        {
            Vector2 center = V2(hill.Center);
            for (float angle = 0f; angle < 360f; angle += Next(8f, 11.5f))
            {
                float turn = angle * Mathf.Deg2Rad;
                var out_ = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                if (hill.AngleToRamp(ToMap(center + out_ * hill.Radius)) < 5f) continue;
                float s = Next(0.72f, 0.98f);
                Vector2 p = center + out_ * (hill.Radius + Next(0.28f, 0.46f));
                _stone.At(p).Boulder(new Vector3(p.x, MapLayout.HillHeight - 0.72f, p.y), new Vector3(s * 0.82f, Next(0.82f, 1.0f), s), _random, PropMesh.Cliff, 0.7f, Grey(), 15);
                Vector2 q = center + out_ * (hill.Radius + Next(0.85f, 1.05f));
                float low = Next(0.42f, 0.62f);
                _stone.At(q).Boulder(new Vector3(q.x, 0.12f, q.y), new Vector3(low, low * 1.1f, low * 1.1f), _random, PropMesh.Cliff, 0.55f, Grey(), 12);
                if (_random.NextDouble() < 0.4) Bush(center + out_ * (hill.Radius + 1.35f), Next(0.3f, 0.45f), _random.Next(5) == 0 ? 1 : 0);
            }
            Shading.Add(new Vector4(center.x, center.y, hill.Radius + 0.9f, 0.7f));
        }

        // ---- Plants ------------------------------------------------------------------------

        static readonly Color[] LeafDark = { new Color(0.10f, 0.115f, 0.07f), new Color(0.42f, 0.13f, 0.24f), new Color(0.42f, 0.15f, 0.04f) }, LeafLight = { new Color(0.62f, 0.50f, 0.22f), new Color(1f, 0.60f, 0.68f), new Color(1f, 0.58f, 0.14f) };

        /// <summary>A low round bush. Season 0 is green, 1 blossom, 2 amber.</summary>
        static void Bush(Vector2 p, float radius, int season, float above = 0f)
        {
            Vector3 at = Ground(p, above + radius * 0.35f);
            float warm = Next(-0.05f, 0.05f);
            Color light = LeafLight[season] * Next(0.85f, 1.1f); light.r += warm;
            (radius > 0.6f ? _leaves : _tufts).At(p).Leaves(at, radius, at - Vector3.up * radius * 0.5f, Mathf.RoundToInt(Mathf.Lerp(12f, 24f, Mathf.InverseLerp(0.3f, 0.9f, radius))), _random, LeafDark[season], light, 0.10f);
            if (above <= 0f) Shading.Add(new Vector4(p.x, p.y, radius * 0.8f, radius));
        }

        static void Tree(Vector2 p, float size, int season, bool clears, float? height = null)
        {
            var wood = _stone.At(p); var crown = (clears ? _crowns : _leaves).At(p);
            Vector3 foot = height == null ? Ground(p, -0.15f) : new Vector3(p.x, height.Value, p.y);
            Vector2 lean = new Vector2(Next(-0.5f, 0.5f), Next(-0.35f, 0.35f)) * size;
            var path = new List<Vector3>();
            float tall = Next(2.1f, 2.6f) * size;
            for (int i = 0; i < 7; i++) { float t = i / 6f; path.Add(foot + new Vector3(lean.x * t * t + Mathf.Sin(t * 5f + p.x) * 0.10f * size, tall * t, lean.y * t * t + Mathf.Cos(t * 4f + p.y) * 0.08f * size)); }
            wood.Limb(path, 0.40f * size, 0.22f * size, 10, 1.35f, Color.white, 0.45f);
            Vector3 top = path[6], heart = top + Vector3.up * 0.65f * size;
            float spin = Next(0f, 6.28f);
            Color light = LeafLight[season] * Next(0.9f, 1.08f);
            crown.Leaves(heart + Vector3.up * 0.35f * size, 1.30f * size, heart, 40, _random, LeafDark[season], light, 0.22f);
            for (int i = 0; i < 6; i++)
            {
                float a = spin + i * 1.047f;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 blob = heart + side * (Next(1.15f, 1.45f) * size) + Vector3.up * (Next(-0.45f, 0.25f) * size);
                wood.Limb(new[] { path[4 + i % 2], Vector3.Lerp(path[5], blob, 0.5f) + Vector3.up * 0.1f, blob }, 0.13f * size, 0.05f * size, 5, 0f, Color.white, 0.2f);
                crown.Leaves(blob, Next(0.82f, 1.02f) * size, heart, 27, _random, LeafDark[season], light * Next(0.92f, 1.06f), 0.24f);
            }
            crown.Leaves(heart + Vector3.up * 1.15f * size, 0.92f * size, heart, 26, _random, LeafDark[season], light * 1.05f, 0.26f);
            Shading.Add(new Vector4(p.x, p.y, 0.5f * size, 2.5f));
            Shading.Add(new Vector4(p.x, p.y, 2.0f * size, 1.1f));
        }

        /// <summary>Trees, boulders and bushes on the outer rim. Tall ones stand only behind the action, or open up for the hero they would cover.</summary>
        static void BuildRim()
        {
            bool NearBridge(Vector2 p) => MapLayout.Bridges.Any(b => Vec2.DistanceToSegment(ToMap(p), b.Span.A, b.Span.B) < 3.4f);
            bool NearBrush(Vector2 p) => MapLayout.Brush.Any(b => Vec2.Distance(b.Center, ToMap(p)) < b.Radius + 0.9f);
            // Where the edge runs at a slant, a hero can still stand north of a tree. Such a crown opens up for them.
            bool Covers(Vector2 p)
            {
                for (float x = -3f; x <= 3f; x += 0.5f) for (float y = 0f; y <= 6f; y += 0.5f) if (IsFloor(p + new Vector2(x, y))) return true;
                return false;
            }
            var trees = new List<Vector2>(); var props = new List<Vector2>();
            int Season(Vector2 p) { float mood = Mathf.PerlinNoise(p.x * 0.05f + 11f, p.y * 0.05f + 5f) + p.x * 0.004f; return mood < 0.32f ? 1 : mood > 0.68f ? 2 : 0; }
            for (int attempt = 0; attempt < 26000; attempt++)
            {
                var p = new Vector2(Next(-MapLayout.HalfWidth, MapLayout.HalfWidth), Next(-MapLayout.HalfHeight, MapLayout.HalfHeight));
                float edge = Edge(p);
                if (edge > -0.25f || edge < -1.15f || NearBridge(p) || NearBrush(p) || AtDrain(p, 1.9f)) continue;
                bool maw = AtMaw(p), behind = Outward(p).y > 0.3f && !maw;
                if (behind && !AtColossus(p, 2.2f) && trees.All(t => Vector2.Distance(t, p) > 4.6f) && _random.NextDouble() < 0.5) { trees.Add(p); Tree(p, Next(0.95f, 1.35f), Season(p), Covers(p)); continue; }
                float gap = maw ? 1.5f : 1.25f;
                if (props.Any(q => Vector2.Distance(q, p) < gap) || trees.Any(q => Vector2.Distance(q, p) < 1.2f)) continue;
                props.Add(p);
                double roll = _random.NextDouble();
                if (maw && Vector2.Distance(p, V2(MapLayout.BossPosition)) < 7f) { if (roll < 0.45) Rubble(p, 0f, Next(0.16f, 0.34f), OldStone); continue; }
                if (roll < 0.42)
                {
                    float s = maw ? Next(0.30f, 0.55f) : Next(0.45f, 1.05f);
                    for (int i = 0; i < 2 + _random.Next(2); i++)
                    {
                        Vector2 q = p + new Vector2(Next(-0.7f, 0.7f), Next(-0.7f, 0.7f)) * s;
                        float r = s * (i == 0 ? 1f : Next(0.4f, 0.65f));
                        _stone.At(q).Boulder(Ground(q, r * 0.35f), new Vector3(r, r * Next(0.8f, 1.15f), r * 0.95f), _random, PropMesh.Cliff, Next(0.4f, 0.9f), Grey(), 15);
                    }
                    Shading.Add(new Vector4(p.x, p.y, s, s));
                }
                else if (roll < 0.90) Bush(p, maw ? Next(0.32f, 0.5f) : Next(0.42f, 0.85f), _random.Next(4) == 0 ? Season(p) : 0);
            }
        }

        /// <summary>Loose kerb stones along the roads.</summary>
        static void BuildCurbs()
        {
            for (int lane = 0; lane < MapLayout.LaneCount; lane++)
            {
                var path = MapLayout.LanePath(0, lane).Select(V2).ToArray();
                for (int i = 0; i + 1 < path.Length; i++)
                {
                    Vector2 a = path[i], b = path[i + 1], along = (b - a).normalized, across = new Vector2(-along.y, along.x);
                    foreach (float side in new[] { -1f, 1f })
                        for (float u = 0f; u < Vector2.Distance(a, b);)
                        {
                            float size = Next(0.6f, 1.15f);
                            Vector2 p = a + along * (u + size * 0.5f) + across * (side * 4.75f);
                            u += size + 0.05f;
                            if (Fbm(p, 0.13f, 4f) < 0.47f || Mathf.Abs(LaneDistance(p) - 4.75f) > 0.3f || MapLayout.InBase(ToMap(p)) || Mathf.Abs(GroundHeight.At(p.x, p.y)) > 0.12f) continue;
                            if (MapLayout.Brush.Any(g => Vec2.Distance(g.Center, ToMap(p)) < g.Radius)) continue;
                            _low.At(p).Block(Matrix4x4.TRS(Ground(p, -0.09f + Next(-0.03f, 0.03f)), Quaternion.Euler(Next(-3f, 3f), -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg + Next(-4f, 4f), Next(-3f, 3f)), Vector3.one),
                                new Vector3(size, 0.36f, Next(0.36f, 0.46f)), 0.07f, _random.Next(), PaleStone * Next(0.82f, 1.0f), Next(0f, 0.55f));
                        }
                }
            }
        }

        /// <summary>Tall grass fills the hiding places to their edge; short tufts soften open ground and gather along walls and water.</summary>
        static void BuildGrass()
        {
            Color root = new Color(0.022f, 0.048f, 0.018f), tall = new Color(0.27f, 0.39f, 0.075f), low = new Color(0.075f, 0.125f, 0.028f), tip = new Color(0.25f, 0.33f, 0.075f);
            foreach (var patch in MapLayout.Brush)
            {
                int count = Mathf.RoundToInt(patch.Radius * patch.Radius * Mathf.PI * 46f);
                for (int i = 0; i < count; i++)
                {
                    float a = Next(0f, Mathf.PI * 2f), r = Mathf.Sqrt((float)_random.NextDouble());
                    Vector2 p = V2(patch.Center) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r * (patch.Radius - 0.1f));
                    if (Edge(p) > -0.1f) continue;
                    float height = Mathf.Lerp(1.65f, 1.05f, r * r) * Next(0.75f, 1.15f), turn = Next(0f, 6.28f);
                    Vector2 lean = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * Next(0.15f, 0.55f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.35f * r);
                    _blades.At(p).Blade(Ground(p, -0.03f), height, Next(0.12f, 0.19f), lean, root, tall * Next(0.75f, 1.2f), 0.45f);
                }
                Shading.Add(new Vector4(patch.Center.X, patch.Center.Y, patch.Radius * 0.85f, 0.9f));
            }
            for (int i = 0; i < 5200; i++)
            {
                var p = new Vector2(Next(-MapLayout.HalfWidth, MapLayout.HalfWidth), Next(-MapLayout.HalfHeight, MapLayout.HalfHeight));
                if (Edge(p) > -0.15f || !(IsFloor(p) || Edge(p) > -1.2f)) continue;
                float y = GroundHeight.At(p.x, p.y), wall = WallDistance(p), lane = LaneDistance(p);
                bool shore = y < -0.35f && y > -0.75f;
                if (lane < 4.9f || y < -0.75f || MapLayout.InBase(ToMap(p))) continue;
                float wanted = shore ? 1f : Mathf.Max(0.22f, Mathf.InverseLerp(2.2f, 0.2f, wall), Fbm(p, 0.12f, 9f) > 0.55f ? 0.8f : 0f);
                if (Paved(p) > 0.3f || _random.NextDouble() > wanted) continue;
                int blades = shore ? 9 : 7;
                float size = shore ? Next(0.5f, 0.95f) : Next(0.20f, 0.42f);
                for (int k = 0; k < blades; k++)
                {
                    float turn = Next(0f, 6.28f);
                    var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                    Vector2 q = p + way * Next(0f, 0.16f);
                    _blades.At(p).Blade(Ground(q, -0.02f), size * Next(0.7f, 1.2f), Next(0.045f, 0.08f), way * Next(0.4f, 0.9f) * size, low, tip * Next(0.8f, 1.2f), 0.8f);
                }
            }
        }

        const float Field = 8f;

        /// <summary>
        /// Short grass for the Ultra setting. Every field uses the same few thousand blades, and the shader fits them to the ground,
        /// so the whole map costs one small mesh and one picture.
        /// </summary>
        static GameObject BuildMeadow(Transform parent)
        {
            const int across = 60;
            var random = new System.Random(77);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var vertices = new List<Vector3>(); var uvs = new List<Vector4>(); var triangles = new List<int>();
            // From north to south, so near blades are painted over far ones.
            for (int i = 0; i < across * across; i++)
            {
                var root = new Vector3((i % across + Next(0f, 1f)) / across - 0.5f, 0f, 0.5f - (i / across + Next(0f, 1f)) / across) * Field;
                float height = Next(0.26f, 0.54f), turn = Next(0f, 6.28f), chance = Next(0f, 1f);
                Vector3 over = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), side = new Vector3(-over.z, 0f, over.x) * Next(0.031f, 0.056f);
                over *= height * Next(0.25f, 0.75f);
                int v = vertices.Count;
                void Point(Vector3 p, float t) { vertices.Add(p); uvs.Add(new Vector4(root.x, root.z, t, chance)); }
                Vector3 middle = root + Vector3.up * (height * 0.55f) + over * 0.3f;
                Point(root - side, 0f); Point(root + side, 0f); Point(middle - side * 0.8f, 0.5f); Point(middle + side * 0.8f, 0.5f); Point(root + Vector3.up * height + over, 1f);
                triangles.AddRange(new[] { v, v + 2, v + 3, v, v + 3, v + 1, v + 2, v + 4, v + 3 });
            }
            var mesh = new Mesh { name = "meadow" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
            mesh = Save(mesh, "meadow");
            // The shader lifts the blades onto the hills and into the hollows.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(Field + 1f, 8f, Field + 1f));
            EditorUtility.SetDirty(mesh);

            var grows = BakeMeadow();
            var material = Material("Meadow", "Emberveil/Meadow", m => m.SetTexture("_Grass", AssetDatabase.LoadAssetAtPath<Texture2D>(MeadowPath)));
            var meadow = Child(parent, "Meadow");
            for (float x = -MapLayout.HalfWidth + Field * 0.5f; x < MapLayout.HalfWidth; x += Field)
                for (float y = -MapLayout.HalfHeight + Field * 0.5f; y < MapLayout.HalfHeight; y += Field)
                {
                    if (!grows(new Rect(x - Field * 0.5f, y - Field * 0.5f, Field, Field))) continue;
                    // Not static: joining the fields would store every blade of the map.
                    var piece = Spawn(meadow, "field", mesh, material, false);
                    piece.transform.localPosition = new Vector3(x, 0f, y);
                    piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            meadow.gameObject.SetActive(false);
            return meadow.gameObject;
        }

        // ---- Crossings ---------------------------------------------------------------------

        /// <summary>One row of floating rune stones for the bridges that follow the tide.</summary>
        static (Mesh Stone, Mesh Glow) RuneRow(int number)
        {
            _random = new System.Random(70 + number);
            var stone = new PropMesh(); var glow = new MeshKit();
            // Hexagons with their points along the bridge, so the rows interlock like a honeycomb.
            const float radius = 0.80f, apart = 1.46f;
            foreach (float x in number % 2 == 0 ? new[] { -apart, 0f, apart } : new[] { -apart * 0.5f, apart * 0.5f })
            {
                var top = new Vector3(x, -0.02f + Next(-0.03f, 0.03f), Next(-0.03f, 0.03f));
                stone.Column(top, radius, 0.55f, Next(0.70f, 1.15f), 6, 30f, RuneStone, PropMesh.Slab, 0.10f);
                glow.Transform = Matrix4x4.TRS(top + Vector3.up * 0.012f, Quaternion.Euler(0f, 30f, 0f), Vector3.one);
                glow.Hoop(6, 0.56f, 0.625f, 0f, 0.012f, Seam);
                glow.Hoop(6, radius + 0.004f, radius + 0.022f, -0.24f, -0.17f, Seam);
                glow.Transform = Matrix4x4.Translate(top + Vector3.up * 0.012f);
                glow.Hoop(4, 0.22f, 0.29f, 0f, 0.012f, Seam);
                glow.Hoop(4, 0f, 0.09f, 0f, 0.012f, Seam);
                // Chips that hang below, held by the same power.
                for (int i = 0; i < 2; i++) stone.Boulder(top + new Vector3(Next(-0.5f, 0.5f), Next(-2.1f, -1.35f), Next(-0.4f, 0.4f)), Vector3.one * Next(0.09f, 0.20f), _random, PropMesh.Cliff, 0f, RuneStone, 10, 3f);
            }
            return (Save(stone.Build("rune_stone_" + number), "rune_stone_" + number), Save(glow.Build("rune_glow_" + number), "rune_glow_" + number));
        }

        // ---- Water -------------------------------------------------------------------------

        const float WaterLevel = -0.68f;

        static void BuildWater(Transform world)
        {
            var mesh = new PropMesh();
            Vector2 boss = V2(MapLayout.BossPosition);
            const float cell = 1f;
            var shared = new Dictionary<Vector2, int>();
            int Point(Vector2 p) => shared.TryGetValue(p, out int i) ? i : shared[p] = mesh.Add(new Vector3(p.x, WaterLevel, p.y), Vector3.up, Vector4.zero, Color.black);
            // The river ends where the chasm begins.
            Vector2 Bank(Vector2 p) { Vector2 way = (p - boss).normalized; return Vector2.Distance(p, boss) < 11.6f ? boss + way * RiverLip(way) : p; }
            for (float x = -14f; x < 14f; x += cell)
            for (float y = -MapLayout.HalfHeight; y < 24f; y += cell)
            {
                var o = new Vector2(x, y);
                Vector2[] c = { o, o + new Vector2(0f, cell), o + new Vector2(cell, cell), o + new Vector2(cell, 0f) };
                if (c.Min(q => GroundHeight.At(q.x, q.y)) > WaterLevel + 0.12f || c.All(q => Vector2.Distance(q, boss) < 10.6f)) continue;
                int[] i = c.Select(q => Point(Bank(q))).ToArray();
                mesh.Triangle(i[0], i[1], i[2]); mesh.Triangle(i[0], i[2], i[3]);
            }
            // Falls pour over the lip of the Maw on both sides of the stone bridge.
            float[] drop = { 0f, 0.07f, 0.32f, 0.9f, 1.9f, 3.4f, 5.6f, 8f }, inward = { 0f, 0.09f, 0.20f, 0.36f, 0.54f, 0.72f, 0.88f, 1.0f };
            var previous = new int[drop.Length];
            bool open = false;
            for (float angle = 180f; angle <= 360f; angle += 2f)
            {
                var way = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                Vector2 lip = boss + way * (RiverLip(way) + 0.03f), behind = boss + way * 11.6f;
                Vector2 bank = boss + way * 10.9f;
                bool wet = GroundHeight.At(behind.x, behind.y) < WaterLevel - 0.08f && GroundHeight.At(bank.x, bank.y) < WaterLevel - 0.05f && Edge(behind) < 0f;
                var now = new int[drop.Length];
                for (int k = 0; k < drop.Length; k++)
                    now[k] = mesh.Add(new Vector3(lip.x - way.x * inward[k], WaterLevel + 0.01f - drop[k], lip.y - way.y * inward[k]), new Vector3(-way.x, 0.3f, -way.y).normalized, new Vector4(angle * 0.18f, drop[k], 0f, 0f), Color.red);
                if (wet && open)
                    for (int k = 0; k + 1 < drop.Length; k++) { mesh.Triangle(previous[k], now[k + 1], previous[k + 1]); mesh.Triangle(previous[k], now[k], now[k + 1]); }
                previous = now; open = wet;
            }
            foreach (float angle in Springs)
            {
                var way = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                Spring(mesh, boss + way * (Lip(way) + 0.5f), -way, 2.9f, 0f);
                // A second, thinner sheet in front gives the water depth.
                Spring(mesh, boss + way * (Lip(way) + 0.42f) + new Vector2(-way.y, way.x) * 0.35f, -way, 1.5f, 0.28f);
            }
            DressWater(mesh);
            var water = Spawn(world, "Water", Save(mesh.Build("scene_water"), "scene_water"), Material("Water", "Emberveil/Water", m =>
            {
                m.SetColor("_Shallow", new Color(0.24f, 0.60f, 0.60f, 0.12f)); m.SetColor("_Deep", new Color(0.03f, 0.27f, 0.40f, 0.74f));
                m.SetColor("_Foam", new Color(0.92f, 0.98f, 1f)); m.SetColor("_Sky", new Color(0.93f, 0.76f, 0.86f));
            }), false);
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
