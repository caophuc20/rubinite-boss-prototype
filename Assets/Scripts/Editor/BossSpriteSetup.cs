#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public struct BossSpriteAssets
{
    public Sprite idleFirst;
    public RuntimeAnimatorController controller;
    public Material material;
    public Material litMaterial;
    public Vector2Int pivot;
}

/// <summary>
/// Slices the boss sheets (250x250 grid), measures the feet pivot from the Idle frames, and
/// creates/updates the AnimationClips, AnimatorController and flash material. Idempotent.
/// </summary>
public static class BossSpriteSetup
{
    public const string SheetDir = "Assets/Art/Boss";
    public const string AnimDir = "Assets/Art/Boss/Animations";
    public const string MaterialPath = "Assets/Art/Boss/BossSprite.mat";
    public const string ShaderPath = "Assets/Art/Boss/Shaders/SpriteFlash.shader";
    public const string LitMaterialPath = "Assets/Art/Boss/BossSpriteLit.mat";
    public const string LitShaderPath = "Assets/Art/Boss/Shaders/SpriteFlashLit.shader";
    public const string ControllerPath = AnimDir + "/Boss.controller";
    public const int Cell = 250;
    // Camera ortho size 7 -> 1080 px cover 14 units (77.14 px/unit); this PPU makes each texel exactly 2x2 screen px at 1080p.
    public const float PPU = 1080f / 14f / 2f;
    const byte AlphaThreshold = 10;
    static readonly Vector2Int ExpectedPivot = new Vector2Int(125, 83);

    struct Sheet
    {
        public string file, clip; public float fps; public bool loop;
        public Sheet(string f, string c, float r, bool l) { file = f; clip = c; fps = r; loop = l; }
    }

    static readonly Sheet[] Sheets =
    {
        new Sheet("Idle.png", "Idle", 10f, true),
        new Sheet("Run.png", "Run", 12f, true),
        new Sheet("Jump.png", "Jump", 10f, false),
        new Sheet("Fall.png", "Fall", 10f, false),
        new Sheet("Attack1.png", "Attack1", 10f, false),
        new Sheet("Attack2.png", "Attack2", 10f, false),
        new Sheet("Take hit.png", "TakeHit", 12f, false),
        new Sheet("Death.png", "Death", 10f, false),
    };

    /// <summary>Weak points in Idle-frame pixel coords (x, y top-down): back elbow, staff hand, gold belt, flame orb core.</summary>
    public static readonly Vector2[] WeakPointPixels =
    {
        new Vector2(115f, 132f), new Vector2(143f, 132f), new Vector2(125f, 148f), new Vector2(145f, 111f),
    };

    /// <summary>Converts a top-down pixel coordinate in a cell to sprite-local units relative to the pivot.</summary>
    public static Vector2 PixelToLocal(Vector2 px, Vector2Int pivot)
    {
        return new Vector2((px.x + 0.5f - pivot.x) / PPU, (Cell - 0.5f - px.y - pivot.y) / PPU);
    }

    [MenuItem("Tools/Boss Sprites/Rebuild Import and Animations")]
    static void RebuildMenu()
    {
        var a = EnsureAll(true);
        Debug.Log(a.idleFirst != null ? "[BossSpriteSetup] Done." : "[BossSpriteSetup] Failed: no Idle sprite.");
    }

    public static BossSpriteAssets EnsureAll() => EnsureAll(false);

    static BossSpriteAssets EnsureAll(bool verbose)
    {
        var result = new BossSpriteAssets();
        string idlePath = SheetDir + "/Idle.png";
        if (!File.Exists(idlePath))
        {
            Debug.LogWarning("[BossSpriteSetup] " + idlePath + " not found.");
            return result;
        }

        var pivot = MeasurePivot();
        result.pivot = pivot;
        EnsureFolder(AnimDir);

        var clips = new Dictionary<string, AnimationClip>();
        var summary = new List<string>();
        int reimported = 0;
        foreach (var sheet in Sheets)
        {
            string path = SheetDir + "/" + sheet.file;
            if (!File.Exists(path)) { Debug.LogWarning("[BossSpriteSetup] Missing sheet " + path); continue; }
            if (EnsureSliced(path, sheet.clip, pivot)) reimported++;
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .Where(s => s.name.StartsWith(sheet.clip + "_"))
                .OrderBy(s => int.Parse(s.name.Substring(sheet.clip.Length + 1)))
                .ToArray();
            if (sprites.Length == 0) { Debug.LogWarning("[BossSpriteSetup] No sprites in " + path); continue; }
            if (sheet.clip == "Idle") result.idleFirst = sprites[0];
            var clip = EnsureClip(sheet, sprites);
            clips[sheet.clip] = clip;
            summary.Add(sheet.clip + ":" + sprites.Length + " (" + clip.length.ToString("0.###") + "s" + (sheet.loop ? ", loop" : "") + ")");
        }

        result.controller = EnsureController(clips);
        result.material = EnsureMaterial();
        result.litMaterial = EnsureLitMaterial();
        AssetDatabase.SaveAssets();

        string msg = "[BossSpriteSetup] pivot=(" + pivot.x + "," + pivot.y + ") PPU=" + PPU.ToString("0.###")
            + " sheetsReimported=" + reimported + " " + string.Join(" ", summary);
        if (verbose || reimported > 0) Debug.Log(msg);
        return result;
    }

    // ---------------- pivot ----------------

    /// <summary>Feet pivot in cell pixels (bottom-up): lowest opaque row over all Idle frames, x = mean centre of the bottom 12 opaque rows.</summary>
    public static Vector2Int MeasurePivot()
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(SheetDir + "/Idle.png")))
            {
                Debug.LogWarning("[BossSpriteSetup] Could not decode Idle.png; using expected pivot.");
                return ExpectedPivot;
            }
            var px = tex.GetPixels32(); // row 0 = bottom
            int w = tex.width, frames = Mathf.Max(1, w / Cell);
            int feet = int.MaxValue;
            for (int f = 0; f < frames; f++)
                for (int y = 0; y < Cell && y < feet; y++)
                    if (RowHasOpaque(px, w, f, y)) { feet = y; break; }
            if (feet == int.MaxValue) return ExpectedPivot;

            float sum = 0f;
            for (int f = 0; f < frames; f++)
            {
                int minX = int.MaxValue, maxX = -1;
                for (int y = feet; y < feet + 12 && y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                        if (px[y * w + f * Cell + x].a > AlphaThreshold) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
                sum += maxX < 0 ? Cell * 0.5f : (minX + maxX + 1) * 0.5f;
            }
            var pivot = new Vector2Int(Mathf.RoundToInt(sum / frames), feet);
            if (pivot != ExpectedPivot)
                Debug.LogWarning("[BossSpriteSetup] Measured pivot " + pivot + " differs from expected " + ExpectedPivot + "; weak-point pixels may need adjusting.");
            return pivot;
        }
        finally { UnityEngine.Object.DestroyImmediate(tex); }
    }

    static bool RowHasOpaque(Color32[] px, int w, int frame, int y)
    {
        int row = y * w + frame * Cell;
        for (int x = 0; x < Cell; x++) if (px[row + x].a > AlphaThreshold) return true;
        return false;
    }

    // ---------------- slicing ----------------

    static int PngWidth(string path)
    {
        using (var fs = File.OpenRead(path))
        {
            var b = new byte[24];
            if (fs.Read(b, 0, 24) < 24) return 0;
            return (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
        }
    }

    /// <summary>Returns true if the importer had to be changed and the sheet was reimported.</summary>
    static bool EnsureSliced(string path, string clipName, Vector2Int pivotPx)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return false;
        int frames = Mathf.Max(1, PngWidth(path) / Cell);
        var pivot = new Vector2(pivotPx.x / (float)Cell, pivotPx.y / (float)Cell);

        bool settingsOk = ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Multiple
            && Mathf.Approximately(ti.spritePixelsPerUnit, PPU) && ti.filterMode == FilterMode.Point
            && ti.textureCompression == TextureImporterCompression.Uncompressed && !ti.mipmapEnabled
            && ti.wrapMode == TextureWrapMode.Clamp && ti.alphaIsTransparency;
        if (!settingsOk)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = PPU;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = true;
        }

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(ti);
        dp.InitSpriteEditorDataProvider();
        var existing = dp.GetSpriteRects();
        var byName = new Dictionary<string, SpriteRect>();
        foreach (var r in existing) if (!byName.ContainsKey(r.name)) byName[r.name] = r;

        var rects = new SpriteRect[frames];
        bool rectsOk = existing.Length == frames;
        for (int i = 0; i < frames; i++)
        {
            string name = clipName + "_" + i;
            var want = new Rect(i * Cell, 0, Cell, Cell);
            byName.TryGetValue(name, out var old);
            if (old == null || old.rect != want || old.alignment != SpriteAlignment.Custom || (old.pivot - pivot).sqrMagnitude > 1e-10f)
                rectsOk = false;
            rects[i] = new SpriteRect
            {
                name = name,
                rect = want,
                alignment = SpriteAlignment.Custom,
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

    // ---------------- clips / controller / material ----------------

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static AnimationClip EnsureClip(Sheet sheet, Sprite[] sprites)
    {
        string path = AnimDir + "/" + sheet.clip + ".anim";
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        // One key per frame. Unity gives the last sprite key a full frame, so length = n/fps and normalizedTime >= 1 means "finished".
        var keys = new ObjectReferenceKeyframe[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
            keys[i] = new ObjectReferenceKeyframe { time = i / sheet.fps, value = sprites[i] };

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null && ClipMatches(clip, binding, keys, sheet)) return clip;
        if (clip == null)
        {
            clip = new AnimationClip { name = sheet.clip };
            AssetDatabase.CreateAsset(clip, path);
        }
        else
        {
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) AnimationUtility.SetObjectReferenceCurve(clip, b, null);
            clip.ClearCurves();
        }
        clip.frameRate = sheet.fps;
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = sheet.loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static bool ClipMatches(AnimationClip clip, EditorCurveBinding binding, ObjectReferenceKeyframe[] keys, Sheet sheet)
    {
        if (!Mathf.Approximately(clip.frameRate, sheet.fps)) return false;
        if (AnimationUtility.GetAnimationClipSettings(clip).loopTime != sheet.loop) return false;
        if (AnimationUtility.GetObjectReferenceCurveBindings(clip).Length != 1) return false;
        var cur = AnimationUtility.GetObjectReferenceCurve(clip, binding);
        if (cur == null || cur.Length != keys.Length) return false;
        for (int i = 0; i < keys.Length; i++)
            if (cur[i].value != keys[i].value || !Mathf.Approximately(cur[i].time, keys[i].time)) return false;
        return true;
    }

    static RuntimeAnimatorController EnsureController(Dictionary<string, AnimationClip> clips)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = ctrl.layers[0].stateMachine;

        bool ok = ctrl.parameters.Length == 0 && sm.states.Length == clips.Count && sm.anyStateTransitions.Length == 0
            && sm.defaultState != null && sm.defaultState.name == "Idle";
        if (ok)
            foreach (var cs in sm.states)
                if (!clips.TryGetValue(cs.state.name, out var c) || cs.state.motion != c || cs.state.transitions.Length != 0) { ok = false; break; }
        if (ok) return ctrl;

        foreach (var p in ctrl.parameters) ctrl.RemoveParameter(p);
        foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
        foreach (var cs in sm.states) sm.RemoveState(cs.state);
        AnimatorState idle = null;
        int i = 0;
        foreach (var sheet in Sheets)
        {
            if (!clips.TryGetValue(sheet.clip, out var clip)) continue;
            var st = sm.AddState(sheet.clip, new Vector3(300f, 60f * i++, 0f));
            st.motion = clip;
            if (sheet.clip == "Idle") idle = st;
        }
        if (idle != null) sm.defaultState = idle;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    static Material EnsureMaterial()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null) shader = Shader.Find("Demo/SpriteFlash");
        if (shader == null) { Debug.LogWarning("[BossSpriteSetup] Demo/SpriteFlash shader not found."); return null; }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(shader) { name = "BossSprite" };
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    /// <summary>Creates (or fixes the shader of) BossSpriteLit.mat: Demo/SpriteFlashLit, the 2D-lit variant whose
    /// flash bypasses the lighting. Used by the boss and the training dummy. Returns null if the shader is missing.</summary>
    public static Material EnsureLitMaterial()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(LitShaderPath);
        if (shader == null) shader = Shader.Find("Demo/SpriteFlashLit");
        if (shader == null) { Debug.LogWarning("[BossSpriteSetup] Demo/SpriteFlashLit shader not found."); return null; }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
        if (mat == null)
        {
            mat = new Material(shader) { name = "BossSpriteLit" };
            AssetDatabase.CreateAsset(mat, LitMaterialPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }
}
#endif
