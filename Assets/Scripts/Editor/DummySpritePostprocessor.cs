#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Enforces pixel-art import settings for the training dummy sheets (top-level PNGs in DummySpriteSetup.SheetDir).
/// Slicing is done by DummySpriteSetup.</summary>
public class DummySpritePostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!IsDummySheet(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = DummySpriteSetup.PPU;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
    }

    public static bool IsDummySheet(string path)
    {
        return path.StartsWith(DummySpriteSetup.SheetDir + "/") && path.EndsWith(".png")
            && path.IndexOf('/', DummySpriteSetup.SheetDir.Length + 1) < 0; // top-level sheets only
    }
}
#endif
