#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace UniCom.Prototype.Editor
{
    // Source logos stay in Assets/Art/Logos. Unity Resources cannot load
    // assets outside a Resources directory, so mirror them for player builds.
    [InitializeOnLoad]
    internal sealed class StationLogoResourceSync : AssetPostprocessor
    {
        private const string SourceFolder = "Assets/Art/Logos";
        private const string TargetFolder = "Assets/Resources/StationLogos";
        private static bool syncing;

        static StationLogoResourceSync()
        {
            EditorApplication.delayCall += Sync;
        }

        private static void OnPostprocessAllAssets(string[] importedAssets,
            string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (syncing) return;
            if (ContainsLogoPath(importedAssets) || ContainsLogoPath(deletedAssets) ||
                ContainsLogoPath(movedAssets) || ContainsLogoPath(movedFromAssetPaths))
                EditorApplication.delayCall += Sync;
        }

        private static bool ContainsLogoPath(string[] paths)
        {
            foreach (string path in paths)
                if (path.StartsWith(SourceFolder + "/", StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static void Sync()
        {
            if (syncing || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (!syncing) EditorApplication.delayCall += Sync;
                return;
            }
            syncing = true;
            try
            {
                if (!AssetDatabase.IsValidFolder(SourceFolder)) return;
                if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                    AssetDatabase.CreateFolder("Assets", "Resources");
                if (!AssetDatabase.IsValidFolder(TargetFolder))
                    AssetDatabase.CreateFolder("Assets/Resources", "StationLogos");

                string[] guids = AssetDatabase.FindAssets("t:Texture2D",
                    new[] { SourceFolder });
                foreach (string guid in guids)
                {
                    string source = AssetDatabase.GUIDToAssetPath(guid);
                    if (!source.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                    string destination = TargetFolder + "/" +
                        System.IO.Path.GetFileName(source);
                    // Copy only when the source has changed; preserve stable
                    // Resources asset GUIDs across editor reloads.
                    bool copy = !System.IO.File.Exists(destination) ||
                        System.IO.File.GetLastWriteTimeUtc(source) >
                        System.IO.File.GetLastWriteTimeUtc(destination);
                    if (!copy) continue;
                    if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(destination) != null)
                        AssetDatabase.DeleteAsset(destination);
                    if (!AssetDatabase.CopyAsset(source, destination))
                        Debug.LogWarning("UniCom: could not mirror station logo " + source);
                }
            }
            finally
            {
                syncing = false;
            }
        }
    }
}
#endif
