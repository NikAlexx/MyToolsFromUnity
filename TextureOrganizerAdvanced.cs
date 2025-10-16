#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

public class TextureOrganizerAdvanced
{
    [MenuItem("Tools/Organize Textures/With Compression Alpha (No Force, with NonDiv4 check)")]
    static void OrganizeWithCompressionNoForceNonDiv4()
    {
        OrganizeTextures(true, false);
    }

    [MenuItem("Tools/Organize Textures/With Compression Alpha (Force RGBA, with NonDiv4 check)")]
    static void OrganizeWithCompressionForceNonDiv4()
    {
        OrganizeTextures(true, true);
    }

    [MenuItem("Tools/Organize Textures/With Source Alpha (with NonDiv4 check)")]
    static void OrganizeWithSourceNonDiv4()
    {
        OrganizeTextures(false, false);
    }

    static void OrganizeTextures(bool useCompressionForAlpha, bool forceAlpha)
    {
        bool dryRun = false;  // true для теста без Move

        string sourceFolder = "Assets/Texture2D";
        if (!AssetDatabase.IsValidFolder(sourceFolder))
        {
            Debug.LogError($"Source folder '{sourceFolder}' not found. Create it first.");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { sourceFolder });
        if (guids.Length == 0)
        {
            Debug.LogWarning("No Texture2D found in " + sourceFolder);
            return;
        }

        string baseOrganized = "Assets/Organized/Textures";
        CreateFolderRecursively(baseOrganized);

        // Стандартные папки
        string stdNormalsFolder = baseOrganized + "/Normals";
        string stdDefaultTransparent = baseOrganized + "/Default_Transparent";
        string stdDefaultOpaque = baseOrganized + "/Default_Opaque";
        string stdSpritesTransparent = baseOrganized + "/Sprites_Transparent";
        string stdSpritesOpaque = baseOrganized + "/Sprites_Opaque";

        // NonDiv4 папки (третья категория)
        string nonDiv4Base = baseOrganized + "/NonDiv4";
        CreateFolderRecursively(nonDiv4Base);
        string nonDiv4NormalsFolder = nonDiv4Base + "/Normals";
        string nonDiv4DefaultTransparent = nonDiv4Base + "/Default_Transparent";
        string nonDiv4DefaultOpaque = nonDiv4Base + "/Default_Opaque";
        string nonDiv4SpritesTransparent = nonDiv4Base + "/Sprites_Transparent";
        string nonDiv4SpritesOpaque = nonDiv4Base + "/Sprites_Opaque";

        CreateFolderRecursively(stdNormalsFolder);
        CreateFolderRecursively(stdDefaultTransparent);
        CreateFolderRecursively(stdDefaultOpaque);
        CreateFolderRecursively(stdSpritesTransparent);
        CreateFolderRecursively(stdSpritesOpaque);
        CreateFolderRecursively(nonDiv4NormalsFolder);
        CreateFolderRecursively(nonDiv4DefaultTransparent);
        CreateFolderRecursively(nonDiv4DefaultOpaque);
        CreateFolderRecursively(nonDiv4SpritesTransparent);
        CreateFolderRecursively(nonDiv4SpritesOpaque);

        AssetDatabase.Refresh();

        int movedCount = 0;
        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) continue;

            try
            {
                TextureImporterType texType = importer.textureType;
                bool hasAlpha = GetHasAlpha(importer, useCompressionForAlpha);

                if (forceAlpha && texType != TextureImporterType.NormalMap)
                {
                    TextureImporterPlatformSettings platform = importer.GetPlatformTextureSettings("WebGL");
                    platform.format = TextureImporterFormat.ASTC_4x4;
                    platform.textureCompression = TextureImporterCompression.Compressed;
                    importer.SetPlatformTextureSettings(platform);
                    importer.SaveAndReimport();
                    hasAlpha = true;
                    Debug.Log($"Forced RGBA for {assetPath} (WebGL target alpha)");
                }

                // Новый чек: NonDiv4 по source dims

                importer.GetSourceTextureWidthAndHeight(out int w, out int h);
                bool isNonDiv4 = (w % 4 != 0) || (h % 4 != 0);
                Debug.Log($"Texture {System.IO.Path.GetFileName(assetPath)}: source {w}x{h}, NonDiv4: {isNonDiv4}");

                // Выбор базы по NonDiv4
                string baseFolder = isNonDiv4 ? nonDiv4Base : baseOrganized;

                string targetFolder;
                if (texType == TextureImporterType.NormalMap)
                {
                    targetFolder = isNonDiv4 ? nonDiv4NormalsFolder : stdNormalsFolder;
                }
                else if (texType == TextureImporterType.Sprite)
                {
                    targetFolder = hasAlpha ? (isNonDiv4 ? nonDiv4SpritesTransparent : stdSpritesTransparent) : (isNonDiv4 ? nonDiv4SpritesOpaque : stdSpritesOpaque);
                }
                else  // Default
                {
                    targetFolder = hasAlpha ? (isNonDiv4 ? nonDiv4DefaultTransparent : stdDefaultTransparent) : (isNonDiv4 ? nonDiv4DefaultOpaque : stdDefaultOpaque);
                }

                // Pre-check и recreate
                if (!AssetDatabase.IsValidFolder(targetFolder))
                {
                    CreateFolderRecursively(targetFolder);
                    AssetDatabase.Refresh();
                }

                string fileName = System.IO.Path.GetFileName(assetPath);
                string proposedPath = targetFolder + "/" + fileName;
                string newPath = AssetDatabase.GenerateUniqueAssetPath(proposedPath);

                Debug.Log($"Processing {fileName}: proposed={proposedPath}, generated={newPath}");

                if (string.IsNullOrEmpty(newPath))
                {
                    Debug.LogError($"Invalid newPath for {assetPath}: folder '{targetFolder}' issue. Skipping.");
                    continue;
                }

                if (dryRun)
                {
                    Debug.Log($"[DRY RUN] Would move {assetPath} to {newPath} (NonDiv4: {isNonDiv4})");
                    movedCount++;
                    continue;
                }

                string result = AssetDatabase.MoveAsset(assetPath, newPath);
                bool success = (result == "");
                if (!success)
                {
                    Debug.LogError($"Failed to move {assetPath} to {newPath}: {result}");
                }
                else
                {
                    movedCount++;
                    string method = useCompressionForAlpha ? "Compression" : "Source";
                    Debug.Log($"Moved {fileName} to {targetFolder} (Type: {texType}, Alpha: {hasAlpha} via {method}, NonDiv4: {isNonDiv4})");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Error processing {assetPath}: {e.Message} (dims: x)");
            }
        }

        AssetDatabase.Refresh();
        Debug.Log($"Organized {movedCount}/{guids.Length} textures using {(useCompressionForAlpha ? "compression format" : "source alpha")}{(forceAlpha ? " + force RGBA" : "")} with NonDiv4 check. Dry run: {dryRun}");
    }

    static bool GetHasAlpha(TextureImporter importer, bool useCompression)
    {
        if (!useCompression) return importer.DoesSourceTextureHaveAlpha();

        TextureImporterPlatformSettings platform = importer.GetPlatformTextureSettings("WebGL");
        TextureImporterFormat format = platform.format;

        var noAlphaFormats = new HashSet<TextureImporterFormat> {
            TextureImporterFormat.DXT1, TextureImporterFormat.DXT1Crunched,
            TextureImporterFormat.ETC_RGB4, TextureImporterFormat.ETC2_RGB4,
            TextureImporterFormat.RGB24, TextureImporterFormat.RGB16,
            TextureImporterFormat.R8, TextureImporterFormat.R16
        };

        if (format != TextureImporterFormat.Automatic)
        {
            return !noAlphaFormats.Contains(format);
        }

        return importer.DoesSourceTextureHaveAlpha();
    }

    static void CreateFolderRecursively(string fullPath)
    {
        if (AssetDatabase.IsValidFolder(fullPath)) return;

        string[] segments = fullPath.Split('/').Where(s => !string.IsNullOrEmpty(s)).ToArray();
        string currentPath = "Assets";

        for (int i = 1; i < segments.Length; i++)
        {
            string nextPath = currentPath + "/" + segments[i];
            if (!AssetDatabase.IsValidFolder(nextPath))
            {
                string parent = currentPath;
                string folderName = segments[i];
                string result = AssetDatabase.CreateFolder(parent, folderName);
                if (!string.IsNullOrEmpty(result))
                {
                    Debug.LogError($"Failed to create folder '{nextPath}': {result}");
                    return;
                }
                Debug.Log($"Created subfolder: {nextPath}");
            }
            currentPath = nextPath;
        }
    }
}
#endif