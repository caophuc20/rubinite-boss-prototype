#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Helpers shared by the scene builders (Tools > Build Boss Arena, Tools > Build Village):
/// placeholder sprites, sprite/UI factories, the player prefab-in-code, the scene skeleton (Systems, camera, light),
/// world labels, portals, spawn points, the common HUD and the Build Settings scene list.
/// Call Init() before using any factory.
/// </summary>
public static class SceneBuilderCommon
{
    public const string ArtDir = "Assets/Art/Placeholders";
    public const string BossArenaScenePath = "Assets/Scenes/BossArena.unity";
    public const string VillageScenePath = "Assets/Scenes/Village.unity";
    public const string SakuraFallsScenePath = "Assets/Scenes/SakuraFalls.unity";
    public const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    const string SpriteLitMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat";
    const string SpriteUnlitMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
    public const string GeneratedDir = "Assets/Art/Generated";
    public const string SoftShadowPath = GeneratedDir + "/SoftShadow.png";
    public const string GroundLayerName = "Ground";

    public static Sprite sqr, cir, ring, tri;
    public static Sprite softShadow;
    public static Material mat, unlitMat;
    public static Font font;
    /// <summary>Sorting layer ID of "Ground" (flat ground sprites; the only layer that receives cast shadows).</summary>
    public static int GroundLayerId;

    /// <summary>Loads (or generates) the placeholder sprites, the soft shadow sprite, the Sprite-Lit / Sprite-Unlit
    /// materials and the legacy UI font, and makes sure the Ground sorting layer exists.</summary>
    public static void Init()
    {
        EnsureSortingLayer(GroundLayerName);
        GroundLayerId = SortingLayer.NameToID(GroundLayerName);
        LoadOrCreateSprites();
        softShadow = LoadOrCreateSoftShadow();
        mat = AssetDatabase.LoadAssetAtPath<Material>(SpriteLitMat);
        unlitMat = AssetDatabase.LoadAssetAtPath<Material>(SpriteUnlitMat);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    /// <summary>Adds a sorting layer at the back (index 0, before Default) if no layer has this name. Idempotent.</summary>
    static void EnsureSortingLayer(string name)
    {
        foreach (var l in SortingLayer.layers) if (l.name == name) return;
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("m_SortingLayers");
        var used = new HashSet<long>();
        for (int i = 0; i < layers.arraySize; i++)
        {
            var e = layers.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("name").stringValue == name) return;
            used.Add(e.FindPropertyRelative("uniqueID").longValue);
        }
        var rng = new System.Random();
        long id;
        do id = rng.Next(1, int.MaxValue); while (used.Contains(id));
        layers.InsertArrayElementAtIndex(0);
        var entry = layers.GetArrayElementAtIndex(0);
        entry.FindPropertyRelative("name").stringValue = name;
        entry.FindPropertyRelative("uniqueID").longValue = id;
        entry.FindPropertyRelative("locked").boolValue = false;
        tagManager.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        // The 2D renderer only picks up a sorting layer added in this session after a domain reload
        // (sprites on it were not drawn until then), so request one; it runs after the current build finishes.
        EditorUtility.RequestScriptReload();
        Debug.Log("[SceneBuilderCommon] Added sorting layer '" + name + "' before Default.");
    }

    /// <summary>64x32 soft ellipse (white, radial alpha falloff) used for every drop shadow. Bilinear on purpose:
    /// it is a blur, not pixel art. The PNG is written only if missing; importer settings are fixed when wrong.</summary>
    static Sprite LoadOrCreateSoftShadow()
    {
        Directory.CreateDirectory(GeneratedDir);
        const int w = 64, h = 32;
        if (!File.Exists(SoftShadowPath))
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w * 0.5f) / (w * 0.5f), dy = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = d >= 1f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, d));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(SoftShadowPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SoftShadowPath, ImportAssetOptions.ForceSynchronousImport);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(SoftShadowPath);
        if (ti != null)
        {
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            bool ok = ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(ti.spritePixelsPerUnit, 64f) && ti.filterMode == FilterMode.Bilinear
                && ti.wrapMode == TextureWrapMode.Clamp && !ti.mipmapEnabled && ti.alphaIsTransparency
                && ti.textureCompression == TextureImporterCompression.Uncompressed
                && settings.spriteAlignment == (int)SpriteAlignment.Center;
            if (!ok)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 64f;
                ti.filterMode = FilterMode.Bilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                ti.SetTextureSettings(settings);
                ti.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(SoftShadowPath);
    }

    /// <summary>Build Settings = [Village, BossArena, SakuraFalls, SampleScene] (the game starts in the village),
    /// keeping only the scenes that exist, all enabled. Every builder calls this, so the order stays the same.</summary>
    public static void UpdateBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>();
        foreach (var path in new[] { VillageScenePath, BossArenaScenePath, SakuraFallsScenePath, SampleScenePath })
            if (File.Exists(path)) scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ---------------- sprites ----------------

    static void LoadOrCreateSprites()
    {
        Directory.CreateDirectory(ArtDir);
        sqr = LoadOrCreate("Square", SpriteLibrary.Shape.Square);
        cir = LoadOrCreate("Circle", SpriteLibrary.Shape.Circle);
        ring = LoadOrCreate("Ring", SpriteLibrary.Shape.Ring);
        tri = LoadOrCreate("Triangle", SpriteLibrary.Shape.Triangle);
    }

    static Sprite LoadOrCreate(string name, SpriteLibrary.Shape shape)
    {
        string path = ArtDir + "/" + name + ".png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            tex.SetPixels32(SpriteLibrary.ShapePixels(shape, 64));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti != null && (ti.textureType != TextureImporterType.Sprite || !Mathf.Approximately(ti.spritePixelsPerUnit, 64f)
            || ti.textureCompression != TextureImporterCompression.Uncompressed || ti.mipmapEnabled))
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 64f;
            ti.filterMode = FilterMode.Bilinear;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    public static SpriteRenderer Shape(string name, Transform parent, Sprite s, Color c, Vector2 scale, int order, Vector2 localPos = default)
    {
        var sr = SpriteLibrary.CreateShape(name, parent, s, c, scale, order);
        if (mat != null) sr.sharedMaterial = mat;
        sr.transform.localPosition = localPos;
        return sr;
    }

    /// <summary>Flat ground sprite on the Ground sorting layer (receives cast shadows; drawn behind everything on Default).</summary>
    public static SpriteRenderer GroundShape(string name, Transform parent, Sprite s, Color c, Vector2 scale, int order, Vector2 localPos = default)
    {
        var sr = Shape(name, parent, s, c, scale, order, localPos);
        sr.sortingLayerID = GroundLayerId;
        return sr;
    }

    /// <summary>Sprite with the URP Sprite-Unlit material: gameplay-critical or emissive bits that 2D lights must not dim.</summary>
    public static SpriteRenderer UnlitShape(string name, Transform parent, Sprite s, Color c, Vector2 scale, int order, Vector2 localPos = default)
    {
        var sr = Shape(name, parent, s, c, scale, order, localPos);
        if (unlitMat != null) sr.sharedMaterial = unlitMat;
        return sr;
    }

    // ---------------- lighting ----------------

    /// <summary>Direction the drop shadows fall in this scene (one sun per scene). Set by the builder after NewSceneWithSystems.</summary>
    public static Vector2 SunDir = new Vector2(1f, -0.5f);
    static readonly List<Light2D> sceneLights = new List<Light2D>();
    static readonly List<Light2D> sceneShadowLights = new List<Light2D>();
    public static int casterCount;

    /// <summary>Soft drop shadow (generated SoftShadow sprite) named "Shadow", order -40, offset along SunDir.
    /// size = world size of the ellipse.</summary>
    public static SpriteRenderer DropShadow(Transform parent, Vector2 size, float alpha = 0.42f)
    {
        var sr = Shape("Shadow", parent, softShadow != null ? softShadow : cir, new Color(0f, 0f, 0f, alpha),
            softShadow != null ? new Vector2(size.x, size.y * 2f) : size, -40,
            new Vector2(SunDir.x * size.x * 0.12f, SunDir.y * size.y * 0.25f));
        return sr;
    }

    static int[] AllSortingLayerIds()
    {
        var layers = SortingLayer.layers;
        var ids = new int[layers.Length];
        for (int i = 0; i < layers.Length; i++) ids[i] = layers[i].id;
        return ids;
    }

    /// <summary>Point Light2D on its own child object, targeting every sorting layer. flicker &gt; 0 adds a LightFlicker.
    /// Recorded for the scene's SceneLighting toggle.</summary>
    public static Light2D PointLight(string name, Transform parent, Vector2 localPos, Color c, float intensity, float outer, float inner,
        bool shadows, float shadowIntensity = 0.55f, float flicker = 0f, float flickerSpeed = 6f)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.blendStyleIndex = 0;
        l.color = c;
        l.intensity = intensity;
        l.pointLightOuterRadius = outer;
        l.pointLightInnerRadius = inner;
        l.falloffIntensity = 0.6f;
        l.shadowsEnabled = shadows;
        l.shadowIntensity = shadowIntensity;
        l.shadowSoftness = 0.3f;
        l.targetSortingLayers = AllSortingLayerIds();
        if (flicker > 0f)
        {
            var f = go.AddComponent<LightFlicker>();
            f.intensityAmount = flicker;
            f.speed = flickerSpeed;
        }
        sceneLights.Add(l);
        if (shadows) sceneShadowLights.Add(l);
        return l;
    }

    /// <summary>Footprint-only shadow caster: child "ShadowCaster" (no renderer) at center with a rectangle or 12-point
    /// ellipse path of the given size. CastShadow only; shadows land on the Ground layer only.</summary>
    public static ShadowCaster2D FootprintCaster(Transform parent, Vector2 center, Vector2 size, bool ellipse)
    {
        var go = new GameObject("ShadowCaster");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        var caster = go.AddComponent<ShadowCaster2D>();

        Vector3[] path;
        float hx = size.x * 0.5f, hy = size.y * 0.5f;
        if (ellipse)
        {
            path = new Vector3[12];
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                path[i] = new Vector3(Mathf.Cos(a) * hx, Mathf.Sin(a) * hy, 0f);
            }
        }
        else path = new[] { new Vector3(-hx, -hy), new Vector3(-hx, hy), new Vector3(hx, hy), new Vector3(hx, -hy) };

        int hash = 17;
        unchecked { foreach (var p in path) hash = hash * 31 + p.GetHashCode(); }
        if (hash == 0) hash = 1;

        var so = new SerializedObject(caster);
        var sp = so.FindProperty("m_ShapePath");
        sp.arraySize = path.Length;
        for (int i = 0; i < path.Length; i++) sp.GetArrayElementAtIndex(i).vector3Value = path[i];
        so.FindProperty("m_ShapePathHash").intValue = hash;
        so.FindProperty("m_ShadowCastingSource").intValue = 1; // ShapeEditor
        so.FindProperty("m_CastingOption").intValue = (int)ShadowCaster2D.ShadowCastingOptions.CastShadow;
        so.FindProperty("m_UseRendererSilhouette").boolValue = false;
        var layers = so.FindProperty("m_ApplyToSortingLayers");
        layers.arraySize = 1;
        layers.GetArrayElementAtIndex(0).intValue = GroundLayerId;
        so.ApplyModifiedPropertiesWithoutUndo();
        casterCount++;
        return caster;
    }

    /// <summary>Sets the dimmed global light and creates the "Lighting" root with the SceneLighting toggle, filled with
    /// every light made by PointLight since NewSceneWithSystems.</summary>
    public static SceneLighting FinishLighting(SceneSetup s, float globalIntensity, Color globalColor)
    {
        if (s.globalLight != null)
        {
            s.globalLight.intensity = globalIntensity;
            s.globalLight.color = globalColor;
        }
        var go = new GameObject("Lighting");
        var sl = go.AddComponent<SceneLighting>();
        sl.globalLight = s.globalLight;
        sl.litGlobalIntensity = globalIntensity;
        sl.litGlobalColor = globalColor;
        sl.lights = sceneLights.ToArray();
        sl.shadowLights = sceneShadowLights.ToArray();
        if (sl.shadowLights.Length > 6)
            Debug.LogWarning("[SceneBuilderCommon] " + sl.shadowLights.Length + " shadow-casting lights; the budget is 6.");
        return sl;
    }

    public static void Wall(Transform parent, string name, Vector2 pos, Vector2 size, Color c)
    {
        var sr = Shape(name, parent, sqr, c, size, -80, pos);
        var col = sr.gameObject.AddComponent<BoxCollider2D>();
        col.size = Vector2.one; // local units; the transform scale gives the world size
    }

    // ---------------- player ----------------

    public static GameObject BuildPlayer(out PlayerHealth health, out PlayerController ctrl, out FocusSystem focus)
    {
        var go = new GameObject("Player") { tag = "Player" };
        go.transform.position = new Vector3(0f, -5f, 0f);
        go.AddComponent<SortingGroup>();
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.3f;

        var t = go.transform;
        var shadow = DropShadow(t, new Vector2(0.9f, 0.4f));
        FootprintCaster(t, Vector2.zero, new Vector2(0.45f, 0.2f), true);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(t, false);
        // Animated sprite (Assets/Player sheet, feet pivot at the root); the capsule only if the sheet is missing.
        // No FacingIndicator: the sprite flips toward the facing and the strike aims at the visible cursor.
        var art = PlayerSpriteSetup.EnsureAll();
        SpriteRenderer bodySprite = null;
        SpriteRenderer[] blink;
        if (art.idleFirst != null)
        {
            visual.localPosition = Vector3.zero;
            bodySprite = visual.gameObject.AddComponent<SpriteRenderer>();
            bodySprite.sprite = art.idleFirst;
            bodySprite.sortingOrder = 0;
            bodySprite.sharedMaterial = art.litMaterial != null ? art.litMaterial : mat;
            var anim = visual.gameObject.AddComponent<Animator>();
            anim.runtimeAnimatorController = art.controller;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.Normal;
            blink = new[] { bodySprite };
        }
        else blink = BuildPlaceholderVisual(visual);
        var hop = shadow.gameObject.AddComponent<HopShadow>();
        hop.body = visual;
        hop.maxHeight = 0.9f;
        hop.minScale = 0.55f;
        hop.fadeMinFactor = 0.45f;
        var aura = UnlitShape("FocusAura", t, ring, new Color(0.3f, 1f, 1f, 0.7f), Vector2.one * 1.4f, 3, new Vector2(0f, 0.6f));
        aura.enabled = false;

        var input = go.AddComponent<PlayerInputHandler>();
        ctrl = go.AddComponent<PlayerController>();
        focus = go.AddComponent<FocusSystem>();
        health = go.AddComponent<PlayerHealth>();
        var strike = go.AddComponent<PlayerStrike>();
        var stamina = go.AddComponent<PlayerStamina>();
        var mana = go.AddComponent<PlayerMana>();

        ctrl.stamina = stamina;
        ctrl.input = input; ctrl.focus = focus; ctrl.health = health; ctrl.bodyCollider = col;
        ctrl.visual = visual;
        ctrl.SetFacing(Vector2.down);
        focus.input = input; focus.controller = ctrl; focus.focusAura = aura;
        health.controller = ctrl; health.focus = focus;
        health.blinkRenderers = blink;
        strike.input = input; strike.controller = ctrl; strike.bodyCollider = col;
        if (bodySprite != null)
        {
            strike.showSpear = false; // the Attack frames draw the blade and slash
            var pa = go.AddComponent<PlayerAnimator>();
            pa.controller = ctrl; pa.strike = strike; pa.health = health;
            pa.body = bodySprite; pa.animator = bodySprite.GetComponent<Animator>(); pa.visual = visual;
            pa.deathSprite = art.staticSprite;
        }

        // Lightning ultimate form (R): logic + visuals; the effects are built at runtime under the UltimateFX child.
        var vfxSet = LightningVfxSetup.EnsureAll();
        var ultFx = new GameObject("UltimateFX").transform;
        ultFx.SetParent(t, false);
        var ult = go.AddComponent<PlayerUltimate>();
        ult.input = input; ult.controller = ctrl; ult.strike = strike; ult.stamina = stamina; ult.mana = mana; ult.health = health; ult.focus = focus;
        var ufx = go.AddComponent<UltimateFx>();
        ufx.vfx = vfxSet; ufx.ultimate = ult; ufx.controller = ctrl; ufx.strike = strike; ufx.fxRoot = ultFx;

        // Perfect dodge in the form only: VFX1 burst built at runtime under the PerfectDodgeFX child.
        var dodgeFx = new GameObject("PerfectDodgeFX").transform;
        dodgeFx.SetParent(t, false);
        var pdfx = go.AddComponent<PerfectDodgeFx>();
        pdfx.vfx = vfxSet; pdfx.controller = ctrl; pdfx.ultimate = ult; pdfx.fxRoot = dodgeFx;

        // E-interact prompt: a world label at the scene root (not under the player), moved over the current target.
        var interactor = go.AddComponent<PlayerInteractor>();
        interactor.input = input; interactor.controller = ctrl; interactor.health = health;
        var prompt = MakeWorldLabel(null, "[E] Talk", Vector2.zero, 30, new Color(1f, 0.92f, 0.55f), 3f);
        prompt.transform.parent.gameObject.name = "InteractPrompt";
        interactor.promptRoot = prompt.transform.parent.gameObject;
        interactor.promptText = prompt;
        prompt.transform.parent.gameObject.SetActive(false);
        return go;
    }

    /// <summary>The old blue capsule (body centre 0.6 above the feet), used only when the player sheet is missing.</summary>
    static SpriteRenderer[] BuildPlaceholderVisual(Transform visual)
    {
        visual.localPosition = new Vector3(0f, 0.6f, 0f);
        var blue = new Color(0.25f, 0.55f, 1f);
        var torso = Shape("Torso", visual, sqr, blue, new Vector2(0.6f, 0.6f), 0);
        var capTop = Shape("CapTop", visual, cir, blue, new Vector2(0.6f, 0.6f), 0, new Vector2(0f, 0.3f));
        var capBottom = Shape("CapBottom", visual, cir, blue, new Vector2(0.6f, 0.6f), 0, new Vector2(0f, -0.3f));
        var visor = Shape("Visor", visual, sqr, new Color(0.85f, 0.95f, 1f), new Vector2(0.4f, 0.12f), 1, new Vector2(0f, 0.32f));
        return new[] { torso, capTop, capBottom, visor };
    }

    // ---------------- scene skeleton ----------------

    public class SceneSetup
    {
        public UnityEngine.SceneManagement.Scene scene;
        public GameObject systems;
        public GameManager gm;
        public SceneEntry entry;
        public Camera cam;
        public CameraFollow2D follow;
        public Light2D globalLight;
    }

    /// <summary>New empty scene with Systems (GameManager, TimeController, SpriteLibrary, SceneEntry), the follow camera
    /// and a global 2D light. Call Init() first. Also sets the Y transparency sort axis.</summary>
    public static SceneSetup NewSceneWithSystems(SceneMode mode, string title, Rect camBounds, float lookAhead)
    {
        GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
        GraphicsSettings.transparencySortAxis = new Vector3(0f, 1f, 0f);

        sceneLights.Clear();
        sceneShadowLights.Clear();
        casterCount = 0;

        var s = new SceneSetup();
        s.scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        s.systems = new GameObject("Systems");
        s.gm = s.systems.AddComponent<GameManager>();
        s.gm.mode = mode;
        s.systems.AddComponent<TimeController>();
        var lib = s.systems.AddComponent<SpriteLibrary>();
        lib.Assign(sqr, cir, ring, tri, mat, unlitMat);
        s.entry = s.systems.AddComponent<SceneEntry>();
        s.entry.mapTitle = title;

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0f, -3f, -10f);
        s.cam = camGo.AddComponent<Camera>();
        s.cam.orthographic = true;
        s.cam.orthographicSize = 7f;
        s.cam.clearFlags = CameraClearFlags.SolidColor;
        s.cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f);
        s.cam.nearClipPlane = 0.3f;
        s.cam.farClipPlane = 1000f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<UniversalAdditionalCameraData>();
        camGo.AddComponent<CameraShake>();
        s.follow = camGo.AddComponent<CameraFollow2D>();
        s.follow.arenaBounds = camBounds;
        s.follow.lookAhead = lookAhead;
        s.entry.follow = s.follow;

        var lightGo = new GameObject("Global Light 2D");
        var light = lightGo.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        light.intensity = 1f;
        light.color = Color.white;
        light.targetSortingLayers = AllSortingLayerIds();
        s.globalLight = light;
        return s;
    }

    // ---------------- world props ----------------

    /// <summary>World-space label: Canvas (scale 0.01, sortingOrder 100) + Text with shadow. Returns the Text
    /// (the label root with the Canvas is text.transform.parent). parent may be null (scene root).</summary>
    public static Text MakeWorldLabel(Transform parent, string text, Vector2 localPos, int fontSize, Color color, float widthUnits)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        if (parent != null) rt.SetParent(parent, false);
        rt.localPosition = localPos;
        rt.localScale = Vector3.one * 0.01f;
        rt.sizeDelta = new Vector2(widthUnits * 100f, fontSize * 1.5f);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;

        var textGo = new GameObject("Text", typeof(RectTransform));
        var trt = (RectTransform)textGo.transform;
        trt.SetParent(rt, false);
        Stretch(trt);
        var t = textGo.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = fontSize;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        textGo.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        return t;
    }

    /// <summary>Waystone portal (stone slab, violet glow + ring, sign). No solid collider; E opens the travel menu.</summary>
    public static PortalInteractable BuildPortal(Transform parent, Vector2 pos, string destScene, string arrivalId, string signText,
        bool lightCastsShadows = false, float lightIntensity = 0.8f, float lightRadius = 3.5f)
    {
        var go = new GameObject("Portal");
        var t = go.transform;
        if (parent != null) t.SetParent(parent, false);
        t.localPosition = pos;
        go.AddComponent<SortingGroup>();
        var violet = new Color(0.65f, 0.35f, 1f, 0.55f);
        var glow = UnlitShape("Glow", t, cir, violet, new Vector2(2.6f, 1.2f), -45, new Vector2(0f, 0.1f));
        DropShadow(t, new Vector2(1.6f, 0.55f));
        Shape("Slab", t, sqr, new Color(0.42f, 0.4f, 0.46f), new Vector2(0.9f, 1.6f), 0, new Vector2(0f, 0.8f));
        Shape("SlabTop", t, cir, new Color(0.5f, 0.48f, 0.55f), new Vector2(0.9f, 0.4f), 1, new Vector2(0f, 1.6f));
        UnlitShape("Rune", t, sqr, new Color(0.8f, 0.6f, 1f, 0.95f), new Vector2(0.22f, 0.5f), 2, new Vector2(0f, 0.9f));
        var ringSr = UnlitShape("Ring", t, ring, new Color(0.8f, 0.55f, 1f, 0.9f), new Vector2(1.5f, 1.5f), 3, new Vector2(0f, 0.9f));
        var sign = MakeWorldLabel(t, signText, new Vector2(0f, 2.15f), 28, new Color(0.88f, 0.78f, 1f), 4f);
        sign.transform.parent.gameObject.name = "Sign";
        PointLight("Light_Portal", t, new Vector2(0f, 0.2f), new Color(0.7f, 0.4f, 1f), lightIntensity, lightRadius, 0.4f,
            lightCastsShadows, 0.5f, 0.12f, 2f);

        var portal = go.AddComponent<PortalInteractable>();
        portal.promptVerb = "Travel";
        portal.radius = 1.4f; // arrival spawns sit 1.6 away, so the prompt does not pop up on arrival
        portal.promptOffset = new Vector2(0f, 2.8f);
        portal.destinationScene = destScene;
        portal.arrivalSpawnId = arrivalId;
        portal.glow = glow;
        portal.ring = ringSr;
        return portal;
    }

    public static SpawnPoint AddSpawn(Transform parent, string id, Vector2 pos)
    {
        var go = new GameObject("Spawn_" + id);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var sp = go.AddComponent<SpawnPoint>();
        sp.id = id;
        return sp;
    }

    // ---------------- HUD ----------------

    public const string ControlsHint = "WASD Move  LMB Attack  RMB Dash  Space Jump  Shift Focus  R Ultimate  E Interact  M Map  I Inventory  1/2/3 Items  F1 Admin";

    static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 1f);
    static readonly Color PanelColor = new Color(0.06f, 0.06f, 0.08f, 0.92f);

    public class HudRefs
    {
        public Transform root;
        public GameHUD hud;
        public MapBanner banner;
        public DialogueUI dialogue;
        public TravelMenuUI travel;
        public InventoryUI inventory;
        public Image flash;
        public Text controlsHint;
        public AdminPanel admin;
        public AdminDebugOverlay adminOverlay;
    }

    /// <summary>HUD shared by every scene: HP pips, stamina and mana bars, focus meter, controls hint, map banner, dialogue box,
    /// travel menu, inventory panel, admin panel (F1) with its debug overlays and the full-screen flash (last child). Scene-specific pieces (boss bar, end panel) are added by the caller.</summary>
    public static HudRefs BuildCommonHUD(PlayerHealth pHealth, PlayerController pCtrl, FocusSystem focus)
    {
        var r = new HudRefs();
        var go = new GameObject("HUD");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var hud = go.AddComponent<GameHUD>();
        var root = go.transform;
        r.root = root; r.hud = hud;

        // Player HP (bottom left), stamina and mana bars under it
        MakeText("HPLabel", root, "HP", 28, TextAnchor.MiddleLeft, Color.white, new Vector2(0f, 0f), new Vector2(70f, 110f), new Vector2(60f, 40f));
        var pips = new Image[5];
        for (int i = 0; i < 5; i++)
            pips[i] = MakeImage("Pip_" + i, root, new Color(0.95f, 0.25f, 0.3f), new Vector2(0f, 0f), new Vector2(130f + i * 46f, 110f), new Vector2(36f, 36f));
        hud.hpPips = pips;
        var barBg = new Color(0.08f, 0.08f, 0.1f, 0.9f);
        MakeText("StaminaLabel", root, "STA", 20, TextAnchor.MiddleLeft, Color.white, new Vector2(0f, 0f), new Vector2(70f, 72f), new Vector2(60f, 30f));
        var staBg = MakeImage("StaminaBar", root, barBg, new Vector2(0f, 0f), new Vector2(222f, 72f), new Vector2(220f, 18f));
        hud.staminaFill = MakeFill("Fill", staBg.transform, new Color(0.45f, 0.9f, 0.35f, 1f));
        MakeText("ManaLabel", root, "MANA", 20, TextAnchor.MiddleLeft, Color.white, new Vector2(0f, 0f), new Vector2(70f, 44f), new Vector2(60f, 30f));
        var manaBg = MakeImage("ManaBar", root, barBg, new Vector2(0f, 0f), new Vector2(222f, 44f), new Vector2(220f, 18f));
        hud.manaFill = MakeFill("Fill", manaBg.transform, new Color(0.3f, 0.5f, 1f, 1f));
        // Ultimate duration row (y 15..25, under the mana bar at 35..53); GameHUD shows it only while the form is on.
        var ultRow = new GameObject("UltimateRow", typeof(RectTransform)).GetComponent<RectTransform>();
        ultRow.SetParent(root, false);
        Stretch(ultRow);
        MakeText("UltimateLabel", ultRow, "ULT", 16, TextAnchor.MiddleLeft, new Color(0.35f, 0.95f, 1f, 1f), new Vector2(0f, 0f), new Vector2(70f, 20f), new Vector2(60f, 20f));
        var ultBg = MakeImage("UltimateBar", ultRow, barBg, new Vector2(0f, 0f), new Vector2(222f, 20f), new Vector2(220f, 10f));
        hud.ultimateFill = MakeFill("Fill", ultBg.transform, new Color(0.35f, 0.95f, 1f, 1f));
        hud.ultimateBarRoot = ultRow.gameObject;
        ultRow.gameObject.SetActive(false);

        // Focus meter (bottom centre)
        hud.focusLabel = MakeText("FocusLabel", root, "FOCUS", 24, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(700f, 34f));
        var focusBg = MakeImage("FocusBar", root, new Color(0.08f, 0.08f, 0.1f, 0.9f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(500f, 18f));
        hud.focusFill = MakeFill("Fill", focusBg.transform, new Color(0.3f, 0.95f, 1f, 1f));
        hud.focusFill.fillAmount = 0f;

        // Controls hint (bottom right; y 8..36, clear of the focus bar at y 51..69)
        r.controlsHint = MakeText("ControlsHint", root, ControlsHint, 20,
            TextAnchor.LowerRight, new Color(0.7f, 0.7f, 0.75f, 1f), new Vector2(1f, 0f), new Vector2(-30f, 8f), new Vector2(1400f, 28f));
        r.controlsHint.rectTransform.pivot = new Vector2(1f, 0f);

        r.banner = BuildMapBanner(root);
        r.dialogue = BuildDialoguePanel(root);
        r.travel = BuildTravelMenu(root);
        r.inventory = BuildInventoryPanel(root, pHealth, pCtrl);
        r.adminOverlay = BuildAdminOverlay(root);
        r.admin = BuildAdminPanel(root);

        // Full-screen flash (last = on top)
        var flash = MakeImage("Flash", root, new Color(1f, 1f, 1f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(flash.rectTransform);
        hud.flash = flash;
        r.flash = flash;

        hud.playerHealth = pHealth; hud.playerController = pCtrl; hud.focus = focus;
        hud.stamina = pCtrl.GetComponent<PlayerStamina>();
        hud.mana = pCtrl.GetComponent<PlayerMana>();
        hud.ultimate = pCtrl.GetComponent<PlayerUltimate>();
        return r;
    }

    static InventoryUI BuildInventoryPanel(Transform root, PlayerHealth pHealth, PlayerController pCtrl)
    {
        // Centre. The root stays active so InventoryUI can poll I / Tab and the quick-use keys; the box toggles.
        var rt = MakeRect("InventoryPanel", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 600f));
        var ui = rt.gameObject.AddComponent<InventoryUI>();
        ui.health = pHealth;
        ui.stamina = pCtrl.GetComponent<PlayerStamina>();
        ui.mana = pCtrl.GetComponent<PlayerMana>();
        var box = MakeImage("Box", rt, PanelColor, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(box.rectTransform);
        ui.box = box.gameObject;
        ui.titleText = MakeText("Title", box.transform, "INVENTORY", 40, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, 255f), new Vector2(900f, 56f));
        MakeImage("Underline", box.transform, new Color(Gold.r, Gold.g, Gold.b, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(0f, 222f), new Vector2(420f, 3f));
        const int cols = InventoryUI.Columns, rows = 3;
        ui.slotBgs = new Image[cols * rows];
        ui.slotNames = new Text[cols * rows];
        ui.slotCounts = new Text[cols * rows];
        for (int i = 0; i < cols * rows; i++)
        {
            int cx = i % cols, cy = i / cols;
            var pos = new Vector2(-345f + cx * 230f, 140f - cy * 125f);
            var bg = MakeImage("Slot_" + i, box.transform, new Color(0.18f, 0.18f, 0.22f, 0.95f), new Vector2(0.5f, 0.5f), pos, new Vector2(210f, 110f));
            ui.slotBgs[i] = bg;
            ui.slotNames[i] = MakeText("Name", bg.transform, "", 24, TextAnchor.UpperLeft, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(190f, 80f));
            ui.slotNames[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            ui.slotCounts[i] = MakeText("Count", bg.transform, "", 22, TextAnchor.LowerRight, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(190f, 80f));
        }
        // Grid spans y = 195 .. -165 (centre 140, 15, -110; height 110).
        ui.descText = MakeText("Desc", box.transform, "", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, -195f), new Vector2(900f, 34f));
        ui.descText.horizontalOverflow = HorizontalWrapMode.Wrap;
        ui.feedbackText = MakeText("Feedback", box.transform, "", 24, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, -230f), new Vector2(900f, 34f));
        ui.hintText = MakeText("Hint", box.transform, InventoryUI.Hint, 22, TextAnchor.MiddleCenter, new Color(0.7f, 0.7f, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0f, -268f), new Vector2(900f, 30f));
        box.gameObject.SetActive(false);
        return ui;
    }

    const int AdminRows = 12;

    static AdminPanel BuildAdminPanel(Transform root)
    {
        // Middle right, 700 x 820 at 1920x1080, 20 px from the edge. The root stays active so AdminPanel can poll F1; the box toggles.
        var rt = MakeRect("AdminPanel", root, new Vector2(1f, 0.5f), new Vector2(-370f, 0f), new Vector2(700f, 820f));
        var ui = rt.gameObject.AddComponent<AdminPanel>();
        var box = MakeImage("Box", rt, new Color(PanelColor.r, PanelColor.g, PanelColor.b, 0.85f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(box.rectTransform);
        ui.box = box.gameObject;
        ui.titleText = MakeText("Title", box.transform, AdminPanel.Title, 34, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, 365f), new Vector2(660f, 50f));
        ui.tabsText = MakeText("Tabs", box.transform, "", 18, TextAnchor.MiddleCenter, new Color(0.7f, 0.7f, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0f, 318f), new Vector2(660f, 30f));
        MakeImage("Underline", box.transform, new Color(Gold.r, Gold.g, Gold.b, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(0f, 296f), new Vector2(620f, 3f));
        ui.rowLabels = new Text[AdminRows];
        ui.rowValues = new Text[AdminRows];
        for (int i = 0; i < AdminRows; i++)
        {
            float y = 262f - i * 44f;
            ui.rowLabels[i] = MakeText("Row_" + i, box.transform, "", 24, TextAnchor.MiddleLeft, Color.white, new Vector2(0.5f, 0.5f), new Vector2(-50f, y), new Vector2(560f, 40f));
            ui.rowValues[i] = MakeText("Value_" + i, box.transform, "", 24, TextAnchor.MiddleRight, Color.white, new Vector2(0.5f, 0.5f), new Vector2(50f, y), new Vector2(560f, 40f));
        }
        // Rows span y = 282 .. -242.
        ui.feedbackText = MakeText("Feedback", box.transform, "", 22, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, -290f), new Vector2(660f, 34f));
        ui.hintText = MakeText("Hint", box.transform, AdminPanel.Hint, 18, TextAnchor.MiddleCenter, new Color(0.7f, 0.7f, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0f, -360f), new Vector2(660f, 56f));
        box.gameObject.SetActive(false);
        return ui;
    }

    static AdminDebugOverlay BuildAdminOverlay(Transform root)
    {
        // Top left, x 20..500 (clear of the arena boss bar at x 510..1410). The texts toggle; the overlay root stays active.
        var rt = MakeRect("AdminOverlay", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(rt);
        var ov = rt.gameObject.AddComponent<AdminDebugOverlay>();
        ov.lineMaterial = unlitMat;
        ov.fpsText = MakeText("Fps", rt, "", 22, TextAnchor.UpperLeft, new Color(0.6f, 1f, 0.6f, 1f), new Vector2(0f, 1f), new Vector2(260f, -36f), new Vector2(480f, 32f));
        ov.readoutText = MakeText("Readout", rt, "", 20, TextAnchor.UpperLeft, new Color(0.9f, 0.9f, 0.95f, 1f), new Vector2(0f, 1f), new Vector2(260f, -170f), new Vector2(480f, 220f));
        ov.fpsText.gameObject.SetActive(false);
        ov.readoutText.gameObject.SetActive(false);
        return ov;
    }

    static MapBanner BuildMapBanner(Transform root)
    {
        // Top centre, below the boss bar area.
        var rt = MakeRect("MapBanner", root, new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(1400f, 160f));
        var group = rt.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        var banner = rt.gameObject.AddComponent<MapBanner>();
        banner.group = group;
        banner.title = MakeText("Title", rt, "", 64, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, 25f), new Vector2(1400f, 80f));
        banner.underline = MakeImage("Underline", rt, new Color(Gold.r, Gold.g, Gold.b, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(620f, 3f));
        banner.sub = MakeText("Sub", rt, "", 28, TextAnchor.MiddleCenter, new Color(0.92f, 0.9f, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0f, -55f), new Vector2(1400f, 40f));
        banner.sub.gameObject.SetActive(false);
        return banner;
    }

    static DialogueUI BuildDialoguePanel(Transform root)
    {
        // Bottom centre, above the focus meter. The root stays active so DialogueUI can poll input; boxes toggle.
        var rt = MakeRect("DialoguePanel", root, new Vector2(0.5f, 0f), new Vector2(0f, 270f), new Vector2(1200f, 260f));
        var ui = rt.gameObject.AddComponent<DialogueUI>();

        var box = MakeImage("Box", rt, PanelColor, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(box.rectTransform);
        ui.box = box.gameObject;
        ui.nameText = MakeText("Name", box.transform, "", 32, TextAnchor.UpperLeft, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, 92f), new Vector2(1140f, 44f));
        ui.bodyText = MakeText("Body", box.transform, "", 28, TextAnchor.UpperLeft, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(1140f, 140f));
        ui.bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        ui.hintText = MakeText("Hint", box.transform, "", 20, TextAnchor.LowerRight, new Color(0.7f, 0.7f, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0f, -105f), new Vector2(1140f, 30f));

        var menu = MakeImage("MenuBox", rt, PanelColor, new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(900f, 400f));
        ui.menuBox = menu.gameObject;
        ui.menuTitleText = MakeText("Title", menu.transform, "", 36, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(840f, 50f));
        ui.menuItemsText = MakeText("Items", menu.transform, "", 28, TextAnchor.UpperLeft, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(760f, 200f));
        ui.menuItemsText.lineSpacing = 1.2f;
        ui.menuFooterText = MakeText("Footer", menu.transform, "", 22, TextAnchor.MiddleCenter, new Color(0.75f, 0.75f, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(840f, 34f));
        ui.menuFooterText.fontStyle = FontStyle.Italic;
        ui.menuHintText = MakeText("Hint", menu.transform, "", 20, TextAnchor.LowerRight, new Color(0.7f, 0.7f, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0f, -172f), new Vector2(840f, 30f));

        box.gameObject.SetActive(false);
        menu.gameObject.SetActive(false);
        return ui;
    }

    static TravelMenuUI BuildTravelMenu(Transform root)
    {
        // Centre. The root stays active so TravelMenuUI can poll M; the box toggles.
        var rt = MakeRect("TravelMenu", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 420f));
        var ui = rt.gameObject.AddComponent<TravelMenuUI>();
        var box = MakeImage("Box", rt, PanelColor, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(box.rectTransform);
        ui.box = box.gameObject;
        ui.titleText = MakeText("Title", box.transform, "MAP TRAVEL", 40, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(700f, 56f));
        MakeImage("Underline", box.transform, new Color(Gold.r, Gold.g, Gold.b, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(0f, 125f), new Vector2(420f, 3f));
        int n = TravelService.Maps.Count;
        ui.rows = new Text[n];
        for (int i = 0; i < n; i++)
            ui.rows[i] = MakeText("Row_" + i, box.transform, TravelService.Maps[i].label, 34, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 60f - i * 60f), new Vector2(620f, 50f));
        ui.hintText = MakeText("Hint", box.transform, TravelMenuUI.Hint, 22, TextAnchor.MiddleCenter, new Color(0.7f, 0.7f, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(700f, 34f));
        box.gameObject.SetActive(false);
        return ui;
    }

    // ---------------- UI ----------------

    public static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static Text MakeText(string name, Transform parent, string text, int size, TextAnchor align, Color color, Vector2 anchor, Vector2 pos, Vector2 rectSize)
    {
        var rt = MakeRect(name, parent, anchor, pos, rectSize);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        rt.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        return t;
    }

    public static Image MakeImage(string name, Transform parent, Color c, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = MakeRect(name, parent, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sqr;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    public static Image MakeFill(string name, Transform parent, Color c)
    {
        var img = MakeImage(name, parent, c, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var rt = img.rectTransform;
        Stretch(rt);
        rt.offsetMin = new Vector2(3f, 3f);
        rt.offsetMax = new Vector2(-3f, -3f);
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
        return img;
    }
}
#endif
