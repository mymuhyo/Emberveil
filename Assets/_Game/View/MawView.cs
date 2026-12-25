using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// The lair of the boss as a living place. The outer ring of the floor and the four standing stones count down to its return,
    /// which everyone may know. The cloud below turns faster and brighter shortly before it climbs out.
    /// </summary>
    [ExecuteAlways]
    public sealed class MawView : MonoBehaviour
    {
        [SerializeField] Renderer[] runes = new Renderer[0];
        [SerializeField] Transform[] drift = new Transform[0];
        [SerializeField] Texture2D cloud;

        const float FirstWait = 180f, Wait = 170f, Stir = 6f;
        static readonly int Maw = Shader.PropertyToID("_EvMaw"), Light = Shader.PropertyToID("_EvMawColor"), Dial = Shader.PropertyToID("_EvMawDial"), CloudSea = Shader.PropertyToID("_EvCloudSea"), Night = Shader.PropertyToID("_EvNight"),
            Emission = Shader.PropertyToID("_Emission"), BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color Calm = new Color(0.52f, 0.30f, 0.92f), Hot = new Color(1.05f, 0.28f, 0.72f), Rune = new Color(0.30f, 0.85f, 1f), Anger = new Color(1f, 0.32f, 0.70f);

        MaterialPropertyBlock _block;
        Vector3[] _home;
        float _turn, _full = 1f, _stir, _heat;

        /// <summary>From 0 to 1 in the last seconds before the boss returns.</summary>
        public float Stirring => _stir;

        public void Use(Renderer[] standing, Transform[] pieces, Texture2D sea) { runes = standing; drift = pieces; cloud = sea; Remember(); Rest(); }

        void OnEnable() { Remember(); Rest(); }

        void Remember()
        {
            _home = new Vector3[drift.Length];
            for (int i = 0; i < drift.Length; i++) if (drift[i] != null) _home[i] = drift[i].position;
        }

        /// <summary>How it looks behind the menus, when no match runs.</summary>
        public void Rest()
        {
            (_full, _stir, _heat) = (1f, 0f, 0f);
            Paint();
        }

        /// <summary>Called every frame of a match. <paramref name="boss"/> is null while there is none.</summary>
        public void Show(MatchSim sim, UnitView boss, float dt)
        {
            float left = sim.CampRespawnIn(MatchSim.BossCamp);
            _full = left <= 0f ? 1f : Mathf.Clamp01(1f - left / (sim.Time + left <= FirstWait + 0.5f ? FirstWait : Wait));
            _stir = Mathf.MoveTowards(_stir, left > 0f && left < Stir ? 1f - left / Stir : 0f, dt * 1.2f);
            // Heat shows only a fight the player can see.
            _heat = Mathf.MoveTowards(_heat, boss != null && boss.Shown && !boss.Asleep && boss.Unit.Alive ? 1f : 0f, dt * 0.9f);
        }

        void Update()
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0f;
            _turn += dt * (0.045f + 0.30f * _stir + 0.10f * _heat);
            Paint();
            if (!Application.isPlaying) return;
            float t = Time.time;
            for (int i = 0; i < drift.Length; i++)
            {
                drift[i].position = _home[i] + new Vector3(Mathf.Sin(t * 0.31f + i * 1.7f) * 0.18f, Mathf.Sin(t * 0.52f + i * 2.3f) * 0.26f + _stir * (0.5f + 0.2f * Mathf.Sin(t * 9f + i)), Mathf.Cos(t * 0.27f + i) * 0.14f);
                drift[i].rotation = Quaternion.Euler(t * (5f + i) + i * 40f, t * (7f - i * 0.6f), i * 25f);
            }
        }

        void Paint()
        {
            float night = Shader.GetGlobalFloat(Night), pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (1.1f + 5f * _heat));
            if (cloud != null) Shader.SetGlobalTexture(CloudSea, cloud);
            Shader.SetGlobalVector(Maw, new Vector4(MapLayout.BossPosition.X, MapLayout.BossPosition.Y, _turn, 0f));
            Color glow = Color.Lerp(Calm, Hot, Mathf.Max(_heat, _stir * 0.7f)) * (0.85f + 0.30f * night + 1.0f * _stir + _heat * (0.25f + 0.2f * pulse));
            Shader.SetGlobalColor(Light, glow.WithAlpha(1f));
            Shader.SetGlobalVector(Dial, new Vector4(_full, 0.16f + 0.22f * night + 0.30f * Mathf.Floor(_full + 0.001f) + 0.5f * _heat + 0.3f * _stir, _heat, 0f));

            _block ??= new MaterialPropertyBlock();
            for (int i = 0; i < runes.Length; i++)
            {
                if (runes[i] == null) continue;
                // Each stone wakes when another quarter of the time has passed.
                float lit = Mathf.Clamp01((_full - (i + 1f) / runes.Length) * 40f + 1f);
                Color color = Color.Lerp(Rune, Anger, _heat);
                _block.SetColor(BaseColor, Color.Lerp(new Color(0.34f, 0.40f, 0.48f), color, lit));
                _block.SetColor(Emission, color * (lit * (0.9f + 0.35f * Mathf.Sin(Time.time * 1.6f + i * 1.5f)) + 0.05f));
                runes[i].SetPropertyBlock(_block);
                if (Application.isPlaying && lit > 0.5f && (night > 0.3f || _heat > 0.1f)) SkillLights.Hold(runes[i].bounds.center + Vector3.back * 0.5f, 4.2f, color.WithAlpha(0.30f + 0.25f * Mathf.Max(night, _heat)));
            }
        }
    }
}
