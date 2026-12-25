using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil
{
    /// <summary>Detail that only the Ultra setting draws: the short grass, and the shadows of small stones and plants.</summary>
    public sealed class UltraDetail : MonoBehaviour
    {
        [SerializeField] GameObject meadow;
        [SerializeField] MeshRenderer[] small;

        public void Use(GameObject meadow, MeshRenderer[] small) { this.meadow = meadow; this.small = small; }

        public void Show(bool on)
        {
            meadow.SetActive(on);
            foreach (var renderer in small) renderer.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
