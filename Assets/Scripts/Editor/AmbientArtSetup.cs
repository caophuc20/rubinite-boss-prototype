#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>A sliced ambient sheet: frames in manifest order and each frame's duration in ms.</summary>
public struct AmbientClip
{
    public string name, tier;
    public Sprite[] frames;
    public float[] ms;
    public bool Valid => frames != null && frames.Length > 0 && frames.All(f => f != null);
}

/// <summary>
/// Imports the pvfx ambient sheets under Assets/ambient/&lt;effect&gt;/ (waterfall, rain, underwater-caustics),
/// Assets/Art/water-surface-ripples/ (the water ripple under the feet, used by WaterFxPool) and
/// Assets/Art/lightning/&lt;effect&gt;/ (the ultimate form's sheets, loaded by LightningVfxSetup). The source
/// files (sprite-sheet.png, manifest.json, recipe.json, IMPORTING.md) are only read; only the PNG's .meta changes.
/// Settings (also enforced by AmbientArtPostprocessor): Sprite (Multiple), Point, uncompressed, no mipmaps, clamp,
/// Full Rect meshes (needed by tiled drawing), PPU from Ppu(). Slicing: one rect per manifest frame (sheet x/y/width/height,
/// converted from top-down to Unity's bottom-up rects), pivot = the manifest's canvas pivot. Sprite names &lt;effect&gt;_NN.
/// Idempotent: the importer is touched only when a setting or rect is wrong. Menu: Tools/Ambient/Reimport Sheets.
/// Also holds the scene helpers the builders share (rain layer, masked caustics).
/// </summary>
public static class AmbientArtSetup
{
    public const string Dir = "Assets/ambient";
    /// <summary>Sheets of the same pvfx format kept under Assets/Art/ instead of Assets/ambient/.</summary>
    public const string ArtDir = "Assets/Art";
    public const string Waterfall = "waterfall", Rain = "rain", Caustics = "underwater-caustics";
    public const string Ripples = "water-surface-ripples";
    /// <summary>Lightning sheets of the ultimate form (UltimateFx), under Assets/Art/lightning/&lt;effect&gt;/.</summary>
    public const string LightningDir = ArtDir + "/lightning";
    public const string Thunderclap = "thunderclap", EmpShockRing = "emp-shock-ring", StormField = "storm-field",
        VoltStepTrail = "volt-step-trail", OverchargeAura = "overcharge-aura";
    public static readonly string[] LightningEffects = { Thunderclap, EmpShockRing, StormField, VoltStepTrail, OverchargeAura };
    public static readonly string[] Effects = { Waterfall, Rain, Caustics, Ripples, Thunderclap, EmpShockRing, StormField, VoltStepTrail, OverchargeAura };

    static bool IsLightning(string effect) => Array.IndexOf(LightningEffects, effect) >= 0;

    /// <summary>48 = the Sakura background's PPU (1 sheet px = 1 painted px) for the waterfall and caustics; rain tiles are
    /// 128 px = 4 u at PPU 32 (a 7-ortho view needs ~8x5 tiles). Ripples: PPU 32, so the ~40 px visible ring is 1.25 u
    /// wide around the 1.33 u player (sheet pixels 1.5x the background's). Lightning: PPU 32 (sheet pixels 0.75x the
    /// player's PPU 24): thunderclap canvas 4 x 3.5 u, EMP ring 3 x 2 u, storm field 3.9 x 4 u (ring ~3.1 u wide),
    /// volt step 2 x 1.5 u (zigzag ~1.25 u), overcharge aura 2 x 2 u (circle ~1.75 u around the body).</summary>
    public static float Ppu(string effect) => effect == Rain || effect == Ripples || IsLightning(effect) ? 32f : 48f;

    public static string EffectDir(string effect) => (effect == Ripples ? ArtDir : IsLightning(effect) ? LightningDir : Dir) + "/" + effect;
    public static string SheetPath(string effect) => EffectDir(effect) + "/sprite-sheet.png";
    static string ManifestPath(string effect) => EffectDir(effect) + "/manifest.json";

    public static bool IsAmbientSheet(string path, out string effect)
    {
        effect = null;
        if (path == SheetPath(Ripples)) { effect = Ripples; return true; }
        foreach (var e in LightningEffects) if (path == SheetPath(e)) { effect = e; return true; }
        if (!path.StartsWith(Dir + "/") || !path.EndsWith("/sprite-sheet.png")) return false;
        var parts = path.Substring(Dir.Length + 1).Split('/');
        if (parts.Length != 2) return false;
        effect = parts[0];
        return true;
    }

    // ---------------- manifest (pvfx.fx.export-manifest/1) ----------------

    [Serializable] class Manifest { public string program, tier, loop_mode; public int[] source_size, pivot; public MFrame[] frames; }
    [Serializable] class MFrame { public int frame; public MDuration duration; public int[] trimmed_pivot; public MSheet sheet; }
    [Serializable] class MDuration { public float numerator_ms, denominator; }
    [Serializable] class MSheet { public string image; public int x, y, width, height; }

    static Manifest ReadManifest(string effect)
    {
        var p = ManifestPath(effect);
        if (!File.Exists(p)) { Debug.LogError("[AmbientArtSetup] Missing " + p); return null; }
        var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(p));
        if (m == null || m.frames == null || m.frames.Length == 0) { Debug.LogError("[AmbientArtSetup] No frames in " + p); return null; }
        return m;
    }

    // ---------------- import ----------------

    public static bool SettingsOk(TextureImporter ti, string effect)
    {
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        return ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Multiple
            && Mathf.Approximately(ti.spritePixelsPerUnit, Ppu(effect)) && ti.filterMode == FilterMode.Point
            && ti.textureCompression == TextureImporterCompression.Uncompressed && !ti.mipmapEnabled
            && ti.wrapMode == TextureWrapMode.Clamp && ti.alphaIsTransparency
            && s.spriteMeshType == SpriteMeshType.FullRect && s.spriteExtrude == 0 && !s.spriteGenerateFallbackPhysicsShape;
    }

    public static void ApplySettings(TextureImporter ti, string effect)
    {
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = Ppu(effect);
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteExtrude = 0;
        s.spriteGenerateFallbackPhysicsShape = false;
        ti.SetTextureSettings(s);
    }

    /// <summary>Applies the settings and the manifest slicing to one sheet. True if it was reimported.</summary>
    public static bool EnsureImport(string effect)
    {
        var path = SheetPath(effect);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogError("[AmbientArtSetup] No TextureImporter for " + path); return false; }
        var m = ReadManifest(effect);
        if (m == null) return false;
        bool settingsOk = SettingsOk(ti, effect);
        if (!settingsOk) ApplySettings(ti, effect);

        ti.GetSourceTextureWidthAndHeight(out int texW, out int texH);
        var wanted = new List<SpriteRect>();
        foreach (var f in m.frames)
        {
            // The sheet holds whole canvases (profile trim "none"), so the canvas pivot applies; trimmed_pivot is
            // relative to trim_bounds and differs on frames whose visible pixels don't reach the canvas edge.
            var piv = m.pivot;
            wanted.Add(new SpriteRect
            {
                name = effect + "_" + f.frame.ToString("00"),
                rect = new Rect(f.sheet.x, texH - f.sheet.y - f.sheet.height, f.sheet.width, f.sheet.height),
                alignment = SpriteAlignment.Custom,
                pivot = new Vector2(piv[0] / (float)f.sheet.width, 1f - piv[1] / (float)f.sheet.height),
            });
        }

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

    [MenuItem("Tools/Ambient/Reimport Sheets")]
    public static int EnsureAll()
    {
        int changed = 0;
        foreach (var e in Effects) if (EnsureImport(e)) changed++;
        var sb = new System.Text.StringBuilder("[AmbientArtSetup] changed=" + changed);
        foreach (var e in Effects)
        {
            var c = Load(e);
            sb.Append(" " + e + "=" + (c.frames != null ? c.frames.Length : 0) + "f/" + (c.ms != null && c.ms.Length > 0 ? c.ms[0] : 0) + "ms");
        }
        Debug.Log(sb.ToString());
        return changed;
    }

    /// <summary>Imports (if needed) and loads one sheet: sprites in manifest order plus per-frame ms.</summary>
    public static AmbientClip Load(string effect)
    {
        EnsureImport(effect);
        var clip = new AmbientClip { name = effect };
        var m = ReadManifest(effect);
        if (m == null) return clip;
        clip.tier = m.tier;
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath(effect)).OfType<Sprite>().ToDictionary(s => s.name);
        clip.frames = new Sprite[m.frames.Length];
        clip.ms = new float[m.frames.Length];
        for (int i = 0; i < m.frames.Length; i++)
        {
            var f = m.frames[i];
            sprites.TryGetValue(effect + "_" + f.frame.ToString("00"), out clip.frames[i]);
            float den = f.duration != null && f.duration.denominator > 0f ? f.duration.denominator : 1f;
            clip.ms[i] = f.duration != null ? f.duration.numerator_ms / den : 100f;
        }
        if (!clip.Valid) Debug.LogError("[AmbientArtSetup] Missing sprites for " + effect);
        return clip;
    }

    // ---------------- scene helpers ----------------

    public const string MatDir = SceneBuilderCommon.GeneratedDir + "/Ambient";
    public const string AdditiveMatPath = MatDir + "/AmbientAdditive.mat";

    /// <summary>Caustics: tile scale (128 px = 2.67 u at PPU 48 -> 4.8 u repeat) and playback rate on the manifest ms.</summary>
    public const float CausticsScale = 1.8f, CausticsPlaybackSpeed = 0.55f;
    /// <summary>Rain: playback rate, tile scale (4 u -> 5.6 u, about half the drops per area) and tint alpha.</summary>
    public const float RainPlaybackSpeed = 0.55f, RainTileScale = 1.4f, RainAlpha = 0.36f;

    /// <summary>Additive sprite material (Demo/SpriteAdditive) for the caustics; created once under Assets/Art/Generated/Ambient.</summary>
    public static Material AdditiveMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(AdditiveMatPath);
        if (m != null) return m;
        var sh = Shader.Find("Demo/SpriteAdditive");
        if (sh == null) { Debug.LogError("[AmbientArtSetup] Shader Demo/SpriteAdditive not found"); return null; }
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(SceneBuilderCommon.GeneratedDir, "Ambient");
        m = new Material(sh);
        AssetDatabase.CreateAsset(m, AdditiveMatPath);
        AssetDatabase.SaveAssets();
        return m;
    }

    public static AmbientSpriteLoop AddLoop(GameObject go, AmbientClip clip, int startFrame)
    {
        var loop = go.AddComponent<AmbientSpriteLoop>();
        loop.frames = clip.frames;
        loop.frameMs = clip.ms;
        loop.startFrame = startFrame;
        loop.unscaledTime = true;
        var sr = go.GetComponent<SpriteRenderer>();
        if (sr != null && clip.Valid) sr.sprite = clip.frames[((startFrame % clip.frames.Length) + clip.frames.Length) % clip.frames.Length];
        return loop;
    }

    /// <summary>"Rain" child of the scene's Main Camera with a RainWeather (unlit, Default layer order 650), wired to the
    /// SceneLighting toggle. on = the scene's default (rainEnabled); the GameObject is left inactive when off.</summary>
    public static RainWeather AddRain(SceneBuilderCommon.SceneSetup setup, SceneLighting lighting, bool on)
    {
        var clip = Load(Rain);
        var go = new GameObject("Rain");
        go.transform.SetParent(setup.cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 10f); // camera at z -10 -> world z 0
        var rw = go.AddComponent<RainWeather>();
        rw.frames = clip.frames;
        rw.frameMs = clip.ms;
        rw.material = SceneBuilderCommon.unlitMat;
        rw.targetCamera = setup.cam;
        rw.sortingLayerName = "Default";
        rw.sortingOrder = 650;
        rw.tint = new Color(0.85f, 0.9f, 1f, RainAlpha);
        rw.margin = 1f;
        rw.unscaledTime = true;
        rw.playbackSpeed = RainPlaybackSpeed;
        rw.tileScale = RainTileScale;
        if (lighting != null)
        {
            lighting.rain = rw;
            lighting.rainEnabled = on;
            lighting.rainGlobalMultiplier = 0.85f;
        }
        go.SetActive(on);
        return rw;
    }

    /// <summary>Caustics tiled over rect (world), clipped to the sprite masks the caller adds (VisibleInsideMask).
    /// Additive (Demo/SpriteAdditive) at alpha, on the Ground layer at order.
    /// The tile pattern is scaled by scale (the drawn area stays rect) and plays at CausticsPlaybackSpeed.</summary>
    public static SpriteRenderer AddCaustics(Transform parent, string name, Rect rect, float alpha, int order, int startFrame = 0,
        float scale = CausticsScale)
    {
        var additive = AdditiveMaterial();
        var clip = Load(Caustics);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = rect.center;
        go.transform.localScale = new Vector3(scale, scale, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        AddLoop(go, clip, startFrame).playbackSpeed = CausticsPlaybackSpeed;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = rect.size / scale;
        sr.sharedMaterial = additive;
        sr.color = new Color(1f, 1f, 1f, alpha);
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        sr.sortingLayerID = SceneBuilderCommon.GroundLayerId;
        sr.sortingOrder = order;
        builtCaustics.Add(go);
        return sr;
    }

    /// <summary>Caustics objects made by AddCaustics since the last RegisterCaustics.</summary>
    static readonly List<GameObject> builtCaustics = new List<GameObject>();

    /// <summary>Hands every caustics object AddCaustics made in the active scene to the SceneLighting toggle
    /// (lighting.caustics; causticsEnabled = on, applied to the objects now) and clears the list.
    /// A scene without caustics gets an empty array, so SetCaustics is a no-op there.</summary>
    public static void RegisterCaustics(SceneLighting lighting, bool on = true)
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var list = new List<GameObject>();
        foreach (var go in builtCaustics)
            if (go != null && go.scene == scene) list.Add(go);
        builtCaustics.Clear();
        if (lighting == null) return;
        lighting.caustics = list.ToArray();
        lighting.causticsEnabled = on;
        foreach (var go in list) go.SetActive(on);
    }
}

/// <summary>Enforces AmbientArtSetup's import settings for Assets/ambient/&lt;effect&gt;/sprite-sheet.png and, after an import
/// whose slicing does not match the manifest, re-slices it on the next editor tick.</summary>
public class AmbientArtPostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!AmbientArtSetup.IsAmbientSheet(assetPath, out var effect)) return;
        var ti = (TextureImporter)assetImporter;
        if (!AmbientArtSetup.SettingsOk(ti, effect)) AmbientArtSetup.ApplySettings(ti, effect);
    }

    void OnPostprocessTexture(Texture2D tex)
    {
        if (!AmbientArtSetup.IsAmbientSheet(assetPath, out var effect)) return;
        EditorApplication.delayCall += () => AmbientArtSetup.EnsureImport(effect); // no-op when the rects already match
    }
}
#endif
