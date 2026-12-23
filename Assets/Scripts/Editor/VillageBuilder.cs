#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static SceneBuilderCommon;

/// <summary>
/// Tools > Build Village: (re)builds Assets/Scenes/Village.unity, the "Village of Ashvale" hub: plaza, paths,
/// Village Head house, Blacksmith, Shop, fenced Dojo with the training dummy and damage readout, six villager homes,
/// pond, trees, rocks, eight NPCs and the waystone to the Scarlet Arena. Buildings and props use the sprites sliced by
/// VillageArtSetup (Southeast Asian village sheet, PPU 60); each building's collider and shadow caster follow the
/// measured stilt/base span of its art (sheet x pixels), with the pivot at the ground contact so Y-sorting works.
/// Registers the scene at Build Settings index 0.
/// </summary>
public static class VillageBuilder
{
    const string ScenePath = VillageScenePath;

    static readonly Rect Bounds = new Rect(-30f, -20f, 60f, 40f);
    static readonly Rect DojoYard = new Rect(-23f, -17f, 14f, 9f);
    static readonly Vector2 PondPos = new Vector2(15f, -12f);
    static readonly Vector2 PondSize = new Vector2(9f, 5f);
    static readonly Vector2 PortalPos = new Vector2(0f, -17.5f);
    static readonly Vector2 FromArenaPos = new Vector2(0f, -15.5f);
    static readonly Vector2 DefaultSpawnPos = new Vector2(0f, -3f);
    static readonly Vector2 DummyPos = new Vector2(-16f, -13.5f);
    static readonly Vector2 BoardPos = new Vector2(-12.2f, -13.5f);
    static readonly Vector2 FieldPos = new Vector2(22f, 13f);
    static readonly Vector2 FieldSize = new Vector2(6f, 4f);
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

    static Dictionary<string, Sprite> artSprites;
    // Stair/door landings (world), filled by the building builders and used for the NPCs.
    static Vector2 landingHead, landingSmith, landingShop, landingRen, landingLan, landingBao;
    static int homeCount;

    static readonly Color Grass = new Color(0.22f, 0.42f, 0.22f);
    static readonly Color GrassLight = new Color(0.25f, 0.46f, 0.25f);
    static readonly Color Hedge = new Color(0.12f, 0.28f, 0.14f);
    static readonly Color Dirt = new Color(0.55f, 0.45f, 0.3f);
    static readonly Color Stone = new Color(0.62f, 0.6f, 0.56f);
    static readonly Color Wood = new Color(0.45f, 0.3f, 0.18f);
    static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.35f);
    static readonly Color SignColor = new Color(1f, 0.92f, 0.7f);

    // Exclusion zones for the scattered trees and rocks.
    static readonly List<Rect> blockedRects = new List<Rect>();
    static readonly List<Vector3> blockedCircles = new List<Vector3>(); // x, y, radius

    [MenuItem("Tools/Build Village")]
    public static void Build()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Init();
        artSprites = VillageArtSetup.EnsureAll();
        var art = DummySpriteSetup.EnsureAll();
        blockedRects.Clear();
        blockedCircles.Clear();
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
        var buildings = new GameObject("Buildings").transform;
        BuildVillageHead(buildings);
        BuildBlacksmith(buildings, world);
        BuildShop(buildings, world);
        BuildDojo(buildings, world);
        BuildHomes(buildings);
        BuildField(world);
        BuildDecor(world);

        var player = BuildPlayer(out var pHealth, out var pCtrl, out var focus);
        player.transform.position = DefaultSpawnPos;

        int npcs = BuildNPCs(player.transform);
        var dummy = BuildDummy(art);
        BuildReadoutBoard(dummy);

        BuildPortal(null, PortalPos, "BossArena", "FromVillage", "TO SCARLET ARENA",
            lightCastsShadows: true, lightIntensity: 1.0f, lightRadius: 4.5f);
        var spawns = new GameObject("SpawnPoints").transform;
        AddSpawn(spawns, "FromArena", FromArenaPos);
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

        EditorSceneManager.MarkSceneDirty(scene);
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);

        UpdateBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("[VillageBuilder] Built " + ScenePath + " (Build Settings index 0). lights=" + lighting.lights.Length
            + " shadowLights=" + lighting.shadowLights.Length + " casters=" + casterCount + " homes=" + homeCount + " npcs=" + npcs
            + " artSprites=" + artSprites.Count);
    }

    // ---------------- ground ----------------

    static void BuildGround(Transform world)
    {
        var root = new GameObject("Ground").transform;
        root.SetParent(world, false);
        GroundShape("Grass", root, sqr, Grass, Bounds.size, -100, Bounds.center);

        // Sparse lighter patches so motion reads on the large field.
        var checker = new GameObject("Checker").transform;
        checker.SetParent(root, false);
        for (int x = 0; x < 15; x++)
        for (int y = 0; y < 10; y++)
        {
            if ((x + y) % 2 != 0) continue;
            GroundShape("Patch", checker, sqr, GrassLight, Vector2.one * 2f, -98,
                new Vector2(Bounds.xMin + 2f + x * 4f, Bounds.yMin + 2f + y * 4f));
        }

        var hedges = new GameObject("Hedges").transform;
        hedges.SetParent(root, false);
        Wall(hedges, "Hedge_Top", new Vector2(0f, Bounds.yMax + 0.5f), new Vector2(Bounds.width + 2f, 1f), Hedge);
        Wall(hedges, "Hedge_Bottom", new Vector2(0f, Bounds.yMin - 0.5f), new Vector2(Bounds.width + 2f, 1f), Hedge);
        Wall(hedges, "Hedge_Left", new Vector2(Bounds.xMin - 0.5f, 0f), new Vector2(1f, Bounds.height + 2f), Hedge);
        Wall(hedges, "Hedge_Right", new Vector2(Bounds.xMax + 0.5f, 0f), new Vector2(1f, Bounds.height + 2f), Hedge);
    }

    static void PathRect(Transform parent, string name, float xMin, float xMax, float yMin, float yMax)
    {
        var r = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        GroundShape(name, parent, sqr, Dirt, r.size, -95, r.center);
        blockedRects.Add(Inflate(r, 1f));
    }

    static void BuildPaths(Transform world)
    {
        var root = new GameObject("Paths").transform;
        root.SetParent(world, false);
        PathRect(root, "Path_EastWest", -29f, 29f, -1.2f, 1.2f);
        PathRect(root, "Path_NorthSouth", -1.2f, 1.2f, -19f, 9.9f); // reaches the Village Head's stairs
        PathRect(root, "Path_Blacksmith", -17.5f, -15.9f, 1.2f, 4f);
        PathRect(root, "Path_Shop", 16.1f, 17.7f, 1.2f, 4f);
        PathRect(root, "Path_Dojo", -13f, -11.4f, -8f, -1.2f); // to the dojo gate in the north fence
        PathRect(root, "Path_Pond", 1.2f, 11f, -9.8f, -8.6f);
        PathRect(root, "Path_NorthWest", -24f, -1.2f, 7.6f, 8.8f); // in front of the north-west homes
        PathRect(root, "Path_NorthEast", 1.2f, 17f, 7.6f, 8.8f);   // in front of the north-east homes
        // Both posts stand inside the path inflates above (already blocked).
        LampPost(root, "LampPost_PathSouth", new Vector2(2.4f, -10.5f), false);
        LampPost(root, "LampPost_PathWest", new Vector2(-9f, 1.8f), false);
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
        UnlitShape("Lantern", t, sqr, new Color(1f, 0.85f, 0.5f, 0.6f), new Vector2(0.36f, 0.5f), 2, cage);
        var warm = new Color(1f, 0.78f, 0.45f);
        var lightPos = new Vector2(cage.x, 0.35f);
        blockedCircles.Add(new Vector3(pos.x, pos.y, 1.6f)); // keeps trees from overlapping the post
        if (shadows) PointLight("Light_" + name.Substring("LampPost_".Length), t, lightPos, warm, 1.0f, 6f, 0.5f, true, 0.5f, 0.08f, 4f);
        else PointLight("Light_" + name.Substring("LampPost_".Length), t, lightPos, warm, 0.8f, 4.5f, 0.3f, false, 0.55f, 0.08f, 4f);
    }

    /// <summary>Small unlit lantern hung on the building art at lanternPos and its warm, non-shadow light on the ground at lightPos.</summary>
    static void HouseLantern(Transform building, string lightName, Vector2 lanternPos, Vector2 lightPos, Color c, float intensity, float outer, float inner = 0.3f)
    {
        UnlitShape("DoorLantern", building, sqr, new Color(1f, 0.82f, 0.45f), new Vector2(0.22f, 0.26f), 2, lanternPos);
        PointLight(lightName, building, lightPos, c, intensity, outer, inner, false, 0.55f, 0.08f, 4f);
    }

    static readonly Color LanternLight = new Color(1f, 0.75f, 0.4f);

    static void BuildPlaza(Transform world)
    {
        var root = new GameObject("Plaza").transform;
        root.SetParent(world, false);
        GroundShape("PlazaStone", root, cir, Stone, Vector2.one * 12f, -94, Vector2.zero);
        GroundShape("PlazaInner", root, ring, new Color(0.52f, 0.5f, 0.47f), Vector2.one * 7f, -93, Vector2.zero);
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
        GroundShape("Shore", root, cir, new Color(0.45f, 0.4f, 0.28f), PondSize + new Vector2(0.6f, 0.5f), -93);
        GroundShape("Water", root, cir, new Color(0.25f, 0.5f, 0.8f), PondSize, -92);
        GroundShape("Shine", root, cir, new Color(0.55f, 0.75f, 0.95f, 0.5f), new Vector2(2.2f, 0.5f), -91, new Vector2(-1.5f, 1f));
        var col = new GameObject("Collider").AddComponent<CapsuleCollider2D>();
        col.transform.SetParent(root, false);
        col.direction = CapsuleDirection2D.Horizontal;
        col.size = new Vector2(8.6f, 4.6f);
        blockedRects.Add(Inflate(new Rect(PondPos - PondSize * 0.5f, PondSize), 1f));
        // Tree canopies are ~3 u tall, so keep trees further back from the south shore where they would cover the water.
        blockedRects.Add(new Rect(PondPos.x - PondSize.x * 0.5f, PondPos.y - PondSize.y * 0.5f - 3f, PondSize.x, 3f));

        // Reed tufts around the edge (Y-sorted, no colliders).
        float[] angles = { 20f, 55f, 120f, 150f, 200f, 235f, 300f, 335f };
        for (int i = 0; i < angles.Length; i++)
        {
            float r = angles[i] * Mathf.Deg2Rad;
            var reed = Prop(root, "Reeds", new Vector2(Mathf.Cos(r) * 4.5f, Mathf.Sin(r) * 2.5f));
            ArtSprite(reed, i % 2 == 0 ? "Grass_TuftA" : "Grass_TuftB", Vector2.zero, 0.45f, i % 3 == 0);
        }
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
        return t;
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
        GroundShape("FloorMat", yard, sqr, new Color(0.78f, 0.68f, 0.48f), DojoYard.size, -93, DojoYard.center);
        GroundShape("Ring", yard, ring, new Color(0.65f, 0.5f, 0.32f), new Vector2(4.5f, 3f), -92, DummyPos + new Vector2(0f, 0.2f));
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
    }

    /// <summary>Six villager homes in two clusters along the north paths and one by the pond. Three get porch lanterns.</summary>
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
        Decor(root, "Boat_Large", new Vector2(15.0f, -13.0f), 1f, false, false); // on the water; the pond collider blocks
        BoxCol(Decor(root, "Boat_Small", new Vector2(19.8f, -10.6f)), new Vector2(2.2f, 0.4f));
        BoxCol(Decor(root, "Rack_Fish", new Vector2(21.8f, -9.0f)), new Vector2(2.4f, 0.3f));
        BoxCol(Decor(root, "Frame_Net", new Vector2(8.4f, -13.6f)), new Vector2(2.2f, 0.3f));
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
    }

    static void BuildField(Transform world)
    {
        var root = new GameObject("Field").transform;
        root.SetParent(world, false);
        root.localPosition = FieldPos;
        GroundShape("Soil", root, sqr, new Color(0.4f, 0.28f, 0.18f), FieldSize, -96);
        for (int row = 0; row < 4; row++)
            for (int c = 0; c < 6; c++)
                GroundShape("Crop", root, cir, new Color(0.35f, 0.65f, 0.25f), new Vector2(0.45f, 0.35f), -90,
                    new Vector2(-2.5f + c * 1f, -1.4f + row * 0.95f));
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
            "When the Focus meter fills, weak points glow. Press J to Strike one: a clean hit deals 15 damage.",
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

        NPC(root, "LittleMei", "Little Mei", new Vector2(11f, -9.5f), new Color(0.95f, 0.55f, 0.7f), new Color(1f, 1f, 1f), new[]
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
        blockedCircles.Add(new Vector3(DefaultSpawnPos.x, DefaultSpawnPos.y, 2f));
        blockedCircles.Add(new Vector3(BoardPos.x, BoardPos.y, 2f));

        var root = new GameObject("Nature").transform;
        root.SetParent(world, false);
        var rng = new System.Random(1234);
        var scaleRng = new System.Random(777); // separate stream so the position draws keep the old order
        var placed = new List<Vector2>();

        int trees = 0;
        for (int attempt = 0; attempt < 4000 && trees < 30; attempt++)
        {
            var p = RandomPoint(rng, -18.5f, 17.5f);
            if (IsBlocked(p) || TooClose(placed, p, 2.6f)) continue;
            placed.Add(p);
            Tree(root, p, rng, scaleRng);
            trees++;
        }

        string[] rockSprites = { "Rocks_ShrubA", "Rocks_ShrubB", "Bush_Rocks" };
        int rocks = 0;
        for (int attempt = 0; attempt < 4000 && rocks < 12; attempt++)
        {
            var p = RandomPoint(rng, -19f, 19f);
            if (IsBlocked(p) || TooClose(placed, p, 1.6f)) continue;
            placed.Add(p);
            var r = Prop(root, "Rock", p);
            float s = 0.8f + (float)rng.NextDouble() * 0.4f;
            float scale = 0.45f + (s - 0.8f) / 0.4f * 0.15f; // 0.45 .. 0.6
            float k = scale / 0.5f;
            DropShadow(r, new Vector2(1.15f, 0.4f) * k);
            FootprintCaster(r, new Vector2(0f, 0.15f * k), new Vector2(0.8f, 0.4f) * k, true);
            ArtSprite(r, rockSprites[rocks % rockSprites.Length], Vector2.zero, scale, rocks % 2 == 1);
            var c = r.gameObject.AddComponent<CircleCollider2D>();
            c.radius = 0.4f * k;
            c.offset = new Vector2(0f, 0.2f * k);
            rocks++;
        }
        if (trees < 30 || rocks < 12) Debug.LogWarning("[VillageBuilder] Placed only " + trees + " trees and " + rocks + " rocks.");

        // Grass tufts (decor, no colliders) on their own random stream.
        string[] tuftSprites = { "Grass_TuftA", "Grass_TuftB", "Grass_Rock" };
        var trng = new System.Random(4321);
        int tufts = 0;
        for (int attempt = 0; attempt < 4000 && tufts < 16; attempt++)
        {
            var p = RandomPoint(trng, -19f, 19f);
            if (IsBlocked(p) || TooClose(placed, p, 1.2f)) continue;
            placed.Add(p);
            var g = Prop(root, "Tuft", p);
            ArtSprite(g, tuftSprites[tufts % tuftSprites.Length], Vector2.zero, 0.45f, tufts % 2 == 1);
            tufts++;
        }
    }

    /// <summary>Palm or leafy tree sprite (the old dark/light canopy draw picks the kind) with its trunk on the root,
    /// trunk collider and caster.</summary>
    static void Tree(Transform parent, Vector2 p, System.Random rng, System.Random scaleRng)
    {
        var t = Prop(parent, "Tree", p);
        bool palm = rng.NextDouble() < 0.5;
        string s = palm ? "Tree_Palm" : "Tree_Leafy";
        float scale = 1.3f + 0.2f * (float)scaleRng.NextDouble();
        bool flip = scaleRng.NextDouble() < 0.5;
        float trunk = LocalX(s, palm ? 787f : 937f, flip, scale);
        DropShadow(t, new Vector2(2.4f, 0.8f));
        FootprintCaster(t, new Vector2(0f, 0.15f), new Vector2(0.5f, 0.25f), true);
        ArtSprite(t, s, new Vector2(-trunk, 0f), scale, flip);
        var c = t.gameObject.AddComponent<CircleCollider2D>();
        c.radius = 0.3f;
        c.offset = new Vector2(0f, 0.15f);
    }

    static void BuildFlowers(Transform world)
    {
        var root = new GameObject("Flowers").transform;
        root.SetParent(world, false);
        var colors = new[] { new Color(0.95f, 0.3f, 0.35f), new Color(1f, 0.85f, 0.3f), new Color(0.95f, 0.95f, 0.95f), new Color(0.7f, 0.45f, 0.95f) };
        // Small beds beside the house doors (decor, no colliders).
        var beds = new[]
        {
            new Vector2(-1.9f, 9.5f), new Vector2(1.9f, 9.5f), new Vector2(-15.0f, 3.5f), new Vector2(-18.4f, 3.5f),
            new Vector2(15.4f, 3.5f), new Vector2(18.6f, 3.5f), new Vector2(-14.2f, -6.6f), new Vector2(-10.0f, -6.6f),
        };
        int k = 0;
        foreach (var b in beds)
            for (int i = 0; i < 5; i++)
            {
                var off = new Vector2((i - 2) * 0.32f, (i % 2) * 0.22f - 0.1f);
                GroundShape("Flower", root, cir, colors[(k++) % colors.Length], Vector2.one * 0.2f, -90, b + off);
            }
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
        => VillageArtSetup.PxToLocalX(sprite, sheetPx) * scale * (flip ? -1f : 1f);

    /// <summary>Sheet row (top-down) -> local y above the pivot of a placed sprite.</summary>
    static float LocalY(string sprite, float sheetRow, float scale = 1f) => VillageArtSetup.RowToLocalY(sprite, sheetRow) * scale;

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
