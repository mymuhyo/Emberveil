using UnityEngine;

namespace Emberveil
{
    /// <summary>Pushes the scene's light mood into the shaders.</summary>
    [ExecuteAlways]
    public sealed class WorldLook : MonoBehaviour
    {
        [SerializeField] Color shade = new Color(0.43f, 0.39f, 0.65f), rim = new Color(1f, 0.94f, 0.82f), haze = new Color(0.79f, 0.66f, 0.79f);
        [SerializeField, Range(0f, 1f)] float hazeStrength = 0.75f;
        [SerializeField] float hazeTop = -1.5f, hazeBottom = -13f, hazeNear = 40f, hazeFar = 110f;

        static readonly int Shade = Shader.PropertyToID("_EvShade"), Rim = Shader.PropertyToID("_EvRim"),
            Haze = Shader.PropertyToID("_EvHaze"), HazeRange = Shader.PropertyToID("_EvHazeRange");

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        void Apply()
        {
            Shader.SetGlobalColor(Shade, shade);
            Shader.SetGlobalColor(Rim, rim);
            Shader.SetGlobalColor(Haze, haze.WithAlpha(hazeStrength));
            Shader.SetGlobalVector(HazeRange, new Vector4(hazeTop, hazeBottom, hazeNear, hazeFar));
        }
    }
}
