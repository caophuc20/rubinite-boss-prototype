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
/// Village Head house, Blacksmith, Shop, fenced Dojo with the training dummy and damage readout, pond, trees,
/// rocks, six NPCs and the waystone to the Scarlet Arena. Registers the scene at Build Settings index 0.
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
        var art = DummySpriteSetup.EnsureAll();
        blockedRects.Clear();
        blockedCircles.Clear();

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
        BuildField(world);

        var player = BuildPlayer(out var pHealth, out var pCtrl, out var focus);
        player.transform.position = DefaultSpawnPos;

        BuildNPCs(player.transform);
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
            + " shadowLights=" + lighting.shadowLights.Length + " casters=" + casterCount);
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
        PathRect(root, "Path_NorthSouth", -1.2f, 1.2f, -19f, 9f);
        PathRect(root, "Path_Blacksmith", -17.8f, -16.2f, 1.2f, 4f);
        PathRect(root, "Path_Shop", 16.2f, 17.8f, 1.2f, 4f);
        PathRect(root, "Path_Dojo", -9f, 0f, -13f, -11f);
        PathRect(root, "Path_Pond", 1.2f, 11f, -9.8f, -8.6f);
        // Both posts stand inside the path inflates above (already blocked), so tree/rock placement is unchanged.
        LampPost(root, "LampPost_PathSouth", new Vector2(1.8f, -10.5f), false);
        LampPost(root, "LampPost_PathWest", new Vector2(-9f, 1.8f), false);
    }

    /// <summary>Lamp post (no collider, not added to the blocked lists): post, unlit lantern head and a warm light whose
    /// pool sits on the ground around the foot. Plaza posts cast shadows, path posts do not.</summary>
    static void LampPost(Transform parent, string name, Vector2 pos, bool shadows)
    {
        var t = Prop(parent, name, pos);
        DropShadow(t, new Vector2(0.5f, 0.2f));
        Shape("Post", t, sqr, new Color(0.22f, 0.2f, 0.2f), new Vector2(0.14f, 1.6f), 0, new Vector2(0f, 0.8f));
        Shape("Cap", t, sqr, new Color(0.18f, 0.16f, 0.16f), new Vector2(0.36f, 0.08f), 1, new Vector2(0f, 1.92f));
        UnlitShape("Lantern", t, sqr, new Color(1f, 0.85f, 0.5f), new Vector2(0.28f, 0.32f), 2, new Vector2(0f, 1.7f));
        var warm = new Color(1f, 0.78f, 0.45f);
        if (shadows) PointLight("Light_" + name.Substring("LampPost_".Length), t, new Vector2(0f, 0.35f), warm, 1.0f, 6f, 0.5f, true, 0.5f, 0.08f, 4f);
        else PointLight("Light_" + name.Substring("LampPost_".Length), t, new Vector2(0f, 0.35f), warm, 0.8f, 4.5f, 0.3f, false, 0.55f, 0.08f, 4f);
    }

    /// <summary>Unlit lantern beside a building door (side -1 left, +1 right) and its warm, non-shadow light just in front of the base.</summary>
    static void DoorLantern(Transform building, string id, float side, float intensity, float outer)
    {
        UnlitShape("DoorLantern", building, sqr, new Color(1f, 0.82f, 0.45f), new Vector2(0.3f, 0.35f), 2, new Vector2(side * 1.1f, 2.0f));
        PointLight("Light_Door" + id, building, new Vector2(side * 1.4f, -0.4f), new Color(1f, 0.75f, 0.4f), intensity, outer, 0.3f, false, 0.55f, 0.08f, 4f);
    }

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

        // Reeds around the edge (Y-sorted, no colliders).
        float[] angles = { 20f, 55f, 120f, 150f, 200f, 235f, 300f, 335f };
        foreach (float a in angles)
        {
            float r = a * Mathf.Deg2Rad;
            var reed = Prop(root, "Reeds", new Vector2(Mathf.Cos(r) * 4.5f, Mathf.Sin(r) * 2.5f));
            var green = new Color(0.25f, 0.5f, 0.2f);
            Shape("Blade0", reed, sqr, green, new Vector2(0.07f, 0.6f), 0, new Vector2(-0.1f, 0.3f));
            Shape("Blade1", reed, sqr, green, new Vector2(0.07f, 0.8f), 0, new Vector2(0f, 0.4f));
            Shape("Blade2", reed, sqr, new Color(0.3f, 0.55f, 0.22f), new Vector2(0.07f, 0.5f), 0, new Vector2(0.1f, 0.25f));
            Shape("Tip", reed, sqr, new Color(0.45f, 0.3f, 0.15f), new Vector2(0.1f, 0.2f), 1, new Vector2(0f, 0.8f));
        }
    }

    // ---------------- buildings ----------------

    /// <summary>Root at the base centre (SortingGroup) with body, roof strip, door, a solid footprint collider
    /// (w x 2 at the base, so the player can walk behind the upper part) and a world label sign.</summary>
    static Transform Building(Transform parent, string name, Vector2 basePos, Vector2 size, Color body, Color roof, string signText)
    {
        var t = Prop(parent, name, basePos);
        float w = size.x, h = size.y;
        DropShadow(t, new Vector2(w + 1.2f, 1.2f));
        FootprintCaster(t, new Vector2(0f, 0.3f), new Vector2(w, 0.6f), false);
        Shape("Body", t, sqr, body, size, 0, new Vector2(0f, h * 0.5f));
        Shape("Roof", t, sqr, roof, new Vector2(w + 0.4f, 1.0f), 1, new Vector2(0f, h));
        Shape("Door", t, sqr, new Color(0.2f, 0.13f, 0.08f), new Vector2(1.2f, 1.8f), 1, new Vector2(0f, 0.9f));
        var window = new Color(0.95f, 0.85f, 0.45f);
        if (w >= 6f)
        {
            UnlitShape("WindowL", t, sqr, window, new Vector2(0.9f, 0.8f), 1, new Vector2(-w * 0.3f, h * 0.55f));
            UnlitShape("WindowR", t, sqr, window, new Vector2(0.9f, 0.8f), 1, new Vector2(w * 0.3f, h * 0.55f));
        }
        var col = t.gameObject.AddComponent<BoxCollider2D>();
        col.size = new Vector2(w, 2f);
        col.offset = new Vector2(0f, 1f);
        var sign = MakeWorldLabel(t, signText, new Vector2(0f, h + 0.7f), 36, SignColor, w + 2f);
        sign.transform.parent.gameObject.name = "Sign";
        blockedRects.Add(Inflate(new Rect(basePos.x - w * 0.5f, basePos.y, w, h), 1f));
        return t;
    }

    static void BuildVillageHead(Transform buildings)
    {
        var t = Building(buildings, "VillageHead", new Vector2(0f, 10f), new Vector2(11f, 6f),
            new Color(0.9f, 0.85f, 0.7f), new Color(0.65f, 0.2f, 0.18f), "VILLAGE HEAD");
        Shape("Banner", t, sqr, new Color(0.55f, 0.35f, 0.75f), new Vector2(0.8f, 1.4f), 2, new Vector2(1.4f, 2.6f));
        Shape("Chimney", t, sqr, new Color(0.4f, 0.35f, 0.32f), new Vector2(0.7f, 1.2f), 0, new Vector2(3.5f, 6.6f));
        DoorLantern(t, "VillageHead", -1f, 0.8f, 4f);
    }

    static void BuildBlacksmith(Transform buildings, Transform world)
    {
        var t = Building(buildings, "Blacksmith", new Vector2(-17f, 4f), new Vector2(7f, 4.5f),
            new Color(0.45f, 0.28f, 0.24f), new Color(0.35f, 0.35f, 0.38f), "BLACKSMITH");
        Shape("Chimney", t, sqr, new Color(0.3f, 0.3f, 0.32f), new Vector2(0.8f, 1.4f), 0, new Vector2(-2.3f, 5.2f));
        Shape("Smoke", t, cir, new Color(0.6f, 0.6f, 0.62f, 0.5f), new Vector2(0.9f, 0.7f), 0, new Vector2(-2.1f, 6.2f));
        DoorLantern(t, "Blacksmith", -1f, 0.8f, 4f);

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
    }

    static void BuildShop(Transform buildings, Transform world)
    {
        var t = Building(buildings, "Shop", new Vector2(17f, 4f), new Vector2(6f, 4f),
            new Color(0.6f, 0.42f, 0.25f), new Color(0.2f, 0.55f, 0.3f), "GENERAL SHOP");
        for (int i = 0; i < 4; i++)
            Shape("Stripe_" + i, t, sqr, i % 2 == 0 ? new Color(0.92f, 0.92f, 0.85f) : new Color(0.2f, 0.55f, 0.3f),
                new Vector2(1.6f, 0.5f), 2, new Vector2(-2.4f + i * 1.6f, 3.0f));

        var props = new GameObject("ShopProps").transform;
        props.SetParent(world, false);
        var counter = Prop(props, "Counter", new Vector2(17f, 2.4f));
        DropShadow(counter, new Vector2(4.6f, 0.6f));
        FootprintCaster(counter, new Vector2(0f, 0.2f), new Vector2(4f, 0.4f), false);
        Shape("Body", counter, sqr, new Color(0.5f, 0.32f, 0.18f), new Vector2(4f, 0.8f), 0, new Vector2(0f, 0.4f));
        Shape("Top", counter, sqr, new Color(0.62f, 0.42f, 0.25f), new Vector2(4.1f, 0.2f), 1, new Vector2(0f, 0.8f));
        Shape("Potion", counter, cir, new Color(0.9f, 0.25f, 0.3f), new Vector2(0.3f, 0.35f), 2, new Vector2(-1.2f, 1.0f));
        Shape("Rations", counter, sqr, new Color(0.8f, 0.7f, 0.45f), new Vector2(0.45f, 0.3f), 2, new Vector2(1.1f, 0.98f));
        var cc = counter.gameObject.AddComponent<BoxCollider2D>();
        cc.size = new Vector2(4f, 0.5f);
        cc.offset = new Vector2(0f, 0.25f);
        // Stall lantern on a short pole at the counter's east end; its light pools on the ground in front of the stall.
        Shape("LanternPole", counter, sqr, Wood, new Vector2(0.08f, 0.5f), 2, new Vector2(1.8f, 0.85f));
        UnlitShape("Lantern", counter, sqr, new Color(1f, 0.82f, 0.45f), new Vector2(0.3f, 0.35f), 3, new Vector2(1.8f, 1.1f));
        PointLight("Light_ShopStall", counter, new Vector2(0f, -0.5f), new Color(1f, 0.8f, 0.5f), 0.9f, 4.5f, 0.4f, false, 0.55f, 0.08f, 4f);
    }

    static void BuildDojo(Transform buildings, Transform world)
    {
        var t = Building(buildings, "Dojo", new Vector2(-16f, -10.5f), new Vector2(8f, 3.5f),
            new Color(0.82f, 0.74f, 0.58f), new Color(0.25f, 0.2f, 0.2f), "DOJO");
        Shape("Emblem", t, cir, new Color(0.75f, 0.15f, 0.15f), new Vector2(0.7f, 0.7f), 2, new Vector2(0f, 2.55f));
        DoorLantern(t, "Dojo", 1f, 0.6f, 3f);

        var yard = new GameObject("DojoYard").transform;
        yard.SetParent(world, false);
        GroundShape("FloorMat", yard, sqr, new Color(0.78f, 0.68f, 0.48f), DojoYard.size, -93, DojoYard.center);
        GroundShape("Ring", yard, ring, new Color(0.65f, 0.5f, 0.32f), new Vector2(4.5f, 3f), -92, DummyPos + new Vector2(0f, 0.2f));
        PointLight("Light_Dojo", yard, new Vector2(-16f, -12.4f), new Color(1f, 0.92f, 0.75f), 0.8f, 6.5f, 1f, true, 0.45f);
        var fences = new GameObject("Fences").transform;
        fences.SetParent(yard, false);
        float x0 = DojoYard.xMin, x1 = DojoYard.xMax, y0 = DojoYard.yMin, y1 = DojoYard.yMax;
        Fence(fences, "Fence_North", new Vector2(x0, y1), new Vector2(x1, y1), true);
        Fence(fences, "Fence_South", new Vector2(x0, y0), new Vector2(x1, y0), true);
        Fence(fences, "Fence_West", new Vector2(x0, y0), new Vector2(x0, y1), true);
        Fence(fences, "Fence_East_S", new Vector2(x1, y0), new Vector2(x1, -13.5f), true);
        Fence(fences, "Fence_East_N", new Vector2(x1, -10.5f), new Vector2(x1, y1), true);
        blockedRects.Add(Inflate(DojoYard, 1f));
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
        Fence(fences, "Fence_North", new Vector2(-hx, hy), new Vector2(hx, hy), false);
        Fence(fences, "Fence_South", new Vector2(-hx, -hy), new Vector2(hx, -hy), false);
        Fence(fences, "Fence_West", new Vector2(-hx, -hy), new Vector2(-hx, hy), false);
        Fence(fences, "Fence_East", new Vector2(hx, -hy), new Vector2(hx, hy), false);
        blockedRects.Add(Inflate(new Rect(FieldPos - FieldSize * 0.5f, FieldSize), 1.3f));
    }

    /// <summary>Posts about every unit plus rails, each piece Y-sorted at its base. Solid fences get one box collider (thickness 0.3).</summary>
    static void Fence(Transform parent, string name, Vector2 a, Vector2 b, bool solid)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        Vector2 d = b - a;
        float len = d.magnitude;
        bool horizontal = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
        int segs = Mathf.Max(1, Mathf.RoundToInt(len));
        var post = new Color(0.42f, 0.28f, 0.16f);
        var rail = new Color(0.55f, 0.38f, 0.22f);
        for (int i = 0; i <= segs; i++)
        {
            var p = Prop(root, "Post", a + d * (i / (float)segs));
            Shape("Wood", p, sqr, post, new Vector2(0.18f, 0.8f), 1, new Vector2(0f, 0.4f));
        }
        float segLen = len / segs;
        for (int i = 0; i < segs; i++)
        {
            Vector2 p0 = a + d * (i / (float)segs), p1 = a + d * ((i + 1) / (float)segs);
            if (horizontal)
            {
                var r = Prop(root, "Rail", new Vector2((p0.x + p1.x) * 0.5f, p0.y));
                Shape("Top", r, sqr, rail, new Vector2(segLen, 0.1f), 0, new Vector2(0f, 0.6f));
                Shape("Low", r, sqr, rail, new Vector2(segLen, 0.1f), 0, new Vector2(0f, 0.3f));
            }
            else
            {
                var r = Prop(root, "Rail", new Vector2(p0.x, Mathf.Min(p0.y, p1.y)));
                Shape("Side", r, sqr, rail, new Vector2(0.12f, segLen), 0, new Vector2(0f, segLen * 0.5f + 0.45f));
            }
        }
        if (!solid) return;
        var col = new GameObject("Collider").AddComponent<BoxCollider2D>();
        col.transform.SetParent(root, false);
        col.transform.localPosition = (a + b) * 0.5f;
        col.size = horizontal ? new Vector2(len + 0.3f, 0.3f) : new Vector2(0.3f, len + 0.3f);
    }

    // ---------------- NPCs ----------------

    static void BuildNPCs(Transform player)
    {
        var root = new GameObject("NPCs").transform;

        NPC(root, "ElderHollis", "Elder Hollis", new Vector2(2f, 9.2f), new Color(0.55f, 0.35f, 0.75f), new Color(0.95f, 0.85f, 0.4f), new[]
        {
            "Welcome to Ashvale, traveler. I am Hollis, head of this village.",
            "South of the plaza stands the waystone. Touch it and it will carry you to the Scarlet Arena.",
            "The Carmine Warden waits there. Strength alone will not fell it. Study it and find where it is weak.",
            "See Master Ren at the dojo before you go. Brann and Mira will look after your gear.",
        });

        var brann = NPC(root, "Brann", "Brann the Smith", new Vector2(-15.6f, 2.3f), new Color(0.72f, 0.42f, 0.2f), new Color(0.3f, 0.22f, 0.18f), new[]
        {
            "Hah! Another one bound for the arena? Let me see that spear.",
            "Steel is only half of it. One thrust into a weak point does more than a hundred into armor.",
            "The forge isn't taking orders yet, but here's what I'll offer once it is.",
        });
        SetMenu(brann, "FORGE", new[] { "Sharpen Spear (+strike dmg)", "Reinforce Armor (+1 HP)", "Weak-Point Lens (faster Focus)" }, "Upgrades coming soon");

        var mira = NPC(root, "Mira", "Mira the Merchant", new Vector2(17f, 3.2f), new Color(0.2f, 0.68f, 0.68f), new Color(0.95f, 0.95f, 0.9f), new[]
        {
            "Welcome to the General Shop! Potions, rations, oil, a bit of everything.",
            "Caravans have been slow since the Warden woke, so the shelves are thin.",
            "Here's what I have. No coin is changing hands yet, but have a look.",
        });
        mira.radius = 2.2f; // she stands behind the counter
        SetMenu(mira, "SHOP", new[] { "Healing Draught - 30g", "Travel Rations - 10g", "Lantern Oil - 15g" }, "Trading coming soon - no currency yet");

        NPC(root, "MasterRen", "Master Ren", new Vector2(-19.5f, -12.5f), new Color(0.92f, 0.92f, 0.95f), new Color(0.8f, 0.15f, 0.15f), new[]
        {
            "Welcome to the dojo. Before you face the Warden, you must learn to see.",
            "Hold Shift to Focus. Stay near your target and watch; the marks above it fill as you study it.",
            "When the Focus meter fills, weak points glow. Press J to Strike one: a clean hit deals 15 damage.",
            "Strikes anywhere else barely scratch. Practice on the dummy: it breaks at 100 damage and rebuilds itself.",
        });

        var tomo = NPC(root, "FarmerTomo", "Farmer Tomo", new Vector2(5f, -4f), new Color(0.9f, 0.8f, 0.25f), new Color(0.45f, 0.35f, 0.2f), new[]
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
        wander.radius = 3.5f;
        wander.player = player;
        blockedCircles.Add(new Vector3(5f, -4f, 4.5f));

        NPC(root, "LittleMei", "Little Mei", new Vector2(11f, -9.5f), new Color(0.95f, 0.55f, 0.7f), new Color(1f, 1f, 1f), new[]
        {
            "The pond has frogs! Really big ones!",
            "Grandpa Hollis says the waystone hums at night. I want to see it glow.",
            "Are you going to fight the scary thing in the arena? Be careful!",
        });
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
        var placed = new List<Vector2>();

        int trees = 0;
        for (int attempt = 0; attempt < 4000 && trees < 30; attempt++)
        {
            var p = RandomPoint(rng, -18.5f, 17.5f);
            if (IsBlocked(p) || TooClose(placed, p, 2.6f)) continue;
            placed.Add(p);
            Tree(root, p, rng);
            trees++;
        }

        int rocks = 0;
        for (int attempt = 0; attempt < 4000 && rocks < 12; attempt++)
        {
            var p = RandomPoint(rng, -19f, 19f);
            if (IsBlocked(p) || TooClose(placed, p, 1.6f)) continue;
            placed.Add(p);
            var r = Prop(root, "Rock", p);
            float s = 0.8f + (float)rng.NextDouble() * 0.4f;
            DropShadow(r, new Vector2(1.15f, 0.4f) * s);
            FootprintCaster(r, new Vector2(0f, 0.15f * s), new Vector2(0.8f, 0.4f) * s, true);
            Shape("Stone", r, cir, new Color(0.5f, 0.5f, 0.52f), new Vector2(0.9f, 0.6f) * s, 0, new Vector2(0f, 0.25f * s));
            Shape("Highlight", r, cir, new Color(0.65f, 0.65f, 0.68f), new Vector2(0.4f, 0.2f) * s, 1, new Vector2(-0.12f * s, 0.38f * s));
            var c = r.gameObject.AddComponent<CircleCollider2D>();
            c.radius = 0.35f * s;
            c.offset = new Vector2(0f, 0.2f * s);
            rocks++;
        }
        if (trees < 30 || rocks < 12) Debug.LogWarning("[VillageBuilder] Placed only " + trees + " trees and " + rocks + " rocks.");
    }

    static void Tree(Transform parent, Vector2 p, System.Random rng)
    {
        var t = Prop(parent, "Tree", p);
        bool dark = rng.NextDouble() < 0.5;
        var canopy = dark ? new Color(0.13f, 0.36f, 0.16f) : new Color(0.18f, 0.45f, 0.2f);
        var top = dark ? new Color(0.18f, 0.45f, 0.2f) : new Color(0.26f, 0.55f, 0.26f);
        DropShadow(t, new Vector2(2.0f, 0.75f));
        FootprintCaster(t, new Vector2(0f, 0.05f), new Vector2(0.5f, 0.25f), true);
        Shape("Trunk", t, sqr, new Color(0.4f, 0.26f, 0.15f), new Vector2(0.4f, 1.0f), 0, new Vector2(0f, 0.5f));
        Shape("Canopy", t, cir, canopy, Vector2.one * 2.4f, 1, new Vector2(0f, 1.8f));
        Shape("CanopyTop", t, cir, top, Vector2.one * 1.5f, 2, new Vector2(-0.25f, 2.1f));
        t.gameObject.AddComponent<CircleCollider2D>().radius = 0.3f;
    }

    static void BuildFlowers(Transform world)
    {
        var root = new GameObject("Flowers").transform;
        root.SetParent(world, false);
        var colors = new[] { new Color(0.95f, 0.3f, 0.35f), new Color(1f, 0.85f, 0.3f), new Color(0.95f, 0.95f, 0.95f), new Color(0.7f, 0.45f, 0.95f) };
        // Small beds beside the house doors (decor, no colliders).
        var beds = new[]
        {
            new Vector2(-3.8f, 9.6f), new Vector2(3.8f, 9.6f), new Vector2(-20f, 3.6f), new Vector2(-14.5f, 3.6f),
            new Vector2(14.8f, 3.6f), new Vector2(19.2f, 3.6f), new Vector2(-11f, -9.6f), new Vector2(-6.5f, -8.8f),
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
