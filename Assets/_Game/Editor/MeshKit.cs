using System.Collections.Generic;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Builds flat-shaded, vertex-coloured meshes from simple solids.</summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<int> _triangles = new List<int>();
        readonly List<Vector2> _hang = new List<Vector2>();
        public Matrix4x4 Transform = Matrix4x4.identity;
        /// <summary>Darkens everything below this height, so shapes sit on the ground instead of floating. Zero turns it off.</summary>
        public float GroundShade;
        /// <summary>Set while cloth is built: how far down from its hem a point hangs, 0 to 1. The wind moves it by that much.</summary>
        public System.Func<Vector3, float> Hang;

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            foreach (var p in new[] { a, b, c }) _hang.Add(new Vector2(0f, Hang == null ? 0f : Hang(p)));
            a = Transform.MultiplyPoint3x4(a); b = Transform.MultiplyPoint3x4(b); c = Transform.MultiplyPoint3x4(c);
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            for (int k = 0; k < 3; k++) { _normals.Add(n); _colors.Add(Shaded(color.linear, _vertices[i + k].y)); _triangles.Add(i + k); }
        }

        Color Shaded(Color color, float height)
        {
            if (GroundShade <= 0f) return color;
            float t = Mathf.SmoothStep(0f, 1f, height / GroundShade);
            return color * Color.Lerp(new Color(0.52f, 0.46f, 0.66f), Color.white, t);
        }

        /// <summary>A flat-sided hoop lying around the Y axis.</summary>
        public void Hoop(int sides, float inner, float outer, float y0, float y1, Color color, float from = 0f, float to = 360f)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)sides) * Mathf.Deg2Rad, b = Mathf.Lerp(from, to, (i + 1f) / sides) * Mathf.Deg2Rad;
                Quad(Ring(a, inner, y1), Ring(b, inner, y1), Ring(b, outer, y1), Ring(a, outer, y1), color);
                Quad(Ring(a, inner, y0), Ring(a, outer, y0), Ring(b, outer, y0), Ring(b, inner, y0), color);
                Quad(Ring(a, outer, y0), Ring(a, outer, y1), Ring(b, outer, y1), Ring(b, outer, y0), color);
                Quad(Ring(b, inner, y0), Ring(b, inner, y1), Ring(a, inner, y1), Ring(a, inner, y0), color);
            }
            if (to - from >= 359.9f) return;
            foreach (float end in new[] { from, to })
            {
                float a = end * Mathf.Deg2Rad;
                Quad(Ring(a, inner, y0), Ring(a, inner, y1), Ring(a, outer, y1), Ring(a, outer, y0), color);
                Quad(Ring(a, outer, y0), Ring(a, outer, y1), Ring(a, inner, y1), Ring(a, inner, y0), color);
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color) { Triangle(a, b, c, color); Triangle(a, c, d, color); }

        /// <summary>A tapered column standing on y0.</summary>
        public void Prism(int sides, float bottom, float top, float y0, float y1, Color color, float twist = 0f, bool cap = true)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = (i + twist) / sides * Mathf.PI * 2f, b = (i + 1 + twist) / sides * Mathf.PI * 2f;
                Vector3 a0 = Ring(a, bottom, y0), b0 = Ring(b, bottom, y0), a1 = Ring(a, top, y1), b1 = Ring(b, top, y1);
                if (bottom > 0f) Triangle(a0, b1, b0, color);
                if (top > 0f) Triangle(a0, a1, b1, color);
                if (cap && top > 0f) Triangle(a1, new Vector3(0f, y1, 0f), b1, color);
            }
        }

        public void Crystal(int sides, float radius, float y0, float middle, float y1, Color color)
        {
            Prism(sides, 0f, radius, y0, middle, color, 0f, false);
            Prism(sides, radius, 0f, middle, y1, color, 0f, false);
        }

        public void Box(Vector3 center, Vector3 size, Color color)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), color);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), color);
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), color);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), color);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), color);
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), color);
        }

        /// <summary>Replaces an asset's shape in place, so references stay valid and the graphics card always gets the new data.</summary>
        public static void Refill(Mesh existing, Mesh mesh)
        {
            string name = mesh.name;
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            if (mesh.colors.Length > 0) existing.SetColors(mesh.colors);
            var uv = new List<Vector4>();
            mesh.GetUVs(0, uv);
            if (uv.Count > 0) existing.SetUVs(0, uv);
            mesh.GetUVs(1, uv);
            if (uv.Count > 0) existing.SetUVs(1, uv);
            if (mesh.tangents.Length > 0) existing.SetTangents(mesh.tangents);
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            existing.name = name;
            UnityEditor.EditorUtility.SetDirty(existing);
        }

        /// <summary>Forgets every shape, for kits that live as long as the Editor.</summary>
        public void Clear() { _vertices.Clear(); _normals.Clear(); _colors.Clear(); _triangles.Clear(); _hang.Clear(); Transform = Matrix4x4.identity; }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            if (_hang.Exists(h => h.y > 0f)) mesh.SetUVs(0, _hang);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3 Ring(float angle, float radius, float y) => new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
    }
}
