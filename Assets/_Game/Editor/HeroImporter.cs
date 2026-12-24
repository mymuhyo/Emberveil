using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>Reads a generated hero (mesh file plus three textures) from Art/Heroes and makes a mesh and material for it.</summary>
    public static class HeroImporter
    {
        const string Source = "Assets/_Game/Art/Heroes/";
        /// <summary>How tall heroes stand in the world, to the top of the head gear.</summary>
        const float Height = 2.55f;

        public static Mesh ImportMesh(string name)
        {
            using var file = new BinaryReader(File.OpenRead($"{Source}{name}.bytes"));
            int vertexCount = file.ReadInt32(), indexCount = file.ReadInt32();
            Vector3[] Points() { var a = new Vector3[vertexCount]; for (int i = 0; i < a.Length; i++) a[i] = new Vector3(-file.ReadSingle(), file.ReadSingle(), file.ReadSingle()); return a; }
            Vector3[] positions = Points(), normals = Points();
            var tangents = new Vector4[vertexCount];
            // The file is right-handed; mirroring x also turns the winding and the tangent sign around.
            for (int i = 0; i < vertexCount; i++) tangents[i] = new Vector4(-file.ReadSingle(), file.ReadSingle(), file.ReadSingle(), -file.ReadSingle());
            var uv = new Vector2[vertexCount];
            for (int i = 0; i < vertexCount; i++) uv[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            var triangles = new int[indexCount];
            for (int i = 0; i < indexCount; i += 3) { triangles[i] = file.ReadInt32(); triangles[i + 2] = file.ReadInt32(); triangles[i + 1] = file.ReadInt32(); }

            var bounds = new Bounds(positions[0], Vector3.zero);
            foreach (var p in positions) bounds.Encapsulate(p);
            float scale = Height / bounds.size.y;
            var feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            for (int i = 0; i < vertexCount; i++) positions[i] = (positions[i] - feet) * scale;

            var mesh = new Mesh { name = name, indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = positions; mesh.normals = normals; mesh.tangents = tangents; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Material ImportMaterial(string name)
        {
            var material = new Material(Shader.Find("Emberveil/Hero")) { name = name };
            material.SetTexture("_BaseMap", Texture(name + "_color", true, false));
            material.SetTexture("_DetailMap", Texture(name + "_normal", false, true));
            material.SetTexture("_MaskMap", Texture(name + "_mask", false, false));
            return material;
        }

        static Texture2D Texture(string name, bool colour, bool detail)
        {
            string path = $"{Source}{name}.png";
            AssetDatabase.ImportAsset(path);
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
