#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public struct DummySpriteAssets
{
    public Sprite idleFirst;
    public RuntimeAnimatorController controller;
    public Vector2Int pivot;
}

/// <summary>
/// Slices the training dummy sheets (80x48 grid), measures the feet pivot from the IDLE frame, and
/// creates/updates the Idle/Hit/Breaking clips and Dummy.controller. Idempotent.
/// </summary>
public static class DummySpriteSetup
{
    public const string SheetDir = "Assets/Art/Training Dummy 2D Pixel Art/Training Dummy 2D Pixel Art/Sprites";
    public const string AnimDir = "Assets/Art/TrainingDummy/Animations";
    public const string ControllerPath = AnimDir + "/Dummy.controller";
    public const int CellW = 80;
    public const int CellH = 48;
    // The 39-px dummy is 1.5 units tall; at ortho 7 / 1080p each texel is ~2.97 screen px.
    public const float PPU = 26f;
    const byte AlphaThreshold = 10;
    static readonly Vector2Int ExpectedPivot = new Vector2Int(39, 4);

    struct Sheet
    {
        public string file, prefix, clip; public float fps; public bool loop;
        public Sheet(string f, string p, string c, float r, bool l) { file = f; prefix = p; clip = c; fps = r; loop = l; }
    }

    static readonly Sheet[] Sheets =
    {
        new Sheet("IDLE.png", "IDLE", "Idle", 8f, true),
        new Sheet("HIT.png", "HIT", "Hit", 14f, false),
        new Sheet("BREAKING.png", "BREAKING", "Breaking", 12f, false),
    };

    /// <summary>Weak points in IDLE-frame pixel coords (x, y top-down): head, chest.</summary>
    public static readonly Vector2[] WeakPointPixels = { new Vector2(39f, 11f), new Vector2(39f, 24f) };

    /// <summary>Converts a top-down pixel coordinate in a cell to sprite-local units relative to the pivot.</summary>
    public static Vector2 PixelToLocal(Vector2 px, Vector2Int pivot)
    {
        return new Vector2((px.x + 0.5f - pivot.x) / PPU, (CellH - 0.5f - px.y - pivot.y) / PPU);
    }

    [MenuItem("Tools/Training Dummy/Rebuild Import and Animations")]
    static void RebuildMenu()
    {
        var a = EnsureAll(true);
        Debug.Log(a.idleFirst != null ? "[DummySpriteSetup] Done." : "[DummySpriteSetup] Failed: no IDLE sprite.");
    }

    public static DummySpriteAssets EnsureAll() => EnsureAll(false);

    static DummySpriteAssets EnsureAll(bool verbose)
    {
        var result = new DummySpriteAssets();
        string idlePath = SheetDir + "/IDLE.png";
        if (!File.Exists(idlePath))
        {
            Debug.LogWarning("[DummySpriteSetup] " + idlePath + " not found.");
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
            if (!File.Exists(path)) { Debug.LogWarning("[DummySpriteSetup] Missing sheet " + path); continue; }
            if (EnsureSliced(path, sheet.prefix, pivot)) reimported++;
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .Where(s => s.name.StartsWith(sheet.prefix + "_") && int.TryParse(s.name.Substring(sheet.prefix.Length + 1), out _))
                .OrderBy(s => int.Parse(s.name.Substring(sheet.prefix.Length + 1)))
                .ToArray();
            if (sprites.Length == 0) { Debug.LogWarning("[DummySpriteSetup] No sprites in " + path); continue; }
            if (sheet.clip == "Idle") result.idleFirst = sprites[0];
            var clip = EnsureClip(sheet, sprites);
            clips[sheet.clip] = clip;
            summary.Add(sheet.clip + ":" + sprites.Length + " (" + clip.length.ToString("0.###") + "s" + (sheet.loop ? ", loop" : "") + ")");
        }

        result.controller = EnsureController(clips);
        AssetDatabase.SaveAssets();

        string msg = "[DummySpriteSetup] pivot=(" + pivot.x + "," + pivot.y + ") PPU=" + PPU.ToString("0.###")
            + " sheetsReimported=" + reimported + " " + string.Join(" ", summary);
        if (verbose || reimported > 0) Debug.Log(msg);
        return result;
    }

    // ---------------- pivot ----------------

    /// <summary>Feet pivot in cell pixels (bottom-up): lowest opaque row over all IDLE frames, x = mean centre of the bottom 6 opaque rows.</summary>
    public static Vector2Int MeasurePivot()
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(SheetDir + "/IDLE.png")))
            {
                Debug.LogWarning("[DummySpriteSetup] Could not decode IDLE.png; using expected pivot.");
                return ExpectedPivot;
            }
            var px = tex.GetPixels32(); // row 0 = bottom
            int w = tex.width, h = Mathf.Min(CellH, tex.height), frames = Mathf.Max(1, w / CellW);
            int feet = int.MaxValue;
            for (int f = 0; f < frames; f++)
                for (int y = 0; y < h && y < feet; y++)
                    if (RowHasOpaque(px, w, f, y)) { feet = y; break; }
            if (feet == int.MaxValue) return ExpectedPivot;

            float sum = 0f;
            for (int f = 0; f < frames; f++)
            {
                int minX = int.MaxValue, maxX = -1;
                for (int y = feet; y < feet + 6 && y < h; y++)
                    for (int x = 0; x < CellW; x++)
                        if (px[y * w + f * CellW + x].a > AlphaThreshold) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
                sum += maxX < 0 ? CellW * 0.5f : (minX + maxX + 1) * 0.5f;
            }
            var pivot = new Vector2Int(Mathf.RoundToInt(sum / frames), feet);
            if (pivot != ExpectedPivot)
                Debug.LogWarning("[DummySpriteSetup] Measured pivot " + pivot + " differs from expected " + ExpectedPivot + "; weak-point pixels may need adjusting.");
            return pivot;
        }
        finally { Object.DestroyImmediate(tex); }
    }

    static bool RowHasOpaque(Color32[] px, int w, int frame, int y)
    {
        int row = y * w + frame * CellW;
        for (int x = 0; x < CellW; x++) if (px[row + x].a > AlphaThreshold) return true;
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
    static bool EnsureSliced(string path, string prefix, Vector2Int pivotPx)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return false;
        int frames = Mathf.Max(1, PngWidth(path) / CellW);
        var pivot = new Vector2(pivotPx.x / (float)CellW, pivotPx.y / (float)CellH);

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
            string name = prefix + "_" + i;
            var want = new Rect(i * CellW, 0, CellW, CellH);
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

    // ---------------- clips / controller ----------------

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
}
#endif
