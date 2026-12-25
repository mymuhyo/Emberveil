using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// The height of the ground for everything that is drawn. It is sampled once a metre, on the same points as the
    /// corners of the ground mesh, so feet, markers and shadows lie exactly on what the player sees.
    /// </summary>
    public static class GroundHeight
    {
        const int Columns = (int)MapLayout.HalfWidth * 2 + 1, Rows = (int)MapLayout.HalfHeight * 2 + 1;
        static readonly float[] Samples = Sample();
        static Texture2D _texture;

        static readonly int Map = Shader.PropertyToID("_EvHeightMap"), MapSize = Shader.PropertyToID("_EvHeightMapSize");

        static float[] Sample()
        {
            var samples = new float[Columns * Rows];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = MapLayout.HeightAt(new Vec2(i % Columns - MapLayout.HalfWidth, i / Columns - MapLayout.HalfHeight));
            return samples;
        }

        public static float At(float x, float z)
        {
            x = Mathf.Clamp(x + MapLayout.HalfWidth, 0f, Columns - 1.001f);
            z = Mathf.Clamp(z + MapLayout.HalfHeight, 0f, Rows - 1.001f);
            int column = (int)x, row = (int)z, i = row * Columns + column;
            float a = Mathf.Lerp(Samples[i], Samples[i + 1], x - column), b = Mathf.Lerp(Samples[i + Columns], Samples[i + Columns + 1], x - column);
            return Mathf.Lerp(a, b, z - row);
        }

        /// <summary>The spot on the ground at a map position.</summary>
        public static Vector3 Place(Vec2 p) => new Vector3(p.X, At(p.X, p.Y), p.Y);

        /// <summary>Gives the heights to the shaders that lay flat shapes over the ground.</summary>
        public static void SendToShaders()
        {
            if (_texture == null)
            {
                _texture = new Texture2D(Columns, Rows, TextureFormat.RHalf, false, true)
                    { name = "Ground Heights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var halves = new ushort[Samples.Length];
                for (int i = 0; i < halves.Length; i++) halves[i] = Mathf.FloatToHalf(Samples[i]);
                _texture.SetPixelData(halves, 0);
                _texture.Apply(false, true);
            }
            Shader.SetGlobalTexture(Map, _texture);
            Shader.SetGlobalVector(MapSize, new Vector4(MapLayout.HalfWidth + 0.5f, MapLayout.HalfHeight + 0.5f, 1f / Columns, 1f / Rows));
        }
    }
}
