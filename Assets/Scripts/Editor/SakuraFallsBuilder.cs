#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static SceneBuilderCommon;

/// <summary>
/// Tools > Build Sakura Falls: (re)builds Assets/Scenes/SakuraFalls.unity from the painted grotto image. The background is
/// one lit sprite; collision, the walkable lake (WaterSurface + island exclusions), the occluder cuts and every anchor come
/// from SakuraLayout (source pixels). Peaceful map (SceneMode.Village): no boss, invulnerable player, no R restart.
/// Also Tools > Sakura > Write Collider Overlay (Temp/Screenshots/sakura_colliders*.jpg).
/// </summary>
public static class SakuraFallsBuilder
{
    const string ScenePath = SakuraFallsScenePath;
    const string OverlayPath = "Temp/Screenshots/sakura_colliders.jpg";

    static int colliderCount;
    /// <summary>Tint of the animated waterfall (pulls the sheet's cyan toward the painting's blue-violet).</summary>
    static readonly Color FallsTint = new Color(0.8f, 0.82f, 1f, 1f);
    /// <summary>Alpha of the additive lake caustics.</summary>
    const float LakeCausticsAlpha = 0.1f;

    [MenuItem("Tools/Build Sakura Falls")]
    public static void Build()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Init();
        var art = SakuraArtSetup.EnsureAll();
        colliderCount = 0;

        var setup = NewSceneWithSystems(SceneMode.Village, "Sakura Falls", SakuraLayout.CamBounds, 0.8f);
        var scene = setup.scene;
        setup.cam.backgroundColor = new Color(0.11f, 0.09f, 0.18f, 1f); // the dark rock of the frame
        SunDir = new Vector2(1f, -0.5f);

        BuildBackground(art);
        BuildCollision();
        var water = BuildWater(art);
        int occluders = BuildOccluders(art);
        BuildWaterfall(art);
        BuildAmbient(art);
        var pool = BuildWaterFx(art);

        var player = BuildPlayer(out var pHealth, out var pCtrl, out var focus);
        var spawnPos = SakuraLayout.PixelToWorld(SakuraLayout.EntranceSpawn);
        player.transform.position = spawnPos;
        var walker = player.AddComponent<WaterWalker>();
        walker.controller = pCtrl;
        walker.strike = player.GetComponent<PlayerStrike>();
        walker.visual = player.transform.Find("Visual");
        var shadow = player.transform.Find("Shadow");
        walker.shadow = shadow != null ? shadow.GetComponent<SpriteRenderer>() : null;
        walker.pool = pool;
        walker.body = player.GetComponent<Rigidbody2D>();
        walker.reflectionMaterial = unlitMat;

        // Travel: waystone at the bottom-centre steps back to the village; arrivals at the top of the steps.
        BuildPortal(null, SakuraLayout.PixelToWorld(SakuraLayout.EntrancePortal), "Village", "FromSakura", "TO VILLAGE",
            lightCastsShadows: false, lightIntensity: 0.8f, lightRadius: 3.5f);
        var spawns = new GameObject("SpawnPoints").transform;
        AddSpawn(spawns, SpawnPoint.DefaultId, spawnPos);
        AddSpawn(spawns, "FromVillage", spawnPos);

        ShrineKeeper();

        // Cross references (GameManager in Village mode makes the player invulnerable in Awake).
        setup.gm.playerHealth = pHealth;
        setup.follow.player = player.transform;
        setup.follow.playerBody = player.GetComponent<Rigidbody2D>();
        setup.follow.boss = null;

        var hud = BuildCommonHUD(pHealth, pCtrl, focus);
        setup.entry.player = player.transform;
        setup.entry.banner = hud.banner;

        var lights = new GameObject("Lights").transform;
        PointLight("Light_Lantern", lights, SakuraLayout.PixelToWorld(SakuraLayout.LanternPos), new Color(1f, 0.8f, 0.5f), 1.0f, 4f, 0.4f,
            false, 0.55f, 0.15f, 6f);
        PointLight("Light_Waterfall", lights, SakuraLayout.PixelToWorld(SakuraLayout.WaterfallBase) + new Vector2(0f, -0.4f),
            new Color(0.6f, 0.85f, 1f), 0.8f, 6f, 0.6f, false);
        PointLight("Light_Rays", lights, SakuraLayout.PixelToWorld(SakuraLayout.LightRaysPos), new Color(1f, 0.95f, 0.8f), 0.5f, 7f, 1f, false);
        var lighting = FinishLighting(setup, 0.85f, new Color(1f, 0.95f, 0.97f));
        AmbientArtSetup.AddRain(setup, lighting, false); // available, off by default (rain is on in the Village only; SceneLighting.SetRain)
        AmbientArtSetup.RegisterCaustics(lighting); // lake caustics, on by default (SceneLighting.SetCaustics)

        EditorSceneManager.MarkSceneDirty(scene);
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);

        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        var size = SakuraLayout.CamBounds.size;
        Debug.Log("[SakuraFallsBuilder] Built " + ScenePath + " and updated Build Settings ([Village, BossArena, SakuraFalls, SampleScene], existing scenes only)."
            + " ppu=" + SakuraLayout.Ppu + " size=" + size.x.ToString("0.00") + "x" + size.y.ToString("0.00")
            + " lights=" + lighting.lights.Length + " shadowLights=" + lighting.shadowLights.Length + " casters=" + casterCount
            + " colliders=" + colliderCount + " occluders=" + occluders + " lakeIslands=" + water.excluded.Length);
    }

    // ---------------- background and collision ----------------

    static void BuildBackground(SakuraArt art)
    {
        var go = new GameObject("Background");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = art.background;
        sr.sharedMaterial = mat;
        sr.sortingLayerID = GroundLayerId;
        sr.sortingOrder = -100;
    }

    static void BuildCollision()
    {
        var root = new GameObject("Collision").transform;
        Edge(root, "Bound_Walkable", SakuraLayout.WalkableBoundary, true);
        var b = SakuraLayout.CamBounds;
        var image = new GameObject("Bound_Image").AddComponent<EdgeCollider2D>();
        image.transform.SetParent(root, false);
        image.points = new[] { new Vector2(b.xMin, b.yMin), new Vector2(b.xMin, b.yMax), new Vector2(b.xMax, b.yMax), new Vector2(b.xMax, b.yMin), new Vector2(b.xMin, b.yMin) };
        colliderCount++;
        var obstacles = new GameObject("Obstacles").transform;
        obstacles.SetParent(root, false);
        foreach (var o in SakuraLayout.Obstacles)
        {
            var go = new GameObject(o.name);
            go.transform.SetParent(obstacles, false);
            var pc = go.AddComponent<PolygonCollider2D>();
            pc.points = SakuraLayout.ToWorld(o.points);
            colliderCount++;
        }
        var faces = new GameObject("PlateauFaces").transform;
        faces.SetParent(root, false);
        foreach (var f in SakuraLayout.PlateauFaces) Edge(faces, f.name, f.points, false);
    }

    static EdgeCollider2D Edge(Transform parent, string name, Vector2[] px, bool closed)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var e = go.AddComponent<EdgeCollider2D>();
        var pts = new List<Vector2>(SakuraLayout.ToWorld(px));
        if (closed) pts.Add(pts[0]);
        e.points = pts.ToArray();
        colliderCount++;
        return e;
    }

    // ---------------- water ----------------

    static WaterSurface BuildWater(SakuraArt art)
    {
        var go = new GameObject("Water");
        var lake = go.AddComponent<PolygonCollider2D>();
        lake.isTrigger = true;
        lake.points = SakuraLayout.ToWorld(SakuraLayout.Lake);
        var ws = go.AddComponent<WaterSurface>();
        var islands = new List<PolygonCollider2D>();
        foreach (var isl in SakuraLayout.Islands)
        {
            var ig = new GameObject(isl.name);
            ig.transform.SetParent(go.transform, false);
            var pc = ig.AddComponent<PolygonCollider2D>();
            pc.isTrigger = true;
            pc.points = SakuraLayout.ToWorld(isl.points);
            islands.Add(pc);
        }
        ws.excluded = islands.ToArray();

        if (art.lakeMask != null && art.shimmer != null)
        {
            var r = SakuraArtSetup.Bounds(SakuraLayout.Lake);
            var sh = new GameObject("LakeShimmer");
            sh.transform.SetParent(go.transform, false);
            sh.transform.position = SakuraLayout.PixelToWorld(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
            var sr = sh.AddComponent<SpriteRenderer>();
            sr.sprite = art.lakeMask;
            sr.sharedMaterial = art.shimmer;
            sr.sortingLayerID = GroundLayerId;
            sr.sortingOrder = -90;
        }

        // Underwater caustics (Assets/ambient/underwater-caustics): one tiled renderer over the lake bounds (128 px tiles
        // = 2.67 u at PPU 48, scaled x1.8 by AddCaustics to a 4.8 u repeat), additive at low alpha, clipped by a SpriteMask made from
        // Sakura_LakeMask (the same mask the shimmer uses) so nothing lands on grass, rock or the islands.
        if (art.lakeMask != null)
        {
            var r = SakuraArtSetup.Bounds(SakuraLayout.Lake);
            var centre = SakuraLayout.PixelToWorld(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
            var maskGo = new GameObject("LakeCausticsMask");
            maskGo.transform.SetParent(go.transform, false);
            maskGo.transform.position = centre;
            var sm = maskGo.AddComponent<SpriteMask>();
            sm.sprite = art.lakeMask;
            sm.alphaCutoff = 0.2f;
            sm.isCustomRangeActive = true; // only the caustics (Ground -88)
            sm.backSortingLayerID = sm.frontSortingLayerID = GroundLayerId;
            sm.backSortingOrder = -89;
            sm.frontSortingOrder = -88;
            var size = new Vector2(r.width, r.height) / SakuraLayout.Ppu;
            AmbientArtSetup.AddCaustics(go.transform, "LakeCaustics", new Rect(centre - size * 0.5f, size), LakeCausticsAlpha, -88);
        }

        var petals = new GameObject("DriftingPetals");
        petals.transform.SetParent(go.transform, false);
        var dp = petals.AddComponent<DriftingPetals>();
        dp.sprite = art.petal;
        dp.surface = ws;
        dp.material = unlitMat;
        dp.sortingLayer = GroundLayerName;
        dp.sortingOrder = -85;
        return ws;
    }

    static int BuildOccluders(SakuraArt art)
    {
        var root = new GameObject("Occluders").transform;
        int n = 0;
        var occ = SakuraLayout.Occluders;
        for (int i = 0; i < occ.Length && i < art.occluders.Length; i++)
        {
            if (art.occluders[i] == null) continue;
            var go = new GameObject(occ[i].name);
            go.transform.SetParent(root, false);
            go.transform.position = SakuraLayout.PixelToWorld(occ[i].ground);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = art.occluders[i];
            sr.sharedMaterial = mat; // same lit material as the background: invisible until it covers something
            sr.sortingOrder = 0;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            n++;
        }
        return n;
    }

    // ---------------- waterfall, ambient, FX pool ----------------

    static void BuildWaterfall(SakuraArt art)
    {
        var root = new GameObject("Waterfall").transform;
        var basePos = SakuraLayout.PixelToWorld(SakuraLayout.WaterfallBase);
        // Animated waterfall (Assets/ambient/waterfall, replaces the old WaterfallStreaks overlay): two instances side by
        // side over the painted column. The sheet's water body is 34 px wide (frame x 7..40, centred on the pivot x 24)
        // and 88 px tall above the pivot, so x scale = column width / 68 and y scale stretches the body from the lake
        // (pivot at FallsBaseY) up past the image top. Start frames half a loop apart so the two halves don't pulse
        // together. Lit like the background; in a SortingGroup whose sort point is FallsSortY (see SakuraLayout).
        var falls = AmbientArtSetup.Load(AmbientArtSetup.Waterfall);
        if (falls.Valid)
        {
            var group = new GameObject("AnimatedFalls");
            group.transform.SetParent(root, false);
            group.transform.position = SakuraLayout.PixelToWorld((SakuraLayout.FallsLeft + SakuraLayout.FallsRight) * 0.5f, SakuraLayout.FallsSortY);
            group.AddComponent<SortingGroup>();
            float colW = SakuraLayout.FallsRight - SakuraLayout.FallsLeft;
            var scale = new Vector3(colW / 68f, (SakuraLayout.FallsBaseY + 2f) / 88f, 1f);
            // The sheet's last 8 rows under the pivot are the pool line (rows 92..95 nearly black); stretched they read as
            // a dark bar on the painted foam, so a mask clips the falls at the pivot line (Default layer range only, so
            // the lake caustics on Ground are not affected).
            var clip = new GameObject("FallsClip");
            clip.transform.SetParent(group.transform, false);
            float clipTop = -40f, clipW = 160f;
            clip.transform.position = SakuraLayout.PixelToWorld((SakuraLayout.FallsLeft + SakuraLayout.FallsRight) * 0.5f, (clipTop + SakuraLayout.FallsBaseY) * 0.5f);
            Vector2 unit = sqr.bounds.size;
            clip.transform.localScale = new Vector3(clipW / SakuraLayout.Ppu / unit.x, (SakuraLayout.FallsBaseY - clipTop) / SakuraLayout.Ppu / unit.y, 1f);
            var clipMask = clip.AddComponent<SpriteMask>();
            clipMask.sprite = sqr;
            clipMask.isCustomRangeActive = true;
            clipMask.backSortingLayerID = clipMask.frontSortingLayerID = SortingLayer.NameToID("Default");
            clipMask.backSortingOrder = -1;
            clipMask.frontSortingOrder = 1;
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Falls_" + i);
                go.transform.SetParent(group.transform, false);
                go.transform.position = SakuraLayout.PixelToWorld(SakuraLayout.FallsLeft + colW * (0.25f + 0.5f * i), SakuraLayout.FallsBaseY);
                go.transform.localScale = scale;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sharedMaterial = mat;
                sr.color = FallsTint;
                sr.sortingOrder = 0;
                sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                AmbientArtSetup.AddLoop(go, falls, i * falls.frames.Length / 2);
            }
        }

        var mist = new GameObject("Mist");
        mist.transform.SetParent(root, false);
        mist.transform.position = basePos + new Vector2(0f, -0.15f);
        var ps = mist.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startColor = new Color(1f, 1f, 1f, 0.35f);
        main.maxParticles = 30;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        var em = ps.emission;
        em.rateOverTime = 12f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.6f, 0.25f, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        vel.y = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient(Color.white, 0.25f, 0.6f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.4f));
        SpriteSheet(ps, art.mist);
        var pr = mist.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = unlitMat;
        pr.sortingOrder = 1;

        var emitter = new GameObject("RippleEmitter");
        emitter.transform.SetParent(root, false);
        emitter.transform.position = SakuraLayout.PixelToWorld(SakuraLayout.WaterfallBase + new Vector2(0f, 14f));
        emitter.AddComponent<WaterRippleEmitter>();
    }

    static void BuildAmbient(SakuraArt art)
    {
        var root = new GameObject("Ambient").transform;
        var b = SakuraLayout.CamBounds;

        var petals = new GameObject("FallingPetals");
        petals.transform.SetParent(root, false);
        petals.transform.position = new Vector3(b.center.x - 1.5f, b.center.y + 1f, 0f); // drift carries them down-right
        var ps = petals.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(1f, 0.9f, 0.95f, 0.95f);
        main.maxParticles = 40;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = 3.5f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(b.width, b.height, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.45f, -0.25f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.3f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.2f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient(Color.white, 0.1f, 0.85f);
        SpriteSheet(ps, art.petal);
        var pr = petals.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = unlitMat;
        pr.sortingOrder = 500;

        if (art.lightRays != null && art.additive != null)
        {
            var r = SakuraArtSetup.Bounds(SakuraLayout.LightShafts);
            var go = new GameObject("LightRays");
            go.transform.SetParent(root, false);
            go.transform.position = SakuraLayout.PixelToWorld(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = art.lightRays;
            sr.sharedMaterial = art.additive;
            sr.color = new Color(1f, 0.95f, 0.85f, 0.35f);
            sr.sortingOrder = 500;
            var pulse = go.AddComponent<AlphaPulse>();
            pulse.minAlpha = 0.25f;
            pulse.maxAlpha = 0.5f;
        }
    }

    static WaterFxPool BuildWaterFx(SakuraArt art)
    {
        var go = new GameObject("WaterFX");
        var pool = go.AddComponent<WaterFxPool>();
        pool.rippleSprite = art.ripple; // droplet landing rings; every ripple if the sheet is missing
        if (File.Exists(AmbientArtSetup.SheetPath(AmbientArtSetup.Ripples)))
        {
            var clip = AmbientArtSetup.Load(AmbientArtSetup.Ripples);
            if (clip.Valid)
            {
                pool.rippleFrames = clip.frames;
                pool.rippleFrameMs = clip.ms[0];
            }
        }
        else Debug.LogWarning("[SakuraFallsBuilder] " + AmbientArtSetup.SheetPath(AmbientArtSetup.Ripples) + " missing; using the generated ring.");
        pool.dropletSprite = art.droplet;
        pool.material = unlitMat;
        pool.rippleSortingLayer = GroundLayerName;
        return pool;
    }

    static Gradient FadeGradient(Color c, float inT, float outT)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inT), new GradientAlphaKey(1f, outT), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    static void SpriteSheet(ParticleSystem ps, Sprite s)
    {
        if (s == null) return;
        var ts = ps.textureSheetAnimation;
        ts.enabled = true;
        ts.mode = ParticleSystemAnimationMode.Sprites;
        while (ts.spriteCount > 0) ts.RemoveSprite(0);
        ts.AddSprite(s);
    }

    // ---------------- NPC ----------------

    /// <summary>Capsule NPC by the stone lantern (local copy of the VillageBuilder.NPC recipe).</summary>
    static void ShrineKeeper()
    {
        var go = new GameObject("NPC_ShrineKeeper");
        var t = go.transform;
        t.position = SakuraLayout.PixelToWorld(SakuraLayout.ShrineKeeper);
        go.AddComponent<SortingGroup>();
        go.AddComponent<CircleCollider2D>().radius = 0.3f;
        DropShadow(t, new Vector2(0.9f, 0.4f));
        FootprintCaster(t, Vector2.zero, new Vector2(0.45f, 0.2f), true);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(t, false);
        visual.localPosition = new Vector3(0f, 0.6f, 0f);
        var robe = new Color(0.92f, 0.9f, 0.86f);
        var sash = new Color(0.85f, 0.25f, 0.35f);
        Shape("Torso", visual, sqr, robe, new Vector2(0.6f, 0.6f), 0);
        Shape("CapTop", visual, cir, robe, new Vector2(0.6f, 0.6f), 0, new Vector2(0f, 0.3f));
        Shape("CapBottom", visual, cir, robe, new Vector2(0.6f, 0.6f), 0, new Vector2(0f, -0.3f));
        Shape("Sash", visual, sqr, sash, new Vector2(0.6f, 0.12f), 1, new Vector2(0f, -0.05f));
        Shape("Eye", visual, cir, new Color(0.1f, 0.1f, 0.12f), new Vector2(0.1f, 0.1f), 2, new Vector2(0.14f, 0.35f));
        var label = MakeWorldLabel(t, "Shrine Keeper", new Vector2(0f, 1.5f), 22, new Color(0.95f, 0.95f, 0.9f), 3f);
        label.transform.parent.gameObject.name = "NameLabel";

        var d = go.AddComponent<DialogueInteractable>();
        d.speakerName = "Shrine Keeper";
        d.lines = new[]
        {
            "Welcome to Sakura Falls. Walk softly; the lake holds anyone with a calm heart.",
            "I light this lantern every dusk. The petals that fall on the water drift toward it.",
            "The waystone on the southern steps will take you back to Ashvale when you are ready.",
        };
        d.visual = visual;
        d.promptVerb = "Talk";
    }

    // ---------------- collider overlay ----------------

    [MenuItem("Tools/Sakura/Write Collider Overlay")]
    public static void WriteColliderOverlay()
    {
        if (!SakuraArtSetup.Load(SakuraArtSetup.SourcePath, out var src, out int w, out int h)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(OverlayPath));
        // Full map at 1280 wide, plus the left and right halves at 1:1 for checking the fit.
        WriteOverlay(OverlayPath, src, w, h, new RectInt(0, 0, w, h), 1280f / w, 2);
        WriteOverlay(OverlayPath.Replace(".jpg", "_left.jpg"), src, w, h, new RectInt(0, 0, 840, h), 1f, 1);
        WriteOverlay(OverlayPath.Replace(".jpg", "_right.jpg"), src, w, h, new RectInt(830, 0, w - 830, h), 1f, 1);
        WriteOverlay(OverlayPath.Replace(".jpg", "_zoom_br.jpg"), src, w, h, new RectInt(1350, 600, 321, 341), 2f, 2);
        Debug.Log("[SakuraFallsBuilder] Wrote collider overlays " + OverlayPath + " (+ _left, _right).");
    }

    static void WriteOverlay(string path, Color32[] src, int w, int h, RectInt r, float scale, int thick)
    {
        int ow = Mathf.RoundToInt(r.width * scale), oh = Mathf.RoundToInt(r.height * scale);
        var o = new Color32[ow * oh];
        for (int y = 0; y < oh; y++)
        for (int x = 0; x < ow; x++)
        {
            var c = src[Mathf.Min(h - 1, r.y + (int)(y / scale)) * w + Mathf.Min(w - 1, r.x + (int)(x / scale))];
            o[y * ow + x] = new Color32((byte)(c.r * 0.8f), (byte)(c.g * 0.8f), (byte)(c.b * 0.8f), 255);
        }
        if (scale >= 2f) // zoom crops: faint grid every 50 source px
        {
            for (int sx = (r.x / 50 + 1) * 50; sx < r.xMax; sx += 50)
                for (int y = 0; y < oh; y++) o[y * ow + Mathf.RoundToInt((sx - r.x) * scale)] = new Color32(255, 255, 255, 255);
            for (int sy = (r.y / 50 + 1) * 50; sy < r.yMax; sy += 50)
                for (int x = 0; x < ow; x++) o[Mathf.RoundToInt((sy - r.y) * scale) * ow + x] = new Color32(255, 255, 255, 255);
        }
        System.Func<Vector2, Vector2> map = p => new Vector2((p.x - r.x) * scale, (p.y - r.y) * scale);
        void Line(Vector2 a, Vector2 b, Color32 c)
        {
            a = map(a); b = map(b);
            int n = Mathf.CeilToInt(Vector2.Distance(a, b)) + 1;
            for (int i = 0; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                for (int dy = -thick / 2; dy <= thick / 2; dy++)
                for (int dx = -thick / 2; dx <= thick / 2; dx++)
                {
                    int x = Mathf.RoundToInt(p.x) + dx, y = Mathf.RoundToInt(p.y) + dy;
                    if (x >= 0 && y >= 0 && x < ow && y < oh) o[y * ow + x] = c;
                }
            }
        }
        void Poly(Vector2[] pts, bool closed, Color32 c)
        {
            for (int i = 0; i + 1 < pts.Length; i++) Line(pts[i], pts[i + 1], c);
            if (closed) Line(pts[pts.Length - 1], pts[0], c);
        }
        void Dot(Vector2 p, Color32 c)
        {
            var q = map(p);
            for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int x = Mathf.RoundToInt(q.x) + dx, y = Mathf.RoundToInt(q.y) + dy;
                if (dx * dx + dy * dy <= 16 && x >= 0 && y >= 0 && x < ow && y < oh) o[y * ow + x] = c;
            }
        }
        var red = new Color32(255, 40, 40, 255);
        var orange = new Color32(255, 150, 0, 255);
        var cyan = new Color32(0, 230, 255, 255);
        var green = new Color32(60, 255, 90, 255);
        var yellow = new Color32(255, 240, 0, 255);
        var magenta = new Color32(255, 0, 255, 255);
        foreach (var occ in SakuraLayout.Occluders) Poly(occ.polygon, true, yellow);
        Poly(SakuraLayout.Lake, true, cyan);
        foreach (var isl in SakuraLayout.Islands) Poly(isl.points, true, green);
        Poly(SakuraLayout.WalkableBoundary, true, red);
        foreach (var ob in SakuraLayout.Obstacles) Poly(ob.points, true, red);
        foreach (var f in SakuraLayout.PlateauFaces) Poly(f.points, false, orange);
        Dot(SakuraLayout.EntrancePortal, magenta);
        Dot(SakuraLayout.EntranceSpawn, magenta);
        Dot(SakuraLayout.ShrineKeeper, magenta);
        foreach (var occ in SakuraLayout.Occluders) Dot(occ.ground, yellow);
        File.WriteAllBytes(path, SakuraArtSetup.EncodeJpg(o, ow, oh, 85));
    }
}
#endif
