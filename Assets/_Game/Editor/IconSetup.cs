using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Assigns the app icon: layered for current Android versions, flat for the rest.</summary>
    public static class IconSetup
    {
        const string Folder = "Assets/_Game/Art/Icon/";

        [MenuItem("Emberveil/Set App Icon")]
        public static void Apply()
        {
            Texture2D Load(string name)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name + ".png");
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png");
            }
            Texture2D flat = Load("icon"), front = Load("icon_front"), back = Load("icon_back"), mono = Load("icon_mono");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { flat }, IconKind.Any);
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var icon in icons)
                    {
                    if (icon.maxLayerCount >= 3) icon.SetTextures(back, front, mono);
                    else if (icon.maxLayerCount == 2) icon.SetTextures(back, front);
                    else icon.SetTexture(flat);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
