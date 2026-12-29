#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Builds a generated atlas from the 16 px TopDownFantasy Forest pack (Tiles/Tileset.png and Decorations/Decorations.png;
/// both are only read, their importers are left alone). Tiles: 16x16 composites of tileset cells (grass edge pieces over
/// the dirt fill, shore pieces over grass or dirt, all fully opaque) in 20 px slots with a 2 px edge extrusion; pivot
/// centre. Decorations: measured rects copied with a 2 px transparent gutter, pivot bottom-centre (trees: trunk base).
/// Imported at PPU 16 (one tile = one 1x1 Tilemap cell), Point, uncompressed, no mipmaps, FullRect. One Tile asset per
/// tile sprite (collider None). Idempotent: the PNG is only rewritten when its bytes change. All names start with "F_".
/// </summary>
public static class ForestArtSetup
{
    public const string ForestDir = "Assets/Art/TopDownFantasy_Forest_v1/TopDownFantasy-Forest";
    public const string TilesetPath = ForestDir + "/Tiles/Tileset.png";
    public const string DecoPath = ForestDir + "/Decorations/Decorations.png";
    public const string AtlasDir = SceneBuilderCommon.GeneratedDir + "/Forest";
    public const string AtlasPath = AtlasDir + "/ForestAtlas.png";
    public const string TileDir = AtlasDir + "/Tiles";
    public const float PPU = 16f;
    public const FilterMode Filter = FilterMode.Point;
    public const int AtlasSize = 512;
    const int TilePx = 16, TileSlot = 20, TilesPerRow = 25, Extrude = 2, Gap = 2, DecoTop = 48;
    const string PreviewPath = "Temp/forest_preview/atlas3x.png";

    // Tileset cells (c, r), top-down.
    static readonly Vector2Int GrassFill = new Vector2Int(1, 1), DirtFill = new Vector2Int(6, 0), WaterFill = new Vector2Int(1, 11);

    /// <summary>Corner-mask grass pieces (NW=1, NE=2, SW=4, SE=8 = dirt corners), index = mask 1..14.</summary>
    static readonly Vector2Int[] GrassPieces =
    {
        default, new Vector2Int(4, 1), new Vector2Int(3, 1), new Vector2Int(1, 0), new Vector2Int(4, 0), new Vector2Int(0, 1),
        new Vector2Int(4, 2), new Vector2Int(0, 0), new Vector2Int(3, 0), new Vector2Int(3, 2), new Vector2Int(2, 1),
        new Vector2Int(2, 0), new Vector2Int(1, 2), new Vector2Int(0, 2), new Vector2Int(2, 2),
    };

    public static readonly string[] ShoreDirs = { "NW", "N", "NE", "W", "E", "SW", "S", "SE" };
    static readonly Vector2Int[] ShoreCells =
    {
        new Vector2Int(0, 10), new Vector2Int(1, 10), new Vector2Int(2, 10), new Vector2Int(0, 11),
        new Vector2Int(2, 11), new Vector2Int(0, 12), new Vector2Int(1, 12), new Vector2Int(2, 12),
    };

    struct Deco
    {
        public string name; public RectInt rect; public Vector2 pivotPx; // rect top-down; pivot px from rect left / bottom
        public Deco(string n, int x0, int x1, int y0, int y1, float px = -1f, float py = 0f)
        {
            name = n; rect = new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            pivotPx = new Vector2(px < 0f ? rect.width * 0.5f : px, py);
        }
    }

    // Decorations.png rects (x0, x1, y0, y1 inclusive, top-down), measured from the alpha islands.
    static readonly Deco[] Decos =
    {
        new Deco("F_Bush_Big", 13, 47, 4, 30),
        new Deco("F_Bush_BigBare", 15, 45, 35, 59),
        new Deco("F_Log_Moss", 75, 114, 0, 31),
        new Deco("F_Log_Bare", 75, 113, 32, 61),
        new Deco("F_Shrub", 136, 151, 9, 22),
        new Deco("F_Shrub_Bare", 136, 151, 41, 53),
        new Deco("F_Mush_Pair", 170, 182, 10, 22),
        new Deco("F_Mush_Pair2", 170, 182, 73, 85),
        new Deco("F_Mush_Big", 203, 215, 8, 21),
        new Deco("F_Mush_Big2", 203, 215, 71, 84),
        new Deco("F_Mush_Tiny", 235, 245, 9, 22),
        new Deco("F_Tuft_A", 8, 21, 70, 91),
        new Deco("F_Tuft_B", 40, 53, 70, 91),
        new Deco("F_Cattail_A", 68, 91, 67, 93),
        new Deco("F_Cattail_B", 100, 123, 67, 93),
        new Deco("F_Pebbles", 138, 149, 110, 119),
        new Deco("F_Rock_A", 169, 183, 109, 119),
        new Deco("F_Rock_B", 200, 215, 109, 120),
        new Deco("F_Rock_C", 234, 245, 109, 118),
        new Deco("F_RockCluster_A", 163, 188, 133, 154),
        new Deco("F_RockCluster_B", 194, 220, 133, 155),
        new Deco("F_RockCluster_C", 228, 249, 133, 153),
        new Deco("F_Tree_Broadleaf", 11, 80, 143, 240, 34f, 7f),
        new Deco("F_Tree_BroadleafBare", 88, 157, 143, 236, 33f, 3f),
        new Deco("F_Tree_Conifer", 163, 200, 163, 236, 18.5f, 5f),
        new Deco("F_Tree_ConiferBare", 211, 248, 163, 232, 18.5f, 2f),
    };

    public static readonly Dictionary<string, TileBase> Tiles = new Dictionary<string, TileBase>();

    [MenuItem("Tools/Village Art/Rebuild Forest Atlas")]
    static void RebuildMenu() => EnsureAll(true);

    public static Dictionary<string, Sprite> EnsureAll() => EnsureAll(false);

    /// <summary>Tile name -> tileset cells composited bottom to top (alpha over).</summary>
    static List<KeyValuePair<string, Vector2Int[]>> TileDefs()
    {
        var d = new List<KeyValuePair<string, Vector2Int[]>>();
        void Add(string n, params Vector2Int[] cells) => d.Add(new KeyValuePair<string, Vector2Int[]>(n, cells));
        Add("F_Grass_c00", GrassFill);
        for (int m = 1; m <= 14; m++) Add("F_Grass_c" + m.ToString("00"), DirtFill, GrassPieces[m]);
        Add("F_Grass_DetA", GrassFill, new Vector2Int(5, 0));
        Add("F_Grass_DetB", GrassFill, new Vector2Int(5, 1));
        Add("F_Grass_DetC", GrassFill, new Vector2Int(5, 2));
        Vector2Int[] dirt = { DirtFill, new Vector2Int(7, 0), new Vector2Int(6, 1), new Vector2Int(7, 1), new Vector2Int(6, 2), new Vector2Int(7, 2) };
        for (int i = 0; i < dirt.Length; i++) Add("F_Dirt_" + i, DirtFill, dirt[i]);
        Vector2Int[] water = { WaterFill, new Vector2Int(6, 10), new Vector2Int(7, 10), new Vector2Int(6, 13), new Vector2Int(6, 14) };
        for (int i = 0; i < water.Length; i++) Add("F_Water_" + i, WaterFill, water[i]);
        Add("F_Water_Lily", WaterFill, new Vector2Int(7, 14));
        Add("F_Water_LilyFlower", WaterFill, new Vector2Int(7, 13));
        for (int i = 0; i < ShoreDirs.Length; i++) Add("F_ShoreG_" + ShoreDirs[i], GrassFill, ShoreCells[i]);
        for (int i = 0; i < ShoreDirs.Length; i++) Add("F_ShoreD_" + ShoreDirs[i], DirtFill, ShoreCells[i] + new Vector2Int(3, 0));
        return d;
    }

    static Dictionary<string, Sprite> EnsureAll(bool verbose)
    {
        var result = new Dictionary<string, Sprite>();
        if (!Load(TilesetPath, out var tileset, out int tw, out _) || !Load(DecoPath, out var deco, out int dw, out _)) return result;

        var atlas = new Color32[AtlasSize * AtlasSize]; // top-down
        var rects = new List<SpriteRect>();
        var defs = TileDefs();
        int notOpaque = 0;
        for (int t = 0; t < defs.Count; t++)
        {
            var px = new Color32[TilePx * TilePx];
            foreach (var c in defs[t].Value)
                for (int y = 0; y < TilePx; y++)
                    for (int x = 0; x < TilePx; x++)
                        px[y * TilePx + x] = Over(tileset[(c.y * TilePx + y) * tw + c.x * TilePx + x], px[y * TilePx + x]);
            if (px.Any(p => p.a < 255)) { notOpaque++; Debug.LogWarning("[ForestArtSetup] Tile " + defs[t].Key + " has transparent pixels."); }
            int sx = (t % TilesPerRow) * TileSlot, sy = (t / TilesPerRow) * TileSlot;
            for (int y = -Extrude; y < TilePx + Extrude; y++)
                for (int x = -Extrude; x < TilePx + Extrude; x++)
                {
                    int cx = Mathf.Clamp(x, 0, TilePx - 1), cy = Mathf.Clamp(y, 0, TilePx - 1);
                    atlas[(sy + Extrude + y) * AtlasSize + sx + Extrude + x] = px[cy * TilePx + cx];
                }
            rects.Add(MakeRect(defs[t].Key, new RectInt(sx + Extrude, sy + Extrude, TilePx, TilePx), new Vector2(0.5f, 0.5f), SpriteAlignment.Center));
        }

        // Decorations: shelf-packed (height desc) from DecoTop, 2 px gutter around each.
        int shelfX = Gap, shelfY = DecoTop, shelfH = 0;
        bool overflow = false;
        foreach (var o in Decos.OrderByDescending(o => o.rect.height).ThenBy(o => o.name, System.StringComparer.Ordinal))
        {
            int ow = o.rect.width, oh = o.rect.height;
            if (shelfX + ow + Gap > AtlasSize) { shelfX = Gap; shelfY += shelfH + Gap; shelfH = 0; }
            if (shelfY + oh > AtlasSize) { Debug.LogError("[ForestArtSetup] Atlas overflow at " + o.name); overflow = true; continue; }
            for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                    atlas[(shelfY + y) * AtlasSize + shelfX + x] = deco[(o.rect.y + y) * dw + o.rect.x + x];
            rects.Add(MakeRect(o.name, new RectInt(shelfX, shelfY, ow, oh), new Vector2(o.pivotPx.x / ow, o.pivotPx.y / oh), SpriteAlignment.Custom));
            shelfX += ow + Gap;
            shelfH = Mathf.Max(shelfH, oh);
        }

        bool pngChanged = WriteAtlas(atlas);
        bool reimported = EnsureImport(rects);
        foreach (var s in AssetDatabase.LoadAllAssetsAtPath(AtlasPath).OfType<Sprite>()) result[s.name] = s;
        int tilesChanged = EnsureTiles(defs.Select(d => d.Key), result);
        if (verbose) WritePreview(atlas);

        if (verbose || pngChanged || reimported || tilesChanged > 0 || overflow || notOpaque > 0)
            Debug.Log("[ForestArtSetup] tiles=" + defs.Count + " sprites=" + result.Count + " atlasChanged=" + pngChanged
                + " reimported=" + reimported + " tileAssetsChanged=" + tilesChanged + " packedBottom=" + (shelfY + shelfH)
                + " notOpaqueTiles=" + notOpaque);
        return result;
    }

    /// <summary>Alpha-over of src onto dst (straight alpha).</summary>
    static Color32 Over(Color32 s, Color32 d)
    {
        if (s.a == 255 || d.a == 0) return s.a == 0 ? d : s;
        if (s.a == 0) return d;
        float sa = s.a / 255f, da = d.a / 255f, oa = sa + da * (1f - sa);
        byte Mix(byte sc, byte dc) => (byte)Mathf.Clamp(Mathf.RoundToInt((sc * sa + dc * da * (1f - sa)) / oa), 0, 255);
        return new Color32(Mix(s.r, d.r), Mix(s.g, d.g), Mix(s.b, d.b), (byte)Mathf.RoundToInt(oa * 255f));
    }

    static bool Load(string path, out Color32[] px, out int w, out int h)
    {
        px = null; w = h = 0;
        if (!File.Exists(path)) { Debug.LogWarning("[ForestArtSetup] " + path + " not found."); return false; }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(path))) { Debug.LogWarning("[ForestArtSetup] Could not decode " + path); return false; }
            w = tex.width; h = tex.height;
            var raw = tex.GetPixels32(); // row 0 = bottom
            px = new Color32[w * h];
            for (int y = 0; y < h; y++) System.Array.Copy(raw, (h - 1 - y) * w, px, y * w, w);
            return true;
        }
        finally { Object.DestroyImmediate(tex); }
    }

    static SpriteRect MakeRect(string name, RectInt topDown, Vector2 pivot, SpriteAlignment align) => new SpriteRect
    {
        name = name,
        rect = new Rect(topDown.x, AtlasSize - topDown.yMax, topDown.width, topDown.height),
        alignment = align,
        pivot = pivot,
        border = Vector4.zero,
    };

    // ---------------- atlas file, importer, tiles ----------------

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static byte[] Encode(Color32[] topDown, int w, int h)
    {
        var px = new Color32[topDown.Length];
        for (int y = 0; y < h; y++) System.Array.Copy(topDown, (h - 1 - y) * w, px, y * w, w);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        try { tex.SetPixels32(px); tex.Apply(false); return tex.EncodeToPNG(); }
        finally { Object.DestroyImmediate(tex); }
    }

    /// <summary>Writes the atlas PNG only if the encoded bytes differ from the file on disk.</summary>
    static bool WriteAtlas(Color32[] atlas)
    {
        var bytes = Encode(atlas, AtlasSize, AtlasSize);
        if (File.Exists(AtlasPath) && File.ReadAllBytes(AtlasPath).SequenceEqual(bytes)) return false;
        EnsureFolder(AtlasDir);
        File.WriteAllBytes(AtlasPath, bytes);
        AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
        return true;
    }

    /// <summary>3x nearest-neighbour copy of the atlas (1536 px) on a magenta background, for inspection.</summary>
    static void WritePreview(Color32[] atlas)
    {
        const int k = 3, n = AtlasSize * k;
        var o = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var c = atlas[(y / k) * AtlasSize + x / k];
                o[y * n + x] = c.a == 0 ? new Color32(255, 0, 255, 255) : c;
            }
        Directory.CreateDirectory(Path.GetDirectoryName(PreviewPath));
        File.WriteAllBytes(PreviewPath, Encode(o, n, n));
    }

    static bool SettingsOk(TextureImporter ti)
    {
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        return ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Multiple
            && Mathf.Approximately(ti.spritePixelsPerUnit, PPU) && ti.filterMode == Filter
            && ti.textureCompression == TextureImporterCompression.Uncompressed && !ti.mipmapEnabled
            && ti.wrapMode == TextureWrapMode.Clamp && ti.alphaIsTransparency && ti.maxTextureSize == AtlasSize
            && settings.spriteMeshType == SpriteMeshType.FullRect && settings.spriteExtrude == 0;
    }

    static void ApplySettings(TextureImporter ti)
    {
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = PPU;
        ti.filterMode = Filter;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
        ti.maxTextureSize = AtlasSize;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteExtrude = 0;
        ti.SetTextureSettings(settings);
    }

    /// <summary>Applies importer settings and sprite rects (spriteIDs kept by name). True if the atlas was reimported.</summary>
    static bool EnsureImport(List<SpriteRect> wanted)
    {
        var ti = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
        if (ti == null) { Debug.LogError("[ForestArtSetup] No TextureImporter for " + AtlasPath); return false; }
        bool settingsOk = SettingsOk(ti);
        if (!settingsOk) ApplySettings(ti);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(ti);
        dp.InitSpriteEditorDataProvider();
        var existing = dp.GetSpriteRects();
        var byName = new Dictionary<string, SpriteRect>();
        foreach (var r in existing) if (!byName.ContainsKey(r.name)) byName[r.name] = r;

        bool rectsOk = existing.Length == wanted.Count;
        foreach (var r in wanted)
        {
            byName.TryGetValue(r.name, out var old);
            if (old == null || old.rect != r.rect || old.alignment != r.alignment || old.pivot != r.pivot) rectsOk = false;
            r.spriteID = old != null ? old.spriteID : GUID.Generate();
        }

        if (settingsOk && rectsOk) return false;
        if (!rectsOk)
        {
            var arr = wanted.ToArray();
            dp.SetSpriteRects(arr);
            var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null) names.SetNameFileIdPairs(arr.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            dp.Apply();
        }
        ti.SaveAndReimport();
        return true;
    }

    /// <summary>One Tile asset per tile sprite (collider None). Returns the number of created/updated assets.</summary>
    static int EnsureTiles(IEnumerable<string> names, Dictionary<string, Sprite> sprites)
    {
        EnsureFolder(TileDir);
        Tiles.Clear();
        int changed = 0;
        foreach (var name in names)
        {
            sprites.TryGetValue(name, out var sprite);
            string path = TileDir + "/" + name + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = sprite;
                tile.colliderType = Tile.ColliderType.None;
                AssetDatabase.CreateAsset(tile, path);
                changed++;
            }
            else if (tile.sprite != sprite || tile.colliderType != Tile.ColliderType.None)
            {
                tile.sprite = sprite;
                tile.colliderType = Tile.ColliderType.None;
                EditorUtility.SetDirty(tile);
                changed++;
            }
            Tiles[name] = tile;
        }
        if (changed > 0) AssetDatabase.SaveAssets();
        return changed;
    }
}
#endif
