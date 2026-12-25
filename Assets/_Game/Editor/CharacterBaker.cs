using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Makes every character prefab, and the light bodies used in matches.</summary>
    public static class CharacterBaker
    {
        [MenuItem("Emberveil/Bake Characters")]
        public static void BakeAll()
        {
            Directory.CreateDirectory("Assets/_Game/Resources/Characters");
            Directory.CreateDirectory("Assets/_Game/Art/Materials/Characters");
            AssetDatabase.Refresh();
            HeroBaker.BakeAll();
        }

        /// <summary>The first simplified level within the budget, as a mesh of its own, so unused vertices are not animated either.</summary>
        public static Mesh Simplified(Mesh mesh, int budget)
        {
            MeshLodUtility.GenerateMeshLods(mesh, -1);
            int level = 0;
            while (level < mesh.lodCount - 1 && mesh.GetLod(0, level).indexCount / 3 > budget) level++;
            MeshLodRange range = mesh.GetLod(0, level);
            int start = (int)mesh.GetIndexStart(0) + (int)range.indexStart;

            Vector3[] points = mesh.vertices, normals = mesh.normals;
            Vector2[] uv = mesh.uv;
            BoneWeight[] weights = mesh.boneWeights;
            Vector4[] tangents = mesh.tangents;
            var packed = new List<Vector3>();
            mesh.GetUVs(1, packed);
            var moved = new Dictionary<int, int>();
            var keep = new List<int>();
            var triangles = new List<int>();
            using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                bool wide = data[0].indexFormat == UnityEngine.Rendering.IndexFormat.UInt32;
                for (int i = 0; i < range.indexCount; i++)
                {
                    int old = wide ? (int)data[0].GetIndexData<uint>()[start + i] : data[0].GetIndexData<ushort>()[start + i];
                    if (!moved.TryGetValue(old, out int index)) { moved[old] = index = keep.Count; keep.Add(old); }
                    triangles.Add(index);
                }
            }
            var small = new Mesh { name = mesh.name };
            small.SetVertices(keep.Select(k => points[k]).ToList());
            small.SetNormals(keep.Select(k => normals[k]).ToList());
            small.SetUVs(0, keep.Select(k => uv[k]).ToList());
            if (tangents.Length > 0) small.SetTangents(keep.Select(k => tangents[k]).ToList());
            if (packed.Count > 0) small.SetUVs(1, keep.Select(k => packed[k]).ToList());
            // Weapons have no bones.
            if (weights.Length > 0) { small.boneWeights = keep.Select(k => weights[k]).ToArray(); small.bindposes = mesh.bindposes; }
            small.SetTriangles(triangles, 0);
            small.RecalculateBounds();
            Debug.Log($"{mesh.name}: {mesh.GetLod(0, 0).indexCount / 3} to {triangles.Count / 3} triangles, {points.Length} to {keep.Count} vertices");
            return small;
        }
    }
}
