#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static SceneBuilderCommon;

/// <summary>Tools > Build Boss Arena: generates placeholder sprites and (re)builds Assets/Scenes/BossArena.unity.</summary>
public static class BossArenaBuilder
{
    const string ScenePath = BossArenaScenePath;

    static readonly Rect Arena = new Rect(-16f, -10f, 32f, 20f);

    [MenuItem("Tools/Build Boss Arena")]
    public static void Build()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Init();
        var art = BossSpriteSetup.EnsureAll();

        // Camera bounds: arena padded by the 1-unit walls on every side, plus ~3 units on top
        // so a boss pinned to the north wall (body, weak points, marks) stays on screen.
        var camBounds = new Rect(Arena.xMin - 1f, Arena.yMin - 1f, Arena.width + 2f, Arena.height + 2f + 3f);
        var setup = NewSceneWithSystems(SceneMode.BossArena, "Scarlet Arena", camBounds, 0f);
        var scene = setup.scene;
        var gm = setup.gm;
        var follow = setup.follow;
        SunDir = new Vector2(-1f, -0.5f); // arena drop shadows fall west-south-west

        BuildArena();
        var player = BuildPlayer(out var pHealth, out var pCtrl, out var focus);
        var boss = BuildBoss(art, out var bHealth, out var bCtrl, out _, out _);

        // Travel: waystone back to the village and the arrival points.
        BuildPortal(null, new Vector2(0f, -8.4f), "Village", "FromArena", "TO VILLAGE",
            lightCastsShadows: false, lightIntensity: 0.8f, lightRadius: 3.5f);
        var spawns = new GameObject("SpawnPoints").transform;
        AddSpawn(spawns, SpawnPoint.DefaultId, new Vector2(0f, -5f));
        AddSpawn(spawns, "FromVillage", new Vector2(0f, -6.8f));

        // Cross references
        gm.playerHealth = pHealth;
        gm.bossHealth = bHealth;
        follow.player = player.transform;
        follow.boss = boss.transform;
        pCtrl.passThroughWhileDodging = new Collider2D[] { boss.GetComponent<CircleCollider2D>() };
        bCtrl.player = player.transform;

        var hud = BuildHUD(bHealth, bCtrl, pHealth, pCtrl, focus);
        setup.entry.player = player.transform;
        setup.entry.banner = hud.banner;

        var lighting = FinishLighting(setup, 0.5f, new Color(0.8f, 0.55f, 0.75f));
        var rain = AmbientArtSetup.AddRain(setup, lighting, false); // available, off by default (rain is on in the Village only; SceneLighting.SetRain)
        AmbientArtSetup.RegisterCaustics(lighting); // no caustics here: empty list, SetCaustics is a no-op

        EditorSceneManager.MarkSceneDirty(scene);
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);

        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        Debug.Log("[BossArenaBuilder] Built " + ScenePath + " and updated Build Settings ([Village, BossArena, SakuraFalls, SampleScene], existing scenes only)."
            + " lights=" + lighting.lights.Length + " shadowLights=" + lighting.shadowLights.Length + " casters=" + casterCount
            + " rain=" + (rain != null && lighting.rainEnabled ? "on" : "off"));
    }

    // ---------------- arena ----------------

    static void BuildArena()
    {
        var root = new GameObject("Arena").transform;
        GroundShape("Ground", root, sqr, new Color(0.14f, 0.16f, 0.2f), Arena.size, -100, Arena.center);

        var checker = new GameObject("Checker").transform;
        checker.SetParent(root, false);
        var light = new Color(0.17f, 0.19f, 0.24f);
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 10; y++)
        {
            if ((x + y) % 2 != 0) continue;
            GroundShape("Tile", checker, sqr, light, Vector2.one * 2f, -90,
                new Vector2(Arena.xMin + 1f + x * 2f, Arena.yMin + 1f + y * 2f));
        }

        var walls = new GameObject("Walls").transform;
        walls.SetParent(root, false);
        var wallColor = new Color(0.38f, 0.38f, 0.42f);
        ShadedWall(walls, "Wall_Top", new Vector2(0f, Arena.yMax + 0.5f), new Vector2(Arena.width + 2f, 1f), wallColor);
        ShadedWall(walls, "Wall_Bottom", new Vector2(0f, Arena.yMin - 0.5f), new Vector2(Arena.width + 2f, 1f), wallColor);
        ShadedWall(walls, "Wall_Left", new Vector2(Arena.xMin - 0.5f, 0f), new Vector2(1f, Arena.height + 2f), wallColor);
        ShadedWall(walls, "Wall_Right", new Vector2(Arena.xMax + 0.5f, 0f), new Vector2(1f, Arena.height + 2f), wallColor);

        // Wall torches on the north wall (flames unlit, lights without shadows) and a dim fill over the centre.
        var lights = new GameObject("Lights").transform;
        lights.SetParent(root, false);
        var torch = new Color(1f, 0.5f, 0.25f);
        foreach (float x in new[] { -6f, 6f })
        {
            string side = x < 0f ? "W" : "E";
            UnlitShape("TorchFlame_" + side, lights, cir, new Color(1f, 0.6f, 0.25f), new Vector2(0.35f, 0.5f), -79, new Vector2(x, 10.2f));
            PointLight("Light_TorchN_" + side, lights, new Vector2(x, 9.4f), torch, 1.2f, 4.5f, 0.3f, false, 0.55f, 0.2f, 8f);
        }
        PointLight("Light_ArenaFill", lights, Vector2.zero, new Color(0.6f, 0.45f, 0.75f), 0.3f, 15f, 4f, false);

        // Decorative pillars (no colliders); root at the base so they Y-sort with characters.
        var deco = new GameObject("Pillars").transform;
        deco.SetParent(root, false);
        foreach (var p in new[] { new Vector2(-13f, 6.5f), new Vector2(13f, 6.5f), new Vector2(-13f, -7.5f), new Vector2(13f, -7.5f) })
        {
            var pillar = new GameObject("Pillar").transform;
            pillar.SetParent(deco, false);
            pillar.localPosition = p;
            pillar.gameObject.AddComponent<SortingGroup>();
            DropShadow(pillar, new Vector2(1.8f, 0.7f));
            FootprintCaster(pillar, new Vector2(0f, 0.1f), new Vector2(1.0f, 0.45f), true);
            Shape("Column", pillar, sqr, new Color(0.3f, 0.3f, 0.36f), new Vector2(1.1f, 2.4f), 0, new Vector2(0f, 1.2f));
            Shape("Cap", pillar, cir, new Color(0.42f, 0.42f, 0.5f), new Vector2(1.1f, 0.55f), 1, new Vector2(0f, 2.4f));
        }

        // Braziers 1.6 units inward from each pillar: the four shadow-casting lights.
        var braziers = new GameObject("Braziers").transform;
        braziers.SetParent(root, false);
        foreach (var p in new[] { new Vector2(-11.4f, 6.3f), new Vector2(11.4f, 6.3f), new Vector2(-11.4f, -7.7f), new Vector2(11.4f, -7.7f) })
            Brazier(braziers, (p.y > 0f ? "N" : "S") + (p.x < 0f ? "W" : "E"), p);
    }

    static void ShadedWall(Transform walls, string name, Vector2 pos, Vector2 size, Color c)
    {
        Wall(walls, name, pos, size, c);
        FootprintCaster(walls, pos, size, false); // walls read as flat tops in this view, so the whole rect casts
    }

    /// <summary>Y-sorted brazier (stand, bowl, unlit flame) with a flickering, shadow-casting light. No collider.</summary>
    static void Brazier(Transform parent, string id, Vector2 pos)
    {
        var go = new GameObject("Brazier_" + id);
        var t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        go.AddComponent<SortingGroup>();
        DropShadow(t, new Vector2(0.9f, 0.35f));
        Shape("Stand", t, sqr, new Color(0.18f, 0.16f, 0.17f), new Vector2(0.35f, 0.6f), 0, new Vector2(0f, 0.3f));
        Shape("Bowl", t, sqr, new Color(0.28f, 0.24f, 0.22f), new Vector2(0.8f, 0.25f), 1, new Vector2(0f, 0.65f));
        UnlitShape("Flame", t, cir, new Color(1f, 0.55f, 0.2f), new Vector2(0.45f, 0.55f), 2, new Vector2(0f, 0.95f));
        PointLight("Light_Brazier_" + id, t, new Vector2(0f, 0.35f), new Color(1f, 0.45f, 0.2f), 2.0f, 6.5f, 0.6f, true, 0.65f, 0.22f, 8f);
    }

    // ---------------- boss ----------------

    static GameObject BuildBoss(BossSpriteAssets art, out BossHealth health, out BossController ctrl, out BossWeakPoints weak, out SpriteRenderer[] marks)
    {
        bool useSprite = art.idleFirst != null;
        if (!useSprite) Debug.LogWarning("[BossArenaBuilder] Boss sprite sheets not found in " + BossSpriteSetup.SheetDir + "; building the placeholder body.");

        var go = new GameObject("Boss");
        go.transform.position = new Vector3(0f, 3f, 0f);
        go.AddComponent<SortingGroup>();
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.mass = 50f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var col = go.AddComponent<CircleCollider2D>();
        col.radius = useSprite ? 0.5f : 1.1f; // sprite: covers the robe footprint
        if (useSprite) col.offset = new Vector2(0f, 0.2f);

        var t = go.transform;
        var shadow = DropShadow(t, useSprite ? new Vector2(1.8f, 0.6f) : new Vector2(3.2f, 1.1f));
        FootprintCaster(t, new Vector2(0f, 0.1f), new Vector2(0.9f, 0.35f), true); // at the root: stays on the ground during the hop
        var body = new GameObject("Body").transform;
        body.SetParent(t, false);

        SpriteRenderer bodySr;
        Animator animator = null;
        Transform eye = null, anchors = null, wpParent;
        Vector2[] offsets;
        float coreSize, ringSize, wpRadius;
        if (useSprite)
        {
            // The sprite pivot is at the feet, so Body sits at the root (the slam hop / windup jitter still move Body).
            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(body, false);
            bodySr = spriteGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = art.idleFirst;
            bodySr.sharedMaterial = art.litMaterial != null ? art.litMaterial : art.material != null ? art.material : mat;
            bodySr.sortingOrder = 0;
            bodySr.color = Color.white;
            animator = spriteGo.AddComponent<Animator>();
            animator.runtimeAnimatorController = art.controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal; // hit-stop (timeScale 0) freezes the sprite too
            animator.applyRootMotion = false;

            // Anchors mirrors with the sprite (localScale.x = facing sign) and holds the hurtbox and weak points.
            anchors = new GameObject("Anchors").transform;
            anchors.SetParent(body, false);
            // Trigger hurtbox over the robe, hood, staff hand and orb so token strikes register on the art.
            var hurt = anchors.gameObject.AddComponent<CapsuleCollider2D>();
            hurt.isTrigger = true;
            hurt.direction = CapsuleDirection2D.Vertical;
            hurt.size = new Vector2(1.1f, 1.7f);
            hurt.offset = new Vector2(0.08f, 0.85f);
            wpParent = anchors;
            var px = BossSpriteSetup.WeakPointPixels;
            offsets = new Vector2[px.Length];
            for (int i = 0; i < px.Length; i++) offsets[i] = BossSpriteSetup.PixelToLocal(px[i], art.pivot);
            coreSize = 0.32f; ringSize = 0.7f; wpRadius = 0.3f;
        }
        else
        {
            bodySr = BuildPlaceholderBody(body, out eye);
            wpParent = body;
            // Offsets are relative to Body (which sits 1.3 above the feet).
            offsets = new[] { new Vector2(-0.7f, 0.3f), new Vector2(0.7f, 0.3f), new Vector2(0f, -0.4f), new Vector2(0f, 0.9f) };
            coreSize = 0.45f; ringSize = 0.95f; wpRadius = 0.35f;
        }

        // Weak points (under Body so they follow the slam hop / windup jitter).
        // Each WeakPoint resolves its owner (BossHealth, an IStrikeTarget) with GetComponentInParent at runtime.
        var points = new WeakPoint[offsets.Length];
        health = go.AddComponent<BossHealth>();
        for (int i = 0; i < offsets.Length; i++)
        {
            var wpGo = new GameObject("WeakPoint_" + i);
            wpGo.transform.SetParent(wpParent, false);
            wpGo.transform.localPosition = offsets[i];
            var wcol = wpGo.AddComponent<CircleCollider2D>();
            wcol.isTrigger = true;
            wcol.radius = wpRadius;
            var core = UnlitShape("Core", wpGo.transform, cir, new Color(0.35f, 1f, 1f), Vector2.one * coreSize, 20);
            var wring = UnlitShape("Ring", wpGo.transform, ring, new Color(0.6f, 1f, 1f, 0.8f), Vector2.one * ringSize, 21);
            core.enabled = false; wring.enabled = false; wcol.enabled = false;
            var wp = wpGo.AddComponent<WeakPoint>();
            wp.core = core; wp.ring = wring; wp.hitbox = wcol;
            points[i] = wp;
        }

        // Observation marks above the head
        var markRoot = new GameObject("ObservationMarks").transform;
        markRoot.SetParent(t, false);
        markRoot.localPosition = new Vector3(0f, useSprite ? 3.0f : 3.1f, 0f); // sprite flame top is at ~2.67
        marks = new SpriteRenderer[4];
        for (int i = 0; i < 4; i++)
        {
            var m = UnlitShape("Mark_" + i, markRoot, sqr, new Color(1f, 1f, 1f, 0.18f), Vector2.one * 0.22f, 25, new Vector2(-0.6f + i * 0.4f, 0f));
            m.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            m.enabled = false;
            marks[i] = m;
        }

        // Dark-flame glow on the flame orb (weak point 3); under Anchors/Body so it follows the hop and the facing flip.
        PointLight("Light_BossFlame", useSprite ? anchors : body, offsets[3], new Color(0.95f, 0.3f, 0.6f), 0.9f, 4f, 0.4f, false, 0.55f, 0.18f, 7f);
        var hop = shadow.gameObject.AddComponent<HopShadow>();
        hop.body = body;

        weak = go.AddComponent<BossWeakPoints>();
        weak.points = points;
        ctrl = go.AddComponent<BossController>();
        ctrl.health = health; ctrl.weakPoints = weak; ctrl.bodyRenderer = bodySr; ctrl.body = body; ctrl.eye = eye;
        ctrl.animator = animator; ctrl.flipRoot = anchors;
        // Electrified paralysis from the player's ultimate form; the visuals are built at runtime.
        var para = go.AddComponent<Paralyzable>();
        para.vfx = LightningVfxSetup.EnsureAll(); para.body = bodySr;
        para.fieldScale = 1.35f; // EMP ring 4.05 x 2.7 u around the 2.7 u tall boss
        para.sparkAreaCenter = new Vector2(0f, 1.1f); para.sparkAreaSize = new Vector2(1.2f, 1.9f);
        para.labelHeight = 3.4f; para.lightRadius = 3f; para.lightHeight = 1.1f;

        var focusTarget = go.AddComponent<BossFocusTarget>();
        focusTarget.health = health; focusTarget.weakPoints = weak; focusTarget.marks = marks;
        return go;
    }

    /// <summary>Fallback circle body used when the boss sprite sheets are missing.</summary>
    static SpriteRenderer BuildPlaceholderBody(Transform body, out Transform eye)
    {
        body.localPosition = new Vector3(0f, 1.3f, 0f);
        var bodySr = Shape("BodySprite", body, cir, new Color(0.7f, 0.08f, 0.15f), Vector2.one * 2.6f, 0);
        // Trigger hurtbox over the visible body so token strikes register on the sprite, not just the feet.
        var hurt = body.gameObject.AddComponent<CircleCollider2D>();
        hurt.isTrigger = true;
        hurt.radius = 1.25f;
        var plate = new Color(0.25f, 0.06f, 0.1f);
        Shape("ShoulderL", body, sqr, plate, new Vector2(0.9f, 0.7f), 1, new Vector2(-1.15f, 0.55f)).transform.localRotation = Quaternion.Euler(0, 0, 20f);
        Shape("ShoulderR", body, sqr, plate, new Vector2(0.9f, 0.7f), 1, new Vector2(1.15f, 0.55f)).transform.localRotation = Quaternion.Euler(0, 0, -20f);
        eye = Shape("Eye", body, cir, new Color(1f, 0.85f, 0.25f), Vector2.one * 0.45f, 2, new Vector2(0f, -0.3f)).transform;
        return bodySr;
    }

    // ---------------- HUD ----------------

    /// <summary>Common HUD plus the arena's boss bar and end panel (the end panel sits below the banner,
    /// dialogue and travel panels so the travel menu stays readable on the end screen; the flash stays last).</summary>
    static HudRefs BuildHUD(BossHealth bHealth, BossController bCtrl, PlayerHealth pHealth, PlayerController pCtrl, FocusSystem focus)
    {
        var refs = BuildCommonHUD(pHealth, pCtrl, focus);
        var hud = refs.hud;
        var root = refs.root;

        // Boss name + bar (top centre)
        hud.bossName = MakeText("BossName", root, "CARMINE WARDEN", 36, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(900f, 50f));
        var barBg = MakeImage("BossBar", root, new Color(0.08f, 0.08f, 0.1f, 0.9f), new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(900f, 28f));
        hud.bossBarRoot = barBg.gameObject;
        hud.bossTrail = MakeFill("Trail", barBg.transform, new Color(1f, 1f, 1f, 0.85f));
        hud.bossFill = MakeFill("Fill", barBg.transform, new Color(0.85f, 0.12f, 0.18f, 1f));

        // End screen
        var panel = MakeImage("EndPanel", root, new Color(0f, 0f, 0f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(panel.rectTransform);
        hud.endTitle = MakeText("Title", panel.transform, "YOU DIED", 72, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1200f, 100f));
        hud.endSub = MakeText("Sub", panel.transform, "Press R to restart", 28, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(800f, 50f));
        hud.endPanel = panel.gameObject;
        panel.gameObject.SetActive(false);
        panel.transform.SetSiblingIndex(refs.banner.transform.GetSiblingIndex());
        refs.flash.transform.SetAsLastSibling();

        hud.bossHealth = bHealth; hud.bossController = bCtrl;
        return refs;
    }
}
#endif
