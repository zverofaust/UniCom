#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
namespace UniCom.Prototype
{
    public sealed class GateFolderCatalogueBuilder : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report)
        {
            const string root="Assets/Resources/";
            var folders=AssetDatabase.GetSubFolders(root+"Gates");
            Array.Sort(folders,StringComparer.Ordinal);
            for(int i=0;i<folders.Length;i++) folders[i]=folders[i].Substring(root.Length);
            const string path=root+"GateFolderCatalogue.txt";
            File.WriteAllText(path,string.Join("\n",folders));
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
#endif
