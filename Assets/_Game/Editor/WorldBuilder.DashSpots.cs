using Emberveil.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>The marks where a dash goes through a wall: on both sides a doorstep of cut stone with arrows of light that run toward the wall.</summary>
    public static partial class WorldBuilder
    {
        /// <summary>From the middle of the wall to the near and the far edge of a doorstep. Closer in, the wall would hide it from the camera.</summary>
        const float StepNear = 1.45f, StepFar = 3.1f;

        /// <summary>Makes the marks again, also in a scene that already has them.</summary>
        public static void BuildDashSpots(Transform world)
        {
            var random = _random;
            _random = new System.Random(97);
            Transform old = world.Find("Dash Spots");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = Child(world, "Dash Spots");
            var stone = new PropMesh(); var lines = new PropMesh();
            foreach (var spot in MapLayout.DashSpots)
            {
                Vector2 a = V2(spot.A), b = V2(spot.B), middle = (a + b) * 0.5f, way = (b - a).normalized;
                Doorstep(stone, lines, middle, way);
                Doorstep(stone, lines, middle, -way);
            }
            Spawn(root, "Steps", Save(stone.Build("dash_steps"), "dash_steps"), RockMaterial(), true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Spawn(root, "Arrows", Save(lines.Build("dash_arrows"), "dash_arrows"), Material("DialDash", "Emberveil/Dial", m => { m.SetFloat("_Own", 1f); m.SetColor("_Lamp", new Color(0.22f, 0.82f, 1f)); }), true)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            _random = random;
        }

        /// <param name="out_">From the wall to this side of it.</param>
        static void Doorstep(PropMesh stone, PropMesh lines, Vector2 wall, Vector2 out_)
        {
            const float half = MapLayout.DashSpotHalfWidth, deep = StepFar - StepNear;
            Vector2 across = new Vector2(out_.y, -out_.x);
            // It lies on the slope of its ground, and in the river just above the water.
            float Level(float reach)
            {
                float top = WaterLevel;
                for (int i = -1; i <= 1; i++) { Vector2 p = wall + out_ * reach + across * (i * half * 0.8f); top = Mathf.Max(top, GroundHeight.At(p.x, p.y)); }
                return top + 0.05f;
            }
            Vector2 near = wall + out_ * StepNear, far = wall + out_ * StepFar;
            Vector3 from = new Vector3(far.x, Level(StepFar), far.y), to = new Vector3(near.x, Level(StepNear), near.y);
            // x runs across the step and z from its far edge to the wall.
            Matrix4x4 place = Matrix4x4.TRS(from, Quaternion.LookRotation(to - from), Vector3.one);

            float[] rows = { 0f, deep * 0.5f, deep };
            for (int row = 0; row < 2; row++)
                for (float u = -half; u < half - 0.05f;)
                {
                    float size = Next(0.7f, 1.15f);
                    if (half - u - size < 0.6f) size = half - u;
                    var at = new Vector3(u + size * 0.5f, -0.13f + Next(-0.012f, 0f), (rows[row] + rows[row + 1]) * 0.5f);
                    u += size;
                    stone.Block(place * Matrix4x4.TRS(at, Quaternion.Euler(0f, Next(-1f, 1f), 0f), Vector3.one), new Vector3(size - 0.03f, 0.26f, deep * 0.5f - 0.03f), 0.05f, _random.Next(), CourtFloor * Next(0.86f, 1.06f), Next(0.05f, 0.35f));
                }
            foreach (float side in new[] { -1f, 1f })
                stone.Block(place * Matrix4x4.Translate(new Vector3(side * (half + 0.05f), -0.06f, deep * 0.5f)), new Vector3(0.10f, 0.16f, deep), 0.03f, 3, BronzeTint, PropMesh.Bronze, PropMesh.Slab);

            for (int i = 0; i < 3; i++) Arrow(lines, place, 0.12f + i * 0.46f, 0.95f, 0.50f, 0.20f);
        }

        /// <summary>One arrow of light. The light runs along <paramref name="z"/>, so it seems to pull toward the wall.</summary>
        static void Arrow(PropMesh lines, Matrix4x4 place, float z, float half, float tip, float width)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                int first = -1;
                for (int k = 0; k < 4; k++)
                {
                    float t = k == 1 || k == 2 ? 1f : 0f, edge = k < 2 ? 0f : 1f;
                    var at = new Vector3(side * half * (1f - t), 0.012f, z + tip * t + edge * width);
                    int added = lines.Add(place.MultiplyPoint3x4(at), Vector3.up, new Vector4(t * 0.1f, 1f, z * 2.5f, edge), Color.white);
                    if (first < 0) first = added;
                }
                if (side < 0f) { lines.Triangle(first, first + 2, first + 1); lines.Triangle(first, first + 3, first + 2); }
                else { lines.Triangle(first, first + 1, first + 2); lines.Triangle(first, first + 2, first + 3); }
            }
        }
    }
}
