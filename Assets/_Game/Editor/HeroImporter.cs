using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Reads a generated hero from Art/Heroes: a mesh with joints and weights, written by Tools/hero3d/rig.py, and three textures.</summary>
    public static class HeroImporter
    {
        public const string Source = "Assets/_Game/Art/Heroes/";

        /// <summary>What shines on each model. Tools/hero3d/glow.py marks where.</summary>
        static readonly Dictionary<string, Color> Glows = new Dictionary<string, Color>
        {
            ["boss"] = new Color(0.25f, 2.1f, 2.6f), ["shrine"] = new Color(0.2f, 2.3f, 1.9f), ["brakka"] = new Color(2.6f, 0.7f, 0.15f), ["ilyra"] = new Color(2.8f, 1.5f, 0.35f), ["tamsin"] = new Color(0.2f, 1.8f, 1.5f),
            ["bellmace"] = new Color(3f, 1.1f, 0.25f), ["bellshield"] = new Color(3f, 1.1f, 0.25f), ["dagger"] = new Color(1.5f, 0.45f, 2.8f), ["staff"] = new Color(3.2f, 1.3f, 0.25f), ["bow"] = new Color(0.2f, 2f, 1.6f), ["axe"] = new Color(3f, 1.1f, 0.25f), ["camp"] = new Color(3f, 1.4f, 0.25f), ["camp_young"] = new Color(1.2f, 2.6f, 0.5f), ["camp_elder"] = new Color(4.5f, 0.9f, 0.15f),
        };
        /// <summary>Strongly painted bodies need less colour and light than the shader gives, or their hats and skin turn flat.</summary>
        static readonly Dictionary<string, (float vivid, float top)> Colour = new Dictionary<string, (float, float)>
        {
            ["ilyra"] = (1.08f, 1.75f), ["brakka"] = (1.15f, 2.1f), ["tamsin"] = (1.12f, 2f), ["camp"] = (1.35f, 2.5f), ["camp_young"] = (1.6f, 2.9f), ["camp_elder"] = (1.25f, 2.2f),
        };
        static readonly string[] Weapons = { "bellmace", "bellshield", "dagger", "staff", "bow", "axe", "minionblade", "minionstaff" };

        public sealed class Body
        {
            public Mesh Mesh;
            public string[] Joints;
            public Vector3[] Places;
        }

        public static Body Read(string name)
        {
            using var file = new BinaryReader(File.OpenRead($"{Source}{name}.bytes"));
            int vertices = file.ReadInt32(), indices = file.ReadInt32(), joints = file.ReadInt32();
            Vector3[] Points(int count) { var a = new Vector3[count]; for (int i = 0; i < count; i++) a[i] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle()); return a; }
            Vector3[] positions = Points(vertices), normals = Points(vertices);
            var tangents = new Vector4[vertices];
            for (int i = 0; i < vertices; i++) tangents[i] = new Vector4(file.ReadSingle(), file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            var uv = new Vector2[vertices];
            for (int i = 0; i < vertices; i++) uv[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            var triangles = new int[indices];
            for (int i = 0; i < indices; i++) triangles[i] = file.ReadInt32();
            var weights = new BoneWeight[vertices];
            for (int i = 0; i < vertices; i++) weights[i] = new BoneWeight { boneIndex0 = file.ReadInt32(), boneIndex1 = file.ReadInt32(), boneIndex2 = file.ReadInt32(), boneIndex3 = file.ReadInt32() };
            for (int i = 0; i < vertices; i++) { weights[i].weight0 = file.ReadSingle(); weights[i].weight1 = file.ReadSingle(); weights[i].weight2 = file.ReadSingle(); weights[i].weight3 = file.ReadSingle(); }
            var body = new Body { Places = Points(joints), Joints = new string[joints] };
            for (int i = 0; i < joints; i++) body.Joints[i] = System.Text.Encoding.UTF8.GetString(file.ReadBytes(file.ReadByte()));

            body.Mesh = new Mesh { name = name, vertices = positions, normals = normals, uv = uv, triangles = triangles, boneWeights = weights };
            SmoothNormals.Store(body.Mesh);
            Vector4[] smooth = body.Mesh.tangents;
            var packed = new Vector3[vertices];
            for (int i = 0; i < vertices; i++)
            {
                Vector3 across = tangents[i], along = Vector3.Cross(normals[i], across) * tangents[i].w;
                packed[i] = new Vector3(Vector3.Dot(smooth[i], across), Vector3.Dot(smooth[i], along), Vector3.Dot(smooth[i], normals[i]));
            }
            body.Mesh.tangents = tangents;
            body.Mesh.SetUVs(1, packed);
            body.Mesh.RecalculateBounds();
            return body;
        }

        /// <param name="shape">The model whose surface it shares, if it is only another paint job.</param>
        public static Material Material(string name, string shape = null)
        {
            string path = $"Assets/_Game/Art/Materials/Characters/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Emberveil/Hero")); AssetDatabase.CreateAsset(material, path); }
            material.shader = Shader.Find("Emberveil/Hero");
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", Texture(name + "_color", true, false));
            material.SetTexture("_DetailMap", Texture((shape ?? name) + "_normal", false, true));
            material.SetTexture("_MaskMap", Texture((shape ?? name) + "_mask", false, false));
            material.SetFloat("_Rim", 0.7f);
            if (Colour.TryGetValue(name, out var c)) { material.SetFloat("_Vivid", c.vivid); material.SetFloat("_TopLight", c.top); }
            if (Glows.TryGetValue(name, out Color glow)) material.SetColor("_GlowColor", glow);
            // Weapons swing through every height, so they are lit evenly instead of from head to feet.
            if (System.Array.IndexOf(Weapons, name) >= 0) { material.SetFloat("_TopLight", 1.6f); material.SetFloat("_FootLight", 1.6f); material.SetFloat("_Vivid", name == "bellmace" ? 0.85f : 1.2f); }
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Heroes are shown large in the menus, minions never are.</summary>
        static int PhoneSize(string name) => name.StartsWith("minion") ? 512 : !name.EndsWith("_mask") && UnitLook.IsHero("Characters/" + name.Substring(0, name.LastIndexOf('_'))) ? 2048 : 1024;

        public static Texture2D Texture(string name, bool colour, bool detail)
        {
            string path = $"{Source}{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = detail ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = colour;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 2;
            importer.alphaIsTransparency = false;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = PhoneSize(name), format = detail ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6 });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
