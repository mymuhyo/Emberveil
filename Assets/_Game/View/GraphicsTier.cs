using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Emberveil
{
    /// <summary>Low, Medium, High and Ultra graphics, applied to a runtime copy of the pipeline settings.</summary>
    public static class GraphicsTier
    {
        static UniversalRenderPipelineAsset _asset;
        static RenderPipelineAsset _original;

        /// <summary>Low draws round shadows under everyone, Medium only under minions.</summary>
        public static bool RealShadows { get; private set; } = true;
        public static bool RealMinionShadows { get; private set; } = true;

        /// <summary>How many skill lights the shaders may add up. Zero turns them off.</summary>
        public static int Lights { get; private set; }
        public static bool Ultra { get; private set; }

        public static void Apply(int tier, int frameRate)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = frameRate;
            if (_asset == null)
            {
                _original = QualitySettings.renderPipeline;
                _asset = Object.Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
                // Leaving Play mode must not destroy the copy while the renderer still holds it.
                _asset.hideFlags = HideFlags.HideAndDontSave;
                Application.quitting += Restore;
                QualitySettings.renderPipeline = _asset;
            }
            _asset.renderScale = tier == 0 ? 0.65f : tier == 1 ? 0.85f : 1f;
            _asset.msaaSampleCount = tier == 0 ? 1 : tier == 1 ? 2 : 4;
            _asset.shadowDistance = 62f;
            _asset.mainLightShadowmapResolution = tier == 3 ? 4096 : tier == 2 ? 2048 : 1024;
            _asset.supportsHDR = tier > 0;
            RealShadows = tier > 0;
            RealMinionShadows = tier > 1;
            Lights = tier == 2 ? 4 : tier == 3 ? 8 : 0;
            Ultra = tier == 3;
            Toggle("_EV_RICH", tier == 2);
            Toggle("_EV_ULTRA", Ultra);

            foreach (var detail in Object.FindObjectsByType<UltraDetail>()) detail.Show(Ultra);
            foreach (var light in Object.FindObjectsByType<Light>())
                light.shadows = tier == 0 ? LightShadows.None : tier == 1 ? LightShadows.Hard : LightShadows.Soft;
            var camera = Camera.main;
            if (camera != null) camera.GetUniversalAdditionalCameraData().renderPostProcessing = tier > 0;
        }

        static void Toggle(string keyword, bool on) { if (on) Shader.EnableKeyword(keyword); else Shader.DisableKeyword(keyword); }

        /// <summary>Puts the project's own settings back. In the Editor the copy would otherwise outlive Play mode and break the next build.</summary>
        static void Restore()
        {
            Application.quitting -= Restore;
            QualitySettings.renderPipeline = _original;
            _asset = null;
            Toggle("_EV_RICH", false);
            Toggle("_EV_ULTRA", false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _asset = null;
            _original = null;
        }
    }
}
