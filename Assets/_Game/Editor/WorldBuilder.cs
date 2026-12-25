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
    public static partial class WorldBuilder
    {
        const string Art = "Assets/_Game/Art/", Generated = Art + "Generated/", Prefabs = "Assets/_Game/Resources/World/";
        public const string ScenePath = "Assets/_Game/Scenes/Arena.unity";
        const float Rim = 0.8f, MawRim = 0.45f, Chunk = 32f;

        [MenuItem("Emberveil/Build Arena Scene")]
        public static void Build()
        {
            Directory.CreateDirectory(Generated);
            Saved.Clear();
            Directory.CreateDirectory(Prefabs);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var world = new GameObject("World").transform;
            BakeControl();
            BuildStructures();
            BuildScenery(world);
            BuildFloors(world);
            BakeShade();
            BuildGround(world);
            BuildWater(world);
            BuildClouds(world);
            BuildHorizon(world);
            BuildBridges(world);
            BuildGates(world);
            BuildBaseGates(world);
            BuildSpots(world);
            BuildDashSpots(world);
            BuildDressing(world);
            BuildBirds(world);
            BuildMaw(world);
            BuildMist(world);
            BuildMotes(world);
            BuildIslets(world);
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
            MapLayout.DistanceToEdge(new Vec2(p.x, p.y)) - (AtMaw(p) ? MawRim : Rim) - 0.55f * (Mathf.PerlinNoise(p.x * 0.28f + 90f, p.y * 0.28f + 40f) - 0.35f);

        /// <summary>True on the boss island, over its chasm and on the banks around it.</summary>
        static bool AtMaw(Vector2 p) => Vector2.Distance(p, new Vector2(MapLayout.BossPosition.X, MapLayout.BossPosition.Y)) < 14f;

        /// <summary>A point on the ground of the map, or this far above it.</summary>
        static Vector3 Ground(Vector2 p, float above = 0f) => new Vector3(p.x, GroundHeight.At(p.x, p.y) + above, p.y);

        static bool IsFloor(Vector2 p) => MapLayout.IsGround(new Vec2(p.x, p.y), 0) || MapLayout.IsGround(new Vec2(p.x, p.y), 1);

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
                m.SetFloat("_BaseX", MapLayout.BasePosition(1).X);
                m.SetVector("_Lairs", new Vector4(MapLayout.BossPosition.Y, MapLayout.ShrinePosition.Y, 6.7f, 4.9f));
                m.SetTexture("_Control", AssetDatabase.LoadAssetAtPath<Texture2D>(ControlPath));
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
                vertices.Add(Ground(p));
                normals.Add(new Vector3(GroundHeight.At(p.x - 0.5f, p.y) - GroundHeight.At(p.x + 0.5f, p.y), 1f, GroundHeight.At(p.x, p.y - 0.5f) - GroundHeight.At(p.x, p.y + 0.5f)).normalized);
                colors.Add(Color.clear);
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
            Vector2 outward = Outward((a + b) * 0.5f);
            // Keep the strip facing outward whichever way the outline was cut.
            if (Vector2.Dot(new Vector2(b.y - a.y, a.x - b.x), outward) < 0f) (a, b) = (b, a);
            int first = vertices.Count;
            for (int ring = 0; ring < CliffDepth.Length; ring++)
                foreach (Vector2 p in new[] { a, b })
                {
                    float depth = CliffDepth[ring];
                    Vector2 side = Outward(p), along = new Vector2(-side.y, side.x) * 0.25f;
                    Vector3 across = Hang(p + along, depth) - Hang(p - along, depth), down = Hang(p, depth + 0.2f) - Hang(p, Mathf.Max(0f, depth - 0.2f));
                    Vector3 normal = Vector3.Cross(across, down).normalized;
                    if (Vector3.Dot(normal, new Vector3(side.x, 0f, side.y)) < 0f) normal = -normal;
                    vertices.Add(Hang(p, depth)); normals.Add(normal); colors.Add(new Color(0f, 0f, 0f, depth / 11f));
                }
            Vector3 face = Vector3.Cross(vertices[first + 1] - vertices[first], vertices[first + 2] - vertices[first]);
            bool flip = Vector3.Dot(face, new Vector3(outward.x, 0f, outward.y)) < 0f;
            for (int ring = 0; ring + 1 < CliffDepth.Length; ring++)
            {
                int i = first + ring * 2;
                triangles.AddRange(flip ? new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 } : new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 });
            }
        }

        static readonly float[] CliffDepth = { 0f, 0.14f, 0.55f, 1.1f, 1.8f, 2.8f, 4.2f, 6.4f, 11f };

        /// <summary>A point on the face of the cliff. Rough columns stand side by side and break off at different depths.</summary>
        static Vector3 Hang(Vector2 p, float depth)
        {
            float grow = Mathf.SmoothStep(0f, 1f, depth / 1.2f);
            float column = Mathf.PerlinNoise(p.x * 0.62f + 40f, p.y * 0.62f + 7f), broken = Mathf.PerlinNoise(p.x * 0.45f + 3f, p.y * 0.45f + 80f + Mathf.Floor(depth * 0.55f) * 3.7f), fine = Mathf.PerlinNoise(p.x * 1.7f + depth * 0.9f, p.y * 1.7f + 11f);
            float inset = -0.16f * Mathf.InverseLerp(0f, 0.14f, depth) + grow * ((Mathf.SmoothStep(0.3f, 0.7f, column) - 0.45f) * 0.9f + (broken - 0.5f) * (0.5f + depth * 0.16f) + (fine - 0.5f) * 0.35f) + depth * depth * 0.034f + depth * 0.05f;
            Vector2 q = p - Outward(p) * inset;
            return new Vector3(q.x, GroundHeight.At(p.x, p.y) - depth, q.y);
        }

        // ---- Sky, bridges, light -----------------------------------------------------------

        static void BuildClouds(Transform world)
        {
            var plane = new MeshKit();
            plane.Quad(new Vector3(-220, 0, -160), new Vector3(-220, 0, 200), new Vector3(220, 0, 200), new Vector3(220, 0, -160), Color.white);
            var clouds = Spawn(world, "Cloud Sea", Save(plane.Build("clouds"), "clouds"), Material("Clouds", "Emberveil/CloudSea", _ => { }), false);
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
                    points.Add(new Vector3(Mathf.Cos(a) * 150f, band.Y, Mathf.Sin(a) * 140f));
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

        /// <summary>Bridges that follow the tide: rows of rune stones that float in place and drop away when their time is over.</summary>
        static void BuildBridges(Transform world)
        {
            var root = Child(world, "Bridges");
            Material stone = RockMaterial(), rune = VertexMaterial("BridgeRune", Color.white, 0.3f, Palette.Frost * 0.85f);
            var rows = new[] { RuneRow(0), RuneRow(1), RuneRow(2), RuneRow(3) };
            foreach (var bridge in MapLayout.Bridges)
            {
                if (bridge.Phase < 0) continue;
                Vector3 a = At(bridge.Span.A), b = At(bridge.Span.B);
                // Trim to the parts that hang over the gap, plus a little overlap at each end.
                Vector3 direction = (b - a).normalized;
                while (Edge(new Vector2(a.x, a.z)) < -0.3f && Vector3.Distance(a, b) > 1f) a += direction * 0.2f;
                while (Edge(new Vector2(b.x, b.z)) < -0.3f && Vector3.Distance(a, b) > 1f) b -= direction * 0.2f;

                var go = Child(root, "Shifting Bridge " + bridge.Phase);
                go.position = a;
                go.rotation = Quaternion.LookRotation(direction);
                int count = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / 1.27f));
                var planks = new Transform[count];
                for (int i = 0; i < count; i++)
                {
                    var row = rows[i % rows.Length];
                    planks[i] = Spawn(go, "Stones", row.Stone, stone, false).transform;
                    Spawn(planks[i], "Glow", row.Glow, rune, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    // Each row lies at the height the rules give it, so a bridge can climb.
                    Vector3 at = Vector3.Lerp(a, b, (i + 0.5f) / count);
                    planks[i].position = Ground(new Vector2(at.x, at.z), 0.04f);
                }
                var view = go.gameObject.AddComponent<BridgeView>();
                view.phase = bridge.Phase;
                view.SetPlanks(planks);
            }
        }

        // ---- Walls, ledges and gates -------------------------------------------------------

        static readonly Color RuneStone = new Color(0.60f, 0.70f, 1.0f), BronzeTint = new Color(0.40f, 0.215f, 0.085f), Seam = new Color(0.30f, 0.86f, 1f);

        /// <summary>Slabs of the same glowing sky-stone as the shifting bridges, so everything the tide moves looks alike.</summary>
        static void BuildGates(Transform world)
        {
            var root = Child(world, "Gates");
            Material stone = RockMaterial(), rune = VertexMaterial("BridgeRune", Color.white, 0.3f, Palette.Frost * 0.85f);
            const float opening = MapLayout.BridgeHalfWidth + 0.15f, height = MapLayout.WallHeight - 0.1f;
            const int count = 4;
            float width = opening * 2f / count;
            PropMesh slab = new PropMesh(), posts = new PropMesh();
            MeshKit glow = new MeshKit(), lights = new MeshKit();
            _random = new System.Random(8);
            slab.Block(Matrix4x4.Translate(new Vector3(0f, height * 0.5f - 0.15f, 0f)), new Vector3(0.86f, height + 0.3f, width - 0.05f), 0.10f, 4, RuneStone, 0f, PropMesh.Slab);
            slab.Block(Matrix4x4.Translate(new Vector3(0f, height + 0.04f, 0f)), new Vector3(1.0f, 0.2f, width - 0.12f), 0.06f, 2, RuneStone * 1.1f, 0.1f, PropMesh.Slab);
            foreach (float side in new[] { -1f, 1f })
            {
                glow.Box(new Vector3(side * 0.44f, height * 0.5f, 0f), new Vector3(0.03f, height * 0.42f, 0.07f), Seam);
                foreach (float turn in new[] { 45f, -45f })
                {
                    glow.Transform = Matrix4x4.TRS(new Vector3(side * 0.44f, height * 0.5f, 0f), Quaternion.Euler(turn, 0f, 0f), Vector3.one);
                    glow.Box(new Vector3(0f, 0.13f, 0.13f), new Vector3(0.03f, 0.3f, 0.05f), Seam); glow.Box(new Vector3(0f, -0.13f, -0.13f), new Vector3(0.03f, 0.3f, 0.05f), Seam);
                }
                glow.Transform = Matrix4x4.identity;
                float z = side * (opening + 0.35f);
                posts.Column(new Vector3(0f, 0.42f, z), 0.86f, 1.7f, 0.9f, 6, 0f, PaleStone * 0.9f, PropMesh.Masonry, 0.4f);
                posts.Column(new Vector3(0f, MapLayout.WallHeight + 0.05f, z), 0.64f, 1.5f, 1.4f, 6, 0f, RuneStone, PropMesh.Slab, 0f);
                posts.Column(new Vector3(0f, MapLayout.WallHeight + 0.24f, z), 0.72f, 1.6f, 0.2f, 6, 0f, PaleStone * 1.05f, PropMesh.Slab, 0.2f);
                for (int k = 0; k < 3; k++)
                {
                    float a = (k * 120f + 30f) * Mathf.Deg2Rad;
                    posts.Block(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.44f, MapLayout.WallHeight + 0.42f, z + Mathf.Sin(a) * 0.44f), Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-16f, 0f, 0f), Vector3.one), new Vector3(0.17f, 0.62f, 0.14f), 0.04f, k, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
                }
                lights.Transform = Matrix4x4.Translate(new Vector3(0f, 0f, z));
                lights.Crystal(5, 0.26f, MapLayout.WallHeight + 0.2f, MapLayout.WallHeight + 0.55f, MapLayout.WallHeight + 1.15f, Seam);
            }
            Mesh slabMesh = Save(slab.Build("gate_slab"), "gate_slab"), glowMesh = Save(glow.Build("gate_glow"), "gate_glow");
            Mesh postMesh = Save(posts.Build("gate_posts"), "gate_posts"), lightMesh = Save(lights.Build("gate_lights"), "gate_lights");
            foreach (var gate in MapLayout.Gates)
            {
                Vector3 a = At(gate.Span.A), b = At(gate.Span.B), middle = (a + b) * 0.5f;
                var go = Child(root, "Gate " + gate.Phase);
                go.position = Ground(new Vector2(middle.x, middle.z));
                go.rotation = Quaternion.LookRotation(b - a);
                Spawn(go, "Posts", postMesh, stone, true);
                Spawn(go, "Lights", lightMesh, rune, true);
                var slabs = new Transform[count];
                for (int i = 0; i < count; i++)
                {
                    slabs[i] = Spawn(go, "Slab", slabMesh, stone, false).transform;
                    Spawn(slabs[i], "Glow", glowMesh, rune, false);
                    slabs[i].localPosition = new Vector3(0f, 0f, -opening + (i + 0.5f) * width);
                }
                var view = go.gameObject.AddComponent<BridgeView>();
                view.phase = gate.Phase;
                view.gate = true;
                view.SetPlanks(slabs);
            }
        }

        static void BuildLight(Transform world)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(world);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(SunTurn);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Palette.Shade;
            RenderSettings.skybox = null;
            var look = new GameObject("Look").AddComponent<WorldLook>();
            look.transform.SetParent(world);
            look.Use(sun, AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/clouds.png"), AssetDatabase.LoadAssetAtPath<Texture2DArray>(Art + "Textures/terrain_color.png"), AssetDatabase.LoadAssetAtPath<Texture2DArray>(Art + "Textures/terrain_normal.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>(ShadePath), AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/water.png"));

            string path = Generated + "ArenaVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f); bloom.intensity.Override(0.75f); bloom.scatter.Override(0.6f); bloom.tint.Override(new Color(1f, 0.93f, 0.86f));
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(0.16f); grade.contrast.Override(14f); grade.saturation.Override(6f);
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

        /// <summary>Small unreachable islands drifting around the arena, for depth.</summary>
        static void BuildIslets(Transform world)
        {
            _random = new System.Random(5);
            PropMesh rock = new PropMesh(), leaves = new PropMesh();
            var stones = _stone; var bushes = _leaves;
            _stone = new Squares(1000f, rock); _leaves = new Squares(1000f, leaves);
            var spots = new List<Vector2>();
            for (int attempt = 0; attempt < 900 && spots.Count < 28; attempt++)
            {
                var p = new Vector2(Next(-MapLayout.HalfWidth - 12f, MapLayout.HalfWidth + 12f), Next(-MapLayout.HalfHeight + 2f, MapLayout.HalfHeight + 10f));
                float radius = Next(1.0f, 3.2f), y = Next(-6f, -2f);
                if (Edge(p) < radius + 1.8f || spots.Any(s => Vector2.Distance(s, p) < 8f)) continue;
                if (MapLayout.Bridges.Any(b => Vec2.DistanceToSegment(new Vec2(p.x, p.y), b.Span.A, b.Span.B) < radius + 3.5f)) continue;
                spots.Add(p);
                rock.Boulder(new Vector3(p.x, y - radius * 0.35f, p.y), new Vector3(radius, radius * 0.5f, radius), _random, PropMesh.Cliff, 1f, Color.white, 16);
                rock.Boulder(new Vector3(p.x + 0.1f, y - radius * 0.9f, p.y), new Vector3(radius * 0.7f, radius * 1.1f, radius * 0.66f), _random, PropMesh.Cliff, 0f, Color.white * 0.8f, 13);
                leaves.Leaves(new Vector3(p.x - radius * 0.3f, y + 0.35f, p.y), radius * 0.45f, new Vector3(p.x, y, p.y), 14, _random, LeafDark[0], LeafLight[spots.Count % 3], 0.1f);
            }
            (_stone, _leaves) = (stones, bushes);
            var root = Child(world, "Islets");
            Spawn(root, "Rock", Save(rock.Build("islets"), "islets"), RockMaterial(), false);
            Spawn(root, "Leaves", Save(leaves.Build("islet_leaves"), "islet_leaves"), LeafMaterial("Leaves", 0f), false);
        }

        // ---- Structures --------------------------------------------------------------------

        static readonly Color Light = new Color(0.80f, 0.75f, 0.86f), Mid = new Color(0.52f, 0.48f, 0.63f), Dark = new Color(0.34f, 0.29f, 0.44f), Trim = new Color(0.88f, 0.64f, 0.30f);

        static Matrix4x4 Around(float degrees) => Matrix4x4.Rotate(Quaternion.Euler(0f, degrees, 0f));

        /// <summary>A hanging banner: a cloth strip that ends in a point, facing outward along +X.</summary>
        static void Banner(MeshKit cloth, Matrix4x4 place, float width, float top, float bottom, float lean)
        {
            cloth.Transform = place;
            cloth.Hang = p => Mathf.InverseLerp(top, bottom - width * 0.4f, p.y);
            // Hanging folds: strips that bend in and out, each lit a little differently, with a dark hem and a torn end.
            const int strips = 6, rows = 4;
            float half = width / 2f;
            Vector3 P(int i, int k)
            {
                float u = i / (float)strips, end = bottom - width * (0.42f - Mathf.Abs(u - 0.5f) * 0.75f) - (i % 2 == 0 ? 0f : width * 0.10f), y = Mathf.Lerp(top, end, k / (float)rows);
                return new Vector3(lean * (top - y) / Mathf.Max(0.01f, top - bottom) + (i % 2 == 0 ? 0.045f : -0.02f) * (0.4f + k * 0.25f), y, Mathf.Lerp(-half, half, u));
            }
            for (int i = 0; i < strips; i++)
                for (int k = 0; k < rows; k++)
                {
                    float tone = (i % 2 == 0 ? 0.92f : 0.60f) * Mathf.Lerp(1f, 0.72f, k / (float)rows);
                    if (i == 0 || i == strips - 1) tone *= 0.55f;
                    var shade = new Color(tone, tone, tone);
                    cloth.Quad(P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1), shade); cloth.Quad(P(i + 1, k), P(i, k), P(i, k + 1), P(i + 1, k + 1), shade);
                }
            cloth.Hang = null;
        }

        static void BuildStructures()
        {
            _random = new System.Random(3);
            var gem = new MeshKit();
            Jewel(gem, 0.50f, 1.0f);
            Orbiters(gem, 3, 1.02f, 0.15f, 0.05f);
            var (body, cloth) = Keep(1f, 4, 5);
            SaveStructure("tower", body, cloth, gem, 4.35f);

            gem = new MeshKit();
            Jewel(gem, 0.64f, 1.32f);
            Orbiters(gem, 4, 1.4f, 0.19f, 0f);
            (body, cloth) = Keep(1.27f, 6, 5);
            SaveStructure("guardian", body, cloth, gem, 5.45f);

            gem = new MeshKit();
            Jewel(gem, 0.95f, 2.1f);
            Orbiters(gem, 6, 1.75f, 0.17f, -0.15f);
            gem.Transform = Matrix4x4.Rotate(Quaternion.Euler(14f, 0f, 8f));
            gem.Hoop(20, 2.0f, 2.13f, -0.06f, 0.06f, new Color(0.9f, 0.9f, 0.9f), 0f, 300f);
            gem.Transform = Matrix4x4.Rotate(Quaternion.Euler(-20f, 0f, 24f));
            gem.Hoop(20, 1.55f, 1.64f, -0.05f, 0.05f, new Color(0.8f, 0.8f, 0.8f), 60f, 330f);
            (body, cloth) = Heart();
            SaveStructure("core", body, cloth, gem, 3.5f);

            // The stand heroes pose on in the hero select.
            var stand = new PropMesh();
            Course(stand, 2.02f, -0.06f, 0.24f, 0.6f, 16, 0f, PaleStone * 0.85f, 0.30f);
            Course(stand, 1.68f, 0.16f, 0.19f, 0.5f, 14, 9f, PaleStone, 0f);
            for (int i = 0; i < 20; i++) Bronze(stand, i * 18f, 1.42f, 0.35f, new Vector3(0.45f, 0.08f, 0.12f));
            stand.Column(new Vector3(0f, 0.36f, 0f), 1.42f, 2.4f, 0.3f, 20, 0f, PaleStone * 0.92f, PropMesh.Slab, 0f);
            var shine = new MeshKit();
            shine.Hoop(24, 1.68f, 1.78f, 0.15f, 0.20f, Color.white);
            var root = new GameObject("pedestal");
            Spawn(root.transform, "Body", Save(stand.Build("pedestal"), "pedestal"), RockMaterial(), false);
            Spawn(root.transform, "Shine", Save(shine.Build("pedestal_shine"), "pedestal_shine"), VertexMaterial("Lamp", Color.white, 0f, Palette.Ember * 1.5f), false);
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "pedestal.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>A cut crystal: a short shaft between two points.</summary>
        static void Jewel(MeshKit gem, float radius, float height)
        {
            gem.Prism(6, 0f, radius, -height * 0.85f, -height * 0.16f, Color.white, 0f, false);
            gem.Prism(6, radius, radius * 0.92f, -height * 0.16f, height * 0.28f, Color.white, 0f, false);
            gem.Prism(6, radius * 0.92f, 0f, height * 0.28f, height, Color.white, 0f, false);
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

        /// <summary>
        /// Finds the single stones of a building and tells each corner the middle of its stone and a number of its own, so the shader can let
        /// them fall apart. Whatever stands in the middle and is taller than a stone is filling: it only sinks away.
        /// </summary>
        static Mesh Loose(Mesh mesh)
        {
            Vector3[] points = mesh.vertices; int[] triangles = mesh.triangles;
            var owner = Enumerable.Range(0, points.Length).ToArray();
            int Find(int i) { while (owner[i] != i) i = owner[i] = owner[owner[i]]; return i; }
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < points.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[i] * 2000f);
                if (same.TryGetValue(key, out int first)) owner[Find(i)] = Find(first); else same[key] = i;
            }
            for (int i = 0; i < triangles.Length; i += 3) { owner[Find(triangles[i + 1])] = Find(triangles[i]); owner[Find(triangles[i + 2])] = Find(triangles[i]); }
            var bounds = new Dictionary<int, Bounds>();
            for (int i = 0; i < points.Length; i++) { int stone = Find(i); if (bounds.TryGetValue(stone, out var b)) { b.Encapsulate(points[i]); bounds[stone] = b; } else bounds[stone] = new Bounds(points[i], Vector3.zero); }
            var random = new System.Random(points.Length);
            var number = bounds.ToDictionary(b => b.Key, b => b.Value.size.x > 1.5f && b.Value.size.z > 1.5f ? -1f : (float)random.NextDouble());
            var pieces = new List<Vector4>();
            for (int i = 0; i < points.Length; i++) { int stone = Find(i); Vector3 c = bounds[stone].center; pieces.Add(new Vector4(c.x, c.y, c.z, number[stone])); }
            mesh.SetUVs(1, pieces);
            Debug.Log($"{mesh.name}: {bounds.Count} stones, {number.Count(n => n.Value < 0f)} of them filling");
            return mesh;
        }

        static void SaveStructure(string name, PropMesh body, MeshKit cloth, MeshKit gem, float crystalHeight)
        {
            var root = new GameObject(name);
            Spawn(root.transform, "Body", Save(Loose(body.Build(name)), name), Material("Tower", "Emberveil/Rock", m => { m.SetFloat("_Bump", 1f); m.SetFloat("_Breaks", 1f); m.EnableKeyword("_BREAKS"); }), false);
            // Units tint anything using a material whose name starts with "Team" in their own colour.
            Spawn(root.transform, "Banners", Save(cloth.Build(name + "_cloth"), name + "_cloth"), ClothMaterial("TeamCloth", Color.white), false);
            var crystal = Spawn(root.transform, "Crystal", Save(gem.Build(name + "_crystal"), name + "_crystal"), Material("Crystal", "Emberveil/Crystal", _ => { }), false);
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
                var p = new Vector2(((float)random.NextDouble() * 2f - 1f) * MapLayout.HalfWidth, ((float)random.NextDouble() * 2f - 1f) * MapLayout.HalfHeight);
                float edge = Edge(p);
                if (edge > -0.45f || edge < -1.0f || AtMaw(p) || spots.Any(s => Vector2.Distance(s, p) < 10.5f)) continue;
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
            for (int drift = 0; drift < 620; drift++)
            {
                var center = new Vector2(Next(-MapLayout.HalfWidth, MapLayout.HalfWidth), Next(-MapLayout.HalfHeight, MapLayout.HalfHeight));
                Color color = (center.x + Next(-18f, 18f) < 0f ? west : east)[random.Next(3)];
                for (int i = random.Next(3, 8); i > 0; i--)
                {
                    Vector2 p = center + new Vector2(Next(-1.3f, 1.3f), Next(-1.3f, 1.3f));
                    if (Edge(p) > -0.4f || Paved(p) > 0.25f || WallDistance(p) < 0.1f || GroundHeight.At(p.x, p.y) < -0.4f || !IsFloor(p)) continue;
                    kit.Transform = Matrix4x4.TRS(Ground(p, Next(0.12f, 0.26f)), Quaternion.Euler(Next(-22f, 4f), Next(0f, 360f), 0f), Vector3.one * Next(0.5f, 0.85f));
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
                if ((name.StartsWith("ground_") || name.StartsWith("nature_") || name.StartsWith("walls_") || name.StartsWith("scene_")) && !Saved.Contains(Generated + name)) AssetDatabase.DeleteAsset(Generated + name);
            }
        }

        /// <summary>Cloth that moves in the wind of the map.</summary>
        static Material ClothMaterial(string name, Color tint) => Material(name, "Emberveil/Stylized", m =>
        {
            m.SetColor("_BaseColor", tint); m.SetFloat("_Rim", 0.2f); m.SetFloat("_Wind", 1f); m.SetFloat("_VertexTint", 1f); m.EnableKeyword("_VERTEX_TINT");
        });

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
            // Start from the shader's own defaults. A saved material would keep old values and pull unused pictures into the app.
            var fresh = new Material(Shader.Find(shader)) { name = name };
            EditorUtility.CopySerialized(fresh, material);
            Object.DestroyImmediate(fresh);
            setup(material);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
