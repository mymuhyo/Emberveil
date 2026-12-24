using System.Collections.Generic;
using System.IO;
using System.Linq;
using Emberveil.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Emberveil.EditorTools
{
    /// <summary>Generates the arena scene from <see cref="MapLayout"/>, so visuals always match the walkable map.</summary>
    public static class WorldBuilder
    {
        const string Art = "Assets/_Game/Art/", Generated = Art + "Generated/", Prefabs = "Assets/_Game/Resources/World/";
        public const string ScenePath = "Assets/_Game/Scenes/Arena.unity";
        const float Rim = 0.8f, Chunk = 32f, NatureChunk = 14f;

        [MenuItem("Emberveil/Build Arena Scene")]
        public static void Build()
        {
            Directory.CreateDirectory(Generated);
            Saved.Clear();
            Directory.CreateDirectory(Prefabs);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var world = new GameObject("World").transform;
            BuildStructures();
            BuildGround(world);
            BuildClouds(world);
            BuildHorizon(world);
            BuildBridges(world);
            BuildNature(world);
            BuildLanterns(world);
            BuildFlowers(world);
            BuildLight(world);
            RemoveLeftovers();
            new GameObject("Game").AddComponent<Game>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        // ---- Ground ------------------------------------------------------------------------

        /// <summary>Distance to the visible edge: slightly wider than the walkable area, with a ragged outline.</summary>
        static float Edge(Vector2 p) =>
            MapLayout.DistanceToIsles(new Vec2(p.x, p.y)) - Rim - 0.55f * (Mathf.PerlinNoise(p.x * 0.28f + 90f, p.y * 0.28f + 40f) - 0.35f);

        static Vector2 Outward(Vector2 p)
        {
            const float e = 0.3f;
            var g = new Vector2(Edge(p + Vector2.right * e) - Edge(p - Vector2.right * e), Edge(p + Vector2.up * e) - Edge(p - Vector2.up * e));
            return g.sqrMagnitude > 1e-6f ? g.normalized : Vector2.up;
        }

        static void BuildGround(Transform world)
        {
            Material material = Material("Ground", "Emberveil/Ground", m =>
            {
                m.SetColor("_Grass", Palette.Grass); m.SetColor("_GrassDeep", Palette.GrassDeep); m.SetColor("_Path", Palette.Path);
                m.SetColor("_PathEdge", Palette.PathEdge); m.SetColor("_Plaza", Palette.Plaza); m.SetColor("_Cliff", Palette.Cliff); m.SetColor("_CliffDeep", Palette.CliffDeep);
                m.SetColor("_Dawn", Palette.Dawn); m.SetColor("_Dusk", Palette.Dusk);
                m.SetTexture("_Detail", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/ground.png"));
            });
            var root = Child(world, "Ground");
            int index = 0;
            for (float x = -96f; x < 96f; x += Chunk)
            for (float y = -64f; y < 64f; y += Chunk)
            {
                Mesh mesh = GroundChunk(x, y);
                if (mesh == null) continue;
                Spawn(root, "Ground " + index, Save(mesh, "ground_" + index), material, true);
                index++;
            }
        }

        static Mesh GroundChunk(float x0, float y0)
        {
            const float cell = 1f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var shared = new Dictionary<Vector2, int>();

            int Top(Vector2 p)
            {
                if (shared.TryGetValue(p, out int existing)) return existing;
                shared[p] = vertices.Count;
                vertices.Add(new Vector3(p.x, 0f, p.y));
                normals.Add(Vector3.up);
                colors.Add(Masks(p));
                return vertices.Count - 1;
            }

            int count = Mathf.RoundToInt(Chunk / cell);
            var corners = new Vector2[4];
            var values = new float[4];
            var polygon = new List<Vector2>();
            for (int j = 0; j < count; j++)
            for (int i = 0; i < count; i++)
            {
                var o = new Vector2(x0 + i * cell, y0 + j * cell);
                corners[0] = o; corners[1] = o + new Vector2(0f, cell); corners[2] = o + new Vector2(cell, cell); corners[3] = o + new Vector2(cell, 0f);
                for (int k = 0; k < 4; k++) values[k] = Edge(corners[k]);

                polygon.Clear();
                var cuts = new List<Vector2>();
                for (int k = 0; k < 4; k++)
                {
                    int n = (k + 1) % 4;
                    if (values[k] <= 0f) polygon.Add(corners[k]);
                    if (values[k] <= 0f == values[n] <= 0f) continue;
                    // Always interpolate in the same direction so neighbouring cells share exact points.
                    bool forward = corners[k].x < corners[n].x || (corners[k].x == corners[n].x && corners[k].y < corners[n].y);
                    int a = forward ? k : n, b = forward ? n : k;
                    Vector2 cut = Vector2.Lerp(corners[a], corners[b], values[a] / (values[a] - values[b]));
                    polygon.Add(cut);
                    cuts.Add(cut);
                }
                for (int k = 1; k + 1 < polygon.Count; k++) { triangles.Add(Top(polygon[0])); triangles.Add(Top(polygon[k])); triangles.Add(Top(polygon[k + 1])); }
                if (cuts.Count == 2) Cliff(cuts[0], cuts[1], vertices, normals, colors, triangles);
            }
            if (triangles.Count == 0) return null;

            var mesh = new Mesh { name = "Ground" };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A strip of hanging rock below one piece of the outline, narrowing as it goes down.</summary>
        static void Cliff(Vector2 a, Vector2 b, List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles)
        {
            float[] depth = { 0f, 0.5f, 2.4f, 5.5f, 10f }, inset = { 0f, -0.18f, 0.35f, 1.6f, 4f };
            Vector2 middle = (a + b) * 0.5f, outward = Outward(middle);
            // Keep the strip facing outward whichever way the outline was cut.
            if (Vector2.Dot(new Vector2(b.y - a.y, a.x - b.x), outward) < 0f) (a, b) = (b, a);

            for (int ring = 0; ring + 1 < depth.Length; ring++)
            {
                Vector3 a0 = Hang(a, depth[ring], inset[ring]), b0 = Hang(b, depth[ring], inset[ring]);
                Vector3 a1 = Hang(a, depth[ring + 1], inset[ring + 1]), b1 = Hang(b, depth[ring + 1], inset[ring + 1]);
                Vector3 normal = Vector3.Cross(b0 - a0, a1 - a0).normalized;
                if (Vector3.Dot(normal, new Vector3(outward.x, 0f, outward.y)) < 0f) { normal = -normal; (a0, b0) = (b0, a0); (a1, b1) = (b1, a1); }
                int i = vertices.Count;
                vertices.Add(a0); vertices.Add(b0); vertices.Add(a1); vertices.Add(b1);
                for (int k = 0; k < 4; k++) { normals.Add(normal); colors.Add(new Color(0f, 0f, 0f, (ring + (k > 1 ? 1f : 0f)) / 4f)); }
                triangles.AddRange(new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 });
            }
        }

        static Vector3 Hang(Vector2 p, float depth, float inset)
        {
            float rough = depth < 0.1f ? 0f : (Mathf.PerlinNoise(p.x * 0.55f + depth, p.y * 0.55f + 7f) - 0.5f) * (0.5f + depth * 0.28f);
            Vector2 q = p - Outward(p) * (inset + rough);
            return new Vector3(q.x, -depth * (0.8f + 0.5f * Mathf.PerlinNoise(p.x * 0.2f, p.y * 0.2f + 3f)), q.y);
        }

        static Color Masks(Vector2 p)
        {
            var v = new Vec2(p.x, p.y);
            float lane = float.MaxValue;
            for (int i = 0; i < MapLayout.LaneCount; i++) lane = Mathf.Min(lane, MapLayout.DistanceToLane(v, i));
            float path = Mathf.InverseLerp(4.6f, 2f, lane);
            foreach (var isle in MapLayout.Isles) path = Mathf.Max(path, 0.75f * Mathf.InverseLerp(4.2f, 2.2f, Vec2.Distance(v, isle.Center)));

            float plaza = 0f;
            for (int team = 0; team < 2; team++)
            {
                plaza = Mathf.Max(plaza, Mathf.InverseLerp(13.5f, 11.5f, Vec2.Distance(v, MapLayout.Mirror(new Vec2(-62f, 0f), team))));
                for (int l = 0; l < MapLayout.LaneCount; l++)
                    for (int tier = 0; tier < 2; tier++)
                        plaza = Mathf.Max(plaza, Mathf.InverseLerp(3.4f, 2.4f, Vec2.Distance(v, MapLayout.TowerPosition(team, l, tier))));
            }
            return new Color(path, plaza, Mathf.InverseLerp(-1.3f, 0f, Edge(p)), 0f);
        }

        // ---- Sky, bridges, light -----------------------------------------------------------

        static void BuildClouds(Transform world)
        {
            var plane = new MeshKit();
            plane.Quad(new Vector3(-220, 0, -160), new Vector3(-220, 0, 200), new Vector3(220, 0, 200), new Vector3(220, 0, -160), Color.white);
            var clouds = Spawn(world, "Cloud Sea", Save(plane.Build("clouds"), "clouds"), Material("Clouds", "Emberveil/CloudSea", m =>
            {
                m.SetTexture("_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/clouds.png"));
                m.SetColor("_Light", Palette.CloudLight); m.SetColor("_Middle", Palette.CloudMiddle); m.SetColor("_Dark", Palette.CloudDark); m.SetColor("_Deep", Palette.CloudDeep);
                m.SetFloat("_Scale", 0.0125f); m.SetFloat("_Speed", 0.0035f);
            }), false);
            clouds.transform.position = new Vector3(0f, -15f, 0f);
        }

        /// <summary>A painted evening sky far behind the arena. Only the low menu cameras ever see it.</summary>
        static void BuildHorizon(Transform world)
        {
            (float Y, Color Color)[] bands = { (-60f, Palette.CloudDark), (-4f, Palette.CloudMiddle), (3f, Palette.SkyHorizon), (14f, Color.Lerp(Palette.SkyHorizon, Palette.SkyTop, 0.55f)), (34f, Palette.SkyTop), (80f, Palette.CloudDeep) };
            var points = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            const int sides = 24;
            for (int i = 0; i <= sides; i++)
                foreach (var band in bands)
                {
                    float a = Mathf.Lerp(-20f, 200f, i / (float)sides) * Mathf.Deg2Rad;
                    points.Add(new Vector3(Mathf.Cos(a) * 125f, band.Y, Mathf.Sin(a) * 90f));
                    colors.Add(band.Color.linear);
                }
            for (int i = 0; i < sides; i++)
                for (int k = 0; k + 1 < bands.Length; k++)
                {
                    int a = i * bands.Length + k, b = a + bands.Length;
                    triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                }
            var mesh = new Mesh { name = "horizon" };
            mesh.SetVertices(points); mesh.SetNormals(points.Select(_ => Vector3.up).ToList()); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Spawn(world, "Horizon", Save(mesh, "horizon"), Material("Horizon", "Emberveil/Sky", _ => { }), false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildBridges(Transform world)
        {
            var root = Child(world, "Bridges");
            Material wood = VertexMaterial("Bridge", Color.white, 0.3f), rune = VertexMaterial("BridgeRune", Color.white, 0.3f, Palette.Frost * 0.55f);
            var plankKit = new MeshKit();
            plankKit.Box(new Vector3(0f, -0.12f, 0f), new Vector3(MapLayout.BridgeHalfWidth * 2f, 0.24f, 0.82f), new Color(0.62f, 0.45f, 0.36f));
            foreach (float x in new[] { -1f, 1f }) plankKit.Box(new Vector3(x * (MapLayout.BridgeHalfWidth - 0.12f), 0.08f, 0f), new Vector3(0.3f, 0.3f, 0.9f), new Color(0.45f, 0.33f, 0.36f));
            Mesh plank = Save(plankKit.Build("plank"), "plank");

            // Shifting bridges are slabs of dark sky-stone with a glowing seam and crystal posts along both sides.
            Color skyStone = new Color(0.27f, 0.30f, 0.56f), seam = new Color(0.62f, 0.95f, 1f);
            var slabKit = new MeshKit();
            slabKit.Box(new Vector3(0f, -0.16f, 0f), new Vector3(MapLayout.BridgeHalfWidth * 2f, 0.32f, 0.72f), skyStone);
            var glowKit = new MeshKit();
            foreach (float x in new[] { -1f, 1f })
            {
                glowKit.Box(new Vector3(x * MapLayout.BridgeHalfWidth * 0.62f, 0.005f, 0f), new Vector3(0.12f, 0.03f, 0.72f), seam);
                glowKit.Transform = Matrix4x4.Translate(new Vector3(x * (MapLayout.BridgeHalfWidth - 0.16f), 0f, 0f));
                glowKit.Crystal(5, 0.17f, 0f, 0.35f, 0.85f, seam);
                glowKit.Transform = Matrix4x4.identity;
            }
            glowKit.Transform = Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f));
            glowKit.Box(new Vector3(0f, 0.005f, 0f), new Vector3(0.3f, 0.03f, 0.3f), seam);
            Mesh slab = Save(slabKit.Build("slab"), "slab"), slabGlow = Save(glowKit.Build("slab_glow"), "slab_glow");

            foreach (var bridge in MapLayout.Bridges)
            {
                Vector3 a = At(bridge.Span.A), b = At(bridge.Span.B);
                // Trim to the parts that hang over the gap, plus a little overlap at each end.
                Vector3 direction = (b - a).normalized;
                while (Edge(new Vector2(a.x, a.z)) < -0.5f && Vector3.Distance(a, b) > 1f) a += direction * 0.2f;
                while (Edge(new Vector2(b.x, b.z)) < -0.5f && Vector3.Distance(a, b) > 1f) b -= direction * 0.2f;

                var go = Child(root, bridge.Phase < 0 ? "Bridge" : "Shifting Bridge " + bridge.Phase);
                go.position = a;
                go.rotation = Quaternion.LookRotation(direction);
                int count = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.92f));
                var planks = new Transform[count];
                for (int i = 0; i < count; i++)
                {
                    planks[i] = Spawn(go, "Plank", bridge.Phase < 0 ? plank : slab, wood, bridge.Phase < 0).transform;
                    if (bridge.Phase >= 0) Spawn(planks[i], "Glow", slabGlow, rune, false);
                    planks[i].localPosition = new Vector3(0f, 0.04f, (i + 0.5f) * Vector3.Distance(a, b) / count);
                }
                if (bridge.Phase < 0) continue;
                var view = go.gameObject.AddComponent<BridgeView>();
                view.phase = bridge.Phase;
                view.SetPlanks(planks);
            }
        }

        static void BuildLight(Transform world)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(world);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            sun.color = Palette.Sun;
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Palette.Shade;
            RenderSettings.skybox = null;
            var look = new GameObject("Look").AddComponent<WorldLook>();
            look.transform.SetParent(world);
            look.Use(AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/clouds.png"));

            string path = Generated + "ArenaVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f); bloom.intensity.Override(0.75f); bloom.scatter.Override(0.6f); bloom.tint.Override(new Color(1f, 0.93f, 0.86f));
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(0.16f); grade.contrast.Override(18f); grade.saturation.Override(14f);
            var vignette = profile.Add<Vignette>(true);
            vignette.color.Override(Palette.Ink); vignette.intensity.Override(0.24f); vignette.smoothness.Override(0.5f);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.transform.SetParent(world);
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.fieldOfView = 38f;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 160f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Palette.CloudDark;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 21f, -16.5f), Quaternion.Euler(52f, 0f, 0f));
            var data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
        }

        // ---- Nature ------------------------------------------------------------------------

        static void BuildNature(Transform world)
        {
            var random = new System.Random(7);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var chunks = new Dictionary<(Vector2Int Cell, bool Grass), List<CombineInstance>>();
            var cache = new Dictionary<string, MeshFilter>();

            // Colour variants live in neighbouring columns of the foliage texture: moss, teal, blossom, amber, violet.
            var tints = new Dictionary<(Mesh, int), Mesh>();
            Mesh Tinted(Mesh mesh, int column)
            {
                if (column == 0) return mesh;
                if (tints.TryGetValue((mesh, column), out var made)) return made;
                made = Object.Instantiate(mesh);
                made.uv = mesh.uv.Select(uv => uv + new Vector2(column / 8f, 0f)).ToArray();
                return tints[(mesh, column)] = made;
            }

            void Place(string model, Vector2 p, float y, float scale)
            {
                // Each part of the map leans toward its own season: blossom by Dawn's base, amber by Dusk's.
                float mood = Mathf.PerlinNoise(p.x * 0.05f + 11f, p.y * 0.05f + 5f) + p.x * 0.0035f;
                bool tree = model.StartsWith("Tree"), bush = model.StartsWith("Bush");
                int column = tree ? (mood < 0.34f ? 2 : mood > 0.66f ? 3 : random.Next(2)) : bush ? (random.Next(14) == 0 ? (mood < 0.5f ? 2 : 3) : random.Next(2)) : 0;
                if (!cache.TryGetValue(model, out var filter))
                    cache[model] = filter = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Models/Nature/{model}_Color1.fbx").GetComponentInChildren<MeshFilter>();
                var key = (new Vector2Int(Mathf.FloorToInt(p.x / NatureChunk), Mathf.FloorToInt(p.y / NatureChunk)), model.StartsWith("Grass"));
                if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new List<CombineInstance>();
                var matrix = Matrix4x4.TRS(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, Next(0f, 360f), 0f), Vector3.one * scale);
                list.Add(new CombineInstance { mesh = Tinted(filter.sharedMesh, column), transform = matrix * filter.transform.localToWorldMatrix });
            }
            string Pick(params string[] names) => names[random.Next(names.Length)];

            bool NearBrush(Vector2 p, float margin) => MapLayout.Brush.Any(b => Vec2.Distance(b.Center, new Vec2(p.x, p.y)) < b.Radius + margin);
            bool NearBridge(Vector2 p) => MapLayout.Bridges.Any(b => Vec2.DistanceToSegment(new Vec2(p.x, p.y), b.Span.A, b.Span.B) < 3.6f);

            // Props stand on the unwalkable rim, taller ones behind the action (north side) so they never hide it.
            for (int attempt = 0; attempt < 9000; attempt++)
            {
                var p = new Vector2(Next(-80f, 80f), Next(-44f, 44f));
                float edge = Edge(p);
                if (edge > -0.15f || edge < -1.05f || NearBridge(p) || NearBrush(p, 1.6f)) continue;
                bool behind = Outward(p).y > 0.35f;
                double roll = random.NextDouble();
                if (roll < 0.10 && behind) Place(Pick("Tree_1_A", "Tree_1_B", "Tree_3_A", "Tree_3_B", "Tree_3_C", "Tree_1_C"), p, -0.05f, Next(0.75f, 1.1f));
                else if (roll < 0.34) Place(Pick("Rock_3_A", "Rock_3_E", "Rock_3_G", "Rock_3_J", "Rock_3_K", "Rock_3_L"), p, -0.1f, Next(0.7f, 1.5f));
                else if (roll < 0.62) Place(Pick("Bush_1_C", "Bush_1_D", "Bush_1_E", "Bush_1_F", "Bush_1_G", "Bush_3_B"), p, -0.03f, Next(0.6f, 1.05f));
                else if (roll < 0.95) Place(Pick("Grass_1_A", "Grass_1_B", "Grass_2_A", "Grass_2_B"), p, 0f, Next(0.7f, 1.2f));
            }

            // Tall reeds fill every brush patch to its edge, and nothing else in the arena looks like them.
            foreach (var patch in MapLayout.Brush)
                for (int i = 0; i < 210; i++)
                {
                    float angle = Next(0f, Mathf.PI * 2f), r = Mathf.Sqrt((float)random.NextDouble()) * patch.Radius;
                    var p = new Vector2(patch.Center.X + Mathf.Cos(angle) * r, patch.Center.Y + Mathf.Sin(angle) * r);
                    if (Edge(p) < -0.1f) Place(Pick("Grass_1_B", "Grass_2_B", "Grass_1_C"), p, 0f, Next(2.1f, 2.9f));
                }

            // Small grass tufts on open ground, away from the lanes.
            for (int i = 0; i < 1500; i++)
            {
                var p = new Vector2(Next(-78f, 78f), Next(-42f, 42f));
                Color mask = Masks(p);
                if (Edge(p) < -1.2f && mask.r < 0.2f && mask.g < 0.2f) Place(Pick("Grass_1_A", "Grass_2_A", "Grass_1_B"), p, 0f, Next(0.45f, 0.8f));
            }

            var islets = BuildIslets(world, (model, p, y, s) => Place(model, p, y, s), Next);
            Material material = Material("Nature", "Emberveil/Stylized", m =>
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/foliage.png"));
                m.SetFloat("_Wind", 0.35f); m.SetFloat("_Rim", 0.3f); m.SetColor("_BaseColor", Color.white);
            });
            var root = Child(world, "Nature");
            int index = 0;
            foreach (var (key, chunk) in chunks)
            {
                var mesh = new Mesh { name = "Nature", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(chunk.ToArray(), true, true);
                mesh.uv2 = null; mesh.tangents = null; mesh.colors = null;
                var piece = Spawn(root, "Nature " + index, Save(mesh, "nature_" + index), material, true);
                // Grass is too fine for its shadow to read, and drawing it twice is costly on a phone.
                if (key.Grass) piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                index++;
            }
        }

        /// <summary>Small unreachable islands drifting around the arena, for depth.</summary>
        static Transform BuildIslets(Transform world, System.Action<string, Vector2, float, float> place, System.Func<float, float, float> next)
        {
            var kit = new MeshKit();
            var spots = new List<Vector3>();
            for (int attempt = 0; attempt < 600 && spots.Count < 26; attempt++)
            {
                var p = new Vector2(next(-92f, 92f), next(-46f, 58f));
                float radius = next(1.2f, 3.6f);
                if (Edge(p) < radius + 1.5f || spots.Any(s => Vector2.Distance(new Vector2(s.x, s.z), p) < 8f)) continue;
                if (MapLayout.Bridges.Any(b => Vec2.DistanceToSegment(new Vec2(p.x, p.y), b.Span.A, b.Span.B) < radius + 3.5f)) continue;
                float y = next(-5f, -1.2f);
                spots.Add(new Vector3(p.x, y, p.y));
                kit.Transform = Matrix4x4.TRS(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, next(0f, 360f), 0f), Vector3.one);
                kit.Prism(8, radius * 0.96f, radius, -0.35f, 0f, Palette.Grass);
                kit.Prism(8, radius * 0.6f, radius * 0.96f, -radius * 0.9f, -0.35f, Palette.Cliff, 0f, false);
                kit.Prism(8, 0f, radius * 0.6f, -radius * 2f, -radius * 0.9f, Palette.CliffDeep, 0f, false);
                place(radius > 2.2f ? "Tree_3_A" : "Bush_1_D", p, y, next(0.7f, 1f));
                place("Rock_3_E", p + new Vector2(radius * 0.5f, radius * 0.2f), y, next(0.8f, 1.3f));
                place("Bush_1_E", p - new Vector2(radius * 0.4f, radius * 0.4f), y, 1f);
            }
            return Spawn(world, "Islets", Save(kit.Build("islets"), "islets"), VertexMaterial("Islets", Color.white, 0.25f), false).transform;
        }

        // ---- Structures --------------------------------------------------------------------

        static readonly Color Light = new Color(0.80f, 0.75f, 0.86f), Mid = new Color(0.52f, 0.48f, 0.63f), Dark = new Color(0.34f, 0.29f, 0.44f), Trim = new Color(0.88f, 0.64f, 0.30f);

        static Matrix4x4 Around(float degrees) => Matrix4x4.Rotate(Quaternion.Euler(0f, degrees, 0f));

        /// <summary>A hanging banner: a cloth strip that ends in a point, facing outward along +X.</summary>
        static void Banner(MeshKit cloth, Matrix4x4 place, float width, float top, float bottom, float lean)
        {
            cloth.Transform = place;
            float half = width / 2f, tip = bottom - width * 0.45f;
            Vector3 P(float z, float y) => new Vector3(lean * (top - y) / Mathf.Max(0.01f, top - tip), y, z);
            Vector3 a = P(-half, top), b = P(half, top), c = P(half, bottom), d = P(-half, bottom), e = P(0f, tip);
            Color light = Color.white, shade = new Color(0.72f, 0.72f, 0.72f);
            cloth.Quad(a, b, c, d, light); cloth.Triangle(d, c, e, shade);
            cloth.Quad(b, a, d, c, light); cloth.Triangle(c, d, e, shade);
        }

        static void BuildStructures()
        {
            var tower = new MeshKit { GroundShade = 1.7f };
            var cloth = new MeshKit();
            var gem = new MeshKit();
            tower.Prism(8, 1.95f, 1.85f, 0f, 0.28f, Dark);
            tower.Prism(8, 1.65f, 1.5f, 0.28f, 0.62f, Mid);
            tower.Prism(8, 1.18f, 0.86f, 0.62f, 2.75f, Light, 0.5f);
            tower.Prism(8, 0.98f, 0.98f, 1.62f, 1.78f, Trim, 0.5f);
            tower.Prism(8, 0.9f, 1.34f, 2.75f, 3.1f, Mid, 0.5f);
            tower.Hoop(8, 1.16f, 1.40f, 3.1f, 3.24f, Trim, 22.5f, 382.5f);
            tower.Prism(8, 1.16f, 1.16f, 3.1f, 3.14f, Dark, 0.5f);
            tower.Prism(6, 0.46f, 0.28f, 3.14f, 3.55f, Mid);
            for (int i = 0; i < 4; i++)
            {
                tower.Transform = Around(i * 90f + 45f);
                tower.Box(new Vector3(1.22f, 0.95f, 0f), new Vector3(0.55f, 1.5f, 0.5f), Mid);
                tower.Transform *= Matrix4x4.TRS(new Vector3(1.22f, 1.7f, 0f), Quaternion.identity, Vector3.one);
                tower.Prism(4, 0.38f, 0f, 0f, 0.42f, Trim, 0.5f);
                tower.Transform = Around(i * 90f + 45f) * Matrix4x4.TRS(new Vector3(1.26f, 3.2f, 0f), Quaternion.Euler(0f, 0f, 12f), Vector3.one);
                tower.Prism(4, 0.24f, 0.03f, 0f, 1.15f, Light, 0.5f);
                Banner(cloth, Around(i * 90f) * Matrix4x4.Translate(new Vector3(1.24f, 0f, 0f)), 0.62f, 2.98f, 1.75f, 0.12f);
            }
            gem.Crystal(6, 0.60f, -0.62f, 0f, 0.95f, Color.white);
            Orbiters(gem, 3, 1.02f, 0.15f, 0.05f);
            SaveStructure("tower", tower, cloth, gem, 4.5f);

            var guardian = new MeshKit { GroundShade = 2.1f };
            cloth = new MeshKit(); gem = new MeshKit();
            guardian.Prism(10, 2.5f, 2.35f, 0f, 0.3f, Dark);
            guardian.Prism(10, 2.1f, 1.95f, 0.3f, 0.7f, Mid);
            guardian.Prism(6, 1.5f, 1.08f, 0.7f, 3.4f, Light);
            guardian.Prism(6, 1.32f, 1.32f, 1.9f, 2.1f, Trim);
            guardian.Prism(6, 1.12f, 1.72f, 3.4f, 3.85f, Mid);
            guardian.Hoop(6, 1.5f, 1.8f, 3.85f, 4.02f, Trim);
            guardian.Prism(6, 1.5f, 1.5f, 3.85f, 3.9f, Dark);
            guardian.Prism(6, 0.6f, 0.36f, 3.9f, 4.4f, Mid);
            for (int i = 0; i < 6; i++)
            {
                guardian.Transform = Around(i * 60f);
                guardian.Box(new Vector3(1.62f, 1.15f, 0f), new Vector3(0.5f, 1.9f, 0.5f), Mid);
                guardian.Transform *= Matrix4x4.Translate(new Vector3(1.62f, 2.1f, 0f));
                guardian.Prism(4, 0.36f, 0f, 0f, 0.5f, Trim, 0.5f);
                guardian.Transform = Around(i * 60f) * Matrix4x4.TRS(new Vector3(1.64f, 3.95f, 0f), Quaternion.Euler(0f, 0f, -16f), Vector3.one);
                guardian.Prism(4, 0.28f, 0.02f, 0f, 1.7f, Light, 0.5f);
                Banner(cloth, Around(i * 60f + 30f) * Matrix4x4.Translate(new Vector3(1.5f, 0f, 0f)), 0.74f, 3.6f, 2.1f, 0.16f);
            }
            gem.Crystal(6, 0.78f, -0.8f, 0f, 1.25f, Color.white);
            Orbiters(gem, 4, 1.4f, 0.19f, 0f);
            SaveStructure("guardian", guardian, cloth, gem, 5.5f);

            // The Core: a stepped dais, six leaning spires and a great crystal held inside turning hoops.
            var core = new MeshKit { GroundShade = 1.4f };
            cloth = new MeshKit(); gem = new MeshKit();
            core.Prism(12, 3.7f, 3.55f, 0f, 0.26f, Dark);
            core.Prism(12, 3.1f, 2.95f, 0.26f, 0.56f, Mid);
            core.Hoop(12, 2.35f, 2.6f, 0.56f, 0.72f, Trim);
            core.Prism(12, 2.36f, 2.36f, 0.56f, 0.6f, Dark);
            core.Prism(12, 1.5f, 1.1f, 0.6f, 1.15f, Mid);
            core.Hoop(12, 0.8f, 1.16f, 1.15f, 1.3f, Trim);
            for (int i = 0; i < 6; i++)
            {
                // Each spire bends inward halfway up, like a claw holding the crystal.
                Matrix4x4 foot = Around(i * 60f + 30f) * Matrix4x4.TRS(new Vector3(2.75f, 0.4f, 0f), Quaternion.Euler(0f, 0f, -10f), Vector3.one);
                core.Transform = foot;
                core.Prism(4, 0.56f, 0.40f, 0f, 1.9f, Light, 0.5f);
                core.Prism(4, 0.50f, 0.50f, 1.72f, 1.92f, Trim, 0.5f);
                core.Transform = foot * Matrix4x4.TRS(new Vector3(0f, 1.9f, 0f), Quaternion.Euler(0f, 0f, 34f), Vector3.one);
                core.Prism(4, 0.40f, 0.03f, 0f, 2.3f, Light, 0.5f);
                Banner(cloth, foot * Matrix4x4.Translate(new Vector3(0.46f, 0f, 0f)), 0.52f, 1.7f, 0.75f, 0.05f);
            }
            gem.Crystal(6, 1.15f, -1.5f, 0f, 2.0f, Color.white);
            Orbiters(gem, 6, 1.75f, 0.17f, -0.15f);
            gem.Transform = Matrix4x4.Rotate(Quaternion.Euler(14f, 0f, 8f));
            gem.Hoop(20, 2.0f, 2.13f, -0.06f, 0.06f, new Color(0.9f, 0.9f, 0.9f), 0f, 300f);
            gem.Transform = Matrix4x4.Rotate(Quaternion.Euler(-20f, 0f, 24f));
            gem.Hoop(20, 1.55f, 1.64f, -0.05f, 0.05f, new Color(0.8f, 0.8f, 0.8f), 60f, 330f);
            SaveStructure("core", core, cloth, gem, 3.5f);

            // The stand heroes pose on in the hero select.
            var stand = new MeshKit { GroundShade = 0.3f };
            stand.Prism(16, 2.0f, 1.9f, 0f, 0.16f, Dark);
            stand.Prism(16, 1.65f, 1.55f, 0.16f, 0.34f, Mid);
            stand.Hoop(16, 1.30f, 1.55f, 0.34f, 0.40f, Trim);
            stand.Prism(16, 1.32f, 1.30f, 0.34f, 0.36f, Light);
            var shine = new MeshKit();
            shine.Hoop(24, 1.68f, 1.78f, 0.15f, 0.20f, Color.white);
            var root = new GameObject("pedestal");
            Spawn(root.transform, "Body", Save(stand.Build("pedestal"), "pedestal"), VertexMaterial("Structure", Color.white, 0.35f), false);
            Spawn(root.transform, "Shine", Save(shine.Build("pedestal_shine"), "pedestal_shine"), VertexMaterial("Lamp", Color.white, 0f, Palette.Ember * 1.5f), false);
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "pedestal.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>Small shards that circle with the main crystal.</summary>
        static void Orbiters(MeshKit gem, int count, float distance, float size, float height)
        {
            for (int i = 0; i < count; i++)
            {
                gem.Transform = Around(i * 360f / count) * Matrix4x4.TRS(new Vector3(distance, height + (i % 2) * 0.22f, 0f), Quaternion.Euler(0f, 0f, 14f), Vector3.one);
                gem.Crystal(4, size, -size * 1.7f, 0f, size * 2.3f, Color.white);
            }
            gem.Transform = Matrix4x4.identity;
        }

        static void SaveStructure(string name, MeshKit body, MeshKit cloth, MeshKit gem, float crystalHeight)
        {
            var root = new GameObject(name);
            Spawn(root.transform, "Body", Save(body.Build(name), name), VertexMaterial("Structure", Color.white, 0.35f), false);
            // Units tint anything using a material whose name starts with "Team" in their own colour.
            Spawn(root.transform, "Banners", Save(cloth.Build(name + "_cloth"), name + "_cloth"), VertexMaterial("TeamCloth", Color.white, 0.2f), false);
            var crystal = Spawn(root.transform, "Crystal", Save(gem.Build(name + "_crystal"), name + "_crystal"), VertexMaterial("Crystal", Color.white, 1.2f), false);
            crystal.transform.localPosition = new Vector3(0f, crystalHeight, 0f);
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + name + ".prefab");
            Object.DestroyImmediate(root);
        }

        // ---- Lanterns and flowers ----------------------------------------------------------

        /// <summary>Ember lanterns along the lanes. Their pools of light are painted glows, so they cost no real lights.</summary>
        static void BuildLanterns(Transform world)
        {
            var random = new System.Random(19);
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 9000; attempt++)
            {
                var p = new Vector2((float)random.NextDouble() * 156f - 78f, (float)random.NextDouble() * 88f - 44f);
                float edge = Edge(p);
                if (edge > -0.45f || edge < -1.0f || spots.Any(s => Vector2.Distance(s, p) < 10.5f)) continue;
                var v = new Vec2(p.x, p.y);
                float lane = Enumerable.Range(0, MapLayout.LaneCount).Min(l => MapLayout.DistanceToLane(v, l));
                if (lane > 7f || MapLayout.Bridges.Any(b => Vec2.DistanceToSegment(v, b.Span.A, b.Span.B) < 3f)) continue;
                spots.Add(p);
            }

            MeshKit posts = new MeshKit { GroundShade = 0.9f }, lamps = new MeshKit();
            var pool = new List<Vector3>(); var uv = new List<Vector2>(); var colors = new List<Color>(); var triangles = new List<int>();
            Color wood = new Color(0.36f, 0.27f, 0.33f);
            foreach (var p in spots)
            {
                Matrix4x4 place = Matrix4x4.TRS(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), Vector3.one);
                posts.Transform = lamps.Transform = place;
                posts.Prism(6, 0.30f, 0.22f, 0f, 0.22f, Mid);
                posts.Prism(5, 0.10f, 0.07f, 0.22f, 1.75f, wood);
                posts.Prism(5, 0.20f, 0.24f, 1.75f, 1.85f, Trim);
                posts.Prism(5, 0.30f, 0f, 2.42f, 2.72f, wood);
                lamps.Prism(5, 0.15f, 0.21f, 1.85f, 2.42f, new Color(1f, 0.72f, 0.36f));
                int i = pool.Count;
                const float r = 2.5f;
                pool.Add(new Vector3(p.x - r, 0.05f, p.y - r)); pool.Add(new Vector3(p.x - r, 0.05f, p.y + r)); pool.Add(new Vector3(p.x + r, 0.05f, p.y + r)); pool.Add(new Vector3(p.x + r, 0.05f, p.y - r));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                for (int k = 0; k < 4; k++) colors.Add(Palette.Ember.WithAlpha(0.42f));
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            var light = new Mesh { name = "lantern_light" };
            light.SetVertices(pool); light.SetUVs(0, uv); light.SetColors(colors); light.SetTriangles(triangles, 0);
            light.RecalculateBounds();

            var root = Child(world, "Lanterns");
            Spawn(root, "Posts", Save(posts.Build("lantern_posts"), "lantern_posts"), VertexMaterial("Structure", Color.white, 0.35f), true);
            Spawn(root, "Lamps", Save(lamps.Build("lantern_lamps"), "lantern_lamps"), VertexMaterial("Lamp", Color.white, 0f, Palette.Ember * 1.5f), true);
            var glow = Spawn(root, "Light", Save(light, "lantern_light"), AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Resources/Materials/GlowPool.mat"), true);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) if (r.name != "Posts") r.shadowCastingMode = ShadowCastingMode.Off;
            glow.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        /// <summary>Drifts of small flowers on open grass, in each side's season.</summary>
        static void BuildFlowers(Transform world)
        {
            var random = new System.Random(31);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var kit = new MeshKit();
            Color[] west = { new Color(0.98f, 0.72f, 0.80f), new Color(0.97f, 0.94f, 0.98f), new Color(0.66f, 0.72f, 1f) }, east = { new Color(1f, 0.78f, 0.35f), new Color(1f, 0.55f, 0.38f), new Color(1f, 0.93f, 0.78f) };
            for (int drift = 0; drift < 400; drift++)
            {
                var center = new Vector2(Next(-78f, 78f), Next(-42f, 42f));
                Color color = (center.x + Next(-18f, 18f) < 0f ? west : east)[random.Next(3)];
                for (int i = random.Next(3, 8); i > 0; i--)
                {
                    Vector2 p = center + new Vector2(Next(-1.3f, 1.3f), Next(-1.3f, 1.3f));
                    Color mask = Masks(p);
                    if (Edge(p) > -0.4f || mask.r > 0.25f || mask.g > 0.1f) continue;
                    kit.Transform = Matrix4x4.TRS(new Vector3(p.x, Next(0.12f, 0.26f), p.y), Quaternion.Euler(Next(-22f, 4f), Next(0f, 360f), 0f), Vector3.one * Next(0.8f, 1.3f));
                    for (int petal = 0; petal < 5; petal++)
                    {
                        float a = petal * 72f * Mathf.Deg2Rad, w = 0.5f;
                        kit.Quad(Vector3.zero, Flat(a - w, 0.10f), Flat(a, 0.16f), Flat(a + w, 0.10f), color);
                    }
                    kit.Transform *= Matrix4x4.Translate(new Vector3(0f, 0.012f, 0f));
                    kit.Quad(Flat(0f, 0.045f), Flat(4.71f, 0.045f), Flat(3.14f, 0.045f), Flat(1.57f, 0.045f), new Color(1f, 0.84f, 0.36f));
                }
            }
            var go = Spawn(world, "Flowers", Save(kit.Build("flowers"), "flowers"), VertexMaterial("Flowers", Color.white, 0f), true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            static Vector3 Flat(float angle, float r) => new Vector3(Mathf.Cos(-angle) * r, 0f, Mathf.Sin(-angle) * r);
        }

        // ---- Helpers -----------------------------------------------------------------------

        static Vector3 At(Vec2 p) => new Vector3(p.X, 0f, p.Y);

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static GameObject Spawn(Transform parent, string name, Mesh mesh, Material material, bool isStatic)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.isStatic = isStatic;
            return go;
        }

        static Mesh Save(Mesh mesh, string name)
        {
            string path = Generated + name + ".asset";
            Saved.Add(path);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            mesh.name = name;
            MeshKit.Refill(existing, mesh);
            return existing;
        }

        static readonly HashSet<string> Saved = new();

        /// <summary>Removes ground and foliage pieces left from an earlier build that this one no longer makes.</summary>
        static void RemoveLeftovers()
        {
            foreach (string file in Directory.GetFiles(Generated, "*.asset"))
            {
                string name = Path.GetFileName(file);
                if ((name.StartsWith("ground_") || name.StartsWith("nature_")) && !Saved.Contains(Generated + name)) AssetDatabase.DeleteAsset(Generated + name);
            }
        }

        static Material VertexMaterial(string name, Color tint, float rim, Color emission = default) => Material(name, "Emberveil/Stylized", m =>
        {
            m.SetColor("_BaseColor", tint); m.SetFloat("_Rim", rim); m.SetColor("_Emission", emission);
            m.SetFloat("_VertexTint", 1f); m.EnableKeyword("_VERTEX_TINT");
        });

        static Material Material(string name, string shader, System.Action<Material> setup)
        {
            string path = $"{Art}Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(material, path); }
            setup(material);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
