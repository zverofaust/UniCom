#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace UniCom.Editor
{
    /// <summary>Keeps the main menu art at its original size and sharpness (#69).</summary>
    public sealed class MainMenuImportSettings : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/MainMenu/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
        }
    }
}
#endif
