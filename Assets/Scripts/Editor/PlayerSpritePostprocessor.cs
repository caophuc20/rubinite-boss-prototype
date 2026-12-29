#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Enforces pixel-art import settings for the top-level PNGs in Assets/Player/. Slicing is done by PlayerSpriteSetup.</summary>
public class PlayerSpritePostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!IsPlayerSheet(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = PlayerSpriteSetup.PPU;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
    }

    public static bool IsPlayerSheet(string path)
    {
        return path.StartsWith(PlayerSpriteSetup.SheetDir + "/") && path.EndsWith(".png")
            && path.IndexOf('/', PlayerSpriteSetup.SheetDir.Length + 1) < 0; // top-level sheets only
    }
}
#endif
