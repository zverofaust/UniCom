using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UniCom.Prototype;

[InitializeOnLoad]
public static class CelestialArtCatalogBuilder
{
    private const string Root = "Assets/Art/CelestialBodies/";
    private const string CatalogPath = "Assets/Resources/UniComCelestialArt.asset";
    private static bool building;

    static CelestialArtCatalogBuilder()
    {
        EditorApplication.delayCall += Build;
    }

    [MenuItem("UniCom/Rebuild Celestial Artwork Catalog")]
    public static void Build()
    {
        if (building || EditorApplication.isPlayingOrWillChangePlaymode) return;
        building = true;
        try
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            var catalog = AssetDatabase.LoadAssetAtPath<CelestialArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CelestialArtCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.asteroids = FolderPool(Root + "Asteroids");
            catalog.comets = FolderPool(Root + "Comets");
            catalog.classD = Pool('D');
            catalog.classH = Pool('H');
            catalog.classJ = Pool('J');
            catalog.classK = Pool('K');
            catalog.classL = Pool('L');
            catalog.classM = Pool('M');
            catalog.classO = Pool('O');
            catalog.classY = Pool('Y');
            catalog.protoplanets = Pool(GalaxyChunkPrototype.ProtoplanetClass);
            catalog.yellowDwarf = SpriteAt("Stars/Yellow_Dwarf.png");
            catalog.orangeDwarf = SpriteAt("Stars/Orange_Dwarf.png");
            catalog.redDwarf = SpriteAt("Stars/Red_Dwarf.png");
            catalog.redGiant = SpriteAt("Stars/Red_Giant.png");
            catalog.whiteDwarf = SpriteAt("Stars/White_Dwarf.png");
            catalog.neutron = SpriteAt("Stars/Neutron.png");
            catalog.protostar = SpriteAt("Stars/Protostar.png");
            catalog.blueGiant = SpriteAt("Stars/Blue_Giant.png");
            catalog.shadingMask = SpriteAt("Planets/Shading_Mask.png");
            catalog.colonyLevels = new Sprite[5];
            for (int level = 1; level <= 5; level++)
                catalog.colonyLevels[level - 1] = SpriteAt("Planets/colony_level_" + level + ".png");
            catalog.background = BackgroundAt("background");
            catalog.warpBackground = BackgroundAt("background_warp");
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }
        finally { building = false; }
    }

    private static Texture2D BackgroundAt(string name)
    {
        string path = Root + name + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        if (importer.textureType != TextureImporterType.Default || importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Sprite[] Pool(char type) => FolderPool(Root + "Planets/Class " + type);

    private static Sprite[] FolderPool(string folder)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
        var paths = new List<string>();
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                paths.Add(path);
        }
        paths.Sort(StringComparer.Ordinal);
        var sprites = new List<Sprite>();
        foreach (string path in paths)
        {
            var sprite = SpriteAtAbsolute(path);
            if (sprite != null) sprites.Add(sprite);
        }
        return sprites.ToArray();
    }

    private static Sprite SpriteAt(string relativePath) =>
        SpriteAtAbsolute(Root + relativePath);

    private static Sprite SpriteAtAbsolute(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null) return sprite;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}

public sealed class CelestialArtCatalogPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(string[] imported, string[] deleted,
        string[] moved, string[] movedFrom)
    {
        foreach (string path in imported)
            if (path.StartsWith("Assets/Art/CelestialBodies/", StringComparison.Ordinal))
            {
                EditorApplication.delayCall += CelestialArtCatalogBuilder.Build;
                return;
            }
        foreach (string path in deleted)
            if (path.StartsWith("Assets/Art/CelestialBodies/", StringComparison.Ordinal))
            {
                EditorApplication.delayCall += CelestialArtCatalogBuilder.Build;
                return;
            }
    }
}
