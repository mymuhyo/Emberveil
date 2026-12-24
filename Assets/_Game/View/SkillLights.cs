using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// Soft coloured light that skills cast on the ground and on nearby units. The shaders read a short list,
    /// which is far cheaper than real lights. Runs on High and Ultra only.
    /// </summary>
    public sealed class SkillLights : MonoBehaviour
    {
        struct Entry { public Vector3 At; public float Radius, Born, Life; public Color Color; }

        const int Most = 8;
        static readonly int Places = Shader.PropertyToID("_EvLightPlaces"), Colors = Shader.PropertyToID("_EvLightColors"), Count = Shader.PropertyToID("_EvLightCount");
        static readonly Entry[] Flashes = new Entry[24], Held = new Entry[24];
        static int _nextFlash, _held;

        public CameraRig Rig;

        readonly Vector4[] _places = new Vector4[Most], _colors = new Vector4[Most];
        readonly float[] _scores = new float[Most];

        /// <summary>A light that appears at once and fades out.</summary>
        public static void Flash(Vector3 at, float radius, Color color, float life)
        {
            if (GraphicsTier.Lights == 0) return;
            Flashes[_nextFlash] = new Entry { At = at, Radius = radius, Color = color.linear * (color.a * 3.2f), Born = Time.time, Life = life };
            _nextFlash = (_nextFlash + 1) % Flashes.Length;
        }

        /// <summary>A light for this frame only, for things that move or glow all the time.</summary>
        public static void Hold(Vector3 at, float radius, Color color)
        {
            if (_held < Held.Length && GraphicsTier.Lights > 0) Held[_held++] = new Entry { At = at, Radius = radius, Color = color.linear * (color.a * 1.9f) };
        }

        public static void Clear()
        {
            _held = 0;
            System.Array.Clear(Flashes, 0, Flashes.Length);
        }

        void LateUpdate()
        {
            int most = Mathf.Min(GraphicsTier.Lights, Most), used = 0;
            for (int i = 0; i < _held; i++) Offer(Held[i], 1f, most, ref used);
            foreach (var flash in Flashes)
            {
                if (flash.Life <= 0f) continue;
                float left = 1f - (Time.time - flash.Born) / flash.Life;
                if (left > 0f) Offer(flash, left * left, most, ref used);
            }
            _held = 0;
            Shader.SetGlobalFloat(Count, used);
            if (used == 0) return;
            Shader.SetGlobalVectorArray(Places, _places);
            Shader.SetGlobalVectorArray(Colors, _colors);
        }

        /// <summary>Keeps the strongest lights near the middle of the screen.</summary>
        void Offer(Entry e, float strength, int most, ref int used)
        {
            float away = Vector3.Distance(e.At, Rig.Focus);
            if (away > 26f + e.Radius) return;
            float score = strength * e.Radius * e.Color.maxColorComponent / (4f + away);
            int slot = used;
            if (used < most) used++;
            else
            {
                slot = 0;
                for (int i = 1; i < most; i++) if (_scores[i] < _scores[slot]) slot = i;
                if (_scores[slot] >= score) return;
            }
            _scores[slot] = score;
            _places[slot] = new Vector4(e.At.x, e.At.y, e.At.z, 1f / (e.Radius * e.Radius));
            _colors[slot] = e.Color * strength;
        }

        void OnDisable() => Shader.SetGlobalFloat(Count, 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _nextFlash = 0; Clear(); }
    }
}
