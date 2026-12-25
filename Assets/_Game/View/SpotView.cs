using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// A watch stone, a spring or a rune circle in the world. It shows what the player's team knows, not more:
    /// a spring an unseen enemy drank from still looks full.
    /// </summary>
    public sealed class SpotView : MonoBehaviour
    {
        [SerializeField] int index;
        [SerializeField] SpotKind kind;
        [SerializeField] Transform gem;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_Emission"), Full = Shader.PropertyToID("_Full");
        static readonly Color Asleep = new Color(0.72f, 0.74f, 0.82f), Water = new Color(0.16f, 0.78f, 0.72f), Unknown = new Color(0.85f, 0.88f, 1f);

        Material _material;
        Vector3 _home;
        float _shown, _spin;
        Color _color;

        public int Index => index;
        public SpotKind Kind => kind;
        /// <summary>True while it can be used, as far as the player knows.</summary>
        public bool Ready { get; private set; }
        public Color Color => _color;

        public void Set(int number, SpotKind what, Transform part) => (index, kind, gem) = (number, what, part);

        public static Color ColorOf(RuneKind rune) => rune switch { RuneKind.Swift => Palette.Gale, RuneKind.Fury => Palette.Cinder, RuneKind.Ward => Palette.Frost, _ => Palette.Shadow };

        void Awake()
        {
            var renderer = gem.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material = new Material(renderer.sharedMaterial);
            _home = gem.localPosition;
            _spin = index * 40f;
            Rest();
        }

        void OnDestroy() => Destroy(_material);

        /// <summary>How it looks behind the menus, when no match runs.</summary>
        public void Rest()
        {
            Ready = kind == SpotKind.Spring;
            Pose(1f, kind == SpotKind.Spring ? Water : Asleep, 0.6f, 0f);
            gem.gameObject.SetActive(kind != SpotKind.Rune);
        }

        /// <param name="viewer">The player's team, or -1 for someone who sees everything.</param>
        public void Show(Spot spot, int viewer, float time, float dt)
        {
            float readyAt = viewer < 0 ? spot.ReadyAt : spot.KnownReadyAt[viewer];
            Ready = kind == SpotKind.Stone || time >= readyAt;
            switch (kind)
            {
                case SpotKind.Stone:
                    Color owner = spot.Owner < 0 ? Asleep : Palette.Team(spot.Owner);
                    // While it turns, the other colour flickers in and the eye rises out of its claws.
                    Color color = spot.Claim > 0f ? Color.Lerp(owner, Palette.Team(spot.Claimer), spot.Claim * (0.75f + 0.25f * Mathf.Sin(Time.time * 22f))) : owner;
                    _spin += dt * (spot.Owner < 0 ? 14f : 42f) + dt * 360f * spot.Claim;
                    Pose(1f, color, spot.Owner < 0 ? 0.35f : time < spot.SealedUntil ? 1.9f : 1.2f, 0.32f * spot.Claim);
                    break;
                case SpotKind.Spring:
                    // The water rises slowly back to the rim, so one look tells how long it will take.
                    float full = Ready ? 1f : 0.85f * Mathf.Clamp01(1f - (readyAt - time) / MatchSim.SpringTime);
                    _shown = Mathf.MoveTowards(_shown, full, dt * 1.5f);
                    Pose(1f, Color.Lerp(Water * 0.45f, Water, _shown), Ready ? 1.3f + 0.3f * Mathf.Sin(Time.time * 2.4f) : 0.15f, 0.22f * (_shown - 1f));
                    _material.SetFloat(Full, Ready ? _shown : 0.35f * _shown);
                    break;
                default:
                    _shown = Mathf.MoveTowards(_shown, Ready ? 1f : 0f, dt * 2f);
                    gem.gameObject.SetActive(_shown > 0.01f);
                    _spin += dt * 70f;
                    Pose(Mathf.SmoothStep(0f, 1f, _shown), viewer < 0 || spot.KnowsRune[viewer] ? ColorOf(spot.Rune) : Unknown, 1.8f, 0.12f * Mathf.Sin(Time.time * 2f + index) - 1.6f * (1f - _shown));
                    break;
            }
        }

        void Pose(float size, Color color, float light, float lift)
        {
            _color = color;
            gem.localPosition = _home + Vector3.up * lift;
            gem.localScale = Vector3.one * Mathf.Max(0.001f, size);
            if (kind != SpotKind.Spring) gem.localRotation = Quaternion.Euler(0f, _spin, 0f);
            _material.SetColor(BaseColor, color);
            _material.SetColor(Emission, color * light);
        }
    }
}
