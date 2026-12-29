#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Enforces pixel-art import settings for the lightning frames in Assets/Art/VFX/VFX&lt;n&gt;/Frames/ (PSDs, GIFs and
/// sprite sheets are left alone). PPU and pivot per effect come from LightningVfxSetup.</summary>
public class LightningVfxPostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        int vfx = LightningVfxSetup.VfxIndex(assetPath);
        if (vfx < 0) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = LightningVfxSetup.PPU[vfx];
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = LightningVfxSetup.Pivot[vfx];
        s.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(s);
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
    }
}
#endif
