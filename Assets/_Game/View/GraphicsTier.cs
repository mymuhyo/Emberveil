using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Emberveil
{
    /// <summary>Low, Medium and High graphics, applied to a runtime copy of the pipeline settings.</summary>
    public static class GraphicsTier
    {
        static UniversalRenderPipelineAsset _asset;

        public static void Apply(int tier, int frameRate)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = frameRate;
            if (_asset == null)
            {
                _asset = Object.Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
                QualitySettings.renderPipeline = _asset;
            }
            _asset.renderScale = tier == 0 ? 0.65f : tier == 1 ? 0.85f : 1f;
            _asset.msaaSampleCount = tier == 0 ? 1 : tier == 1 ? 2 : 4;
            _asset.shadowDistance = 62f;
            _asset.mainLightShadowmapResolution = tier == 2 ? 2048 : 1024;
            _asset.supportsHDR = tier > 0;

            foreach (var light in Object.FindObjectsByType<Light>())
                light.shadows = tier == 0 ? LightShadows.None : tier == 1 ? LightShadows.Hard : LightShadows.Soft;
            var camera = Camera.main;
            if (camera != null) camera.GetUniversalAdditionalCameraData().renderPostProcessing = tier > 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (_asset != null) QualitySettings.renderPipeline = null;
            _asset = null;
        }
    }
}
