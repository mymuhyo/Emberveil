using System.Collections.Generic;
using System.Linq;
using Emberveil.Sim;
using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>What lives on the map: flocks of small birds on open ground.</summary>
    public static partial class WorldBuilder
    {
        // West half; the east mirrors it. Close to where people walk and fight, but not on the lanes themselves.
        static readonly Vector2[] Flocks = { new(-13.5f, -9.8f), new(-43f, -13f), new(-12f, -34f), new(-29f, 28.5f), new(-12f, 34f), new(-54f, 12.5f), new(-37f, 22f), new(-55f, -13f) };

        static void BuildBirds(Transform world)
        {
            const int perFlock = 5;
            var random = new System.Random(5);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            var seats = new List<Vector3>();
            foreach (float side in new[] { -1f, 1f })
                foreach (var flock in Flocks)
                {
                    Vector2 middle = new Vector2(flock.x * -side, flock.y);
                    var taken = new List<Vector2>();
                    for (int attempt = 0; attempt < 4000 && taken.Count < perFlock; attempt++)
                    {
                        Vector2 p = middle + new Vector2(Next(-1.9f, 1.9f), Next(-1.3f, 1.3f));
                        var v = new Vec2(p.x, p.y);
                        if (MapLayout.KindAt(v, 0) != GroundKind.Floor || MapLayout.KindAt(v, 1) != GroundKind.Floor || MapLayout.BrushAt(v) >= 0 || MapLayout.LevelAt(v) < 0 || taken.Any(t => Vector2.Distance(t, p) < 0.55f)) continue;
                        taken.Add(p);
                    }
                    if (taken.Count < perFlock) throw new System.InvalidOperationException($"No room for birds at {middle}");
                    seats.AddRange(taken.Select(p => GroundHeight.Place(new Vec2(p.x, p.y))));
                }
            var material = Material("Bird", "Emberveil/Bird", _ => { });
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            var go = new GameObject("Birds");
            go.transform.SetParent(world, false);
            go.AddComponent<Birds>().Set(seats.ToArray(), perFlock, Save(BirdMesh(), "bird"), material);
        }

        /// <summary>A bird of forty centimetres that looks along +Z. Wings carry how far out they reach in uv.x; the shader folds and beats them.</summary>
        static Mesh BirdMesh()
        {
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var colors = new List<Color>(); var triangles = new List<int>();
            void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, float ua = 0f, float ub = 0f, float uc = 0f)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                foreach (var (p, u) in new[] { (a, ua), (b, ub), (c, uc) }) { triangles.Add(points.Count); points.Add(p); normals.Add(n); uv.Add(new Vector2(u, 0f)); colors.Add(color.linear); }
            }
            Color back = new(1f, 0.98f, 0.95f), belly = new(0.88f, 0.84f, 0.88f), wing = new(0.95f, 0.93f, 0.95f), tip = new(0.50f, 0.52f, 0.72f), beak = new(0.95f, 0.55f, 0.18f);
            // Body: two rings between breast and tail.
            Vector3 breast = new(0f, 0.01f, 0.17f), rump = new(0f, 0.035f, -0.17f);
            Vector3[] ring = { new(0f, 0.105f, 0.03f), new(0.095f, 0.03f, 0.03f), new(0f, -0.075f, 0.04f), new(-0.095f, 0.03f, 0.03f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 4];
                Color shade = i == 0 || i == 3 ? back : belly;
                Triangle(breast, a, b, shade); Triangle(rump, b, a, shade);
            }
            // Head and beak.
            Vector3 crown = new(0f, 0.135f, 0.17f), chin = new(0f, 0.045f, 0.18f), nape = new(0f, 0.07f, 0.09f), left = new(-0.055f, 0.095f, 0.17f), right = new(0.055f, 0.095f, 0.17f), face = new(0f, 0.088f, 0.225f);
            Triangle(nape, crown, right, back); Triangle(nape, left, crown, back); Triangle(crown, face, right, back); Triangle(crown, left, face, back);
            Triangle(face, chin, right, belly); Triangle(face, left, chin, belly); Triangle(nape, right, chin, belly); Triangle(nape, chin, left, belly);
            Triangle(new(0.014f, 0.09f, 0.215f), new(0f, 0.08f, 0.275f), new(-0.014f, 0.09f, 0.215f), beak);
            // A fanned tail.
            Triangle(rump + Vector3.forward * 0.05f, new(-0.075f, 0.045f, -0.31f), new(0f, 0.05f, -0.33f), tip); Triangle(rump + Vector3.forward * 0.05f, new(0f, 0.05f, -0.33f), new(0.075f, 0.045f, -0.31f), wing);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 Z(float z) => new(0f, 0f, z);
                Triangle(Z(0.10f), Z(0.13f), Z(-0.08f), wing, s * 0.002f, s * 0.24f, s * 0.002f);
                Triangle(Z(0.13f), Z(-0.09f), Z(-0.08f), wing, s * 0.24f, s * 0.24f, s * 0.002f);
                Triangle(Z(0.13f), Z(-0.05f), Z(-0.09f), tip, s * 0.24f, s * 0.52f, s * 0.24f);
            }
            var mesh = new Mesh { name = "bird" };
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
