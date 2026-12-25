using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>Collects the shapes of painted scenery into one mesh. Texture places carry two extra numbers the shaders explain.</summary>
    public sealed class PropMesh
    {
        /// <summary>Layers of the painted surfaces, in the order of Tools/world3d/pack.py.</summary>
        public const float Slab = 4f, Cliff = 6f, Masonry = 7f, Bark = 8f;
        /// <summary>Smooth stone for statues and columns: the slab painting without its joints.</summary>
        public const float Carved = Slab + 0.25f;

        readonly List<Vector3> _vertices = new(), _normals = new();
        readonly List<Vector4> _uv = new();
        readonly List<Color> _colors = new();
        readonly List<int> _triangles = new();

        public int Triangles => _triangles.Count / 3;

        public int Add(Vector3 at, Vector3 normal, Vector4 uv, Color color)
        {
            _vertices.Add(at); _normals.Add(normal); _uv.Add(uv); _colors.Add(color);
            return _vertices.Count - 1;
        }

        public void Triangle(int a, int b, int c) { _triangles.Add(a); _triangles.Add(b); _triangles.Add(c); }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_vertices); mesh.SetNormals(_normals); mesh.SetUVs(0, _uv); mesh.SetColors(_colors); mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A flat piece with its corners in any order around it. It faces the way <paramref name="outward"/> points.</summary>
        void Flat(IReadOnlyList<Vector3> corners, IReadOnlyList<Vector2> uv, Vector3 outward, float layer, float moss, Color color)
        {
            Vector3 normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
            if (normal.sqrMagnitude < 1e-10f) return;
            normal.Normalize();
            bool flip = Vector3.Dot(normal, outward) < 0f;
            if (flip) normal = -normal;
            int first = _vertices.Count;
            for (int i = 0; i < corners.Count; i++) Add(corners[i], normal, new Vector4(uv[i].x, uv[i].y, layer, moss), color);
            for (int i = 1; i + 1 < corners.Count; i++) { if (flip) Triangle(first, first + i + 1, first + i); else Triangle(first, first + i, first + i + 1); }
        }

        // ---- Cut stone ---------------------------------------------------------------------

        /// <summary>Single painted stones inside the masonry picture, in pixels of 512: left, top, right, bottom.</summary>
        static readonly Vector4[] Stones =
        {
            new(40, 45, 118, 124), new(121, 45, 230, 120), new(234, 45, 390, 122), new(2, 130, 145, 212), new(150, 131, 274, 210), new(278, 130, 425, 210),
            new(70, 216, 170, 297), new(176, 217, 337, 297), new(344, 217, 466, 297), new(118, 303, 252, 383), new(257, 303, 379, 383),
            new(29, 390, 169, 466), new(174, 389, 278, 468), new(283, 388, 422, 466),
        };

        /// <summary>Marks a surface as bronze when it is given in place of moss.</summary>
        public const float Bronze = -1f;

        /// <summary>A stone block with worn edges. Masonry shows one whole painted stone on every side; other layers just cover it.</summary>
        public void Block(Matrix4x4 place, Vector3 size, float bevel, int stone, Color color, float moss, float layer = Masonry)
        {
            Vector3 h = size * 0.5f;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.8f);
            Vector4 r = Stones[(stone & 0x7fffffff) % Stones.Length] / 512f;
            // Where a corner lies in the painting, seen along one axis. Ends use only the middle of the stone, or they would look squeezed.
            Vector2 Uv(Vector3 p, int axis)
            {
                if (layer != Masonry) return (axis == 0 ? new Vector2(p.z, p.y) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) * 0.18f + new Vector2(stone * 0.37f, stone * 0.61f);
                float u = axis == 0 ? p.z / h.z : p.x / h.x, v = axis == 1 ? p.z / h.z : p.y / h.y;
                if (axis == 0) u *= Mathf.Min(1f, size.z / size.x);
                return new Vector2(Mathf.Lerp(r.x, r.z, u * 0.5f + 0.5f), 1f - Mathf.Lerp(r.w, r.y, v * 0.5f + 0.5f));
            }
            Vector3 Corner(int axis, float x, float y, float z)
            {
                Vector3 b = Vector3.one * bevel; b[axis] = 0f;
                return new Vector3(x * (h.x - b.x), y * (h.y - b.y), z * (h.z - b.z));
            }
            void Piece(int axis, float tone, params Vector3[] local)
            {
                var corners = new Vector3[local.Length]; var uv = new Vector2[local.Length]; Vector3 middle = Vector3.zero;
                for (int i = 0; i < local.Length; i++) { corners[i] = place.MultiplyPoint3x4(local[i]); uv[i] = Uv(local[i], axis); middle += local[i]; }
                Flat(corners, uv, place.MultiplyVector(middle), layer, moss, new Color(color.r * tone, color.g * tone, color.b * tone, color.a));
            }
            foreach (float s in Signs)
            {
                Piece(0, 1f, Corner(0, s, -1, -1), Corner(0, s, 1, -1), Corner(0, s, 1, 1), Corner(0, s, -1, 1));
                if (s > 0f) Piece(1, 1f, Corner(1, -1, s, -1), Corner(1, -1, s, 1), Corner(1, 1, s, 1), Corner(1, 1, s, -1));
                Piece(2, 1f, Corner(2, -1, -1, s), Corner(2, -1, 1, s), Corner(2, 1, 1, s), Corner(2, 1, -1, s));
                foreach (float t in Signs)
                {
                    Piece(2, 1.18f, Corner(2, -1, s, t), Corner(2, 1, s, t), Corner(1, 1, s, t), Corner(1, -1, s, t));
                    Piece(0, 1.10f, Corner(0, s, -1, t), Corner(0, s, 1, t), Corner(2, s, 1, t), Corner(2, s, -1, t));
                    Piece(0, 1.18f, Corner(0, s, t, -1), Corner(0, s, t, 1), Corner(1, s, t, 1), Corner(1, s, t, -1));
                    if (s > 0f) foreach (float q in Signs) Piece(2, 1.18f, Corner(0, q, s, t), Corner(1, q, s, t), Corner(2, q, s, t));
                }
            }
        }

        static readonly float[] Signs = { -1f, 1f };

        /// <summary>A paving stone cut from a ring: flat on top with a worn edge all around, showing one whole painted stone. Angles in degrees.</summary>
        public void Tile(Vector3 middle, float inner, float outer, float from, float to, float bevel, float depth, int stone, Color color, float moss)
        {
            Vector4 r = Stones[(stone & 0x7fffffff) % Stones.Length] / 512f;
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) * Mathf.Deg2Rad * outer / 0.8f));
            Vector3 P(float radius, float angle, float down) { float a = angle * Mathf.Deg2Rad; return middle + new Vector3(Mathf.Cos(a) * radius, -down, Mathf.Sin(a) * radius); }
            Vector2 Uv(float u, float v) => new Vector2(Mathf.Lerp(r.x, r.z, u), 1f - Mathf.Lerp(r.w, r.y, v));
            float slantIn = bevel / Mathf.Max(0.2f, inner) * Mathf.Rad2Deg, slantOut = bevel / outer * Mathf.Rad2Deg;
            float In(int i) => Mathf.Lerp(from + slantIn, to - slantIn, i / (float)steps);
            float Out(int i) => Mathf.Lerp(from + slantOut, to - slantOut, i / (float)steps);
            Color edge = color * 1.18f; edge.a = color.a;
            for (int i = 0; i < steps; i++)
            {
                float u0 = i / (float)steps, u1 = (i + 1f) / steps, middleAngle = Mathf.Lerp(from, to, (u0 + u1) * 0.5f) * Mathf.Deg2Rad;
                var way = new Vector3(Mathf.Cos(middleAngle), 0f, Mathf.Sin(middleAngle));
                Vector3 a = P(inner + bevel, In(i), 0f), b = P(outer - bevel, Out(i), 0f), c = P(outer - bevel, Out(i + 1), 0f), d = P(inner + bevel, In(i + 1), 0f);
                Flat(new[] { a, b, c, d }, new[] { Uv(u0, 0.08f), Uv(u0, 0.92f), Uv(u1, 0.92f), Uv(u1, 0.08f) }, Vector3.up, Masonry, moss, color);
                Vector3 b2 = P(outer, Mathf.Lerp(from, to, u0), depth), c2 = P(outer, Mathf.Lerp(from, to, u1), depth), a2 = P(inner, Mathf.Lerp(from, to, u0), depth), d2 = P(inner, Mathf.Lerp(from, to, u1), depth);
                Flat(new[] { b, b2, c2, c }, new[] { Uv(u0, 0.92f), Uv(u0, 1f), Uv(u1, 1f), Uv(u1, 0.92f) }, way + Vector3.up, Masonry, moss, edge);
                Flat(new[] { a, a2, d2, d }, new[] { Uv(u0, 0.08f), Uv(u0, 0f), Uv(u1, 0f), Uv(u1, 0.08f) }, Vector3.up - way, Masonry, moss, edge);
            }
            foreach (int end in new[] { 0, steps })
            {
                float angle = (end == 0 ? from : to) * Mathf.Deg2Rad, u = end == 0 ? 0f : 1f;
                var side = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (end == 0 ? -1f : 1f);
                Flat(new[] { P(inner + bevel, In(end), 0f), P(outer - bevel, Out(end), 0f), P(outer, end == 0 ? from : to, depth), P(inner, end == 0 ? from : to, depth) },
                    new[] { Uv(u, 0.08f), Uv(u, 0.92f), Uv(u, 1f), Uv(u, 0f) }, side + Vector3.up, Masonry, moss, edge);
            }
        }

        // ---- Natural rock ------------------------------------------------------------------

        /// <summary>A chiselled boulder: a ball cut flat by many planes, so every face is crisp.</summary>
        public void Boulder(Vector3 center, Vector3 radius, System.Random random, float layer, float moss, Color color, int cuts = 15, float textureSize = 5.5f)
        {
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Quaternion turn = Quaternion.Euler(Next(-14f, 14f), Next(0f, 360f), Next(-14f, 14f));
            var planes = new List<(Vector3 Normal, float Distance)>();
            float spin = Next(0f, 6.28f);
            for (int i = 0; i < cuts; i++)
            {
                // Evenly spread directions with some disorder.
                float y = 1f - (i + 0.5f) * 2f / cuts, ring = Mathf.Sqrt(1f - y * y), a = spin + i * 2.39996f;
                Vector3 n = new Vector3(Mathf.Cos(a) * ring + Next(-0.28f, 0.28f), y + Next(-0.2f, 0.2f), Mathf.Sin(a) * ring + Next(-0.28f, 0.28f)).normalized;
                planes.Add((n, Next(0.72f, 0.98f)));
            }
            var offset = new Vector2(Next(0f, 1f), Next(0f, 1f));
            for (int i = 0; i < planes.Count; i++)
            {
                Vector3 n = planes[i].Normal, side = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, other = Vector3.Cross(n, side), at = n * planes[i].Distance;
                var face = new List<Vector3> { at - side * 3f - other * 3f, at - side * 3f + other * 3f, at + side * 3f + other * 3f, at + side * 3f - other * 3f };
                for (int k = 0; k < planes.Count && face.Count > 2; k++) if (k != i) face = Cut(face, planes[k].Normal, planes[k].Distance);
                if (face.Count < 3) continue;
                var corners = new List<Vector3>(); var uv = new List<Vector2>();
                Vector3 outward = turn * new Vector3(n.x / radius.x, n.y / radius.y, n.z / radius.z);
                foreach (Vector3 p in face)
                {
                    Vector3 q = center + turn * Vector3.Scale(p, radius);
                    corners.Add(q);
                    Vector3 o = new Vector3(Mathf.Abs(outward.x), Mathf.Abs(outward.y), Mathf.Abs(outward.z));
                    uv.Add(offset + (o.y > o.x && o.y > o.z ? new Vector2(q.x, q.z) : o.x > o.z ? new Vector2(q.z, q.y) : new Vector2(q.x, q.y)) / textureSize);
                }
                if (corners[0].y < center.y - radius.y * 0.9f && outward.normalized.y < -0.8f) continue;
                Flat(corners, uv, outward, layer, moss, color * Next(0.92f, 1.08f));
            }
        }

        static List<Vector3> Cut(List<Vector3> face, Vector3 normal, float distance)
        {
            var kept = new List<Vector3>();
            for (int i = 0; i < face.Count; i++)
            {
                Vector3 a = face[i], b = face[(i + 1) % face.Count];
                float da = Vector3.Dot(a, normal) - distance, db = Vector3.Dot(b, normal) - distance;
                if (da <= 0f) kept.Add(a);
                if (da <= 0f != db <= 0f) kept.Add(Vector3.Lerp(a, b, da / (da - db)));
            }
            return kept;
        }

        /// <summary>An upright column with a flat top that narrows downward, such as a floating stone.</summary>
        public void Column(Vector3 top, float radius, float foot, float height, int sides, float turn, Color color, float layer, float moss)
        {
            Vector3 P(int i, float r, float down) { float a = (turn + i * 360f / sides) * Mathf.Deg2Rad; return top + new Vector3(Mathf.Cos(a) * r, -down, Mathf.Sin(a) * r); }
            var cap = new Vector3[sides]; var capUv = new Vector2[sides];
            for (int i = 0; i < sides; i++) { cap[i] = P(i, radius * 0.92f, 0f); capUv[i] = new Vector2(cap[i].x, cap[i].z) * 0.32f; }
            Flat(cap, capUv, Vector3.up, layer, moss, color);
            float[] at = { 0f, 0.06f, height * 0.45f, height }, r = { radius * 0.92f, radius, radius * 0.86f, foot * 0.4f };
            for (int i = 0; i < sides; i++)
                for (int k = 0; k + 1 < at.Length; k++)
                {
                    Vector3 a = P(i, r[k], at[k]), b = P(i + 1, r[k], at[k]), c = P(i + 1, r[k + 1], at[k + 1]), d = P(i, r[k + 1], at[k + 1]), out_ = (a + b) * 0.5f - top; out_.y = 0f;
                    Color shade = color * (k == 0 ? 1.2f : 1f - 0.2f * k); shade.a = color.a;
                    Flat(new[] { a, b, c, d }, new[] { new Vector2(i, -at[k]) * 0.2f, new Vector2(i + 1f, -at[k]) * 0.2f, new Vector2(i + 1f, -at[k + 1]) * 0.2f, new Vector2(i, -at[k + 1]) * 0.2f }, k == 0 ? out_ + Vector3.up * 0.2f : out_, layer == Slab && k > 0 ? Cliff : layer, k == 0 ? moss : 0f, shade);
                }
        }

        /// <summary>The shaft of a fluted column, swelling a little in the middle. <paramref name="ragged"/> is how far its broken top slants, 0 for a cut one.</summary>
        public void Shaft(Vector3 foot, float radius, float height, int flutes, float ragged, Color color, float moss, System.Random random)
        {
            const int rows = 4;
            int sides = flutes * 2;
            float turn = (float)random.NextDouble() * 6.28f, slant = (float)random.NextDouble() * 6.28f, u0 = (float)random.NextDouble();
            var break_ = new float[sides];
            for (int i = 0; i < sides; i++) break_[i] = ragged <= 0f ? 0f : ragged * (0.55f * Mathf.Cos(i * 6.2832f / sides - slant) + 0.45f * (float)random.NextDouble());
            Vector3 P(int i, int k)
            {
                i %= sides;
                float a = turn + i * 6.2832f / sides, t = k / (float)rows, r = radius * (i % 2 == 0 ? 1f : 0.86f) * (1f - 0.14f * t + 0.05f * Mathf.Sin(t * Mathf.PI));
                return foot + new Vector3(Mathf.Cos(a) * r, height * t + (k == rows ? break_[i] : 0f), Mathf.Sin(a) * r);
            }
            for (int i = 0; i < sides; i++)
                for (int k = 0; k < rows; k++)
                {
                    Vector3 a = P(i, k), b = P(i + 1, k), c = P(i + 1, k + 1), d = P(i, k + 1), out_ = (a + b) * 0.5f - foot; out_.y = 0f;
                    Color shade = color * (i % 2 == 0 ? 1.62f : 1.38f); shade.a = color.a * (k == 0 ? 0.82f : 1f);
                    float u = u0 + i * 0.5f / sides * 4f * radius, v = u0 * 3f;
                    Flat(new[] { a, b, c, d }, new[] { new Vector2(u, v + a.y / 4.2f), new Vector2(u + 2f * radius / sides, v + b.y / 4.2f), new Vector2(u + 2f * radius / sides, v + c.y / 4.2f), new Vector2(u, v + d.y / 4.2f) }, out_, Carved, moss * 0.4f, shade);
                }
            Vector3 top = Vector3.zero;
            for (int i = 0; i < sides; i++) top += P(i, rows) / sides;
            if (ragged > 0f) top += Vector3.down * radius * 0.25f;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = P(i, rows), b = P(i + 1, rows);
                Flat(new[] { top, a, b }, new[] { new Vector2(top.x, top.z) / 4.2f, new Vector2(a.x, a.z) / 4.2f, new Vector2(b.x, b.z) / 4.2f }, Vector3.up, Carved, moss * 1.6f, color * 1.1f);
            }
        }

        // ---- Wood --------------------------------------------------------------------------

        /// <summary>A round limb along a path. <paramref name="flare"/> spreads its foot into roots.</summary>
        public void Limb(IReadOnlyList<Vector3> path, float from, float to, int sides, float flare, Color color, float moss, float layer = Bark)
        {
            int previous = -1;
            float length = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                float t = i / (float)(path.Count - 1);
                if (i > 0) length += Vector3.Distance(path[i], path[i - 1]);
                Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(along, Mathf.Abs(along.z) < 0.9f ? Vector3.forward : Vector3.right).normalized, other = Vector3.Cross(along, side);
                float radius = Mathf.Lerp(from, to, Mathf.Pow(t, 0.8f));
                int first = _vertices.Count;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides, root = flare * Mathf.Pow(1f - t, 5f) * (0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f + path[0].x)), 2f));
                    Vector3 n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    Color c = color; c.a *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(t * 3f)) * Mathf.Lerp(1f, 0.7f, Mathf.Clamp01(t * 3f - 2f));
                    Add(path[i] + n * (radius * (1f + root)), n, new Vector4(s / (float)sides * Mathf.Max(1f, Mathf.Round(from * 2.4f)) * 0.5f, length * 0.28f, layer, moss), c);
                }
                if (previous >= 0)
                    for (int s = 0; s < sides; s++) { int a = previous + s, b = first + s; Triangle(a, b, b + 1); Triangle(a, b + 1, a + 1); }
                previous = first;
            }
        }

        // ---- Leaves ------------------------------------------------------------------------

        /// <summary>
        /// A round mass of leaves made of cards. All cards borrow the direction of the ball they form, so light rolls over the whole
        /// mass softly instead of flickering from card to card.
        /// </summary>
        public void Leaves(Vector3 center, float radius, Vector3 heart, int cards, System.Random random, Color dark, Color light, float bend)
        {
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < cards; i++)
            {
                float y = 1f - (i + 0.5f) * 1.72f / cards, ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = i * 2.39996f + Next(-0.3f, 0.3f);
                var out_ = new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring);
                Vector3 at = center + out_ * (radius * Next(0.70f, 0.96f));
                Vector3 facing = (out_ + new Vector3(Next(-0.55f, 0.55f), Next(-0.15f, 0.75f), Next(-0.55f, 0.55f))).normalized;
                Vector3 side = Vector3.Cross(facing, Vector3.up).normalized;
                if (side.sqrMagnitude < 0.5f) side = Vector3.right;
                Vector3 up = Vector3.Cross(side, facing);
                float spin = Next(0f, 6.28f), size = radius * Next(0.62f, 0.86f);
                (side, up) = (side * Mathf.Cos(spin) + up * Mathf.Sin(spin), up * Mathf.Cos(spin) - side * Mathf.Sin(spin));
                Vector3 normal = (out_ * 0.75f + (at - heart).normalized * 0.45f + Vector3.up * 0.15f).normalized;
                float height = Mathf.Clamp01((at.y - heart.y) / Mathf.Max(0.3f, radius * 2.2f) * 0.5f + 0.5f), lit = Mathf.Clamp01(out_.y * 0.5f + 0.5f);
                Color color = Color.Lerp(dark, light, Mathf.Clamp01(lit * 0.6f + height * 0.5f - 0.1f + Next(-0.12f, 0.12f)));
                color.a = Mathf.Lerp(0.42f, 1f, lit * 0.6f + height * 0.4f);
                float u = random.Next(2) * 0.5f, v = random.Next(2) * 0.5f;
                int first = _vertices.Count;
                for (int k = 0; k < 4; k++)
                {
                    float sx = k == 0 || k == 3 ? -1f : 1f, sy = k < 2 ? -1f : 1f;
                    Add(at + side * (sx * size) + up * (sy * size) - out_ * (0.12f * size * (sx * sx + sy * sy)), normal, new Vector4(u + (sx * 0.5f + 0.5f) * 0.5f, v + (sy * 0.5f + 0.5f) * 0.5f, 1f, bend * Next(0.7f, 1.3f)), color);
                }
                Triangle(first, first + 2, first + 1); Triangle(first, first + 3, first + 2);
            }
        }

        /// <summary>One curved blade of grass, dark at the root and bright at the tip.</summary>
        public void Blade(Vector3 root, float height, float width, Vector2 lean, Color dark, Color light, float shade)
        {
            Vector3 over = new Vector3(lean.x, 0f, lean.y), side = Vector3.Cross(Vector3.up, over.sqrMagnitude > 1e-4f ? over.normalized : Vector3.forward) * (width * 0.5f);
            Vector3 normal = (Vector3.up * 0.9f + over * 0.6f).normalized;
            int i = _vertices.Count;
            void Point(Vector3 p, float t) { Color c = Color.Lerp(dark, light, t); c.a = Mathf.Lerp(shade, 1f, t); Add(p, normal, new Vector4(0.5f, t, height * t, 1f), c); }
            Point(root - side, 0f); Point(root + side, 0f);
            Vector3 middle = root + Vector3.up * (height * 0.55f) + over * 0.3f;
            Point(middle - side * 0.85f, 0.5f); Point(middle + side * 0.85f, 0.5f);
            Point(root + Vector3.up * height + over, 1f);
            Triangle(i, i + 2, i + 3); Triangle(i, i + 3, i + 1); Triangle(i + 2, i + 4, i + 3);
        }
    }
}
