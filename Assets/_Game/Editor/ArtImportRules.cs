using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Import settings for the art folders, chosen by path so new files need no manual setup.</summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        const string Models = "Assets/_Game/Art/Models/", Textures = "Assets/_Game/Art/Textures/",
            Icons = "Assets/_Game/Resources/Icons/", Portraits = "Assets/_Game/Resources/Portraits/", Audio = "Assets/_Game/Resources/Audio/";
        static readonly string[] Looping = { "Idle", "Running", "Walking", "Blocking", "Spinning", "Spellcasting", "Cheering", "Aiming" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Models)) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.meshCompression = ModelImporterMeshCompression.Low;
            importer.isReadable = false;
            // Weapons are small on screen, so they drop to simpler shapes with distance.
            importer.generateMeshLods = assetPath.StartsWith(Models + "Weapons/");

            bool character = assetPath.StartsWith(Models + "Characters/"), animation = assetPath.StartsWith(Models + "Animations/");
            importer.animationType = character || animation ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.importAnimation = animation;
            if (animation) importer.animationCompression = ModelImporterAnimationCompression.Optimal;
        }

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(Models + "Weapons/")) return;
            foreach (var part in model.GetComponentsInChildren<MeshFilter>()) SmoothNormals.Store(part.sharedMesh);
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
            if (assetPath.StartsWith(Icons) || assetPath.StartsWith(Portraits)) { ImportSprite((TextureImporter)assetImporter); return; }
            if (!assetPath.StartsWith(Textures)) return;
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            bool tiles = assetPath.EndsWith("clouds.png") || assetPath.EndsWith("ground.png");
            importer.wrapMode = tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.sRGBTexture = !tiles;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ASTC_5x5;
            importer.SetPlatformTextureSettings(android);
        }

        void ImportSprite(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            // These three stretch, so their corners keep a fixed size.
            if (assetPath.Contains("shape_round") || assetPath.Contains("shape_outline") || assetPath.Contains("shape_button")) importer.spriteBorder = Vector4.one * 60f;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            android.format = TextureImporterFormat.ASTC_4x4;
            importer.SetPlatformTextureSettings(android);
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Audio)) return;
            var importer = (AudioImporter)assetImporter;
            bool music = assetPath.Contains("music_");
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = 0.55f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !music;
        }
    }
}
