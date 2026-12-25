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
            if (assetPath.Contains("/terrain_")) { ImportLayers(importer); return; }
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            if (assetPath.EndsWith("leaves.png"))
            {
                // Keeps far leaves as dense as near ones when the edges are cut out.
                importer.alphaIsTransparency = importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.4f;
            }
            bool tiles = assetPath.EndsWith("clouds.png") || assetPath.EndsWith("water.png");
            importer.wrapMode = tiles || assetPath.EndsWith("cloudsea.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            // Pictures of the whole map hold measurements, and their pixels must stay where the world expects them.
            bool map = assetPath.Contains("/map_");
            if (map) { importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048; importer.textureCompression = TextureImporterCompression.CompressedHQ; }
            importer.sRGBTexture = !tiles && !map;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = map ? 2048 : 1024;
            android.format = TextureImporterFormat.ASTC_5x5;
            importer.SetPlatformTextureSettings(android);
        }

        /// <summary>The painted world surfaces: one square below the other, read by the shaders as a stack of layers.</summary>
        void ImportLayers(TextureImporter importer)
        {
            importer.textureShape = TextureImporterShape.Texture2DArray;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.flipbookColumns = 1;
            settings.flipbookRows = Layers;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.sRGBTexture = assetPath.Contains("terrain_color");
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
        }

        /// <summary>How many squares Tools/world3d/pack.py writes.</summary>
        const int Layers = 9;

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
            bool music = assetPath.Contains("music_"), place = assetPath.Contains("/amb_");
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : place ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music || place ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = 0.55f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !music;
        }
    }
}
