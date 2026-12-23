using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Import settings for the art folders, chosen by path so new files need no manual setup.</summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        const string Models = "Assets/_Game/Art/Models/", Textures = "Assets/_Game/Art/Textures/";
        static readonly string[] Looping = { "Idle", "Running", "Walking", "Blocking", "Spinning", "Spellcasting", "Cheering", "Aiming" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Models)) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.meshCompression = ModelImporterMeshCompression.Low;
            importer.isReadable = false;

            bool character = assetPath.StartsWith(Models + "Characters/"), animation = assetPath.StartsWith(Models + "Animations/");
            importer.animationType = character || animation ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.importAnimation = animation;
            if (animation) importer.animationCompression = ModelImporterAnimationCompression.Optimal;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Models + "Animations/")) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.loopTime = System.Array.Exists(Looping, clip.name.Contains) && !clip.name.Contains("Pose");
            }
            importer.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Textures)) return;
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ASTC_5x5;
            importer.SetPlatformTextureSettings(android);
        }
    }
}
