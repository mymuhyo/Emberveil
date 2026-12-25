using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Emberveil.EditorTools
{
    /// <summary>Creates the runtime assets that code looks up by name: clips, effect materials, small meshes, fonts and portraits.</summary>
    public static class AssetKit
    {
        const string Art = "Assets/_Game/Art/", Out = "Assets/_Game/Resources/";

        [MenuItem("Emberveil/Build Runtime Assets")]
        public static void BuildAll()
        {
            foreach (string folder in new[] { "Materials", "Meshes", "Fonts", "Portraits" }) Directory.CreateDirectory(Out + folder);
            AssetDatabase.Refresh();
            BuildClips();
            BuildMaterials();
            BuildMeshes();
            BuildFonts();
            AssetDatabase.SaveAssets();
        }

        public static void BuildClips()
        {
            var library = AssetDatabase.LoadAssetAtPath<ClipLibrary>(Out + "Clips.asset");
            if (library == null) { library = ScriptableObject.CreateInstance<ClipLibrary>(); AssetDatabase.CreateAsset(library, Out + "Clips.asset"); }
            // Only clips that a unit actually uses, so the build does not carry the whole pack.
            string source = File.ReadAllText("Assets/_Game/View/UnitLook.cs") + File.ReadAllText("Assets/_Game/View/UnitView.cs") + File.ReadAllText("Assets/_Game/View/MatchRunner.cs");
            var used = new Dictionary<string, AnimationClip>();
            foreach (var clip in AllClips()) if (source.Contains("\"" + clip.name + "\"")) used[clip.name] = clip;
            foreach (string file in Directory.GetFiles(HeroImporter.Source, "*_clips.asset"))
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>()) used[clip.name] = clip;
            library.clips = used.Values.ToArray();
            EditorUtility.SetDirty(library);
        }

        /// <summary>Every clip in the animation packs.</summary>
        public static IEnumerable<AnimationClip> AllClips() => Directory.GetFiles(Art + "Models/Animations", "*.fbx")
            .SelectMany(file => AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>()).Where(clip => !clip.name.StartsWith("__"));

        static void BuildMaterials()
        {
            Glow("GlowDot", 0, 0.35f, 1.35f);
            Glow("GlowStar", 1, 0.25f, 1.6f);
            Glow("GlowRing", 2, 0.75f, 1.1f);
            Glow("GlowStreak", 3, 0.55f, 1.35f);
            Glow("Puff", 4, 1f, 1f);
            Glow("GlowSlash", 5, 0.7f, 1.5f);
            Glow("Scorch", 6, 1f, 1f);
            Glow("ContactShadow", 7, 1f, 1f);
            var contact = Material("ContactShadow", "Emberveil/Glow");
            contact.SetColor("_Color", new Color(0.10f, 0.06f, 0.22f, 0.55f));
            // Lantern pools are pure light: nothing behind them should darken.
            Glow("GlowPool", 0, 0f, 1.35f);

            string[] shapes = { "Circle", "Line", "Cone" };
            for (int i = 0; i < 3; i++)
            {
                var m = Material("Indicator" + shapes[i], "Emberveil/Indicator");
                foreach (string s in shapes) m.DisableKeyword("_SHAPE_" + s.ToUpperInvariant());
                m.EnableKeyword("_SHAPE_" + shapes[i].ToUpperInvariant());
                m.SetFloat("_Shape", i);
            }
            Material("Bars", "Emberveil/Bars");
            Material("Bubble", "Emberveil/Bubble").SetColor("_Color", Palette.Bell);
            var shot = Material("Shot", "Emberveil/Stylized");
            shot.SetFloat("_Rim", 0.2f);
            var shard = Material("Shard", "Emberveil/Stylized");
            shard.SetFloat("_VertexTint", 1f);
            shard.EnableKeyword("_VERTEX_TINT");
            shard.SetFloat("_Rim", 0.5f);
            var ice = Material("Ice", "Emberveil/Stylized");
            ice.SetFloat("_VertexTint", 1f);
            ice.EnableKeyword("_VERTEX_TINT");
            ice.SetFloat("_Rim", 1.4f);
            ice.SetColor("_Emission", new Color(0.05f, 0.20f, 0.34f));
            BuildHeroMarks();
        }

        static void BuildHeroMarks()
        {
            var outline = Material("HeroOutline", "Emberveil/HeroMark");
            outline.SetFloat("_Width", 2.8f);
            // The body marks its pixels first, so only the outer edge remains and no lines cross the hero.
            outline.SetFloat("_StencilTest", (float)UnityEngine.Rendering.CompareFunction.NotEqual);
            outline.renderQueue = 2015;
            // Only where something else covers the hero, and only once per pixel.
            var hidden = Material("HeroHidden", "Emberveil/HeroMark");
            hidden.SetFloat("_DepthTest", (float)UnityEngine.Rendering.CompareFunction.Greater);
            hidden.SetFloat("_StencilTest", (float)UnityEngine.Rendering.CompareFunction.NotEqual);
            hidden.SetFloat("_CullSide", (float)UnityEngine.Rendering.CullMode.Back);
            hidden.SetFloat("_From", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            hidden.SetFloat("_To", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            hidden.SetFloat("_Depth", 0f);
            hidden.renderQueue = 2020;
        }

        static readonly string[] GlowShapes = { "DOT", "STAR", "RING", "STREAK", "SMOKE", "SLASH", "SCORCH", "SHADOW" };

        static void Glow(string name, int index, float cover, float strength)
        {
            var m = Material(name, "Emberveil/Glow");
            foreach (string s in GlowShapes) m.DisableKeyword("_SHAPE_" + s);
            m.EnableKeyword("_SHAPE_" + GlowShapes[index]);
            m.SetFloat("_Shape", index);
            m.SetFloat("_Cover", cover);
            m.SetColor("_Color", new Color(strength, strength, strength, 1f));
        }

        static Material Material(string name, string shader)
        {
            string path = Out + "Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildMeshes()
        {
            var shard = new MeshKit();
            shard.Crystal(4, 0.28f, -0.5f, 0f, 0.6f, Color.white);
            SaveMesh(shard.Build("shard"));

            // Points along +Z.
            var arrow = new MeshKit { Transform = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)) };
            arrow.Crystal(4, 0.16f, 0.25f, 0.45f, 0.95f, Color.white);
            arrow.Prism(4, 0.045f, 0.045f, -0.75f, 0.35f, Color.white);
            arrow.Box(new Vector3(0f, -0.6f, 0f), new Vector3(0.26f, 0.32f, 0.03f), Color.white);
            SaveMesh(arrow.Build("arrow"));

            // An ice spike standing on its base, slightly bent.
            var spike = new MeshKit();
            spike.Prism(5, 0.26f, 0.17f, 0f, 0.62f, new Color(0.78f, 0.86f, 1f));
            spike.Transform = Matrix4x4.TRS(new Vector3(0f, 0.62f, 0f), Quaternion.Euler(0f, 0f, 9f), Vector3.one);
            spike.Prism(5, 0.17f, 0f, 0f, 0.75f, Color.white);
            SaveMesh(spike.Build("spike"));

            // Flat crescents facing +Z with radius 1: u runs along the sweep, v from the inner to the outer edge.
            SaveMesh(Crescent("slash", 150f, 0.42f));
            SaveMesh(Crescent("spin", 330f, 0.45f));

            // A smooth unit-diameter sphere, light enough to use for every projectile and shield.
            var sphere = new Mesh { name = "orb" };
            const int rings = 10, sides = 16;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = Mathf.PI * r / rings, b = Mathf.PI * 2f * s / sides;
                    points.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)) * 0.5f);
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int i = r * (sides + 1) + s, j = i + sides + 1;
                    triangles.AddRange(new[] { i, i + 1, j, i + 1, j + 1, j });
                }
            sphere.SetVertices(points);
            sphere.SetNormals(points.Select(p => p.normalized).ToList());
            sphere.SetTriangles(triangles, 0);
            sphere.RecalculateBounds();
            SaveMesh(sphere);
        }

        static Mesh Crescent(string name, float degrees, float inner)
        {
            int steps = Mathf.CeilToInt(degrees / 10f);
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, a = (0.5f - t) * degrees * Mathf.Deg2Rad;
                for (int k = 0; k < 2; k++) { points.Add(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * (k == 0 ? inner : 1f)); uv.Add(new Vector2(t, k)); }
                if (i < steps) triangles.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetNormals(points.Select(_ => Vector3.up).ToList());
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void SaveMesh(Mesh mesh)
        {
            string path = Out + "Meshes/" + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return; }
            MeshKit.Refill(existing, mesh);
        }

        static void BuildFonts()
        {
            if (!Directory.Exists("Assets/TextMesh Pro")) TMP_PackageResourceImporter.ImportResources(true, false, false);
            BuildFont("NotoSans-Bold", "Body");
            BuildFont("NotoSerifDisplay-Black", "Title");

            // The same font with a dark edge and a soft drop shadow.
            var body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Out + "Fonts/Body.asset");
            string path = Out + "Fonts/BodyOutline.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(body.material); AssetDatabase.CreateAsset(m, path); }
            m.EnableKeyword("OUTLINE_ON");
            m.SetColor("_OutlineColor", Palette.Ink);
            m.SetFloat("_OutlineWidth", 0.22f);
            m.SetFloat("_FaceDilate", 0.2f);
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", Palette.Ink.WithAlpha(0.6f));
            m.SetFloat("_UnderlayOffsetY", -0.5f);
            m.SetFloat("_UnderlaySoftness", 0.35f);
            EditorUtility.SetDirty(m);
        }

        static void BuildFont(string source, string name)
        {
            string path = Out + "Fonts/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(Art + "Fonts/" + source + ".ttf");
            var asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.name = name;
            var characters = new System.Text.StringBuilder();
            for (char c = ' '; c < 127; c++) characters.Append(c);
            characters.Append("·–—’“”…×•");
            asset.TryAddCharacters(characters.ToString(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"{name} is missing: {missing}");
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTexture.name = name + " Atlas";
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
        }

        // ---- Portraits ---------------------------------------------------------------------

        [MenuItem("Emberveil/Render Portraits")]
        public static void RenderPortraits()
        {
            const int size = 256;
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var camera = new GameObject("Portrait Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 20f;
            camera.targetTexture = target;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            // Colour behind the hero, how far above the neck the middle is, how far away the camera stands, and the turn of the body.
            var shots = new Dictionary<string, (Color back, float rise, float distance, float turn)>
            {
                ["orrin"] = (new Color(0.72f, 0.50f, 0.20f), 0.16f, 3.3f, 205f), ["brakka"] = (new Color(0.60f, 0.24f, 0.18f), 0.10f, 3.7f, 195f), ["sable"] = (new Color(0.38f, 0.26f, 0.62f), 0.14f, 3.3f, 205f),
                ["ilyra"] = (new Color(0.24f, 0.34f, 0.52f), 0.20f, 3.9f, 205f), ["tamsin"] = (new Color(0.20f, 0.50f, 0.42f), 0.15f, 3.3f, 180f),
            };
            foreach (var pair in shots)
            {
                var shot = pair.Value;
                var hero = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Out}Characters/{pair.Key}.prefab"), new Vector3(0f, 300f, 0f), Quaternion.Euler(0f, shot.turn, 0f));
                var look = UnitLook.Hero(Emberveil.Sim.Catalog.HeroIndex(pair.Key));
                UnitLook.ShowFullDetail(hero, look.Prefab);
                AssetDatabase.LoadAssetAtPath<ClipLibrary>(Out + "Clips.asset").clips.First(c => c.name == look.Body + "/" + look.Idle).SampleAnimation(hero, 0.2f);
                // Weapons held in front would cover the face.
                foreach (var weapon in hero.GetComponentsInChildren<MeshRenderer>()) weapon.enabled = false;
                camera.backgroundColor = shot.back;
                // Frame the face wherever the pose puts it.
                Vector3 face = hero.GetComponentsInChildren<Transform>().First(t => t.name == "head").position + new Vector3(0f, shot.rise, 0f);
                camera.transform.position = face + new Vector3(0f, 0.1f, -shot.distance);
                camera.transform.LookAt(face);
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                texture.Apply();
                File.WriteAllBytes($"{Out}Portraits/{pair.Key}.png", texture.EncodeToPNG());
                Object.DestroyImmediate(hero);
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(texture);
            AssetDatabase.Refresh();
        }
    }
}
