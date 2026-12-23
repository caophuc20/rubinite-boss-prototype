#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Slices the irregular "Southeast Asian Village Pixel Tileset" sheet into named sprites. Several objects share a grass
/// strip and touch, so pure alpha-island slicing cannot separate them: each sprite has a hand-measured, disjoint seed
/// rect and its final rect is the tight alpha bounding box of the opaque pixels inside the seed. Alpha islands are still
/// computed to validate that the seeds cover the whole sheet. Pivot = bottom-centre (ground contact). Idempotent.
/// </summary>
public static class VillageArtSetup
{
    public const string SheetDir = "Assets/Art/House";
    public const string SheetPath = SheetDir + "/Southeast Asian Village Pixel Tileset.png";
    /// <summary>One shared PPU for the whole sheet: house A ~7.5 u wide, stairs ~1.5 u tall next to the 1.2 u player.</summary>
    public const float PPU = 60f;
    /// <summary>Bilinear: the art is soft-shaded with no integer texel grid, and at PPU 60 / ortho 7 a texel is 1.29 screen
    /// px, so Point filtering doubles rows unevenly (see verification-village-art.md).</summary>
    public const FilterMode Filter = FilterMode.Bilinear;
    const byte AlphaThreshold = 10;
    const int MinIslandPixels = 50;

    struct Seed
    {
        public string name; public int x0, x1, y0, y1; // sheet px, top-down, inclusive
        public Seed(string n, int ax0, int ax1, int ay0, int ay1) { name = n; x0 = ax0; x1 = ax1; y0 = ay0; y1 = ay1; }
    }

    static readonly Seed[] Seeds =
    {
        new Seed("House_A", 12, 474, 0, 330),
        new Seed("House_B", 476, 946, 0, 330),
        new Seed("House_C", 946, 1292, 55, 330),
        new Seed("House_D", 1293, 1530, 80, 330),
        new Seed("House_E", 2, 299, 338, 596),
        new Seed("House_F", 300, 596, 338, 596),
        new Seed("House_G", 597, 815, 360, 596),
        new Seed("Hut_Pot", 816, 1085, 375, 596),
        new Seed("Pavilion", 1086, 1532, 352, 596),
        new Seed("Watchtower", 6, 177, 598, 772),
        new Seed("Fence_Short", 178, 296, 598, 772),
        new Seed("Gate_Banner", 297, 452, 598, 772),
        new Seed("Fence_Section", 455, 626, 598, 772),
        new Seed("Fence_Post", 468, 490, 655, 772), // sub-slice inside Fence_Section (the only allowed overlap)
        new Seed("Rack_Fish", 627, 805, 598, 772),
        new Seed("Rack_Cloth", 812, 988, 598, 772),
        new Seed("Frame_Net", 989, 1148, 598, 772),
        new Seed("Tripod_Pot", 1149, 1253, 598, 772),
        new Seed("Stall_Market", 1254, 1410, 598, 772),
        new Seed("Post_Lantern", 1411, 1530, 598, 772),
        new Seed("Lantern_Cage", 1483, 1520, 632, 710), // sub-slice inside Post_Lantern: the hanging cage with its cap, no post
        new Seed("Boat_Large", 4, 306, 773, 869),
        new Seed("Boat_Small", 307, 476, 773, 869),
        new Seed("Basket", 477, 570, 773, 869),
        new Seed("Basket_Fish", 572, 662, 773, 869),
        new Seed("Pot_Large", 664, 752, 773, 869),
        new Seed("Pot_Medium", 758, 834, 773, 869),
        new Seed("Pot_Small", 836, 886, 773, 869),
        new Seed("Crates_Stack", 888, 975, 773, 869),
        new Seed("Pot_Jar", 976, 1040, 773, 869),
        new Seed("Crate_Long", 1041, 1140, 773, 869),
        new Seed("Bench", 1141, 1253, 773, 869),
        new Seed("WaterWheel", 1254, 1367, 773, 869),
        new Seed("Rack_Net", 1368, 1530, 773, 869),
        new Seed("Bush_Rocks", 4, 146, 870, 1015),
        new Seed("Grass_TuftA", 147, 235, 870, 1015),
        new Seed("Grass_TuftB", 236, 327, 870, 1015),
        new Seed("Rocks_ShrubA", 328, 472, 870, 1015),
        new Seed("Rocks_ShrubB", 473, 574, 870, 1015),
        new Seed("Grass_Rock", 575, 700, 870, 1015),
        new Seed("Tree_Palm", 701, 864, 870, 1015),
        new Seed("Tree_Leafy", 865, 1009, 870, 1015),
        new Seed("Fence_Garden", 1010, 1178, 870, 1015),
        new Seed("Ground_Patch", 1179, 1530, 870, 1015),
    };

    static Dictionary<string, Sprite> cache;

    [MenuItem("Tools/Village Art/Rebuild Import")]
    static void RebuildMenu()
    {
        var sprites = EnsureAll(true);
        var ti = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        Debug.Log("[VillageArtSetup] sprites=" + sprites.Count + " PPU=" + PPU + " filter=" + (ti != null ? ti.filterMode.ToString() : "?"));
    }

    public static Dictionary<string, Sprite> EnsureAll() => EnsureAll(false);

    static Dictionary<string, Sprite> EnsureAll(bool verbose)
    {
        var result = new Dictionary<string, Sprite>();
        if (!File.Exists(SheetPath))
        {
            Debug.LogWarning("[VillageArtSetup] " + SheetPath + " not found.");
            return result;
        }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(SheetPath)))
            {
                Debug.LogWarning("[VillageArtSetup] Could not decode " + SheetPath);
                return result;
            }
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32(); // row 0 = bottom
            var opaque = new bool[w * h];
            for (int i = 0; i < px.Length; i++) opaque[i] = px[i].a > AlphaThreshold;

            var rects = new List<KeyValuePair<string, Rect>>();
            foreach (var s in Seeds)
            {
                int minX = int.MaxValue, maxX = -1, minY = int.MaxValue, maxY = -1; // top-down
                for (int y = s.y0; y <= s.y1 && y < h; y++)
                {
                    int row = (h - 1 - y) * w;
                    for (int x = s.x0; x <= s.x1 && x < w; x++)
                        if (opaque[row + x]) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
                }
                if (maxX < 0) { Debug.LogWarning("[VillageArtSetup] Seed " + s.name + " has no opaque pixels."); continue; }
                rects.Add(new KeyValuePair<string, Rect>(s.name, new Rect(minX, h - 1 - maxY, maxX - minX + 1, maxY - minY + 1)));
            }
            int warnings = ValidateCoverage(opaque, w, h);
            bool reimported = EnsureImport(rects);
            if (verbose || reimported || warnings > 0)
                Debug.Log("[VillageArtSetup] seeds=" + rects.Count + " coverageWarnings=" + warnings + " reimported=" + reimported);
        }
        finally { Object.DestroyImmediate(tex); }

        foreach (var s in AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()) result[s.name] = s;
        cache = result;
        return result;
    }

    /// <summary>8-connected alpha islands; warns for every island (>= 50 px) with less than 95% of its pixels inside a seed.</summary>
    static int ValidateCoverage(bool[] opaque, int w, int h)
    {
        var inSeed = new bool[w * h];
        foreach (var s in Seeds)
            for (int y = s.y0; y <= s.y1 && y < h; y++)
            {
                int row = (h - 1 - y) * w;
                for (int x = s.x0; x <= s.x1 && x < w; x++) inSeed[row + x] = true;
            }
        var seen = new bool[w * h];
        var stack = new Stack<int>();
        int warnings = 0;
        for (int start = 0; start < opaque.Length; start++)
        {
            if (!opaque[start] || seen[start]) continue;
            int count = 0, covered = 0, minX = w, maxX = -1, minY = h, maxY = -1;
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                int x = i % w, y = i / w;
                count++;
                if (inSeed[i]) covered++;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx;
                    if (opaque[j] && !seen[j]) { seen[j] = true; stack.Push(j); }
                }
            }
            if (count >= MinIslandPixels && covered < count * 0.95f)
            {
                warnings++;
                Debug.LogWarning("[VillageArtSetup] Island x " + minX + ".." + maxX + " y(top-down) " + (h - 1 - maxY) + ".." + (h - 1 - minY)
                    + " (" + count + " px) is only " + (100f * covered / count).ToString("0.0") + "% inside the seed rects.");
            }
        }
        return warnings;
    }

    /// <summary>Importer settings shared with VillageArtPostprocessor.</summary>
    public static bool SettingsOk(TextureImporter ti)
    {
        return ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Multiple
            && Mathf.Approximately(ti.spritePixelsPerUnit, PPU) && ti.filterMode == Filter
            && ti.textureCompression == TextureImporterCompression.Uncompressed && !ti.mipmapEnabled
            && ti.wrapMode == TextureWrapMode.Clamp && ti.alphaIsTransparency && ti.maxTextureSize == 2048 && MeshOk(ti);
    }

    static bool MeshOk(TextureImporter ti)
    {
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        return settings.spriteMeshType == SpriteMeshType.Tight && settings.spriteExtrude == 1;
    }

    public static void ApplySettings(TextureImporter ti)
    {
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = PPU;
        ti.filterMode = Filter;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
        ti.maxTextureSize = 2048;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.Tight;
        settings.spriteExtrude = 1;
        ti.SetTextureSettings(settings);
    }

    /// <summary>Returns true if the importer had to be changed and the sheet was reimported.</summary>
    static bool EnsureImport(List<KeyValuePair<string, Rect>> wanted)
    {
        var ti = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (ti == null) return false;
        bool settingsOk = SettingsOk(ti);
        if (!settingsOk) ApplySettings(ti);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(ti);
        dp.InitSpriteEditorDataProvider();
        var existing = dp.GetSpriteRects();
        var byName = new Dictionary<string, SpriteRect>();
        foreach (var r in existing) if (!byName.ContainsKey(r.name)) byName[r.name] = r;

        var pivot = new Vector2(0.5f, 0f);
        bool rectsOk = existing.Length == wanted.Count;
        var rects = new SpriteRect[wanted.Count];
        for (int i = 0; i < wanted.Count; i++)
        {
            byName.TryGetValue(wanted[i].Key, out var old);
            if (old == null || old.rect != wanted[i].Value || old.alignment != SpriteAlignment.BottomCenter)
                rectsOk = false;
            rects[i] = new SpriteRect
            {
                name = wanted[i].Key,
                rect = wanted[i].Value,
                alignment = SpriteAlignment.BottomCenter,
                pivot = pivot,
                border = Vector4.zero,
                spriteID = old != null ? old.spriteID : GUID.Generate(),
            };
        }

        if (settingsOk && rectsOk) return false;
        if (!rectsOk)
        {
            dp.SetSpriteRects(rects);
            var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null) names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            dp.Apply();
        }
        ti.SaveAndReimport();
        return true;
    }

    static Sprite Get(string name)
    {
        if (cache == null || !cache.TryGetValue(name, out var s) || s == null) { EnsureAll(); cache.TryGetValue(name, out s); }
        return s;
    }

    /// <summary>Sheet x pixel (column index) -> sprite-local x in units (pivot = bottom-centre), unscaled, unflipped.</summary>
    public static float PxToLocalX(string sprite, float sheetPx)
    {
        var s = Get(sprite);
        if (s == null) return 0f;
        return (sheetPx + 0.5f - (s.rect.x + s.rect.width * 0.5f)) / PPU;
    }

    /// <summary>Sheet row (top-down) -> sprite-local y in units above the pivot (the bottom edge of the rect).</summary>
    public static float RowToLocalY(string sprite, float sheetRowTopDown)
    {
        var s = Get(sprite);
        if (s == null) return 0f;
        float bottomTopDown = s.texture.height - s.rect.y; // first row below the rect
        return (bottomTopDown - sheetRowTopDown - 0.5f) / PPU;
    }
}
#endif
