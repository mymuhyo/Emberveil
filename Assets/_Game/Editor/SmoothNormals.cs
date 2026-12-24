using System.Collections.Generic;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Stores normals averaged across hard edges in the tangents, where skinning rotates them too. Outlines need them.</summary>
    public static class SmoothNormals
    {
        public static void Store(Mesh mesh)
        {
            Vector3[] points = mesh.vertices, normals = mesh.normals;
            var sums = new Dictionary<Vector3Int, Vector3>();
            for (int i = 0; i < points.Length; i++) { sums.TryGetValue(Key(points[i]), out Vector3 sum); sums[Key(points[i])] = sum + normals[i]; }
            var tangents = new Vector4[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 smooth = sums[Key(points[i])];
                // Two faces back to back cancel out; their own normal is the best answer left.
                smooth = smooth.sqrMagnitude > 0.01f ? smooth.normalized : normals[i];
                tangents[i] = new Vector4(smooth.x, smooth.y, smooth.z, 1f);
            }
            mesh.tangents = tangents;
        }

        static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 2000f);
    }
}
