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

        static void BuildClips()
        {
            var library = AssetDatabase.LoadAssetAtPath<ClipLibrary>(Out + "Clips.asset");
            if (library == null) { library = ScriptableObject.CreateInstance<ClipLibrary>(); AssetDatabase.CreateAsset(library, Out + "Clips.asset"); }
            // Only clips that a unit actually uses, so the build does not carry the whole pack.
            string source = File.ReadAllText("Assets/_Game/View/UnitLook.cs") + File.ReadAllText("Assets/_Game/View/UnitView.cs") + File.ReadAllText("Assets/_Game/View/MatchRunner.cs");
            var used = new Dictionary<string, AnimationClip>();
            foreach (string file in Directory.GetFiles(Art + "Models/Animations", "*.fbx"))
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>())
                    if (!clip.name.StartsWith("__") && source.Contains("\"" + clip.name + "\"")) used[clip.name] = clip;
            library.clips = used.Values.ToArray();
            EditorUtility.SetDirty(library);
        }

        static void BuildMaterials()
        {
            string[] glow = { "Dot", "Star", "Ring", "Streak", "Smoke" };
            for (int i = 0; i < 4; i++) Glow("Glow" + glow[i], i, glow[i], 1f, i == 1 ? 1.6f : 1.35f);
            Glow("Puff", 4, "Smoke", 10f, 1f);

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
        }

        static void Glow(string name, int index, string shape, float blend, float strength)
        {
            var m = Material(name, "Emberveil/Glow");
            foreach (string s in new[] { "DOT", "STAR", "RING", "STREAK", "SMOKE" }) m.DisableKeyword("_SHAPE_" + s);
            m.EnableKeyword("_SHAPE_" + shape.ToUpperInvariant());
            m.SetFloat("_Shape", index);
            m.SetFloat("_Dst", blend);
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

        static void SaveMesh(Mesh mesh)
        {
            string path = Out + "Meshes/" + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return; }
            string name = mesh.name;
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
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
            var backgrounds = new Dictionary<string, Color>
            {
                ["orrin"] = new Color(0.72f, 0.50f, 0.20f), ["brakka"] = new Color(0.68f, 0.26f, 0.20f), ["sable"] = new Color(0.38f, 0.26f, 0.62f),
                ["ilyra"] = new Color(0.78f, 0.42f, 0.30f), ["tamsin"] = new Color(0.20f, 0.50f, 0.42f),
            };
            foreach (var pair in backgrounds)
            {
                Vector3 at = new Vector3(0f, 300f, 0f);
                var hero = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Out}Characters/{pair.Key}.prefab"), at, Quaternion.Euler(0f, 205f, 0f));
                string idle = pair.Key == "sable" ? "Skeletons_Idle" : UnitLook.Hero(Emberveil.Sim.Catalog.HeroIndex(pair.Key)).Idle;
                AssetDatabase.LoadAssetAtPath<ClipLibrary>(Out + "Clips.asset").clips.First(c => c.name == idle).SampleAnimation(hero, pair.Key == "sable" ? 0.75f : 0.2f);
                camera.backgroundColor = pair.Value;
                // Frame the face wherever the pose puts it.
                Vector3 face = hero.GetComponentsInChildren<Transform>().First(t => t.name == "head").position + new Vector3(0f, 0.32f, 0f);
                camera.transform.position = face + new Vector3(0f, 0.35f, -5.4f);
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
