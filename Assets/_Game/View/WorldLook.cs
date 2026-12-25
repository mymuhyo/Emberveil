using System;
using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// The light of the arena. It hands the painted surfaces to the shaders and turns golden day into violet night
    /// when the tide changes, so a player knows from the light alone which bridges stand.
    /// </summary>
    [ExecuteAlways]
    public sealed class WorldLook : MonoBehaviour
    {
        /// <summary>Everything that changes between day and night.</summary>
        [Serializable]
        public struct Mood
        {
            public Color Sun, Shade, Bounce, Rim, Haze, Clouds;
            public float SunStrength, HazeStrength, Shafts;

            public static Mood Blend(Mood a, Mood b, float t) => new Mood
            {
                Sun = Color.Lerp(a.Sun, b.Sun, t), Shade = Color.Lerp(a.Shade, b.Shade, t), Bounce = Color.Lerp(a.Bounce, b.Bounce, t), Rim = Color.Lerp(a.Rim, b.Rim, t),
                Haze = Color.Lerp(a.Haze, b.Haze, t), Clouds = Color.Lerp(a.Clouds, b.Clouds, t),
                SunStrength = Mathf.Lerp(a.SunStrength, b.SunStrength, t), HazeStrength = Mathf.Lerp(a.HazeStrength, b.HazeStrength, t), Shafts = Mathf.Lerp(a.Shafts, b.Shafts, t),
            };
        }

        /// <summary>How long the change takes to cross the map, and how far outside the map it starts and ends.</summary>
        const float Sweep = 4f, Outside = 26f;

        [SerializeField] Mood day = new Mood
        {
            Sun = new Color(1f, 0.89f, 0.72f), Shade = new Color(0.30f, 0.33f, 0.52f), Bounce = new Color(0.22f, 0.21f, 0.14f), Rim = new Color(1f, 0.94f, 0.82f),
            Haze = new Color(0.74f, 0.62f, 0.84f), Clouds = Color.white, SunStrength = 1.7f, HazeStrength = 0.92f, Shafts = 0.17f,
        };
        [SerializeField] Mood night = new Mood
        {
            Sun = new Color(0.56f, 0.66f, 1f), Shade = new Color(0.25f, 0.25f, 0.50f), Bounce = new Color(0.10f, 0.12f, 0.20f), Rim = new Color(0.70f, 0.80f, 1f),
            Haze = new Color(0.36f, 0.32f, 0.62f), Clouds = new Color(0.46f, 0.46f, 0.78f), SunStrength = 1.32f, HazeStrength = 0.92f, Shafts = 0.10f,
        };
        [SerializeField] float hazeTop = -4f, hazeBottom = -40f, hazeNear = 40f, hazeFar = 110f;
        [SerializeField] Light sun;
        [SerializeField] Texture2D clouds, shadeMap, water;
        [SerializeField] Texture2DArray layers, bumps;
        float _night, _target;

        static readonly int CloudMap = Shader.PropertyToID("_EvCloudMap"), ShadeColor = Shader.PropertyToID("_EvShade"), RimColor = Shader.PropertyToID("_EvRim"),
            HazeColor = Shader.PropertyToID("_EvHaze"), HazeRange = Shader.PropertyToID("_EvHazeRange"), BounceColor = Shader.PropertyToID("_EvBounce"), CloudTint = Shader.PropertyToID("_EvCloudTint"),
            Layers = Shader.PropertyToID("_EvLayers"), Bumps = Shader.PropertyToID("_EvBumps"), ShadeMap = Shader.PropertyToID("_EvShadeMap"), Water = Shader.PropertyToID("_EvWater"),
            ShaftStrength = Shader.PropertyToID("_EvShafts"), Night = Shader.PropertyToID("_EvNight"),
            Tide = Shader.PropertyToID("_EvTide"), Behind = Shader.PropertyToID("_EvTideBehind"), Ahead = Shader.PropertyToID("_EvTideAhead"), Glow = Shader.PropertyToID("_EvTideGlow");

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Use(Light sunLight, Texture2D cloudMap, Texture2DArray surfaceLayers, Texture2DArray surfaceBumps, Texture2D openSky, Texture2D waterMap)
        {
            (sun, clouds, layers, bumps, shadeMap, water) = (sunLight, cloudMap, surfaceLayers, surfaceBumps, openSky, waterMap);
            Apply();
        }

        /// <summary>Day or night, at once or as a slow sweep.</summary>
        public void SetPhase(int phase, bool instant)
        {
            _target = phase;
            if (instant) { _night = _target; Blend(); }
        }

        void Update()
        {
            if (Mathf.Approximately(_night, _target)) return;
            _night = Mathf.MoveTowards(_night, _target, Time.deltaTime / Sweep);
            Blend();
        }

        void Apply()
        {
            Shader.SetGlobalTexture(CloudMap, clouds != null ? clouds : Texture2D.blackTexture);
            if (layers != null) Shader.SetGlobalTexture(Layers, layers);
            if (bumps != null) Shader.SetGlobalTexture(Bumps, bumps);
            Shader.SetGlobalTexture(ShadeMap, shadeMap != null ? shadeMap : Texture2D.whiteTexture);
            if (water != null) Shader.SetGlobalTexture(Water, water);
            Shader.SetGlobalVector(HazeRange, new Vector4(hazeTop, hazeBottom, hazeNear, hazeFar));
            GroundHeight.SendToShaders();
            Blend();
        }

        void Blend()
        {
            Mood now = Mood.Blend(day, night, Mathf.SmoothStep(0f, 1f, _night));
            Shader.SetGlobalColor(ShadeColor, now.Shade);
            Shader.SetGlobalColor(BounceColor, now.Bounce);
            Shader.SetGlobalColor(RimColor, now.Rim);
            Shader.SetGlobalColor(HazeColor, now.Haze.WithAlpha(now.HazeStrength));
            Shader.SetGlobalColor(CloudTint, now.Clouds);
            Shader.SetGlobalFloat(ShaftStrength, now.Shafts);
            Shader.SetGlobalFloat(Night, _night);
            SendWave();
            if (sun == null) return;
            sun.color = now.Sun;
            sun.intensity = now.SunStrength;
        }

        /// <summary>All the light a surface gets in a mood, roughly.</summary>
        static Color Sum(Mood mood) => mood.Sun.linear * mood.SunStrength + mood.Shade.linear;

        /// <summary>Day rises on the side of Dawn and runs east, night rises on the side of Dusk and runs west.</summary>
        void SendWave()
        {
            bool running = !Mathf.Approximately(_night, _target), dusk = _target > 0.5f;
            float gone = dusk ? _night : 1f - _night, way = dusk ? -1f : 1f;
            Shader.SetGlobalVector(Tide, new Vector4(way * Mathf.Lerp(-88f - Outside, 88f + Outside, gone), way, running ? 1f : 0f, 0f));
            if (!running) return;
            Color light = Sum(day), dark = Sum(night), now = Color.Lerp(light, dark, Mathf.SmoothStep(0f, 1f, _night));
            Color Against(Color goal) => new Color(goal.r / now.r, goal.g / now.g, goal.b / now.b);
            Shader.SetGlobalVector(Behind, Against(dusk ? dark : light));
            Shader.SetGlobalVector(Ahead, Against(dusk ? light : dark));
            Shader.SetGlobalVector(Glow, dusk ? new Color(0.62f, 0.50f, 1.7f) : new Color(1.9f, 1.15f, 0.42f));
        }
    }
}
