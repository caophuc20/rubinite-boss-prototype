#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using static SceneBuilderCommon;

/// <summary>
/// Tools > Build Village: (re)builds Assets/Scenes/Village.unity, the "Village of Ashvale" hub: plaza, paths,
/// Village Head house, Blacksmith, Shop, fenced Dojo with the training dummy and damage readout, eleven villager homes
/// (five Riverside houses on the north lanes), small huts, pond with a pier and boats, stream and bridge, trees, rocks,
/// ten NPCs and the waystones to the Scarlet Arena and Sakura Falls. Riverside (sheet-2) sprites come from VillageArt2Setup ("R_" names); the
/// ground tiles, trees and wild nature (bushes, rocks, mushrooms, logs, tufts, cattails) come from the 16 px forest pack via
/// ForestArtSetup ("F_" names, PPU 16, scale 1). Buildings and props use the sprites sliced by
/// VillageArtSetup (Southeast Asian village sheet, PPU 60); each building's collider and shadow caster follow the
/// measured stilt/base span of its art (sheet x pixels), with the pivot at the ground contact so Y-sorting works.
/// Registers the scene at Build Settings index 0.
/// </summary>
public static class VillageBuilder
{
    const string ScenePath = VillageScenePath;

    static readonly Rect Bounds = new Rect(-30f, -20f, 60f, 40f);
    static readonly Rect DojoYard = new Rect(-23f, -17f, 14f, 9f);
    static readonly Vector2 PondPos = new Vector2(14f, -12f);   // 12 x 6 cell rectangle x 8..20, y -15..-9
    static readonly Vector2 PondSize = new Vector2(12f, 6f);
    static readonly Vector2 PortalPos = new Vector2(0f, -17.5f);
    static readonly Vector2 FromArenaPos = new Vector2(0f, -15.5f);
    static readonly Vector2 SakuraPortalPos = new Vector2(-4.5f, -17.8f);
    static readonly Vector2 FromSakuraPos = new Vector2(-4.5f, -15.9f);
    static readonly Vector2 DefaultSpawnPos = new Vector2(0f, -3f);
    static readonly Vector2 DummyPos = new Vector2(-16f, -13.5f);
    static readonly Vector2 BoardPos = new Vector2(-12.2f, -13.5f);
    static readonly Vector2 FieldPos = new Vector2(21f, 12.5f);  // soil cells x 18..24, y 11..14
    static readonly Vector2 FieldSize = new Vector2(6f, 3f);
    const int StreamI = 25;                                       // stream cells i 25 (W rim) / 26 (water) / 27 (E rim)
    static readonly Vector2 DojoGatePos = new Vector2(-12.1f, -8f);
    static readonly Vector2 TomoHome = new Vector2(-6f, -4.5f);
    const float FenceScale = 0.6f;
    const float LandingDepth = 0.35f; // NPCs stand this far in front of a building's base line (the stair foot)

    /// <summary>Building art: sprite name and sheet x pixels of the stilt/base span (collider + caster), the stair/door
    /// foot, and the deck row (top-down) used to hang the porch lantern; depth = collider depth behind the base line.</summary>
    struct BuildingArt
    {
        public string sprite; public float spanMinPx, spanMaxPx, stairPx, deckRowPx, depth;
        public BuildingArt(string s, float spanMin, float spanMax, float stair, float deckRow, float d = 1.4f)
        { sprite = s; spanMinPx = spanMin; spanMaxPx = spanMax; stairPx = stair; deckRowPx = deckRow; depth = d; }
    }

    static readonly BuildingArt ArtHouseA = new BuildingArt("House_A", 73, 414, 243, 225);
    static readonly BuildingArt ArtHouseB = new BuildingArt("House_B", 502, 915, 694, 225, 2.4f);
    static readonly BuildingArt ArtHouseC = new BuildingArt("House_C", 954, 1278, 1130, 225);
    static readonly BuildingArt ArtHouseD = new BuildingArt("House_D", 1308, 1500, 1435, 225);
    static readonly BuildingArt ArtHouseE = new BuildingArt("House_E", 16, 277, 170, 500);
    static readonly BuildingArt ArtHouseF = new BuildingArt("House_F", 309, 582, 470, 500);
    static readonly BuildingArt ArtHouseG = new BuildingArt("House_G", 614, 800, 752, 500);
    static readonly BuildingArt ArtHutPot = new BuildingArt("Hut_Pot", 824, 1059, 967, 500);
    static readonly BuildingArt ArtPavilion = new BuildingArt("Pavilion", 1099, 1509, 1300, 500);
    // Sheet-2 (Riverside) buildings: px measured on gridded crops of the source sheet (post columns of the bottom rows).
    static readonly BuildingArt ArtTwoStorey = new BuildingArt("R_House_TwoStorey", 770, 1085, 926, 155);
    static readonly BuildingArt ArtLarge1 = new BuildingArt("R_House_Large1", 432, 696, 580, 150);
    static readonly BuildingArt ArtMedium3 = new BuildingArt("R_House_Medium3", 726, 889, 796, 375);
    static readonly BuildingArt ArtLarge2 = new BuildingArt("R_House_Large2", 424, 698, 565, 375);
    static readonly BuildingArt ArtHouseSmall = new BuildingArt("R_House_Small", 1335, 1505, 1419, 138);
    static readonly BuildingArt ArtGazebo = new BuildingArt("R_Gazebo", 1255, 1318, 1286, 222, 1.0f);
    static readonly BuildingArt ArtLongRoof = new BuildingArt("R_Hut_LongRoof", 1376, 1513, 1445, 230);
    static readonly BuildingArt ArtHutCloth = new BuildingArt("R_Hut_Cloth", 911, 1014, 962, 340);
    static readonly BuildingArt ArtHutTall = new BuildingArt("R_Hut_Tall", 1170, 1258, 1214, 360);
    static readonly BuildingArt ArtWatchtower = new BuildingArt("R_Watchtower", 1466, 1523, 1494, 400, 0.5f);

    /// <summary>Dark door/window openings (sheet px, top-down, inclusive x0, y0, x1, y1). The house art is 247..254 alpha
    /// everywhere, so a player behind a house shows faintly through these dark areas; each gets an opaque backing.</summary>
    static readonly Dictionary<string, int[][]> Openings = new Dictionary<string, int[][]>
    {
        { "House_A", new[] { new[] { 226, 164, 268, 219 } } },
        { "R_House_Large1", new[] { new[] { 502, 98, 532, 142 }, new[] { 610, 98, 648, 142 } } },
        { "R_House_TwoStorey", new[] { new[] { 832, 97, 880, 142 }, new[] { 898, 106, 955, 150 }, new[] { 988, 98, 1016, 142 } } },
        { "R_House_Large2", new[] { new[] { 467, 328, 503, 364 }, new[] { 522, 328, 596, 358 }, new[] { 620, 325, 660, 364 } } },
        { "R_House_Medium3", new[] { new[] { 737, 325, 771, 351 }, new[] { 780, 314, 812, 358 }, new[] { 833, 326, 860, 360 } } },
        { "R_House_Small", new[] { new[] { 1362, 88, 1393, 109 }, new[] { 1401, 90, 1436, 139 }, new[] { 1461, 88, 1488, 111 } } },
    };

    static Dictionary<string, Sprite> artSprites;
    // Stair/door landings (world), filled by the building builders and used for the NPCs.
    static Vector2 landingHead, landingSmith, landingShop, landingRen, landingLan, landingBao, landingSen;
    static int homeCount;

    static readonly Color Wood = new Color(0.45f, 0.3f, 0.18f);
    static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.35f);
    static readonly Color SignColor = new Color(1f, 0.92f, 0.7f);

    // Exclusion zones for the scattered trees and rocks.
    static readonly List<Rect> blockedRects = new List<Rect>();
    static readonly List<Vector3> blockedCircles = new List<Vector3>(); // x, y, radius
    // Building sprite rects and the pond: a broadleaf whose canopy would overlap one becomes a conifer.
    static readonly List<Rect> canopyAvoid = new List<Rect>();

    [MenuItem("Tools/Build Village")]
    public static void Build()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Init();
        artSprites = VillageArtSetup.EnsureAll();
        foreach (var kv in VillageArt2Setup.EnsureAll()) artSprites[kv.Key] = kv.Value; // sheet-2 names all start with "R_"
        foreach (var kv in ForestArtSetup.EnsureAll()) artSprites[kv.Key] = kv.Value;   // forest pack names all start with "F_"
        var art = DummySpriteSetup.EnsureAll();
        blockedRects.Clear();
        blockedCircles.Clear();
        canopyAvoid.Clear();
        homeCount = 0;

        var camBounds = new Rect(-31f, -21f, 62f, 43f);
        var setup = NewSceneWithSystems(SceneMode.Village, "Village of Ashvale", camBounds, 1.0f);
        var scene = setup.scene;
        setup.cam.backgroundColor = new Color(0.08f, 0.14f, 0.09f, 1f);
        SunDir = new Vector2(1f, -0.5f); // village drop shadows fall east-south-east

        var world = new GameObject("Village").transform;
        BuildGround(world);
        BuildPaths(world);
        BuildPlaza(world);
        BuildPond(world);
        BuildStream(world);
        BuildGroundTiles(world);
        var buildings = new GameObject("Buildings").transform;
        BuildVillageHead(buildings);
        BuildBlacksmith(buildings, world);
        BuildShop(buildings, world);
        BuildDojo(buildings, world);
        BuildHomes(buildings);
        BuildSmallBuildings(buildings);
        BuildField(world);
        BuildDecor(world);

        var player = BuildPlayer(out var pHealth, out var pCtrl, out var focus);
        player.transform.position = DefaultSpawnPos;

        int npcs = BuildNPCs(player.transform);
        var dummy = BuildDummy(art);
        BuildReadoutBoard(dummy);

        BuildPortal(null, PortalPos, "BossArena", "FromVillage", "TO SCARLET ARENA",
            lightCastsShadows: true, lightIntensity: 1.0f, lightRadius: 4.5f);
        BuildPortal(null, SakuraPortalPos, "SakuraFalls", "FromVillage", "TO SAKURA FALLS",
            lightCastsShadows: false, lightIntensity: 0.9f, lightRadius: 4f);
        var spawns = new GameObject("SpawnPoints").transform;
        AddSpawn(spawns, "FromArena", FromArenaPos);
        AddSpawn(spawns, "FromSakura", FromSakuraPos);
        AddSpawn(spawns, SpawnPoint.DefaultId, DefaultSpawnPos);

        // Trees and rocks last, so every zone above is already registered as blocked.
        BuildNature(world);
        BuildFlowers(world);

        // Cross references (GameManager in Village mode makes the player invulnerable in Awake).
        setup.gm.playerHealth = pHealth;
        setup.follow.player = player.transform;
        setup.follow.playerBody = player.GetComponent<Rigidbody2D>();
        setup.follow.boss = null;

        var hud = BuildCommonHUD(pHealth, pCtrl, focus);
        setup.entry.player = player.transform;
        setup.entry.banner = hud.banner;

        var lighting = FinishLighting(setup, 0.65f, new Color(1f, 0.84f, 0.72f));
        AmbientArtSetup.AddRain(setup, lighting, true); // rain on by default in the Village only (SceneLighting.SetRain)
        AmbientArtSetup.RegisterCaustics(lighting); // pond + stream caustics, on by default (SceneLighting.SetCaustics)
        foreach (var tex in sheetPixels.Values) if (tex != null) Object.DestroyImmediate(tex);
        sheetPixels.Clear();

        EditorSceneManager.MarkSceneDirty(scene);
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);

        UpdateBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("[VillageBuilder] Built " + ScenePath + " (Build Settings index 0). lights=" + lighting.lights.Length
            + " shadowLights=" + lighting.shadowLights.Length + " casters=" + casterCount + " homes=" + homeCount + " npcs=" + npcs
            + " portals=2 artSprites=" + artSprites.Count);
    }

    // ---------------- ground ----------------

    // Ground material grid for the tilemap: cell (i, j) covers x [i, i+1), y [j, j+1). Painted in the order
    // Grass, Soil, Sand (BuildGround), Dirt (BuildPaths), Cobble (BuildPlaza), Pond (BuildPond), Stream (BuildStream);
    // later paints win. BuildGroundTiles resolves the tiles. The area covers the camera clamp (-31, -21, 62, 43).
    enum GroundKind : byte { Grass, Soil, Sand, Dirt, Cobble, Pond, Stream }
    const int GroundI0 = -31, GroundJ0 = -21, GroundW = 62, GroundH = 43;
    static readonly GroundKind[,] groundCells = new GroundKind[GroundW, GroundH];

    static bool InGround(int i, int j) => i >= GroundI0 && j >= GroundJ0 && i < GroundI0 + GroundW && j < GroundJ0 + GroundH;

    /// <summary>Paints cells i0..i1, j0..j1 (inclusive, clipped to the ground area).</summary>
    static void PaintCells(int i0, int i1, int j0, int j1, GroundKind k)
    {
        for (int i = i0; i <= i1; i++)
            for (int j = j0; j <= j1; j++)
                if (InGround(i, j)) groundCells[i - GroundI0, j - GroundJ0] = k;
    }

    /// <summary>Paints the cells of a cell-aligned world rect.</summary>
    static void PaintRect(Rect r, GroundKind k)
        => PaintCells(Mathf.RoundToInt(r.xMin), Mathf.RoundToInt(r.xMax) - 1, Mathf.RoundToInt(r.yMin), Mathf.RoundToInt(r.yMax) - 1, k);

    static void BuildGround(Transform world)
    {
        var root = new GameObject("Ground").transform;
        root.SetParent(world, false);
        PaintCells(GroundI0, GroundI0 + GroundW - 1, GroundJ0, GroundJ0 + GroundH - 1, GroundKind.Grass);
        PaintRect(new Rect(FieldPos - FieldSize * 0.5f, FieldSize), GroundKind.Soil);
        PaintRect(DojoYard, GroundKind.Sand);
        PaintCells(21, 23, -13, -12, GroundKind.Sand); // bare patch in front of the net-mender's gazebo

        // The border keeps the old hedge colliders, now invisible (the visible border is dressing).
        var hedges = new GameObject("Hedges").transform;
        hedges.SetParent(root, false);
        BorderCollider(hedges, "Hedge_Top", new Vector2(0f, Bounds.yMax + 0.5f), new Vector2(Bounds.width + 2f, 1f));
        BorderCollider(hedges, "Hedge_Bottom", new Vector2(0f, Bounds.yMin - 0.5f), new Vector2(Bounds.width + 2f, 1f));
        BorderCollider(hedges, "Hedge_Left", new Vector2(Bounds.xMin - 0.5f, 0f), new Vector2(1f, Bounds.height + 2f));
        BorderCollider(hedges, "Hedge_Right", new Vector2(Bounds.xMax + 0.5f, 0f), new Vector2(1f, Bounds.height + 2f));
    }

    /// <summary>Invisible solid box (no renderer) centred at pos.</summary>
    static void BorderCollider(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.AddComponent<BoxCollider2D>().size = size;
    }

    /// <summary>Dirt path over cells i0..i1, j0..j1 (inclusive); its world rect inflated by 1 keeps trees/rocks off.</summary>
    static void PathCells(int i0, int i1, int j0, int j1)
    {
        PaintCells(i0, i1, j0, j1, GroundKind.Dirt);
        blockedRects.Add(Inflate(Rect.MinMaxRect(i0, j0, i1 + 1, j1 + 1), 1f));
    }

    static void BuildPaths(Transform world)
    {
        var root = new GameObject("Paths").transform;
        root.SetParent(world, false);
        PathCells(-30, 29, -1, 0);    // Path_EastWest, y -1..1
        PathCells(-1, 0, -19, 9);     // Path_NorthSouth, reaches the Village Head's stairs
        PathCells(-17, -17, 1, 3);    // Path_Blacksmith
        PathCells(16, 16, 1, 3);      // Path_Shop
        PathCells(-13, -12, -8, -2);  // Path_Dojo, to the dojo gate in the north fence
        PathCells(1, 14, -9, -9);     // Path_Pond, reaches the pier
        PathCells(-24, -2, 8, 8);     // Path_NorthWest, in front of the north-west homes
        PathCells(1, 16, 8, 8);       // Path_NorthEast, in front of the north-east homes
        PathCells(-6, -6, 9, 13);     // Path_ConnectorW, up to the north lane
        PathCells(5, 5, 9, 13);       // Path_ConnectorE
        PathCells(-24, -6, 14, 14);   // Path_NorthLaneW
        PathCells(5, 16, 14, 14);     // Path_NorthLaneE
        PathCells(-8, -2, -16, -16);  // Path_SouthWest
        // Both posts stand beside the paths, inside their inflates (already blocked).
        LampPost(root, "LampPost_PathSouth", new Vector2(2.4f, -10.5f), false);
        LampPost(root, "LampPost_PathWest", new Vector2(-9f, 1.8f), false);
    }

    /// <summary>Resolves the painted grid into tiles and builds Village/GroundGrid/GroundTiles: one lit Tilemap on the
    /// Ground sorting layer (receives the footprint shadows), no collider. Tiles are the 16 px forest-pack tiles
    /// (ForestArtSetup, PPU 16 = one tile per cell), chosen by GroundTileName.</summary>
    static void BuildGroundTiles(Transform world)
    {
        var grid = new GameObject("GroundGrid").AddComponent<Grid>();
        grid.transform.SetParent(world, false);
        grid.cellSize = new Vector3(1f, 1f, 0f);
        var go = new GameObject("GroundTiles");
        go.transform.SetParent(grid.transform, false);
        var tilemap = go.AddComponent<Tilemap>();
        var tr = go.AddComponent<TilemapRenderer>();
        tr.mode = TilemapRenderer.Mode.Chunk;
        tr.sortingLayerID = GroundLayerId;
        tr.sortingOrder = -100;
        if (mat != null) tr.sharedMaterial = mat;

        var tiles = new TileBase[GroundW * GroundH];
        int missing = 0;
        for (int y = 0; y < GroundH; y++)
            for (int x = 0; x < GroundW; x++)
            {
                string name = GroundTileName(GroundI0 + x, GroundJ0 + y);
                if (!ForestArtSetup.Tiles.TryGetValue(name, out var tile) || tile == null) { missing++; continue; }
                tiles[y * GroundW + x] = tile;
            }
        if (missing > 0) Debug.LogWarning("[VillageBuilder] " + missing + " ground tiles missing from " + ForestArtSetup.TileDir);
        tilemap.SetTilesBlock(new BoundsInt(GroundI0, GroundJ0, 0, GroundW, GroundH, 1), tiles);
    }

    static GroundKind GroundAt(int i, int j, GroundKind outside)
        => InGround(i, j) ? groundCells[i - GroundI0, j - GroundJ0] : outside;

    /// <summary>Bare-ground kinds: grass next to them takes a ragged edge piece, shores next to them a dirt fringe.</summary>
    static bool IsDirt(GroundKind k) => k == GroundKind.Dirt || k == GroundKind.Cobble || k == GroundKind.Sand || k == GroundKind.Soil;

    // Fixed lily cells in the pond and the stream (all clear of the boats and the pier).
    static readonly Dictionary<Vector2Int, string> LilyCells = new Dictionary<Vector2Int, string>
    {
        { new Vector2Int(18, -11), "F_Water_Lily" }, { new Vector2Int(9, -14), "F_Water_Lily" },
        { new Vector2Int(17, -14), "F_Water_LilyFlower" }, { new Vector2Int(15, -14), "F_Water_LilyFlower" },
        { new Vector2Int(26, 10), "F_Water_Lily" }, { new Vector2Int(26, -12), "F_Water_LilyFlower" },
    };

    /// <summary>Forest-pack tile for cell (i, j). Grass: corner mask (NW=1, NE=2, SW=4, SE=8), a corner is bare when any
    /// of the three other cells touching it is a dirt kind; mask 0 sometimes takes a detail fill, mask 15 is plain dirt.
    /// Dirt kinds: dirt fill with stony/cracked variants by a cell hash (plaza stonier, field cracked). Water: rock-rim
    /// shore pieces by position (dirt fringe where the rim faces a dirt kind), ripple variants and fixed lily cells.</summary>
    static string GroundTileName(int i, int j)
    {
        var k = GroundAt(i, j, GroundKind.Grass);
        int h = ((i * 73856093) ^ (j * 19349663)) & int.MaxValue;
        bool D(int di, int dj) => IsDirt(GroundAt(i + di, j + dj, GroundKind.Grass));
        switch (k)
        {
            case GroundKind.Dirt:
            case GroundKind.Sand:
                return "F_Dirt_" + (h % 100 < 10 ? 1 + (h / 100) % 5 : 0);
            case GroundKind.Cobble:
                return "F_Dirt_" + (h % 100 < 45 ? 1 + (h / 100) % 3 : 0);
            case GroundKind.Soil:
                return "F_Dirt_" + (h % 100 < 60 ? 4 + (h / 100) % 2 : 0);
            case GroundKind.Pond:
            case GroundKind.Stream:
            {
                bool w, e, n = false, s = false;
                if (k == GroundKind.Pond)
                {
                    var r = new Rect(PondPos - PondSize * 0.5f, PondSize);
                    w = i == Mathf.RoundToInt(r.xMin); e = i == Mathf.RoundToInt(r.xMax) - 1;
                    s = j == Mathf.RoundToInt(r.yMin); n = j == Mathf.RoundToInt(r.yMax) - 1;
                }
                else { w = i == StreamI; e = i == StreamI + 2; }
                if (!(w || e || n || s))
                {
                    if (LilyCells.TryGetValue(new Vector2Int(i, j), out var lily)) return lily;
                    return "F_Water_" + (h % 100 < 15 ? 1 + (h / 100) % 4 : 0);
                }
                string dir = (n ? "N" : s ? "S" : "") + (w ? "W" : e ? "E" : "");
                bool dirtOut = (n && D(0, 1)) || (s && D(0, -1)) || (w && D(-1, 0)) || (e && D(1, 0));
                return (dirtOut ? "F_ShoreD_" : "F_ShoreG_") + dir;
            }
            default:
            {
                int mask = (D(-1, 0) || D(-1, 1) || D(0, 1) ? 1 : 0) | (D(1, 0) || D(1, 1) || D(0, 1) ? 2 : 0)
                    | (D(-1, 0) || D(-1, -1) || D(0, -1) ? 4 : 0) | (D(1, 0) || D(1, -1) || D(0, -1) ? 8 : 0);
                if (mask == 15) return "F_Dirt_0";
                if (mask == 0 && h % 100 < 12) return "F_Grass_Det" + (char)('A' + (h / 100) % 3);
                return "F_Grass_c" + mask.ToString("00");
            }
        }
    }

    /// <summary>Lamp post (Post_Lantern sprite; no collider, not added to the blocked lists): unlit glow over the
    /// sprite's lantern cap and a warm light whose pool sits on the ground under it. Plaza posts cast shadows, path posts do not.</summary>
    static void LampPost(Transform parent, string name, Vector2 pos, bool shadows)
    {
        var t = Prop(parent, name, pos);
        DropShadow(t, new Vector2(1.0f, 0.3f));
        ArtSprite(t, "Post_Lantern", Vector2.zero);
        // Glow over the hanging lantern cage on the right arm (sheet px 1488..1512, rows 655..688).
        var cage = new Vector2(LocalX("Post_Lantern", 1500f), LocalY("Post_Lantern", 671f));
        LanternGlow(t, cage);
        var warm = new Color(1f, 0.78f, 0.45f);
        var lightPos = new Vector2(cage.x, 0.35f);
        blockedCircles.Add(new Vector3(pos.x, pos.y, 1.6f)); // keeps trees from overlapping the post
        if (shadows) PointLight("Light_" + name.Substring("LampPost_".Length), t, lightPos, warm, 1.0f, 6f, 0.5f, true, 0.5f, 0.08f, 4f);
        else PointLight("Light_" + name.Substring("LampPost_".Length), t, lightPos, warm, 0.8f, 4.5f, 0.3f, false, 0.55f, 0.08f, 4f);
    }

    /// <summary>Small lantern (sheet-1 Lantern_Cage, unlit, ~0.45 u tall, centred on lanternPos) with its soft glow hung
    /// on the building art, and its warm, non-shadow light on the ground at lightPos.</summary>
    static void HouseLantern(Transform building, string lightName, Vector2 lanternPos, Vector2 lightPos, Color c, float intensity, float outer, float inner = 0.3f)
    {
        var cageSprite = Art("Lantern_Cage");
        float h = cageSprite != null ? cageSprite.bounds.size.y : 1.3f;
        float s = 0.45f / h;
        var cage = ArtSprite(building, "Lantern_Cage", lanternPos - new Vector2(0f, 0.225f), s, false, 2);
        cage.gameObject.name = "DoorLantern";
        if (unlitMat != null) cage.sharedMaterial = unlitMat;
        LanternGlow(building, lanternPos);
        PointLight(lightName, building, lightPos, c, intensity, outer, inner, false, 0.55f, 0.08f, 4f);
    }

    /// <summary>Soft warm glow (SoftShadow sprite, unlit, 0.9 x 0.9 u) centred on a lantern. Order 1: above the building or
    /// post art (order 0), below the door lantern cage (order 2).</summary>
    static void LanternGlow(Transform parent, Vector2 centre)
    {
        var sprite = softShadow != null ? softShadow : cir;
        Vector2 b = sprite.bounds.size;
        UnlitShape("Glow", parent, sprite, new Color(1f, 0.8f, 0.45f, 0.45f), new Vector2(0.9f / b.x, 0.9f / b.y), 1, centre);
    }

    static readonly Color LanternLight = new Color(1f, 0.75f, 0.4f);

    static void BuildPlaza(Transform world)
    {
        var root = new GameObject("Plaza").transform;
        root.SetParent(world, false);
        // Cobble octagon: cells whose centre c has |cx| <= 6, |cy| <= 6 and |cx| + |cy| <= 8.5.
        for (int i = -7; i <= 6; i++)
            for (int j = -7; j <= 6; j++)
            {
                float cx = Mathf.Abs(i + 0.5f), cy = Mathf.Abs(j + 0.5f);
                if (cx <= 6f && cy <= 6f && cx + cy <= 8.5f) PaintCells(i, i, j, j, GroundKind.Cobble);
            }
        blockedCircles.Add(new Vector3(0f, 0f, 7f));
        LampPost(root, "LampPost_PlazaW", new Vector2(-4.6f, 2.0f), true);
        LampPost(root, "LampPost_PlazaE", new Vector2(4.6f, -2.0f), true);

        // Well (Y-sorted prop with a solid base).
        var well = Prop(root, "Well", new Vector2(3.5f, 2.6f));
        DropShadow(well, new Vector2(1.8f, 0.7f));
        FootprintCaster(well, new Vector2(0f, 0.25f), new Vector2(1.4f, 0.6f), true);
        Shape("Base", well, sqr, new Color(0.5f, 0.48f, 0.45f), new Vector2(1.4f, 0.8f), 0, new Vector2(0f, 0.4f));
        Shape("Rim", well, cir, new Color(0.6f, 0.58f, 0.54f), new Vector2(1.4f, 0.5f), 1, new Vector2(0f, 0.8f));
        Shape("Water", well, cir, new Color(0.15f, 0.25f, 0.45f), new Vector2(1.0f, 0.3f), 2, new Vector2(0f, 0.82f));
        Shape("PostL", well, sqr, Wood, new Vector2(0.12f, 1.1f), 3, new Vector2(-0.6f, 1.3f));
        Shape("PostR", well, sqr, Wood, new Vector2(0.12f, 1.1f), 3, new Vector2(0.6f, 1.3f));
        Shape("Roof", well, tri, new Color(0.55f, 0.22f, 0.18f), new Vector2(1.7f, 0.7f), 4, new Vector2(0f, 2.1f));
        well.gameObject.AddComponent<CircleCollider2D>().radius = 0.6f;
    }

    static void BuildPond(Transform world)
    {
        var root = new GameObject("Pond").transform;
        root.SetParent(world, false);
        root.localPosition = PondPos;
        var rect = new Rect(PondPos - PondSize * 0.5f, PondSize);
        PaintRect(rect, GroundKind.Pond);
        // Water = 3 boxes inset 0.45 u (the shore tiles' sand + foam band stays walkable), leaving the pier notch
        // x 12.95..14.05, y -12.6..-9.45 open.
        var col = new GameObject("Collider").transform;
        col.SetParent(root, false);
        WaterBox(col, PondPos, 8.45f, 12.95f, -14.55f, -9.45f);  // West
        WaterBox(col, PondPos, 14.05f, 19.55f, -14.55f, -9.45f); // East
        WaterBox(col, PondPos, 12.95f, 14.05f, -14.55f, -12.6f); // South, below the pier head
        WaterCaustics(root, Rect.MinMaxRect(8.45f, -14.55f, 19.55f, -9.45f), Rect.MinMaxRect(8.45f, -14.55f, 12.95f, -9.45f),
            Rect.MinMaxRect(14.05f, -14.55f, 19.55f, -9.45f), Rect.MinMaxRect(12.95f, -14.55f, 14.05f, -12.6f));
        blockedRects.Add(Inflate(rect, 1f));
        canopyAvoid.Add(rect);
        // Tree canopies are ~3 u tall, so keep trees further back from the south shore where they would cover the water.
        blockedRects.Add(new Rect(rect.xMin, rect.yMin - 3f, rect.width, 3f));

        // Cattails on the shore ring just outside the water boxes, clear of the pier notch and the pond path
        // (Y-sorted, no colliders).
        Vector2[] reeds =
        {
            new Vector2(9.6f, -9.25f), new Vector2(17.8f, -9.25f),   // north shore
            new Vector2(8.25f, -10.8f), new Vector2(8.25f, -13.4f),  // west
            new Vector2(19.75f, -11.2f), new Vector2(19.75f, -13.6f), // east
            new Vector2(10.6f, -14.8f), new Vector2(16.4f, -14.8f),  // south
        };
        for (int i = 0; i < reeds.Length; i++)
        {
            var reed = Prop(root, "Reeds", reeds[i] - PondPos);
            ArtSprite(reed, i % 2 == 0 ? "F_Cattail_A" : "F_Cattail_B", Vector2.zero, 1f, i % 3 == 0);
        }

        // Walkable pier in the notch (Ground layer, no colliders): the walkway's planks (sheet px 656..712, centre 684)
        // are centred on x 13.5, the head sits below it over the notch end.
        var pier = new GameObject("Pier").transform;
        pier.SetParent(root, false);
        float plank = LocalX("R_Dock_Walk", 684f);
        ArtGround(pier, "R_Dock_Walk", new Vector2(13.5f - plank, -11.5f) - PondPos, 1f, -55);
        // Head base 0.2 u above the notch end so it meets the walkway's bottom posts; drawn over the walkway.
        ArtGround(pier, "R_Dock_Head", new Vector2(13.5f, -12.4f) - PondPos, 1f, -54);

        // Moored boats inside the water boxes (Y-sorted, no colliders); the lilies are water tiles (LilyCells).
        var boats = new GameObject("Boats").transform;
        boats.SetParent(root, false);
        ArtSprite(Prop(boats, "Boat_West", new Vector2(11.0f, -11.2f) - PondPos), "R_Boat_Long", Vector2.zero);
        ArtSprite(Prop(boats, "Boat_East", new Vector2(16.2f, -12.0f) - PondPos), "R_Boat_Covered", Vector2.zero);
        ArtSprite(Prop(boats, "Boat_SouthWest", new Vector2(11.0f, -13.6f) - PondPos), "R_Boat_Small", Vector2.zero, 1f, true);
    }

    /// <summary>Alpha of the additive pond / stream caustics.</summary>
    const float VillageCausticsAlpha = 0.2f;

    /// <summary>Visual only: the ambient caustics tiled over area and clipped to the water rects (one square SpriteMask
    /// per rect, the same rects as the water colliders, so the shore band and the pier notch stay clear). Ground order -90:
    /// over the water tiles (-100), under the pier / bridge (-55). No colliders.</summary>
    static void WaterCaustics(Transform parent, Rect area, params Rect[] water)
    {
        var root = new GameObject("Caustics").transform;
        root.SetParent(parent, false);
        Vector2 unit = sqr.bounds.size;
        foreach (var w in water)
        {
            var m = new GameObject("Mask");
            m.transform.SetParent(root, false);
            m.transform.position = w.center;
            m.transform.localScale = new Vector3(w.width / unit.x, w.height / unit.y, 1f);
            var sm = m.AddComponent<SpriteMask>();
            sm.sprite = sqr;
            sm.isCustomRangeActive = true; // only the caustics (Ground -90)
            sm.backSortingLayerID = sm.frontSortingLayerID = GroundLayerId;
            sm.backSortingOrder = -91;
            sm.frontSortingOrder = -90;
        }
        AmbientArtSetup.AddCaustics(root, "Tiles", area, VillageCausticsAlpha, -90);
    }

    /// <summary>BoxCollider2D on parent covering the world rect x0..x1, y0..y1 (parent sits at origin).</summary>
    static void WaterBox(Transform parent, Vector2 origin, float x0, float x1, float y0, float y1)
    {
        var b = parent.gameObject.AddComponent<BoxCollider2D>();
        b.size = new Vector2(x1 - x0, y1 - y0);
        b.offset = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f) - origin;
    }

    /// <summary>Stream x 25..28 over the full map height (cells Shore_W / Water / Shore_E), crossed by the E-W path on
    /// R_Bridge: two water boxes leave the bridge deck y -0.95..0.3 walkable.</summary>
    static void BuildStream(Transform world)
    {
        var root = new GameObject("Stream").transform;
        root.SetParent(world, false);
        PaintCells(StreamI, StreamI + 2, GroundJ0, GroundJ0 + GroundH - 1, GroundKind.Stream);
        var col = new GameObject("Collider").transform;
        col.SetParent(root, false);
        WaterBox(col, Vector2.zero, 25.45f, 27.55f, 0.3f, 22f);    // North
        WaterBox(col, Vector2.zero, 25.45f, 27.55f, -22f, -0.95f); // South
        WaterCaustics(root, Rect.MinMaxRect(25.45f, -22f, 27.55f, 22f), Rect.MinMaxRect(25.45f, 0.3f, 27.55f, 22f),
            Rect.MinMaxRect(25.45f, -22f, 27.55f, -0.95f));
        blockedRects.Add(Rect.MinMaxRect(24f, -21f, 29f, 21f));
        var bridge = ArtGround(root, "R_Bridge", new Vector2(26.5f, -1.0f), 1.25f, -55);
        bridge.gameObject.name = "Bridge";
        LampPost(root, "LampPost_Bridge", new Vector2(23.8f, 1.8f), false); // light "Light_Bridge"
        // Cattails on both banks (Y-sorted, no colliders), clear of the bridge, its lamp and the east watchtower.
        Vector2[] cattails = { new Vector2(24.7f, 6f), new Vector2(24.7f, 12f), new Vector2(24.7f, -7f), new Vector2(24.7f, -14f), new Vector2(28.3f, 9f), new Vector2(28.3f, -11f) };
        for (int i = 0; i < cattails.Length; i++)
            ArtSprite(Prop(root, "Cattails", cattails[i]), i % 2 == 0 ? "F_Cattail_A" : "F_Cattail_B", Vector2.zero, 1f, i % 3 == 1);
    }

    // ---------------- buildings ----------------

    /// <summary>Building from the village art: root at the base (pivot = ground contact, SortingGroup), the sprite, a solid
    /// collider over the measured stilt/base span reaching depth units back from the base line (so the player is blocked
    /// by the posts, walks in front of the stairs and is hidden by the roof when behind it), the footprint caster over the
    /// same span, the drop shadow, an optional sign (above the stairs at signY) and the blocked rect for trees/rocks.
    /// stairX = local x of the stair/door foot.</summary>
    static Transform ArtBuilding(Transform parent, string name, Vector2 basePos, BuildingArt a, bool flip, string signText, float signY, out float stairX)
    {
        var t = Prop(parent, name, basePos);
        var sr = ArtSprite(t, a.sprite, Vector2.zero, 1f, flip);
        Vector2 size = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : new Vector2(5f, 4f);
        float x0 = LocalX(a.sprite, a.spanMinPx, flip), x1 = LocalX(a.sprite, a.spanMaxPx, flip);
        float cx = (x0 + x1) * 0.5f, span = Mathf.Abs(x1 - x0);
        stairX = LocalX(a.sprite, a.stairPx, flip);

        DropShadow(t, new Vector2(size.x + 0.6f, 1.2f));
        FootprintCaster(t, new Vector2(cx, 0.35f), new Vector2(span, 0.7f), false);
        var col = t.gameObject.AddComponent<BoxCollider2D>();
        col.size = new Vector2(span, a.depth);
        col.offset = new Vector2(cx, a.depth * 0.5f);
        if (!string.IsNullOrEmpty(signText))
        {
            var sign = MakeWorldLabel(t, signText, new Vector2(stairX, signY), 36, SignColor, 5f);
            sign.transform.parent.gameObject.name = "Sign";
        }
        blockedRects.Add(Inflate(new Rect(basePos.x - size.x * 0.5f, basePos.y, size.x, size.y), 1f));
        canopyAvoid.Add(new Rect(basePos.x - size.x * 0.5f, basePos.y, size.x, size.y));
        if (Openings.TryGetValue(a.sprite, out var openings))
            foreach (var o in openings) DoorBacking(t, a.sprite, new RectInt(o[0], o[1], o[2] - o[0] + 1, o[3] - o[1] + 1), flip);
        return t;
    }

    // Decoded source sheets (sheet path -> readable texture) for DoorBacking colours; freed at the end of Build().
    static readonly Dictionary<string, Texture2D> sheetPixels = new Dictionary<string, Texture2D>();

    /// <summary>Opaque backing quad (order -1 inside the building's SortingGroup) behind a door/window opening given in
    /// sheet px (top-down; inset 1 px so it stays inside the frame), in the average colour of the rect's opaque pixels.
    /// The art itself is ~98 % opaque, so this stops a player behind the house showing through the dark opening.</summary>
    static void DoorBacking(Transform building, string sprite, RectInt px, bool flip)
    {
        string path = IsSheet2(sprite) ? VillageArt2Setup.SheetPath : VillageArtSetup.SheetPath;
        if (!sheetPixels.TryGetValue(path, out var tex) || tex == null)
        {
            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(path));
            sheetPixels[path] = tex;
        }
        float r = 0f, g = 0f, b = 0f; int n = 0;
        for (int y = px.yMin; y < px.yMax; y++)
            for (int x = px.xMin; x < px.xMax; x++)
            {
                var c = tex.GetPixel(x, tex.height - 1 - y);
                if (c.a <= 0.8f) continue;
                r += c.r; g += c.g; b += c.b; n++;
            }
        var col = n > 0 ? new Color(r / n, g / n, b / n, 1f) : new Color(0.25f, 0.15f, 0.1f, 1f);
        float cx = LocalX(sprite, px.xMin + (px.width - 1) * 0.5f, flip), cy = LocalY(sprite, px.yMin + (px.height - 1) * 0.5f);
        var size = new Vector2(Mathf.Max(1, px.width - 2), Mathf.Max(1, px.height - 2)) / VillageArtSetup.PPU;
        Shape("DoorBacking", building, sqr, col, size, -1, new Vector2(cx, cy));
    }

    /// <summary>Local position of a porch lantern beside the stair top (on the porch post, side +1 right / -1 left of the stairs).</summary>
    static Vector2 PorchLantern(BuildingArt a, float stairX, bool flip, float side = 1f)
    {
        return new Vector2(stairX + side * (flip ? -0.55f : 0.55f), LocalY(a.sprite, a.deckRowPx) + 0.15f);
    }

    static Vector2 Landing(Transform building, float stairX) => (Vector2)building.position + new Vector2(stairX, -LandingDepth);

    static void BuildVillageHead(Transform buildings)
    {
        var a = ArtHouseA;
        var t = ArtBuilding(buildings, "VillageHead", new Vector2(0f, 10f), a, false, "VILLAGE HEAD", 2.9f, out float sx);
        HouseLantern(t, "Light_DoorVillageHead", PorchLantern(a, sx, false, -1f), new Vector2(sx, -0.4f), LanternLight, 0.8f, 4f);
        landingHead = Landing(t, sx);
    }

    static void BuildBlacksmith(Transform buildings, Transform world)
    {
        var a = ArtHutPot;
        var t = ArtBuilding(buildings, "Blacksmith", new Vector2(-17f, 4f), a, false, "BLACKSMITH", 2.3f, out float sx);
        // Lantern on the right door post of the woven door.
        HouseLantern(t, "Light_DoorBlacksmith", new Vector2(LocalX(a.sprite, 1015f), LocalY(a.sprite, 495f)), new Vector2(sx, -0.4f), LanternLight, 0.8f, 4f);
        landingSmith = Landing(t, sx);

        var props = new GameObject("BlacksmithProps").transform;
        props.SetParent(world, false);
        var forge = Prop(props, "Forge", new Vector2(-12.6f, 4.3f));
        DropShadow(forge, new Vector2(2.2f, 0.7f));
        UnlitShape("Glow", forge, cir, new Color(1f, 0.55f, 0.15f, 0.35f), new Vector2(2.6f, 1.6f), -1, new Vector2(0f, 0.8f));
        Shape("Box", forge, sqr, new Color(0.85f, 0.4f, 0.12f), new Vector2(1.6f, 1.2f), 0, new Vector2(0f, 0.6f));
        UnlitShape("Mouth", forge, sqr, new Color(1f, 0.85f, 0.3f), new Vector2(0.8f, 0.45f), 1, new Vector2(0f, 0.55f));
        var fc = forge.gameObject.AddComponent<BoxCollider2D>();
        fc.size = new Vector2(1.6f, 0.8f);
        fc.offset = new Vector2(0f, 0.4f);
        blockedCircles.Add(new Vector3(-12.6f, 4.3f, 2f));
        PointLight("Light_Forge", forge, new Vector2(0f, -0.35f), new Color(1f, 0.55f, 0.2f), 1.3f, 6f, 0.6f, true, 0.55f, 0.25f, 9f);

        var anvil = Prop(props, "Anvil", new Vector2(-14.2f, 2.7f));
        DropShadow(anvil, new Vector2(1.15f, 0.4f));
        FootprintCaster(anvil, new Vector2(0f, 0.15f), new Vector2(0.6f, 0.3f), false);
        Shape("Stand", anvil, sqr, new Color(0.25f, 0.25f, 0.27f), new Vector2(0.35f, 0.45f), 0, new Vector2(0f, 0.22f));
        Shape("Top", anvil, sqr, new Color(0.38f, 0.38f, 0.42f), new Vector2(0.9f, 0.25f), 1, new Vector2(0f, 0.55f));
        var ac = anvil.gameObject.AddComponent<BoxCollider2D>();
        ac.size = new Vector2(0.9f, 0.4f);
        ac.offset = new Vector2(0f, 0.2f);
        blockedCircles.Add(new Vector3(-14.2f, 2.7f, 1.5f));

        BoxCol(Decor(props, "WaterWheel", new Vector2(-20.4f, 3.9f)), new Vector2(1.4f, 0.4f));
        BoxCol(Decor(props, "Crates_Stack", new Vector2(-19.9f, 2.4f)), new Vector2(1.2f, 0.4f));
        CircleCol(Decor(props, "Basket", new Vector2(-18.6f, 2.3f), 0.8f), 0.3f);
        BoxCol(Decor(props, "R_Rack_Weapon", new Vector2(-13.4f, 5.8f), 0.7f), new Vector2(0.8f, 0.3f));
        CircleCol(Decor(props, "R_Shield_Woven", new Vector2(-11.3f, 3.6f)), 0.25f);
        BoxCol(Decor(props, "R_Crate_Big", new Vector2(-20.8f, 5.6f)), new Vector2(1.0f, 0.3f));
    }

    static void BuildShop(Transform buildings, Transform world)
    {
        var a = ArtPavilion;
        var t = ArtBuilding(buildings, "Shop", new Vector2(17f, 4f), a, false, "GENERAL SHOP", 2.3f, out float sx);
        // Lantern under the eave east of the table; its light pools on the ground in front of the counter.
        HouseLantern(t, "Light_ShopStall", new Vector2(sx + 1.4f, 1.9f), new Vector2(sx, -0.4f), new Color(1f, 0.8f, 0.5f), 0.9f, 4.5f, 0.4f);
        landingShop = Landing(t, sx);

        var props = new GameObject("ShopProps").transform;
        props.SetParent(world, false);
        var patch = ArtGround(props, "Ground_Patch", new Vector2(23f, 3.4f), 0.7f, -94);
        patch.gameObject.name = "StallGround";
        var patchSize = patch.sprite != null ? (Vector2)patch.sprite.bounds.size * 0.7f : new Vector2(4f, 1.2f);
        blockedRects.Add(Inflate(new Rect(23f - patchSize.x * 0.5f, 3.4f, patchSize.x, patchSize.y), 1f));
        var stall = Decor(props, "Stall_Market", new Vector2(23f, 4f));
        BoxCol(stall, new Vector2(2.2f, 0.4f));
        FootprintCaster(stall, new Vector2(0f, 0.2f), new Vector2(2.2f, 0.4f), false);
        CircleCol(Decor(props, "Pot_Large", new Vector2(12.7f, 4.3f), 0.8f), 0.4f);
        CircleCol(Decor(props, "Basket_Fish", new Vector2(21.0f, 2.6f), 0.8f), 0.3f);
        var baskets = Decor(props, "R_Stall_Baskets", new Vector2(13.2f, 2.0f));
        BoxCol(baskets, new Vector2(1.8f, 0.3f));
        FootprintCaster(baskets, new Vector2(0f, 0.15f), new Vector2(1.8f, 0.3f), false);
        CircleCol(Decor(props, "R_Basket_ProduceA", new Vector2(19.4f, 2.3f)), 0.25f);
        CircleCol(Decor(props, "R_Basket_ProduceB", new Vector2(19.9f, 1.9f)), 0.25f);
        CircleCol(Decor(props, "R_Basket_ProduceC", new Vector2(11.4f, 2.2f)), 0.25f);
        CircleCol(Decor(props, "R_Sack", new Vector2(21.8f, 2.2f)), 0.25f);
        CircleCol(Decor(props, "R_Sack", new Vector2(22.3f, 2.5f), 1f, true), 0.25f);
    }

    static void BuildDojo(Transform buildings, Transform world)
    {
        // Dojo hall (house B, its woven discs read as training targets) at the back of the yard; its collider meets the north fence.
        var a = ArtHouseB;
        var t = ArtBuilding(buildings, "Dojo", new Vector2(-18.5f, -10.6f), a, false, null, 0f, out float sx);
        HouseLantern(t, "Light_DoorDojo", PorchLantern(a, sx, false), new Vector2(sx, -0.4f), LanternLight, 0.6f, 3f);
        landingRen = Landing(t, sx);

        var yard = new GameObject("DojoYard").transform;
        yard.SetParent(world, false);
        PointLight("Light_Dojo", yard, new Vector2(-16f, -12.4f), new Color(1f, 0.92f, 0.75f), 0.8f, 6.5f, 1f, true, 0.45f);
        var fences = new GameObject("Fences").transform;
        fences.SetParent(yard, false);
        float x0 = DojoYard.xMin, x1 = DojoYard.xMax, y0 = DojoYard.yMin, y1 = DojoYard.yMax;
        // Banner gate = the dojo entrance in the north fence (front-facing, fits the 3/4 view). Two post colliders.
        var gate = Prop(yard, "DojoGate", DojoGatePos);
        DropShadow(gate, new Vector2(2.6f, 0.4f));
        ArtSprite(gate, "Gate_Banner", Vector2.zero);
        float pl = LocalX("Gate_Banner", 316f), pr = LocalX("Gate_Banner", 418f);
        foreach (float px in new[] { pl, pr })
        {
            var pc = gate.gameObject.AddComponent<CircleCollider2D>();
            pc.radius = 0.18f;
            pc.offset = new Vector2(px, 0.1f);
        }
        var sign = MakeWorldLabel(gate, "DOJO", new Vector2((pl + pr) * 0.5f, 2.2f), 36, SignColor, 3f);
        sign.transform.parent.gameObject.name = "Sign";

        Fence(fences, "Fence_North_W", new Vector2(x0, y1), new Vector2(DojoGatePos.x + pl - 0.2f, y1), true);
        Fence(fences, "Fence_North_E", new Vector2(DojoGatePos.x + pr + 0.2f, y1), new Vector2(x1, y1), true);
        Fence(fences, "Fence_South", new Vector2(x0, y0), new Vector2(x1, y0), true);
        Fence(fences, "Fence_West", new Vector2(x0, y0), new Vector2(x0, y1), true);
        Fence(fences, "Fence_East", new Vector2(x1, y0), new Vector2(x1, y1), true);
        blockedRects.Add(Inflate(DojoYard, 1f));

        BoxCol(Decor(yard, "Crate_Long", new Vector2(-21.6f, -15.8f)), new Vector2(1.4f, 0.3f));
        CircleCol(Decor(yard, "Pot_Large", new Vector2(-10.2f, -9.3f), 0.8f), 0.4f);
        BoxCol(Decor(yard, "R_Spears", new Vector2(-22.0f, -12.0f)), new Vector2(1.2f, 0.3f));
        CircleCol(Decor(yard, "R_Shield_Round", new Vector2(-22.2f, -14.2f)), 0.25f);
        // Banners flanking the gate, outside its opening (pole circles only).
        CircleCol(Decor(yard, "R_Banner_Red", new Vector2(-13.7f, -7.9f)), 0.12f);
        CircleCol(Decor(yard, "R_Banner_Red", new Vector2(-10.5f, -7.9f), 1f, true), 0.12f);
    }

    /// <summary>Eleven villager homes: two clusters along the north paths, one by the pond and five Riverside houses on
    /// the north lanes. Five get porch lanterns.</summary>
    static void BuildHomes(Transform buildings)
    {
        var root = new GameObject("Homes").transform;
        root.SetParent(buildings, false);
        Home(root, "Home_NW1", ArtHouseE, new Vector2(-9.5f, 9.4f), false, null, out _);
        Home(root, "Home_NW2", ArtHouseF, new Vector2(-16.5f, 9.4f), false, "Light_DoorHomeNW", out landingLan);
        Home(root, "Home_NW3", ArtHouseD, new Vector2(-23f, 9.4f), false, null, out _);
        Home(root, "Home_NE1", ArtHouseC, new Vector2(9.5f, 9.4f), false, "Light_DoorHomeNE", out _);
        Home(root, "Home_NE2", ArtHouseG, new Vector2(15.5f, 9.4f), false, null, out _);
        Home(root, "Home_SE", ArtHouseE, new Vector2(7.5f, -7.4f), true, "Light_DoorHomeSE", out landingBao);
        // Riverside houses on the two north lanes (y 14..15), bases 0.4 u behind the lane.
        Home(root, "Home_N1", ArtTwoStorey, new Vector2(-9.0f, 15.4f), false, "Light_DoorHomeN1", out landingSen);
        Home(root, "Home_N2", ArtLarge1, new Vector2(-16.0f, 15.4f), false, null, out _);
        Home(root, "Home_N3", ArtMedium3, new Vector2(-22.5f, 15.4f), false, null, out _);
        Home(root, "Home_N4", ArtLarge2, new Vector2(9.0f, 15.4f), false, "Light_DoorHomeN4", out _);
        Home(root, "Home_N5", ArtHouseSmall, new Vector2(14.5f, 15.4f), false, null, out _);
    }

    /// <summary>Riverside huts (not homes): field shed, the net-mender's gazebo by the pond, cloth hut, tall hut and the
    /// lookout across the bridge. Same ArtBuilding path (measured span collider, caster, drop shadow, blocked rect).</summary>
    static void BuildSmallBuildings(Transform buildings)
    {
        var root = new GameObject("SmallBuildings").transform;
        root.SetParent(buildings, false);
        ArtBuilding(root, "FieldShed", new Vector2(21.0f, 15.6f), ArtLongRoof, false, null, 0f, out _);
        var hut = ArtBuilding(root, "NetHut", new Vector2(22.6f, -12.0f), ArtGazebo, false, null, 0f, out float gx);
        // Lantern under the roof eave between the left post and the middle post.
        HouseLantern(hut, "Light_Gazebo", new Vector2(LocalX(ArtGazebo.sprite, 1272f), LocalY(ArtGazebo.sprite, ArtGazebo.deckRowPx)),
            new Vector2(gx, -0.4f), LanternLight, 0.8f, 4f);
        ArtBuilding(root, "ClothHut", new Vector2(-6.4f, -14.6f), ArtHutCloth, false, null, 0f, out _);
        ArtBuilding(root, "TallHut", new Vector2(-26.5f, 3.0f), ArtHutTall, false, null, 0f, out _);
        ArtBuilding(root, "Lookout_East", new Vector2(29.0f, -5.0f), ArtWatchtower, false, null, 0f, out _);
    }

    static Transform Home(Transform parent, string name, BuildingArt a, Vector2 basePos, bool flip, string lightName, out Vector2 landing)
    {
        var t = ArtBuilding(parent, name, basePos, a, flip, null, 0f, out float sx);
        if (lightName != null) HouseLantern(t, lightName, PorchLantern(a, sx, flip), new Vector2(sx, -0.4f), LanternLight, 0.8f, 4f);
        landing = Landing(t, sx);
        homeCount++;
        return t;
    }

    /// <summary>Props from the art sheet (racks, boats, pots, benches, tripod, watchtower). Each registers a blocked rect.</summary>
    static void BuildDecor(Transform world)
    {
        var root = new GameObject("Decor").transform;
        root.SetParent(world, false);
        // Plaza
        BoxCol(Decor(root, "Bench", new Vector2(3.6f, -3.4f)), new Vector2(1.5f, 0.3f));
        BoxCol(Decor(root, "Bench", new Vector2(-2.6f, 4.1f)), new Vector2(1.5f, 0.3f));
        CircleCol(Decor(root, "Tripod_Pot", new Vector2(-2.2f, -4.8f)), 0.3f);
        // Pond
        BoxCol(Decor(root, "Boat_Small", new Vector2(7.0f, -11.6f)), new Vector2(2.2f, 0.4f)); // beached on the west shore
        BoxCol(Decor(root, "Rack_Fish", new Vector2(22.6f, -8.4f)), new Vector2(2.4f, 0.3f));
        // Homes
        BoxCol(Decor(root, "Rack_Cloth", new Vector2(-27.0f, 10.2f), 0.8f), new Vector2(2.0f, 0.3f));
        CircleCol(Decor(root, "Pot_Medium", new Vector2(-12.9f, 9.6f), 0.8f), 0.25f);
        CircleCol(Decor(root, "Pot_Small", new Vector2(-13.4f, 9.3f), 0.8f), 0.25f);
        CircleCol(Decor(root, "Basket", new Vector2(13.0f, 9.6f), 0.8f), 0.25f);
        CircleCol(Decor(root, "Pot_Jar", new Vector2(10.4f, -7.6f), 0.8f), 0.25f);
        CircleCol(Decor(root, "Basket_Fish", new Vector2(4.3f, -7.6f), 0.8f), 0.25f);
        // Lookout near the portal
        var tower = Decor(root, "Watchtower", new Vector2(6.5f, -16.2f));
        BoxCol(tower, new Vector2(2.2f, 0.6f));
        FootprintCaster(tower, new Vector2(0f, 0.3f), new Vector2(2.2f, 0.6f), false);
        var towerArt = tower.GetComponentInChildren<SpriteRenderer>().bounds; // keep broadleaf canopies off the lookout
        canopyAvoid.Add(Rect.MinMaxRect(towerArt.min.x, towerArt.min.y, towerArt.max.x, towerArt.max.y));

        // Waterfront east of the pond (by the net-mender's gazebo) and the hanging net on the west shore.
        var rack = Decor(root, "R_Rack_FishLong", new Vector2(22.6f, -15.2f));
        BoxCol(rack, new Vector2(2.6f, 0.3f));
        FootprintCaster(rack, new Vector2(0f, 0.15f), new Vector2(2.6f, 0.3f), false);
        BoxCol(Decor(root, "R_Net_Big", new Vector2(22.6f, -18.2f)), new Vector2(2.0f, 0.3f));
        // (plan 3.0, -11.2 overlaps LampPost_PathSouth's sprite; moved east, still south of the pond path)
        BoxCol(Decor(root, "R_Net_Hanging", new Vector2(4.4f, -11.4f)), new Vector2(1.0f, 0.3f));
        // (the bare patch in front of the gazebo is painted as ground cells in BuildGround)

        // North lanes: banner pole beside Home_N1, pot and barrel beside the Home_N1 / Home_N4 stairs (off the lane),
        // six short garden fences between the houses (decor, no colliders).
        Decor(root, "R_Pole_Banner", new Vector2(-12.3f, 15.5f));
        CircleCol(Decor(root, "R_Pot_Big", new Vector2(-10.4f, 15.2f), 0.6f), 0.3f);
        CircleCol(Decor(root, "R_Barrel_Fish", new Vector2(10.4f, 15.2f), 0.6f), 0.3f);
        var fences = new (string s, float x)[]
        {
            ("R_Fence_PicketA", -27.1f), ("R_Fence_Rail", -25.4f), ("R_Fence_PicketA", -19.6f),
            ("R_Fence_PicketB", 12.2f), ("R_Fence_PicketC", 16.9f), ("R_Fence_PicketD", 18.3f),
        };
        foreach (var f in fences) Decor(root, f.s, new Vector2(f.x, 15.6f), FenceScale);

        BuildBorder(world);
    }

    /// <summary>Visible border (the solid border is the invisible hedge boxes): stone/mossy/boulder wall pieces edge to
    /// edge along the top (y 20.0) and bottom (y -20.6) with a gap for the stream, bush rows down the sides
    /// (x -30.5 / 30.5, every 1.8 u). Drop shadows, no colliders, no casters.</summary>
    static void BuildBorder(Transform world)
    {
        var root = new GameObject("Border").transform;
        root.SetParent(world, false);
        int k = 0;
        WallRow(root, 20.0f, -30.6f, 24.8f, ref k);
        WallRow(root, 20.0f, 28.2f, 30.6f, ref k);
        WallRow(root, -20.6f, -30.6f, 24.8f, ref k);
        WallRow(root, -20.6f, 28.2f, 30.6f, ref k);
        string[] bushes = { "F_Bush_Big", "F_Bush_BigBare" };
        int b = 0;
        for (float y = -19.0f; y <= 19.0f; y += 1.8f)
        {
            Decor(root, bushes[b % bushes.Length], new Vector2(-30.5f, y), 1f, b % 2 == 1);
            Decor(root, bushes[(b + 1) % bushes.Length], new Vector2(30.5f, y), 1f, b % 2 == 0);
            b++;
        }
    }

    /// <summary>Wall pieces cycling through the five wall sprites, stretched slightly in x so the run fills x0..x1 exactly.</summary>
    static void WallRow(Transform parent, float y, float x0, float x1, ref int k)
    {
        string[] walls = { "R_Wall_StoneA", "R_Wall_StoneB", "R_Wall_StoneC", "R_Wall_Mossy", "R_Wall_Boulder" };
        float len = x1 - x0, sum = 0f;
        var picks = new List<(string s, float w)>();
        for (int i = k; sum < len - 0.5f || picks.Count == 0; i++)
        {
            string s = walls[i % walls.Length];
            var sp = Art(s);
            float w = sp != null ? sp.bounds.size.x : 1.8f;
            picks.Add((s, w));
            sum += w;
        }
        // Drop the last piece if the run then needs less stretching than squeezing with it.
        float last = picks[picks.Count - 1].w;
        if (picks.Count > 1 && Mathf.Abs(len / (sum - last) - 1f) < Mathf.Abs(len / sum - 1f)) { picks.RemoveAt(picks.Count - 1); sum -= last; }
        float sx = len / sum, x = x0;
        foreach (var p in picks)
        {
            float w = p.w * sx;
            Decor(parent, p.s, new Vector2(x + w * 0.5f, y), 1f, k % 3 == 1).GetChild(0).localScale = new Vector3(sx, 1f, 1f);
            x += w;
            k++;
        }
    }

    static void BuildField(Transform world)
    {
        var root = new GameObject("Field").transform;
        root.SetParent(world, false);
        root.localPosition = FieldPos; // the soil is painted by BuildGround
        // Crop rows: small fern clumps, Y-sorted, no colliders.
        for (int row = 0; row < 3; row++)
            for (int c = 0; c < 6; c++)
                ArtSprite(Prop(root, "Crop", new Vector2(-2.5f + c * 1f, -1.25f + row * 0.95f)), "R_Fern_Small", Vector2.zero, 0.5f, (row + c) % 2 == 1);
        var fences = new GameObject("Fences").transform;
        fences.SetParent(root, false);
        float hx = FieldSize.x * 0.5f + 0.3f, hy = FieldSize.y * 0.5f + 0.3f;
        Fence(fences, "Fence_North", new Vector2(-hx, hy), new Vector2(hx, hy), false, "Fence_Garden");
        Fence(fences, "Fence_South", new Vector2(-hx, -hy), new Vector2(hx, -hy), false, "Fence_Garden");
        Fence(fences, "Fence_West", new Vector2(-hx, -hy), new Vector2(-hx, hy), false, "Fence_Garden");
        Fence(fences, "Fence_East", new Vector2(hx, -hy), new Vector2(hx, hy), false, "Fence_Garden");
        blockedRects.Add(Inflate(new Rect(FieldPos - FieldSize * 0.5f, FieldSize), 1.3f));
    }

    /// <summary>Horizontal runs tile the rail sprite (Fence_Section or Fence_Garden) at FenceScale, stretched slightly to
    /// fill the run; vertical runs are Fence_Post sprites every ~0.7 u (side rails would be foreshortened in the 3/4 view).
    /// Each piece is Y-sorted at its base. Solid fences get one box collider (thickness 0.3).</summary>
    static void Fence(Transform parent, string name, Vector2 a, Vector2 b, bool solid, string railSprite = "Fence_Section")
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        Vector2 d = b - a;
        float len = d.magnitude;
        bool horizontal = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
        if (horizontal)
        {
            var s = Art(railSprite);
            float w = (s != null ? s.bounds.size.x : 2.7f) * FenceScale;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / w));
            float sx = len / (n * w) * FenceScale, xs = Mathf.Min(a.x, b.x);
            for (int i = 0; i < n; i++)
            {
                var r = Prop(root, "Rail", new Vector2(xs + (i + 0.5f) * len / n, a.y));
                ArtSprite(r, railSprite, Vector2.zero, new Vector2(sx, FenceScale));
            }
        }
        else
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.7f));
            float ys = Mathf.Min(a.y, b.y);
            for (int i = 0; i <= n; i++)
            {
                var p = Prop(root, "Post", new Vector2(a.x, ys + len * i / n));
                ArtSprite(p, "Fence_Post", Vector2.zero, FenceScale);
            }
        }
        if (!solid) return;
        var col = new GameObject("Collider").AddComponent<BoxCollider2D>();
        col.transform.SetParent(root, false);
        col.transform.localPosition = (a + b) * 0.5f;
        col.size = horizontal ? new Vector2(len + 0.3f, 0.3f) : new Vector2(0.3f, len + 0.3f);
    }

    // ---------------- NPCs ----------------

    /// <summary>Villagers at their building's stair/door landing (filled by the building builders). Returns the NPC count.</summary>
    static int BuildNPCs(Transform player)
    {
        var root = new GameObject("NPCs").transform;

        NPC(root, "ElderHollis", "Elder Hollis", landingHead, new Color(0.55f, 0.35f, 0.75f), new Color(0.95f, 0.85f, 0.4f), new[]
        {
            "Welcome to Ashvale, traveler. I am Hollis, head of this village.",
            "South of the plaza stands the waystone. Touch it and it will carry you to the Scarlet Arena.",
            "The Carmine Warden waits there. Strength alone will not fell it. Study it and find where it is weak.",
            "See Master Ren at the dojo before you go. Brann and Mira will look after your gear.",
        });

        var brann = NPC(root, "Brann", "Brann the Smith", landingSmith, new Color(0.72f, 0.42f, 0.2f), new Color(0.3f, 0.22f, 0.18f), new[]
        {
            "Hah! Another one bound for the arena? Let me see that spear.",
            "Steel is only half of it. One thrust into a weak point does more than a hundred into armor.",
            "The forge isn't taking orders yet, but here's what I'll offer once it is.",
        });
        SetMenu(brann, "FORGE", new[] { "Sharpen Spear (+strike dmg)", "Reinforce Armor (+1 HP)", "Weak-Point Lens (faster Focus)" }, "Upgrades coming soon");

        var mira = NPC(root, "Mira", "Mira the Merchant", landingShop, new Color(0.2f, 0.68f, 0.68f), new Color(0.95f, 0.95f, 0.9f), new[]
        {
            "Welcome to the General Shop! Potions, rations, oil, a bit of everything.",
            "Caravans have been slow since the Warden woke, so the shelves are thin.",
            "Here's what I have. No coin is changing hands yet, but have a look.",
        });
        mira.radius = 1.8f; // she stands at the pavilion's counter table
        SetMenu(mira, "SHOP", new[] { "Healing Draught - 30g", "Travel Rations - 10g", "Lantern Oil - 15g" }, "Trading coming soon - no currency yet");

        NPC(root, "MasterRen", "Master Ren", landingRen, new Color(0.92f, 0.92f, 0.95f), new Color(0.8f, 0.15f, 0.15f), new[]
        {
            "Welcome to the dojo. Before you face the Warden, you must learn to see.",
            "Hold Shift to Focus. Stay near your target and watch; the marks above it fill as you study it.",
            "When the Focus meter fills, weak points glow. Left-click to Strike one: a clean hit deals 15 damage.",
            "Strikes anywhere else barely scratch. Practice on the dummy: it breaks at 100 damage and rebuilds itself.",
        });

        var tomo = NPC(root, "FarmerTomo", "Farmer Tomo", TomoHome, new Color(0.9f, 0.8f, 0.25f), new Color(0.45f, 0.35f, 0.2f), new[]
        {
            "Fine weather for the crops, as long as that Warden keeps its fire to itself.",
            "My field is up north-east. Mind the fence, I only just mended it.",
        });
        var rb = tomo.gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        var wander = tomo.gameObject.AddComponent<NPCWander>();
        wander.radius = 3f; // kinematic: keep its circle clear of props (tripod, benches, Home_SE)
        wander.player = player;
        blockedCircles.Add(new Vector3(TomoHome.x, TomoHome.y, 4f));

        NPC(root, "LittleMei", "Little Mei", new Vector2(11.6f, -8.4f), new Color(0.95f, 0.55f, 0.7f), new Color(1f, 1f, 1f), new[]
        {
            "The pond has frogs! Really big ones!",
            "Grandpa Hollis says the waystone hums at night. I want to see it glow.",
            "Are you going to fight the scary thing in the arena? Be careful!",
        });

        NPC(root, "GrandmaLan", "Grandma Lan", landingLan, new Color(0.75f, 0.55f, 0.85f), new Color(0.9f, 0.3f, 0.3f), new[]
        {
            "Oh, a visitor! Mind the steps, dear, these old stilts creak.",
            "I weave the baskets you see all over Ashvale. My hands still remember every pattern.",
            "We light the lanterns at dusk so travelers find their way home.",
            "When the Warden's smoke rises over the arena, even the river birds go quiet.",
        });

        NPC(root, "FisherBao", "Fisher Bao", landingBao, new Color(0.3f, 0.55f, 0.85f), new Color(0.95f, 0.8f, 0.45f), new[]
        {
            "Morning! The pond's calm today. Good day for mending nets.",
            "That big boat by the reeds was my father's. I still take her out at dawn.",
            "The waystone south of here hums when someone travels. You can feel it in the water.",
        });

        NPC(root, "OldSen", "Old Sen", landingSen, new Color(0.6f, 0.5f, 0.38f), new Color(0.85f, 0.85f, 0.8f), new[]
        {
            "These north houses are the oldest in Ashvale. My grandfather raised this one on twelve stilts.",
            "When the river floods, the whole village climbs up here and waits it out.",
            "Brann says the Warden's fire can melt steel. I say: then don't let it touch you.",
        });

        // Beside the gazebo's front-right post (centred in front of it she would hide the small hut).
        NPC(root, "ThuNetMender", "Thu the Net-Mender", new Vector2(23.55f, -12.35f), new Color(0.35f, 0.7f, 0.45f), new Color(0.95f, 0.75f, 0.35f), new[]
        {
            "Mind the nets, they're drying. I mend every one by hand.",
            "Bao brings in the fish, I keep the nets whole. Fair trade.",
            "Cross the bridge to the east bank if you want a quiet view of the river.",
        });
        return root.childCount;
    }

    /// <summary>Capsule NPC like the player (distinct colour + accent sash, an eye that shows facing), shadow,
    /// name label, small solid collider and a DialogueInteractable.</summary>
    static DialogueInteractable NPC(Transform parent, string id, string speaker, Vector2 pos, Color color, Color accent, string[] lines)
    {
        var t = Prop(parent, "NPC_" + id, pos);
        t.gameObject.AddComponent<CircleCollider2D>().radius = 0.3f;
        DropShadow(t, new Vector2(0.9f, 0.4f));
        FootprintCaster(t, Vector2.zero, new Vector2(0.45f, 0.2f), true);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(t, false);
        visual.localPosition = new Vector3(0f, 0.6f, 0f);
        Shape("Torso", visual, sqr, color, new Vector2(0.6f, 0.6f), 0);
        Shape("CapTop", visual, cir, color, new Vector2(0.6f, 0.6f), 0, new Vector2(0f, 0.3f));
        Shape("CapBottom", visual, cir, color, new Vector2(0.6f, 0.6f), 0, new Vector2(0f, -0.3f));
        Shape("Sash", visual, sqr, accent, new Vector2(0.6f, 0.12f), 1, new Vector2(0f, -0.05f));
        Shape("Eye", visual, cir, new Color(0.1f, 0.1f, 0.12f), new Vector2(0.1f, 0.1f), 2, new Vector2(0.14f, 0.35f));
        var label = MakeWorldLabel(t, speaker, new Vector2(0f, 1.5f), 22, new Color(0.95f, 0.95f, 0.9f), 3f);
        label.transform.parent.gameObject.name = "NameLabel";

        var d = t.gameObject.AddComponent<DialogueInteractable>();
        d.speakerName = speaker;
        d.lines = lines;
        d.visual = visual;
        d.promptVerb = "Talk";
        blockedCircles.Add(new Vector3(pos.x, pos.y, 2f));
        return d;
    }

    static void SetMenu(DialogueInteractable d, string title, string[] items, string footer)
    {
        d.hasMenu = true;
        d.menuTitle = title;
        d.menuItems = items;
        d.menuFooter = footer;
    }

    // ---------------- dojo dummy + readout ----------------

    static TrainingDummy BuildDummy(DummySpriteAssets art)
    {
        bool useSprite = art.idleFirst != null && art.controller != null;
        if (!useSprite) Debug.LogWarning("[VillageBuilder] Training dummy sheets not found in " + DummySpriteSetup.SheetDir + "; building a placeholder capsule dummy.");

        var t = Prop(null, "TrainingDummy", DummyPos);
        t.gameObject.AddComponent<CircleCollider2D>().radius = 0.3f; // static solid base
        DropShadow(t, new Vector2(1.0f, 0.4f));
        FootprintCaster(t, Vector2.zero, new Vector2(0.5f, 0.22f), true);

        SpriteRenderer body;
        Animator animator = null;
        Vector2[] offsets;
        if (useSprite)
        {
            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(t, false);
            body = spriteGo.AddComponent<SpriteRenderer>();
            body.sprite = art.idleFirst;
            // Lit flash material (white hit flash that bypasses the 2D lights); falls back to the unlit flash material.
            var flashMat = BossSpriteSetup.EnsureLitMaterial();
            if (flashMat == null) flashMat = AssetDatabase.LoadAssetAtPath<Material>(BossSpriteSetup.MaterialPath);
            body.sharedMaterial = flashMat != null ? flashMat : mat;
            body.sortingOrder = 0;
            body.color = Color.white;
            animator = spriteGo.AddComponent<Animator>();
            animator.runtimeAnimatorController = art.controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.applyRootMotion = false;
            var px = DummySpriteSetup.WeakPointPixels;
            offsets = new Vector2[px.Length];
            for (int i = 0; i < px.Length; i++) offsets[i] = DummySpriteSetup.PixelToLocal(px[i], art.pivot);
        }
        else
        {
            var visual = new GameObject("Visual").transform;
            visual.SetParent(t, false);
            var straw = new Color(0.78f, 0.62f, 0.35f);
            Shape("Post", visual, sqr, Wood, new Vector2(0.18f, 1.5f), 0, new Vector2(0f, 0.75f));
            body = Shape("Body", visual, sqr, straw, new Vector2(0.6f, 0.7f), 1, new Vector2(0f, 0.85f));
            Shape("Head", visual, cir, straw, new Vector2(0.5f, 0.5f), 1, new Vector2(0f, 1.35f));
            offsets = new[] { new Vector2(0f, 1.25f), new Vector2(0f, 0.75f) };
        }

        var anchors = new GameObject("Anchors").transform;
        anchors.SetParent(t, false);
        var hurt = anchors.gameObject.AddComponent<CapsuleCollider2D>();
        hurt.isTrigger = true;
        hurt.direction = CapsuleDirection2D.Vertical;
        hurt.size = new Vector2(0.8f, 1.4f);
        hurt.offset = new Vector2(0f, 0.75f);

        var points = new WeakPoint[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            var wpGo = new GameObject("WeakPoint_" + i);
            wpGo.transform.SetParent(anchors, false);
            wpGo.transform.localPosition = offsets[i];
            var wcol = wpGo.AddComponent<CircleCollider2D>();
            wcol.isTrigger = true;
            wcol.radius = 0.28f;
            var core = UnlitShape("Core", wpGo.transform, cir, new Color(0.35f, 1f, 1f), Vector2.one * 0.28f, 20);
            var wring = UnlitShape("Ring", wpGo.transform, ring, new Color(0.6f, 1f, 1f, 0.8f), Vector2.one * 0.6f, 21);
            core.enabled = false; wring.enabled = false; wcol.enabled = false;
            var wp = wpGo.AddComponent<WeakPoint>();
            wp.core = core; wp.ring = wring; wp.hitbox = wcol;
            points[i] = wp;
        }

        var markRoot = new GameObject("ObservationMarks").transform;
        markRoot.SetParent(t, false);
        markRoot.localPosition = new Vector3(0f, 1.9f, 0f);
        var marks = new SpriteRenderer[4];
        for (int i = 0; i < marks.Length; i++)
        {
            var m = UnlitShape("Mark_" + i, markRoot, sqr, new Color(1f, 1f, 1f, 0.18f), Vector2.one * 0.18f, 25, new Vector2(-0.45f + i * 0.3f, 0f));
            m.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            m.enabled = false;
            marks[i] = m;
        }

        var weak = t.gameObject.AddComponent<BossWeakPoints>();
        weak.points = points;
        var dummy = t.gameObject.AddComponent<TrainingDummy>();
        dummy.animator = animator;
        dummy.body = body;
        dummy.weakPoints = weak;
        dummy.marks = marks;
        dummy.hurtbox = hurt;
        // Electrified paralysis visuals when struck in the ultimate form (runtime-built).
        var para = t.gameObject.AddComponent<Paralyzable>();
        para.vfx = LightningVfxSetup.EnsureAll(); para.body = body;
        para.fieldScale = 0.75f; // EMP ring 2.25 x 1.5 u under the dummy
        para.sparkAreaCenter = new Vector2(0f, 0.75f); para.sparkAreaSize = new Vector2(0.8f, 1.3f);
        para.labelHeight = 2.4f; para.lightRadius = 2f; para.lightHeight = 0.8f;
        return dummy;
    }

    static void BuildReadoutBoard(TrainingDummy dummy)
    {
        var t = Prop(null, "ReadoutBoard", BoardPos);
        DropShadow(t, new Vector2(2.5f, 0.45f));
        FootprintCaster(t, new Vector2(0f, 0.1f), new Vector2(2f, 0.2f), false);
        Shape("PostL", t, sqr, Wood, new Vector2(0.15f, 1.0f), 0, new Vector2(-0.9f, 0.5f));
        Shape("PostR", t, sqr, Wood, new Vector2(0.15f, 1.0f), 0, new Vector2(0.9f, 0.5f));
        Shape("Frame", t, sqr, new Color(0.35f, 0.24f, 0.14f), new Vector2(2.4f, 1.8f), 1, new Vector2(0f, 1.55f));
        Shape("Board", t, sqr, new Color(0.12f, 0.12f, 0.14f), new Vector2(2.2f, 1.6f), 2, new Vector2(0f, 1.55f));
        var col = t.gameObject.AddComponent<BoxCollider2D>();
        col.size = new Vector2(2f, 0.3f);
        col.offset = new Vector2(0f, 0.15f);

        var label = MakeWorldLabel(t, "DAMAGE TEST", new Vector2(0f, 1.55f), 22, Color.white, 2.2f);
        label.transform.parent.gameObject.name = "ReadoutLabel";
        label.lineSpacing = 1.05f;

        var readout = t.gameObject.AddComponent<DamageTestReadout>();
        readout.dummy = dummy;
        readout.label = label;
        var inter = t.gameObject.AddComponent<DummyInteractable>();
        inter.readout = readout;
        inter.promptVerb = "Reset stats";
        inter.radius = 1.8f;
        inter.promptOffset = new Vector2(0f, 2.9f);
    }

    // ---------------- nature ----------------

    static void BuildNature(Transform world)
    {
        // Portal surroundings and spawn points stay clear.
        blockedCircles.Add(new Vector3(PortalPos.x, PortalPos.y, 3f));
        blockedCircles.Add(new Vector3(FromArenaPos.x, FromArenaPos.y, 2f));
        blockedCircles.Add(new Vector3(SakuraPortalPos.x, SakuraPortalPos.y, 3f));
        blockedCircles.Add(new Vector3(FromSakuraPos.x, FromSakuraPos.y, 2f));
        blockedCircles.Add(new Vector3(DefaultSpawnPos.x, DefaultSpawnPos.y, 2f));
        blockedCircles.Add(new Vector3(BoardPos.x, BoardPos.y, 2f));

        var root = new GameObject("Nature").transform;
        root.SetParent(world, false);
        var rng = new System.Random(1234);
        var scaleRng = new System.Random(777); // separate stream so the position draws keep the old order
        var placed = new List<Vector2>();

        const int TreeTarget = 26, RockTarget = 12, TuftTarget = 16, BushTarget = 18;
        int trees = 0;
        for (int attempt = 0; attempt < 4000 && trees < TreeTarget; attempt++)
        {
            var p = RandomPoint(rng, -18.5f, 17.5f);
            if (IsBlocked(p) || TooClose(placed, p, 2.6f)) continue;
            if (CanopyOverWater(p))
            {
                // Skip the spot but make the draws Tree() would have made, so the other trees keep their seeded spots.
                rng.NextDouble(); scaleRng.NextDouble(); scaleRng.NextDouble();
                continue;
            }
            placed.Add(p);
            Tree(root, p, rng, scaleRng);
            trees++;
        }

        string[] rockSprites = { "F_RockCluster_A", "F_Rock_A", "F_RockCluster_B", "F_Rock_B", "F_RockCluster_C", "F_Rock_C" };
        int rocks = 0;
        for (int attempt = 0; attempt < 4000 && rocks < RockTarget; attempt++)
        {
            var p = RandomPoint(rng, -19f, 19f);
            if (IsBlocked(p) || TooClose(placed, p, 1.6f)) continue;
            placed.Add(p);
            var r = Prop(root, "Rock", p);
            rng.NextDouble(); // old size draw, kept so the later position draws do not move
            string sprite = rockSprites[rocks % rockSprites.Length];
            bool cluster = sprite.StartsWith("F_RockCluster", System.StringComparison.Ordinal);
            DropShadow(r, cluster ? new Vector2(1.5f, 0.45f) : new Vector2(0.9f, 0.3f));
            FootprintCaster(r, new Vector2(0f, cluster ? 0.25f : 0.18f), cluster ? new Vector2(1.3f, 0.5f) : new Vector2(0.8f, 0.35f), true);
            ArtSprite(r, sprite, Vector2.zero, 1f, rocks % 2 == 1);
            var c = r.gameObject.AddComponent<CircleCollider2D>();
            c.radius = cluster ? 0.55f : 0.35f;
            c.offset = new Vector2(0f, cluster ? 0.3f : 0.2f);
            rocks++;
        }
        // Grass tufts, mushrooms and pebbles (decor, no colliders) on their own random stream.
        string[] tuftSprites = { "F_Tuft_A", "F_Mush_Pair", "F_Tuft_B", "F_Mush_Big", "F_Pebbles", "F_Mush_Tiny", "F_Mush_Pair2", "F_Mush_Big2" };
        var trng = new System.Random(4321);
        int tufts = 0;
        for (int attempt = 0; attempt < 4000 && tufts < TuftTarget; attempt++)
        {
            var p = RandomPoint(trng, -19f, 19f);
            if (IsBlocked(p) || TooClose(placed, p, 1.2f)) continue;
            placed.Add(p);
            var g = Prop(root, "Tuft", p);
            ArtSprite(g, tuftSprites[tufts % tuftSprites.Length], Vector2.zero, 1f, tufts % 2 == 1);
            tufts++;
        }

        // Forest bushes and shrubs (decor with a small drop shadow, no colliders) on their own random stream.
        string[] bushSprites = { "F_Bush_Big", "F_Shrub", "F_Bush_BigBare", "F_Shrub_Bare" };
        var brng = new System.Random(5678);
        int bushes = 0;
        for (int attempt = 0; attempt < 4000 && bushes < BushTarget; attempt++)
        {
            var p = RandomPoint(brng, -19f, 19f);
            if (IsBlocked(p) || TooClose(placed, p, 1.4f)) continue;
            placed.Add(p);
            var g = Prop(root, "Bush", p);
            var sr = ArtSprite(g, bushSprites[bushes % bushSprites.Length], Vector2.zero, 1f, bushes % 2 == 1);
            float w = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
            DropShadow(g, new Vector2(w * 0.9f, 0.35f));
            bushes++;
        }

        // Fallen logs (solid, with a footprint caster) on their own stream, placed last so nothing above moves.
        const int LogTarget = 3;
        string[] logSprites = { "F_Log_Moss", "F_Log_Bare", "F_Log_Moss" };
        var lrng = new System.Random(2468);
        int logs = 0;
        for (int attempt = 0; attempt < 4000 && logs < LogTarget; attempt++)
        {
            var p = RandomPoint(lrng, -19f, 19f);
            if (IsBlocked(p) || TooClose(placed, p, 2.0f)) continue;
            placed.Add(p);
            var g = Prop(root, "Log", p);
            DropShadow(g, new Vector2(2.4f, 0.5f));
            FootprintCaster(g, new Vector2(0f, 0.2f), new Vector2(1.8f, 0.4f), false);
            ArtSprite(g, logSprites[logs], Vector2.zero, 1f, logs % 2 == 1);
            BoxCol(g, new Vector2(1.8f, 0.4f));
            logs++;
        }
        if (trees < TreeTarget || rocks < RockTarget || tufts < TuftTarget || bushes < BushTarget || logs < LogTarget)
            Debug.LogWarning("[VillageBuilder] Placed only " + trees + " trees, " + rocks + " rocks, " + tufts + " tufts, " + bushes
                + " bushes and " + logs + " logs.");
    }

    /// <summary>True if even a conifer canopy (~2.4 x 3.8 u above the trunk) at p would cover the pond or the stream.</summary>
    static bool CanopyOverWater(Vector2 p)
    {
        var canopy = new Rect(p.x - 1.2f, p.y + 0.8f, 2.4f, 3.8f);
        return canopy.Overlaps(new Rect(PondPos - PondSize * 0.5f, PondSize)) || canopy.Overlaps(Rect.MinMaxRect(StreamI, GroundJ0, StreamI + 3, GroundJ0 + GroundH));
    }

    // Forest-pack trees (PPU 16, scale 1, pivot = trunk base): 0/1 broadleaf (full/bare), 2/3 conifer (full/bare).
    static readonly string[] TreeKinds = { "F_Tree_Broadleaf", "F_Tree_BroadleafBare", "F_Tree_Conifer", "F_Tree_ConiferBare" };

    /// <summary>Forest tree (the old canopy draw picks the kind) with its trunk base on the root, trunk collider and
    /// footprint caster. A broadleaf whose ~4.4 x 5.3 u canopy would cover a building or the pond becomes a conifer.</summary>
    static void Tree(Transform parent, Vector2 p, System.Random rng, System.Random scaleRng)
    {
        var t = Prop(parent, "Tree", p);
        int kind = Mathf.Min(TreeKinds.Length - 1, (int)(rng.NextDouble() * TreeKinds.Length));
        scaleRng.NextDouble(); // old scale draw, kept so the flip draws stay in order
        bool flip = scaleRng.NextDouble() < 0.5;
        if (kind < 2)
        {
            var canopy = new Rect(p.x - 2.2f, p.y + 0.8f, 4.4f, 5.3f);
            foreach (var r in canopyAvoid) if (r.Overlaps(canopy)) { kind += 2; break; }
        }
        bool broad = kind < 2;
        DropShadow(t, broad ? new Vector2(3.4f, 1.0f) : new Vector2(2.0f, 0.7f));
        FootprintCaster(t, new Vector2(0f, 0.12f), broad ? new Vector2(0.6f, 0.3f) : new Vector2(0.5f, 0.25f), true);
        ArtSprite(t, TreeKinds[kind], Vector2.zero, 1f, flip);
        var c = t.gameObject.AddComponent<CircleCollider2D>();
        c.radius = broad ? 0.28f : 0.24f;
        c.offset = new Vector2(0f, 0.12f);
    }

    static void BuildFlowers(Transform world)
    {
        var root = new GameObject("Flowers").transform;
        root.SetParent(world, false);
        // Small shrubs beside the house doors (Y-sorted decor, no colliders).
        var beds = new[]
        {
            new Vector2(-1.9f, 9.5f), new Vector2(1.9f, 9.5f), new Vector2(-15.0f, 3.5f), new Vector2(-18.4f, 3.5f),
            new Vector2(15.4f, 3.5f), new Vector2(18.6f, 3.5f), new Vector2(-14.2f, -6.6f), new Vector2(-10.0f, -6.6f),
        };
        for (int i = 0; i < beds.Length; i++)
            ArtSprite(Prop(root, "Flower", beds[i]), i % 2 == 0 ? "F_Shrub" : "F_Shrub_Bare", Vector2.zero, 1f, i % 2 == 1);
    }

    // ---------------- helpers ----------------

    /// <summary>Empty root at a position with a SortingGroup, so its children Y-sort as one unit by the root (feet/base).</summary>
    static Transform Prop(Transform parent, string name, Vector2 pos)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.AddComponent<SortingGroup>();
        return go.transform;
    }

    static Sprite Art(string name)
    {
        if (artSprites != null && artSprites.TryGetValue(name, out var s) && s != null) return s;
        Debug.LogWarning("[VillageBuilder] Village art sprite '" + name + "' not found in " + VillageArtSetup.SheetPath);
        return null;
    }

    /// <summary>Sprite-Lit renderer child (Default layer) showing a sliced village-art sprite; pivot = its ground contact.</summary>
    static SpriteRenderer ArtSprite(Transform parent, string sprite, Vector2 localPos, Vector2 scale, bool flip = false, int order = 0)
    {
        var go = new GameObject(sprite);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art(sprite);
        sr.flipX = flip;
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingOrder = order;
        return sr;
    }

    static SpriteRenderer ArtSprite(Transform parent, string sprite, Vector2 localPos, float scale = 1f, bool flip = false, int order = 0)
        => ArtSprite(parent, sprite, localPos, new Vector2(scale, scale), flip, order);

    /// <summary>Flat village-art sprite on the Ground sorting layer.</summary>
    static SpriteRenderer ArtGround(Transform parent, string sprite, Vector2 localPos, float scale, int order)
    {
        var sr = ArtSprite(parent, sprite, localPos, scale, false, order);
        sr.sortingLayerID = GroundLayerId;
        return sr;
    }

    /// <summary>Sheet x pixel -> local x of a placed sprite (scale and flipX applied).</summary>
    static float LocalX(string sprite, float sheetPx, bool flip = false, float scale = 1f)
        => (IsSheet2(sprite) ? VillageArt2Setup.PxToLocalX(sprite, sheetPx) : VillageArtSetup.PxToLocalX(sprite, sheetPx)) * scale * (flip ? -1f : 1f);

    /// <summary>Sheet row (top-down) -> local y above the pivot of a placed sprite.</summary>
    static float LocalY(string sprite, float sheetRow, float scale = 1f)
        => (IsSheet2(sprite) ? VillageArt2Setup.RowToLocalY(sprite, sheetRow) : VillageArtSetup.RowToLocalY(sprite, sheetRow)) * scale;

    /// <summary>Sheet-2 (Riverside atlas) sprites carry the "R_" prefix; their px/rows are sheet-2 source coordinates.</summary>
    static bool IsSheet2(string sprite) => sprite.StartsWith("R_", System.StringComparison.Ordinal);

    /// <summary>Y-sorted prop root with an art sprite, an optional drop shadow and a blocked rect (inflated 1) for trees/rocks.</summary>
    static Transform Decor(Transform parent, string sprite, Vector2 pos, float scale = 1f, bool flip = false, bool shadow = true)
    {
        var t = Prop(parent, sprite, pos);
        var sr = ArtSprite(t, sprite, Vector2.zero, scale, flip);
        Vector2 size = sr.sprite != null ? (Vector2)sr.sprite.bounds.size * scale : Vector2.one;
        if (shadow) DropShadow(t, new Vector2(size.x * 0.9f, Mathf.Clamp(size.x * 0.25f, 0.3f, 0.6f)));
        blockedRects.Add(Inflate(new Rect(pos.x - size.x * 0.5f, pos.y, size.x, size.y), 1f));
        return t;
    }

    /// <summary>Solid box on the prop's base line (front edge at the pivot).</summary>
    static void BoxCol(Transform t, Vector2 size)
    {
        var c = t.gameObject.AddComponent<BoxCollider2D>();
        c.size = size;
        c.offset = new Vector2(0f, size.y * 0.5f);
    }

    static void CircleCol(Transform t, float radius)
    {
        var c = t.gameObject.AddComponent<CircleCollider2D>();
        c.radius = radius;
        c.offset = new Vector2(0f, radius * 0.6f);
    }

    static Rect Inflate(Rect r, float m) => new Rect(r.xMin - m, r.yMin - m, r.width + 2f * m, r.height + 2f * m);

    static Vector2 RandomPoint(System.Random rng, float yMin, float yMax)
    {
        float x = Mathf.Lerp(Bounds.xMin + 1.5f, Bounds.xMax - 1.5f, (float)rng.NextDouble());
        float y = Mathf.Lerp(yMin, yMax, (float)rng.NextDouble());
        return new Vector2(x, y);
    }

    static bool IsBlocked(Vector2 p)
    {
        foreach (var r in blockedRects) if (r.Contains(p)) return true;
        foreach (var c in blockedCircles) if ((p - new Vector2(c.x, c.y)).sqrMagnitude < c.z * c.z) return true;
        return false;
    }

    static bool TooClose(List<Vector2> placed, Vector2 p, float d)
    {
        foreach (var q in placed) if ((q - p).sqrMagnitude < d * d) return true;
        return false;
    }
}
#endif
