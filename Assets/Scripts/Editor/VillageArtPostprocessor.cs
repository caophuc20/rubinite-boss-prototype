#if UNITY_EDITOR
using UnityEditor;

/// <summary>Enforces the import settings for the village art sheets (PNGs under VillageArtSetup.SheetDir):
/// Sprite (Multiple), PPU 60, VillageArtSetup.Filter, uncompressed, no mipmaps, clamp. Slicing is done by VillageArtSetup.</summary>
public class VillageArtPostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(VillageArtSetup.SheetDir + "/") || !assetPath.EndsWith(".png")) return;
        var ti = (TextureImporter)assetImporter;
        if (!VillageArtSetup.SettingsOk(ti)) VillageArtSetup.ApplySettings(ti);
    }
}
#endif
