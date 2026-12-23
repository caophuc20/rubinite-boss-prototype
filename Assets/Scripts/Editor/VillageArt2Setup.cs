#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Builds a repacked atlas from the "Pixel Art Riverside Village Tileset" sheet (sheet 2; the sheet itself is only read).
/// Objects: 8-connected alpha islands; an island goes wholly to a seed holding >= 95% of it, otherwise each pixel goes to
/// the first seed (table order) whose rects contain it, so touching/overlapping objects separate cleanly. Only assigned
/// pixels are copied (prefix R_, pivot bottom-centre). Tiles: 60x60 ground tiles cross-faded to wrap, alpha 255, flip
/// variants, 16-mask Dirt/Cobble autotiles with a grass band, shore and corner tiles (pivot centre, 2 px extruded slots).
/// Imported at the sheet-1 PPU and filter, FullRect. One Tile asset per tile sprite. Idempotent.
/// </summary>
public static class VillageArt2Setup
{
    public const string SheetPath = VillageArtSetup.SheetDir + "/Pixel Art Riverside Village Tileset.png";
    public const string AtlasDir = SceneBuilderCommon.GeneratedDir + "/Riverside";
    public const string AtlasPath = AtlasDir + "/RiversideAtlas.png";
    public const string TileDir = AtlasDir + "/Tiles";
    public const float PPU = VillageArtSetup.PPU;
    public const FilterMode Filter = VillageArtSetup.Filter;
    public const int TilePx = 60;
    public const int Fade = 12;
    public const int AtlasSize = 2048;
    const byte AlphaThreshold = 10;
    const int TileSlot = 64, TilesPerRow = 16, Gap = 2;
    const int TileRegion = 410; // tile grid x 0..410, y 0..410: skipped unless a seed claims the island
    const int ReportIslandPixels = 400;
    const string PreviewDir = "Temp/TilesPlan";

    struct Seed
    {
        public string name; public RectInt[] rects; // sheet px, top-down; RectInt from inclusive x0..x1 / y0..y1
        public Seed(string n, params int[] r)
        {
            name = n;
            rects = new RectInt[r.Length / 4];
            for (int i = 0; i < rects.Length; i++)
                rects[i] = new RectInt(r[i * 4], r[i * 4 + 2], r[i * 4 + 1] - r[i * 4] + 1, r[i * 4 + 3] - r[i * 4 + 2] + 1);
        }
        public bool Contains(int x, int y)
        {
            foreach (var r in rects) if (x >= r.x && x < r.xMax && y >= r.y && y < r.yMax) return true;
            return false;
        }
    }

    // Seed(name, x0, x1, y0, y1 [, x0, x1, y0, y1 ...]); table order = priority for touching objects.
    static readonly Seed[] Seeds =
    {
        // buildings
        new Seed("R_House_Large1", 416, 704, 0, 224),
        new Seed("R_Pole_Banner", 705, 752, 35, 224),
        new Seed("R_House_TwoStorey", 755, 1091, 0, 238), // Medium3 roof tip starts at row 240
        new Seed("R_Gazebo", 1234, 1343, 158, 210, 1234, 1322, 211, 285), // roof over Medium1's posts; railing ends at x 1318
        new Seed("R_House_Medium1", 1092, 1322, 0, 222),
        new Seed("R_House_Small", 1326, 1524, 0, 160),
        new Seed("R_Gate_Small", 1323, 1372, 211, 290), // little gate between the gazebo and the long-roof hut
        new Seed("R_Hut_LongRoof", 1350, 1529, 160, 290),
        new Seed("R_House_Large2", 410, 716, 226, 412),
        new Seed("R_House_Medium3", 718, 902, 228, 422),
        new Seed("R_Hut_Cloth", 900, 1026, 240, 422),
        new Seed("R_Roof_Only", 1026, 1162, 235, 330),
        new Seed("R_Hut_Tall", 1148, 1280, 238, 424),
        new Seed("R_Palm", 1280, 1366, 290, 424),
        new Seed("R_Tree_Small", 1366, 1450, 285, 424),
        new Seed("R_Watchtower", 1452, 1530, 290, 428),
        // nature, ground decals
        new Seed("R_Tree_Grove", 8, 192, 408, 597),
        new Seed("R_Palm_Fern", 184, 335, 408, 598),
        new Seed("R_Fence_PicketA", 422, 452, 416, 510), // before R_Palm_Rocks: its island lies inside the palm's rect
        new Seed("R_Fence_PicketB", 456, 516, 416, 510),
        new Seed("R_Fence_PicketC", 518, 560, 416, 510),
        new Seed("R_Fence_PicketD", 561, 620, 416, 510),
        new Seed("R_Palm_Rocks", 294, 458, 408, 598),
        new Seed("R_Bush_Round", 8, 78, 598, 668),
        new Seed("R_Bush_Flower", 148, 224, 600, 666),
        new Seed("R_Lotus_Plant", 224, 314, 600, 669),
        new Seed("R_Bush_Rocks", 314, 452, 598, 666), // the fern bushes from x 453 belong to the boulder island
        new Seed("R_Ground_Sand", 6, 130, 668, 744),
        new Seed("R_Bush_A", 136, 194, 670, 736),
        new Seed("R_Bush_B", 198, 260, 670, 738),
        new Seed("R_LilyPads", 265, 336, 678, 740),
        new Seed("R_Lily_Flowers", 334, 424, 666, 754),
        new Seed("R_Boulders", 426, 518, 672, 752),
        new Seed("R_Fern_Small", 84, 150, 600, 668),
        new Seed("R_Hedge_Flower", 12, 86, 964, 1006),
        new Seed("R_Bush_FlowerTree", 92, 234, 928, 1012),
        new Seed("R_Wall_Mossy", 238, 354, 948, 1012),
        new Seed("R_Wall_Boulder", 408, 514, 950, 1012),
        new Seed("R_Fence_Palisade", 562, 724, 953, 1012),
        new Seed("R_Bush_C", 728, 796, 955, 1012), // fence piece above ends at row 951
        new Seed("R_Wall_StoneA", 858, 972, 958, 1012),
        new Seed("R_Wall_StoneB", 973, 1082, 958, 1012),
        new Seed("R_Wall_StoneC", 1084, 1272, 958, 1012),
        new Seed("R_Bridge", 1288, 1528, 948, 1014), // stumps above end at row 947
        // fences, gates, waterfront, props
        new Seed("R_Fence_Rail", 632, 710, 426, 510),
        new Seed("R_Gate_Banner2", 712, 830, 426, 544),
        new Seed("R_Rack_FishLong", 955, 1134, 436, 544),
        new Seed("R_Net_Hanging", 1240, 1310, 434, 574, 1214, 1239, 550, 574),
        new Seed("R_Rack_FishSmall", 1310, 1432, 438, 542),
        new Seed("R_Frame_Hammock", 1434, 1530, 442, 542),
        new Seed("R_Dock_Rail", 452, 625, 515, 600),
        new Seed("R_Dock_Walk", 626, 726, 515, 672), // incl. the side panel at x 628..655
        new Seed("R_Dock_Head", 566, 640, 600, 668),
        new Seed("R_Dock_Stairs", 725, 815, 582, 670),
        new Seed("R_Boardwalk", 832, 1138, 540, 634),
        new Seed("R_Boat_Covered", 1355, 1530, 538, 612),
        new Seed("R_Boat_Canoe", 1152, 1185, 570, 600, 1186, 1362, 570, 615), // net corner touches at (1158, 607)
        new Seed("R_Net_Big", 1152, 1304, 601, 720),
        new Seed("R_Boat_CoveredLarge", 1305, 1528, 616, 712),
        new Seed("R_Boat_Long", 848, 1062, 624, 680),
        new Seed("R_Boat_Small", 1046, 1176, 650, 696), // keeps clear of the small table at x <= 1045
        new Seed("R_Barrel_Fish", 903, 978, 752, 834),
        new Seed("R_Shield_Round", 1156, 1206, 696, 746),
        new Seed("R_Shield_Woven", 1462, 1522, 718, 772),
        new Seed("R_Banner_Red", 1205, 1258, 730, 850),
        new Seed("R_Banner_Cloth", 1259, 1308, 730, 850),
        new Seed("R_Spears", 1312, 1398, 718, 894),
        new Seed("R_Rack_Weapon", 1400, 1454, 718, 892),
        new Seed("R_Stall_Baskets", 895, 1026, 830, 950),
        new Seed("R_Rack_FishVert", 1032, 1172, 830, 950),
        new Seed("R_Crate_Big", 806, 884, 832, 890),
        new Seed("R_Basket_ProduceA", 119, 168, 809, 858), // hanging cloth above ends at row 807
        new Seed("R_Basket_ProduceB", 185, 217, 804, 808, 172, 219, 809, 858), // produce top between the stand legs
        new Seed("R_Basket_ProduceC", 221, 274, 809, 858),
        new Seed("R_Sack", 694, 740, 848, 900),
        new Seed("R_Pot_Big", 565, 636, 680, 754),
        new Seed("R_Bench2", 350, 430, 812, 866),
    };

    // ---------------- tile sources (sheet px, top-down, x, y, w, h) ----------------
    static readonly RectInt SrcGrassA = new RectInt(117, 118, 72, 72);
    static readonly RectInt SrcGrassB = new RectInt(117, 12, 72, 72);
    static readonly RectInt SrcWater = new RectInt(18, 318, 72, 72);
    static readonly RectInt SrcSand = new RectInt(220, 318, 72, 72); // rows 369..373 (a full-width crack) are skipped
    const int SandSkipRow = 369, SandSkipRows = 5;
    static readonly RectInt SrcSoil = new RectInt(322, 318, 72, 72);
    static readonly RectInt SrcDirt = new RectInt(23, 124, 72, 72);   // least grass in r1c0; its grass streak falls in the fade zone
    static readonly RectInt SrcCobble = new RectInt(322, 118, 72, 72);
    static readonly RectInt SrcBand = new RectInt(11, 18, 30, 72);   // r0c0, column 0 = grass side
    static readonly RectInt SrcShore = new RectInt(17, 213, 72, 60); // r2c0 sand / foam / water
    const float CornerRadius = 40f; // px, convex shore corner (built from the Shore_N profile so its edges match)
    public const int MaskN = 1, MaskE = 2, MaskS = 4, MaskW = 8;

    static Dictionary<string, Sprite> cache;
    static readonly Dictionary<string, RectInt> sourceRects = new Dictionary<string, RectInt>();
    public static readonly Dictionary<string, TileBase> Tiles = new Dictionary<string, TileBase>();

    [MenuItem("Tools/Village Art/Rebuild Riverside Atlas")]
    static void RebuildMenu()
    {
        var sprites = EnsureAll(true);
        Debug.Log("[VillageArt2Setup] sprites=" + sprites.Count + " tiles=" + Tiles.Count + " PPU=" + PPU + " filter=" + Filter);
    }

    public static Dictionary<string, Sprite> EnsureAll() => EnsureAll(false);

    static Dictionary<string, Sprite> EnsureAll(bool verbose)
    {
        var result = new Dictionary<string, Sprite>();
        if (!LoadSheet(out var sheet, out int w, out int h)) return result;

        var objects = SliceObjects(sheet, w, h, out string sliceReport, out int emptySeeds);
        var tiles = BuildTiles(sheet, w);

        // Pack: tiles in 64x64 slots from the top-left, objects shelf-packed below (height desc).
        var atlas = new Color32[AtlasSize * AtlasSize]; // top-down
        var rects = new List<SpriteRect>();
        long usedPx = 0;
        for (int i = 0; i < tiles.Count; i++)
        {
            int sx = (i % TilesPerRow) * TileSlot, sy = (i / TilesPerRow) * TileSlot;
            for (int y = -2; y < TilePx + 2; y++)
            for (int x = -2; x < TilePx + 2; x++)
            {
                int cx = Mathf.Clamp(x, 0, TilePx - 1), cy = Mathf.Clamp(y, 0, TilePx - 1);
                atlas[(sy + 2 + y) * AtlasSize + sx + 2 + x] = tiles[i].Value[cy * TilePx + cx];
            }
            rects.Add(MakeRect(tiles[i].Key, new RectInt(sx + 2, sy + 2, TilePx, TilePx), SpriteAlignment.Center));
            usedPx += TileSlot * TileSlot;
        }
        int tileRows = (tiles.Count + TilesPerRow - 1) / TilesPerRow;
        int shelfX = 0, shelfY = tileRows * TileSlot + Gap, shelfH = 0;
        bool overflow = false;
        foreach (var o in objects.OrderByDescending(o => o.rect.height).ThenBy(o => o.name, System.StringComparer.Ordinal))
        {
            int ow = o.rect.width, oh = o.rect.height;
            if (shelfX + ow > AtlasSize) { shelfX = 0; shelfY += shelfH + Gap; shelfH = 0; }
            if (shelfY + oh > AtlasSize || ow > AtlasSize)
            {
                Debug.LogError("[VillageArt2Setup] Atlas overflow: " + o.name + " (" + ow + "x" + oh + ") does not fit in " + AtlasSize + "x" + AtlasSize + ".");
                overflow = true;
                continue;
            }
            for (int y = 0; y < oh; y++)
                System.Array.Copy(o.pixels, y * ow, atlas, (shelfY + y) * AtlasSize + shelfX, ow);
            rects.Add(MakeRect(o.name, new RectInt(shelfX, shelfY, ow, oh), SpriteAlignment.BottomCenter));
            usedPx += (long)ow * oh;
            shelfX += ow + Gap;
            shelfH = Mathf.Max(shelfH, oh);
        }

        bool pngChanged = WriteAtlas(atlas);
        bool reimported = EnsureImport(rects, pngChanged);
        foreach (var s in AssetDatabase.LoadAllAssetsAtPath(AtlasPath).OfType<Sprite>()) result[s.name] = s;
        int tilesChanged = EnsureTiles(tiles.Select(t => t.Key), result);
        cache = result;

        if (verbose || pngChanged || reimported || tilesChanged > 0 || overflow)
            Debug.Log("[VillageArt2Setup] seeds=" + Seeds.Length + " objects=" + objects.Count + " tiles=" + tiles.Count
                + " atlasFill=" + (100.0 * usedPx / ((long)AtlasSize * AtlasSize)).ToString("0.0") + "% packedBottom=" + (shelfY + shelfH)
                + " emptySeeds=" + emptySeeds + " pngChanged=" + pngChanged + " reimported=" + reimported + " tileAssetsChanged=" + tilesChanged
                + (verbose ? "\n" + sliceReport : ""));
        return result;
    }

    static bool LoadSheet(out Color32[] sheet, out int w, out int h)
    {
        sheet = null; w = h = 0;
        if (!File.Exists(SheetPath)) { Debug.LogWarning("[VillageArt2Setup] " + SheetPath + " not found."); return false; }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(SheetPath))) { Debug.LogWarning("[VillageArt2Setup] Could not decode " + SheetPath); return false; }
            w = tex.width; h = tex.height;
            var px = tex.GetPixels32(); // row 0 = bottom
            sheet = new Color32[w * h];
            for (int y = 0; y < h; y++) System.Array.Copy(px, (h - 1 - y) * w, sheet, y * w, w);
            return true;
        }
        finally { Object.DestroyImmediate(tex); }
    }

    static SpriteRect MakeRect(string name, RectInt topDown, SpriteAlignment align)
    {
        return new SpriteRect
        {
            name = name,
            rect = new Rect(topDown.x, AtlasSize - topDown.yMax, topDown.width, topDown.height),
            alignment = align,
            pivot = align == SpriteAlignment.Center ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 0f),
            border = Vector4.zero,
        };
    }

    // ---------------- objects ----------------

    class SlicedObject { public string name; public RectInt rect; public Color32[] pixels; }

    static List<SlicedObject> SliceObjects(Color32[] sheet, int w, int h, out string report, out int emptySeeds)
    {
        var owner = new int[w * h];
        for (int i = 0; i < owner.Length; i++) owner[i] = -1;
        var seen = new bool[w * h];
        var island = new List<int>();
        var stack = new Stack<int>();
        var counts = new int[Seeds.Length];
        var sb = new System.Text.StringBuilder();
        int partial = 0;
        for (int start = 0; start < sheet.Length; start++)
        {
            if (sheet[start].a <= AlphaThreshold || seen[start]) continue;
            island.Clear();
            seen[start] = true;
            stack.Push(start);
            int minX = w, maxX = -1, minY = h, maxY = -1;
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                island.Add(i);
                int x = i % w, y = i / w;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx;
                    if (sheet[j].a > AlphaThreshold && !seen[j]) { seen[j] = true; stack.Push(j); }
                }
            }
            System.Array.Clear(counts, 0, counts.Length);
            foreach (int i in island)
                for (int s = 0; s < Seeds.Length; s++) if (Seeds[s].Contains(i % w, i / w)) counts[s]++;
            int whole = -1;
            for (int s = 0; s < Seeds.Length; s++) if (counts[s] >= island.Count * 0.95f) { whole = s; break; }
            bool inTileRegion = maxX <= TileRegion && maxY <= TileRegion;
            int assigned = 0;
            if (whole >= 0) { foreach (int i in island) owner[i] = whole; assigned = island.Count; }
            else if (!inTileRegion)
                foreach (int i in island)
                    for (int s = 0; s < Seeds.Length; s++)
                        if (Seeds[s].Contains(i % w, i / w)) { owner[i] = s; assigned++; break; }
            if (island.Count >= ReportIslandPixels && assigned < island.Count * 0.95f)
            {
                partial++;
                sb.Append("  island x " + minX + ".." + maxX + " y " + minY + ".." + maxY + " (" + island.Count + " px) "
                    + (100f * assigned / island.Count).ToString("0") + "% assigned" + (inTileRegion ? " (tile grid)" : "") + "\n");
            }
        }

        var minXs = new int[Seeds.Length]; var maxXs = new int[Seeds.Length]; var minYs = new int[Seeds.Length]; var maxYs = new int[Seeds.Length];
        var px = new int[Seeds.Length];
        for (int s = 0; s < Seeds.Length; s++) { minXs[s] = minYs[s] = int.MaxValue; maxXs[s] = maxYs[s] = -1; }
        for (int i = 0; i < owner.Length; i++)
        {
            int s = owner[i];
            if (s < 0) continue;
            int x = i % w, y = i / w;
            px[s]++;
            if (x < minXs[s]) minXs[s] = x; if (x > maxXs[s]) maxXs[s] = x; if (y < minYs[s]) minYs[s] = y; if (y > maxYs[s]) maxYs[s] = y;
        }

        var list = new List<SlicedObject>();
        sourceRects.Clear();
        emptySeeds = 0;
        var seedReport = new System.Text.StringBuilder("  seeds (name src x/y/w/h px):");
        for (int s = 0; s < Seeds.Length; s++)
        {
            if (px[s] == 0) { emptySeeds++; Debug.LogWarning("[VillageArt2Setup] Seed " + Seeds[s].name + " has no pixels."); continue; }
            var r = new RectInt(minXs[s], minYs[s], maxXs[s] - minXs[s] + 1, maxYs[s] - minYs[s] + 1);
            var pixels = new Color32[r.width * r.height];
            for (int y = 0; y < r.height; y++)
            for (int x = 0; x < r.width; x++)
            {
                int i = (r.y + y) * w + r.x + x;
                if (owner[i] == s) pixels[y * r.width + x] = sheet[i];
            }
            sourceRects[Seeds[s].name] = r;
            list.Add(new SlicedObject { name = Seeds[s].name, rect = r, pixels = pixels });
            seedReport.Append(" " + Seeds[s].name + " " + r.x + "/" + r.y + "/" + r.width + "/" + r.height + " " + px[s]);
        }
        report = seedReport + "\n  islands >= " + ReportIslandPixels + " px less than 95% assigned: " + partial + "\n" + sb;
        return list;
    }

    // ---------------- tiles ----------------

    static List<KeyValuePair<string, Color32[]>> BuildTiles(Color32[] sheet, int w)
    {
        var tiles = new List<KeyValuePair<string, Color32[]>>();
        void AddVariants(string name, Color[] t)
        {
            tiles.Add(new KeyValuePair<string, Color32[]>(name + "_0", Opaque(t)));
            tiles.Add(new KeyValuePair<string, Color32[]>(name + "_1", Opaque(FlipX(t))));
            tiles.Add(new KeyValuePair<string, Color32[]>(name + "_2", Opaque(FlipY(t))));
            tiles.Add(new KeyValuePair<string, Color32[]>(name + "_3", Opaque(FlipY(FlipX(t)))));
        }
        var water = Seamless(sheet, w, SrcWater);
        var grassA = Seamless(sheet, w, SrcGrassA);
        var grassB = Seamless(sheet, w, SrcGrassB);
        // GrassB keeps its own interior but takes GrassA's edges (ramp 2..12 px from each edge), so A and B tiles (and
        // their flips) meet without a seam.
        for (int y = 0; y < TilePx; y++)
        for (int x = 0; x < TilePx; x++)
        {
            int e = Mathf.Min(Mathf.Min(x, TilePx - 1 - x), Mathf.Min(y, TilePx - 1 - y));
            int i = y * TilePx + x;
            grassB[i] = Color.Lerp(grassA[i], grassB[i], Mathf.Clamp01((e - 2f) / 10f));
        }
        AddVariants("T_GrassA", grassA);
        AddVariants("T_GrassB", grassB);
        AddVariants("T_Water", water);
        AddVariants("T_Sand", FadeY(FadeX(Crop(sheet, w, SrcSand, SandSkipRow, SandSkipRows), SrcSand.width, SrcSand.height), TilePx, SrcSand.height));
        AddVariants("T_Soil", Seamless(sheet, w, SrcSoil));

        // Grass -> dirt band, west-side frame (grass at x 0), cross-faded along its length to 60 rows.
        var band = FadeY(Crop(sheet, w, SrcBand), SrcBand.width, SrcBand.height);
        var bandCol = new Color[TilePx * TilePx];
        var bandW = new float[TilePx * TilePx];
        var lightW = new float[TilePx * TilePx];
        for (int y = 0; y < TilePx; y++)
        for (int x = 0; x < SrcBand.width; x++)
        {
            bandCol[y * TilePx + x] = band[y * SrcBand.width + x];
            bandW[y * TilePx + x] = Ramp(x, 16f, 30f);
            lightW[y * TilePx + x] = Ramp(x, 6f, 14f);
        }
        // Rotations (clockwise quarter turns) of the west frame per side: N 1, E 2, S 3, W 0.
        int[] sideMask = { MaskN, MaskE, MaskS, MaskW };
        int[] sideTurns = { 1, 2, 3, 0 };
        var sideCol = new Color[4][]; var sideW = new float[4][]; var lightNW = Rot(lightW, 1);
        for (int k = 0; k < 4; k++) { sideCol[k] = Rot(bandCol, sideTurns[k]); sideW[k] = Rot(bandW, sideTurns[k]); }

        foreach (var (name, src) in new[] { ("T_Dirt", SrcDirt), ("T_Cobble", SrcCobble) })
        {
            var baseTile = Seamless(sheet, w, src);
            for (int m = 0; m < 16; m++)
            {
                var t = (Color[])baseTile.Clone();
                for (int k = 0; k < 4; k++) if ((m & sideMask[k]) != 0) Blend(t, sideCol[k], sideW[k]);
                tiles.Add(new KeyValuePair<string, Color32[]>(name + "_m" + m.ToString("00"), Opaque(t)));
            }
        }

        // Shore (north frame: land on top): sand / foam / water from r2c0, wraps along X, narrow grass band on top.
        // Row = depth from the land edge. The convex corner NE (land on top and right) samples the same profile by a
        // rounded depth, so its left edge continues Shore_N and its bottom edge continues Shore_E.
        var shoreN = FadeX(Crop(sheet, w, SrcShore), SrcShore.width, SrcShore.height);
        Blend(shoreN, Rot(bandCol, 1), lightNW);
        var depthN = new float[TilePx * TilePx];
        var cornerNE = new Color[TilePx * TilePx];
        var depthNE = new float[TilePx * TilePx];
        for (int y = 0; y < TilePx; y++)
        for (int x = 0; x < TilePx; x++)
        {
            int i = y * TilePx + x;
            depthN[i] = y;
            float dTop = y, dRight = TilePx - 1 - x, R = CornerRadius;
            float d = dTop < R && dRight < R
                ? Mathf.Max(0f, R - Mathf.Sqrt((R - dTop) * (R - dTop) + (R - dRight) * (R - dRight)))
                : Mathf.Min(dTop, dRight);
            // Along the top edge the profile runs with x (as in Shore_N), along the right edge with y (as in Shore_E).
            cornerNE[i] = Color.Lerp(SampleRow(shoreN, y, d), SampleRow(shoreN, x, d), Mathf.Clamp01(0.5f + (dRight - dTop) / 20f));
            depthNE[i] = d;
        }
        // Water side (depth 48..59) blends into T_Water_0 in the final orientation, so every shore/corner meets plain
        // T_Water_0 water without a seam.
        string[] dirs = { "N", "E", "S", "W" };
        string[] cornerDirs = { "NE", "SE", "SW", "NW" };
        for (int k = 0; k < 4; k++) tiles.Add(new KeyValuePair<string, Color32[]>("T_Shore_" + dirs[k], Opaque(IntoWater(Rot(shoreN, k), Rot(depthN, k), water))));
        for (int k = 0; k < 4; k++) tiles.Add(new KeyValuePair<string, Color32[]>("T_Corner_" + cornerDirs[k], Opaque(IntoWater(Rot(cornerNE, k), Rot(depthNE, k), water))));
        return tiles;
    }

    /// <summary>Profile pixel at column 'along', row 'depth' (linear between rows).</summary>
    static Color SampleRow(Color[] profile, int along, float depth)
    {
        int r0 = Mathf.Clamp(Mathf.FloorToInt(depth), 0, TilePx - 1), r1 = Mathf.Min(r0 + 1, TilePx - 1);
        return Color.Lerp(profile[r0 * TilePx + along], profile[r1 * TilePx + along], depth - r0);
    }

    static Color[] IntoWater(Color[] t, float[] depth, Color[] water)
    {
        var o = (Color[])t.Clone();
        for (int i = 0; i < o.Length; i++)
        {
            float k = Mathf.Clamp01((depth[i] - (TilePx - Fade) + 0.5f) / Fade);
            if (k > 0f) o[i] = Color.Lerp(o[i], water[i], k);
        }
        return o;
    }

    /// <summary>Weight 1 for d below full, linear to 0 at zero.</summary>
    static float Ramp(float d, float full, float zero) => d < full ? 1f : Mathf.Clamp01((zero - d) / (zero - full));

    /// <summary>Crop of r.height rows starting at r.y; rows skipFrom .. skipFrom + skipCount - 1 are left out.</summary>
    static Color[] Crop(Color32[] sheet, int w, RectInt r, int skipFrom = int.MaxValue, int skipCount = 0)
    {
        var c = new Color[r.width * r.height];
        for (int y = 0; y < r.height; y++)
        {
            int sy = r.y + y;
            if (sy >= skipFrom) sy += skipCount;
            for (int x = 0; x < r.width; x++) c[y * r.width + x] = sheet[sy * w + r.x + x];
        }
        return c;
    }

    /// <summary>72x72 crop -> wrapping 60x60 tile (cross-fade X, then Y).</summary>
    static Color[] Seamless(Color32[] sheet, int w, RectInt r)
        => FadeY(FadeX(Crop(sheet, w, r), r.width, r.height), r.width - Fade, r.height);

    /// <summary>For x &lt; k: out(x) = lerp(S(N + x), S(x), (x + 0.5) / k); N = width - k. Output width N.</summary>
    static Color[] FadeX(Color[] s, int cw, int ch)
    {
        int n = cw - Fade;
        var o = new Color[n * ch];
        for (int y = 0; y < ch; y++)
        for (int x = 0; x < n; x++)
            o[y * n + x] = x < Fade ? Color.Lerp(s[y * cw + n + x], s[y * cw + x], (x + 0.5f) / Fade) : s[y * cw + x];
        return o;
    }

    static Color[] FadeY(Color[] s, int cw, int ch)
    {
        int n = ch - Fade;
        var o = new Color[cw * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < cw; x++)
            o[y * cw + x] = y < Fade ? Color.Lerp(s[(n + y) * cw + x], s[y * cw + x], (y + 0.5f) / Fade) : s[y * cw + x];
        return o;
    }

    static void Blend(Color[] t, Color[] col, float[] wt)
    {
        for (int i = 0; i < t.Length; i++) if (wt[i] > 0f) t[i] = Color.Lerp(t[i], col[i], wt[i]);
    }

    static Color[] FlipX(Color[] s)
    {
        var o = new Color[s.Length];
        for (int y = 0; y < TilePx; y++) for (int x = 0; x < TilePx; x++) o[y * TilePx + x] = s[y * TilePx + TilePx - 1 - x];
        return o;
    }

    static Color[] FlipY(Color[] s)
    {
        var o = new Color[s.Length];
        for (int y = 0; y < TilePx; y++) System.Array.Copy(s, (TilePx - 1 - y) * TilePx, o, y * TilePx, TilePx);
        return o;
    }

    /// <summary>Rotates a 60x60 top-down image clockwise by quarter turns: new(x, y) = old(y, n - 1 - x).</summary>
    static T[] Rot<T>(T[] s, int turns)
    {
        const int n = TilePx;
        for (int k = 0; k < (turns & 3); k++)
        {
            var o = new T[s.Length];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) o[y * n + x] = s[(n - 1 - x) * n + y];
            s = o;
        }
        return s;
    }

    static Color32[] Opaque(Color[] t)
    {
        var o = new Color32[t.Length];
        for (int i = 0; i < t.Length; i++) { var c = (Color32)t[i]; c.a = 255; o[i] = c; }
        return o;
    }

    // ---------------- atlas file, importer, tiles ----------------

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static byte[] EncodeAtlas(Color32[] topDown)
    {
        var px = new Color32[topDown.Length];
        for (int y = 0; y < AtlasSize; y++) System.Array.Copy(topDown, (AtlasSize - 1 - y) * AtlasSize, px, y * AtlasSize, AtlasSize);
        var tex = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, false);
        try { tex.SetPixels32(px); tex.Apply(false); return tex.EncodeToPNG(); }
        finally { Object.DestroyImmediate(tex); }
    }

    /// <summary>Writes the atlas PNG only if the encoded bytes differ from the file on disk.</summary>
    static bool WriteAtlas(Color32[] atlas)
    {
        var bytes = EncodeAtlas(atlas);
        if (File.Exists(AtlasPath) && File.ReadAllBytes(AtlasPath).SequenceEqual(bytes)) return false;
        EnsureFolder(AtlasDir);
        File.WriteAllBytes(AtlasPath, bytes);
        AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
        return true;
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
    static bool EnsureImport(List<SpriteRect> wanted, bool pngChanged)
    {
        var ti = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
        if (ti == null) { Debug.LogError("[VillageArt2Setup] No TextureImporter for " + AtlasPath); return false; }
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
            var rects = wanted.ToArray();
            dp.SetSpriteRects(rects);
            var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null) names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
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

    // ---------------- accessors ----------------

    static Sprite Get(string name)
    {
        if (cache == null || !cache.TryGetValue(name, out var s) || s == null) { EnsureAll(); cache.TryGetValue(name, out s); }
        return s;
    }

    /// <summary>Source rect of a sliced object in sheet-2 px (top-down): bounding box of its assigned pixels.</summary>
    public static RectInt SourceRect(string name)
    {
        if (!sourceRects.ContainsKey(name)) EnsureAll();
        return sourceRects.TryGetValue(name, out var r) ? r : new RectInt();
    }

    /// <summary>Sheet-2 x pixel (column index) -> sprite-local x in units (pivot = bottom-centre), unscaled, unflipped.</summary>
    public static float PxToLocalX(string sprite, float sheetPx)
    {
        if (Get(sprite) == null) return 0f;
        var r = SourceRect(sprite);
        return (sheetPx + 0.5f - (r.x + r.width * 0.5f)) / PPU;
    }

    /// <summary>Sheet-2 row (top-down) -> sprite-local y in units above the pivot (the bottom edge of the source rect).</summary>
    public static float RowToLocalY(string sprite, float sheetRowTopDown)
    {
        if (Get(sprite) == null) return 0f;
        var r = SourceRect(sprite);
        return (r.yMax - sheetRowTopDown - 0.5f) / PPU;
    }

    // ---------------- preview ----------------

    [MenuItem("Tools/Village Art/Riverside Preview")]
    static void PreviewMenu()
    {
        EnsureAll();
        Directory.CreateDirectory(PreviewDir);
        // Atlas downscaled 2:1 (box filter) to 1024 x 1024.
        var atlasTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        var small = new Texture2D(AtlasSize / 2, AtlasSize / 2, TextureFormat.RGBA32, false);
        try
        {
            atlasTex.LoadImage(File.ReadAllBytes(AtlasPath));
            var a = atlasTex.GetPixels32();
            int n = AtlasSize / 2;
            var o = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int r = 0, g = 0, b = 0, al = 0;
                for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                {
                    var c = a[(y * 2 + dy) * AtlasSize + x * 2 + dx];
                    r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; al += c.a;
                }
                // Transparent areas become dark grey so the cut edges are visible.
                float k = al / (4f * 255f);
                var bg = new Color32(40, 40, 48, 255);
                o[y * n + x] = al == 0 ? bg : new Color32(
                    (byte)Mathf.Lerp(bg.r, r / (float)al, k), (byte)Mathf.Lerp(bg.g, g / (float)al, k), (byte)Mathf.Lerp(bg.b, b / (float)al, k), 255);
            }
            small.SetPixels32(o); small.Apply(false);
            File.WriteAllBytes(PreviewDir + "/atlas_preview.png", small.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(atlasTex); Object.DestroyImmediate(small); }

        if (!LoadSheet(out var sheet, out int w, out _)) return;
        var tiles = BuildTiles(sheet, w).ToDictionary(t => t.Key, t => t.Value);
        File.WriteAllBytes(PreviewDir + "/tiles_preview.png", TilesPreview(tiles));
        Debug.Log("[VillageArt2Setup] Preview written to " + PreviewDir + "/atlas_preview.png and tiles_preview.png");
    }

    /// <summary>26 x 18 cell mosaic (1560 x 1080 px): 3x3 repeats of each base tile, grass field with dirt shapes that
    /// cover all 16 masks, a road, a cobble patch, sand/soil patches and a 6x4 pond.</summary>
    static byte[] TilesPreview(Dictionary<string, Color32[]> tiles)
    {
        const int gw = 26, gh = 18;
        var mat = new char[gw, gh]; // G grass, D dirt, C cobble, S sand, O soil, W pond, '1'..'7' single-tile repeats
        for (int i = 0; i < gw; i++) for (int j = 0; j < gh; j++) mat[i, j] = 'G';
        void Fill(int x0, int y0, int x1, int y1, char m) { for (int i = x0; i <= x1; i++) for (int j = y0; j <= y1; j++) mat[i, j] = m; }
        string[] repeat = { "T_GrassA_0", "T_GrassB_0", "T_Water_0", "T_Sand_0", "T_Soil_0", "T_Dirt_m00", "T_Cobble_m00" };
        for (int k = 0; k < repeat.Length; k++) Fill(k * 3, 0, k * 3 + 2, 2, (char)('1' + k));
        Fill(1, 5, 3, 7, 'D');       // 3x3 block: m00 + edges + corners
        Fill(6, 5, 8, 5, 'D');       // horizontal line: m05, m07, m13
        Fill(11, 5, 11, 7, 'D');     // vertical line: m10, m11, m14
        Fill(14, 6, 14, 6, 'D');     // single: m15
        Fill(0, 10, 25, 10, 'D');    // road with a branch
        Fill(6, 11, 6, 13, 'D');
        Fill(18, 5, 21, 7, 'C');     // cobble patch with a spur
        Fill(22, 6, 23, 6, 'C');
        Fill(1, 13, 4, 15, 'S');
        Fill(9, 13, 11, 14, 'O');
        Fill(15, 12, 20, 15, 'W');   // pond 6 x 4
        bool Soft(int i, int j, char self) { if (i < 0 || j < 0 || i >= gw || j >= gh) return false; return mat[i, j] == 'G' || mat[i, j] == 'O'; }

        var img = new Color32[gw * TilePx * gh * TilePx]; // top-down
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
        {
            char m = mat[i, j];
            int h = Mathf.Abs((i * 73856093) ^ (j * 19349663));
            string name;
            if (m >= '1' && m <= '7') name = repeat[m - '1'];
            else if (m == 'G') name = (h % 10 < 7 ? "T_GrassA_" : "T_GrassB_") + (h / 10 % 4);
            else if (m == 'S') name = "T_Sand_" + (h / 10 % 4);
            else if (m == 'O') name = "T_Soil_" + (h / 10 % 4);
            else if (m == 'W')
            {
                bool n = j == 12, s = j == 15, wv = i == 15, e = i == 20;
                name = n && e ? "T_Corner_NE" : s && e ? "T_Corner_SE" : s && wv ? "T_Corner_SW" : n && wv ? "T_Corner_NW"
                    : n ? "T_Shore_N" : e ? "T_Shore_E" : s ? "T_Shore_S" : wv ? "T_Shore_W" : "T_Water_0"; // shores blend into T_Water_0
            }
            else
            {
                // y grows downwards in the preview: north = j - 1.
                int mask = (Soft(i, j - 1, m) ? MaskN : 0) | (Soft(i + 1, j, m) ? MaskE : 0) | (Soft(i, j + 1, m) ? MaskS : 0) | (Soft(i - 1, j, m) ? MaskW : 0);
                name = (m == 'D' ? "T_Dirt_m" : "T_Cobble_m") + mask.ToString("00");
            }
            var t = tiles[name];
            for (int y = 0; y < TilePx; y++)
                System.Array.Copy(t, y * TilePx, img, (j * TilePx + y) * gw * TilePx + i * TilePx, TilePx);
        }
        int W = gw * TilePx, H = gh * TilePx;
        var px = new Color32[img.Length];
        for (int y = 0; y < H; y++) System.Array.Copy(img, (H - 1 - y) * W, px, y * W, W);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        try { tex.SetPixels32(px); tex.Apply(false); return tex.EncodeToPNG(); }
        finally { Object.DestroyImmediate(tex); }
    }
}
#endif
