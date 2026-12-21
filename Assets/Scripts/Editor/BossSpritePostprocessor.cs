#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Enforces pixel-art import settings for every PNG under Assets/Art/Boss/. Slicing is done by BossSpriteSetup.</summary>
public class BossSpritePostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!IsBossSheet(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = BossSpriteSetup.PPU;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
    }

    public static bool IsBossSheet(string path)
    {
        return path.StartsWith(BossSpriteSetup.SheetDir + "/") && path.EndsWith(".png")
            && path.IndexOf('/', BossSpriteSetup.SheetDir.Length + 1) < 0; // top-level sheets only
    }
}
#endif
