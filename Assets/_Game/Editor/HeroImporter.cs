using System.IO;
using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Reads a generated hero from Art/Heroes: a mesh with joints and weights, written by Tools/hero3d/rig.py, and three textures.</summary>
    public static class HeroImporter
    {
        public const string Source = "Assets/_Game/Art/Heroes/";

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

        public static Material Material(string name)
        {
            string path = $"Assets/_Game/Art/Materials/Characters/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Emberveil/Hero")); AssetDatabase.CreateAsset(material, path); }
            material.shader = Shader.Find("Emberveil/Hero");
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", Texture(name + "_color", true, false));
            material.SetTexture("_DetailMap", Texture(name + "_normal", false, true));
            material.SetTexture("_MaskMap", Texture(name + "_mask", false, false));
            material.SetFloat("_Rim", 0.7f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The pack's weapons with a metal finish, so they sit beside the detailed heroes until those have weapons of their own.</summary>
        public static Material WeaponMaterial(string texture)
        {
            string path = $"Assets/_Game/Art/Materials/Characters/metal_{texture}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Emberveil/Hero")); AssetDatabase.CreateAsset(material, path); }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Game/Art/Textures/{texture}.png"));
            material.SetTexture("_MaskMap", Texture("metal_mask", false, false));
            material.SetColor("_BaseColor", new Color(0.62f, 0.57f, 0.52f));
            material.SetFloat("_TopLight", 1f);
            material.SetFloat("_FootLight", 1f);
            material.SetFloat("_Rim", 0.7f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D Texture(string name, bool colour, bool detail)
        {
            string path = $"{Source}{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = detail ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = colour;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 2;
            importer.alphaIsTransparency = false;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = detail ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6 });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
