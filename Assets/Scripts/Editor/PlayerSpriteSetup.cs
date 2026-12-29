#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public struct PlayerSpriteAssets
{
    public Sprite idleFirst;
    public Sprite staticSprite;
    public RuntimeAnimatorController controller;
    public Material litMaterial;
    public Vector2Int pivot;
}

/// <summary>
/// Slices the player sheet (Assets/Player/male_hero_template.png, 128x128 grid, 10 columns x 9 rows, one action per row),
/// measures one shared feet pivot from the Idle frames, and creates/updates the AnimationClips and the AnimatorController
/// (no parameters or transitions; PlayerAnimator drives it with Animator.Play). Idempotent. Never writes the PNG.
/// </summary>
public static class PlayerSpriteSetup
{
    public const string SheetDir = "Assets/Player";
    public const string SheetPath = SheetDir + "/male_hero_template.png";
    public const string AnimDir = SheetDir + "/Animations";
    public const string ControllerPath = AnimDir + "/Player.controller";
    public const int Cell = 128;
    public const int Cols = 10;
    public const int Rows = 9;
    /// <summary>Idle figure is 32 px tall, so 1.33 world units at this PPU.</summary>
    public const float PPU = 24f;
    const byte AlphaThreshold = 10;
    static readonly Vector2Int ExpectedPivot = new Vector2Int(64, 48);

    struct Section
    {
        public string name; public int row, expected;
        public Section(string n, int r, int e) { name = n; row = r; expected = e; }
    }

    /// <summary>Sheet rows (top-down) and the number of non-empty cells expected in each.</summary>
    static readonly Section[] Sections =
    {
        new Section("Static", 0, 1),
        new Section("Idle", 1, 10),
        new Section("Walk", 2, 10),
        new Section("Run", 3, 10),
        new Section("Rise", 4, 6),
        new Section("Air", 5, 4),
        new Section("Fall", 6, 3),
        new Section("Attack", 7, 3),
        new Section("Recover", 8, 4),
    };

    struct ClipDef
    {
        public string clip, section; public float fps; public bool loop; public int onlyFrame;
        public ClipDef(string c, string s, float f, bool l, int only = -1) { clip = c; section = s; fps = f; loop = l; onlyFrame = only; }
    }

    /// <summary>Animator states. Jump clips are sized for the default 0.5 s jump: each of Rise/Air/Fall covers about a third of it.</summary>
    static readonly ClipDef[] Clips =
    {
        new ClipDef("Idle", "Idle", 8f, true),
        new ClipDef("Walk", "Walk", 10f, true),
        new ClipDef("Run", "Run", 14f, true),
        new ClipDef("Dash", "Run", 28f, true),
        new ClipDef("JumpRise", "Rise", 36f, false),
        new ClipDef("JumpAir", "Air", 24f, false),
        new ClipDef("JumpFall", "Fall", 18f, false),
        new ClipDef("Land", "Rise", 10f, false, 0),
        new ClipDef("Attack", "Attack", 20f, false),
        new ClipDef("AttackRecover", "Recover", 16f, false),
    };

    [MenuItem("Tools/Player Sprites/Rebuild Import and Animations")]
    static void RebuildMenu()
    {
        var a = EnsureAll(true);
        Debug.Log(a.idleFirst != null ? "[PlayerSpriteSetup] Done." : "[PlayerSpriteSetup] Failed: no Idle sprite.");
    }

    public static PlayerSpriteAssets EnsureAll() => EnsureAll(false);

    static PlayerSpriteAssets EnsureAll(bool verbose)
    {
        var result = new PlayerSpriteAssets();
        if (!File.Exists(SheetPath))
        {
            Debug.LogWarning("[PlayerSpriteSetup] " + SheetPath + " not found; the player keeps the placeholder capsule.");
            return result;
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Vector2Int pivot;
        var counts = new Dictionary<string, int>();
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(SheetPath)) || tex.width != Cols * Cell || tex.height != Rows * Cell)
            {
                Debug.LogWarning("[PlayerSpriteSetup] Unexpected sheet size " + tex.width + "x" + tex.height + "; expected " + Cols * Cell + "x" + Rows * Cell + ".");
                return result;
            }
            var px = tex.GetPixels32(); // row 0 = bottom
            pivot = MeasurePivot(px, tex.width);
            foreach (var s in Sections)
            {
                int n = CountFrames(px, tex.width, s.row);
                if (n != s.expected) Debug.LogWarning("[PlayerSpriteSetup] Row " + s.row + " (" + s.name + ") has " + n + " frames, expected " + s.expected + ".");
                counts[s.name] = n;
            }
        }
        finally { Object.DestroyImmediate(tex); }
        result.pivot = pivot;

        bool reimported = EnsureSliced(counts, pivot);
        var byName = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToDictionary(s => s.name);
        byName.TryGetValue("Idle_0", out result.idleFirst);
        byName.TryGetValue("Static_0", out result.staticSprite);
        if (result.idleFirst == null) { Debug.LogWarning("[PlayerSpriteSetup] Idle_0 not found after slicing."); return result; }

        EnsureFolder(AnimDir);
        var clips = new Dictionary<string, AnimationClip>();
        var summary = new List<string>();
        foreach (var def in Clips)
        {
            int n = counts.TryGetValue(def.section, out var c) ? c : 0;
            var sprites = new List<Sprite>();
            for (int i = 0; i < n; i++)
                if ((def.onlyFrame < 0 || def.onlyFrame == i) && byName.TryGetValue(def.section + "_" + i, out var sp)) sprites.Add(sp);
            if (sprites.Count == 0) { Debug.LogWarning("[PlayerSpriteSetup] No sprites for clip " + def.clip); continue; }
            var clip = EnsureClip(def, sprites.ToArray());
            clips[def.clip] = clip;
            summary.Add(def.clip + ":" + sprites.Count + "@" + def.fps + "=" + clip.length.ToString("0.###") + "s" + (def.loop ? " loop" : ""));
        }

        result.controller = EnsureController(clips);
        result.litMaterial = BossSpriteSetup.EnsureLitMaterial();
        AssetDatabase.SaveAssets();

        string msg = "[PlayerSpriteSetup] pivot=(" + pivot.x + "," + pivot.y + ") PPU=" + PPU + " sheetsReimported=" + (reimported ? 1 : 0)
            + " frames " + string.Join(" ", Sections.Select(s => s.name + "=" + counts[s.name])) + " (" + counts.Values.Sum() + " sprites)"
            + " clips " + string.Join(" ", summary);
        if (verbose || reimported) Debug.Log(msg);
        return result;
    }

    // ---------------- measuring ----------------

    static bool CellHasOpaque(Color32[] px, int w, int col, int row, out int lowestY)
    {
        int y0 = (Rows - 1 - row) * Cell, x0 = col * Cell;
        for (int y = 0; y < Cell; y++)
        {
            int line = (y0 + y) * w + x0;
            for (int x = 0; x < Cell; x++)
                if (px[line + x].a > AlphaThreshold) { lowestY = y; return true; }
        }
        lowestY = -1;
        return false;
    }

    /// <summary>Non-empty cells of a row, counted from the left until the first empty cell.</summary>
    static int CountFrames(Color32[] px, int w, int row)
    {
        int n = 0;
        while (n < Cols && CellHasOpaque(px, w, n, row, out _)) n++;
        for (int c = n + 1; c < Cols; c++)
            if (CellHasOpaque(px, w, c, row, out _)) Debug.LogWarning("[PlayerSpriteSetup] Row " + row + " has a frame after an empty cell (column " + c + "); it is ignored.");
        return n;
    }

    /// <summary>Feet pivot in cell pixels (bottom-up): lowest opaque row over all Idle frames (row 1);
    /// x = centre of the opaque span of the bottom 6 rows over all Idle frames, rounded half up.</summary>
    static Vector2Int MeasurePivot(Color32[] px, int w)
    {
        const int idleRow = 1;
        int feet = int.MaxValue;
        for (int c = 0; c < Cols; c++)
            if (CellHasOpaque(px, w, c, idleRow, out int low)) feet = Mathf.Min(feet, low);
        if (feet == int.MaxValue) { Debug.LogWarning("[PlayerSpriteSetup] Idle row is empty; using expected pivot."); return ExpectedPivot; }

        int y0 = (Rows - 1 - idleRow) * Cell, minX = int.MaxValue, maxX = -1;
        for (int c = 0; c < Cols; c++)
            for (int y = feet; y < feet + 6 && y < Cell; y++)
            {
                int line = (y0 + y) * w + c * Cell;
                for (int x = 0; x < Cell; x++)
                    if (px[line + x].a > AlphaThreshold) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
            }
        var pivot = new Vector2Int(Mathf.FloorToInt((minX + maxX + 1) * 0.5f + 0.5f), feet);
        if (pivot != ExpectedPivot)
            Debug.LogWarning("[PlayerSpriteSetup] Measured pivot " + pivot + " differs from expected " + ExpectedPivot + ".");
        return pivot;
    }

    // ---------------- slicing ----------------

    /// <summary>Returns true if the importer had to be changed and the sheet was reimported.</summary>
    static bool EnsureSliced(Dictionary<string, int> counts, Vector2Int pivotPx)
    {
        var ti = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (ti == null) return false;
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

        var rects = new List<SpriteRect>();
        bool rectsOk = true;
        foreach (var s in Sections)
        {
            for (int c = 0; c < counts[s.name]; c++)
            {
                string name = s.name + "_" + c;
                var want = new Rect(c * Cell, (Rows - 1 - s.row) * Cell, Cell, Cell);
                byName.TryGetValue(name, out var old);
                if (old == null || old.rect != want || old.alignment != SpriteAlignment.Custom || (old.pivot - pivot).sqrMagnitude > 1e-10f)
                    rectsOk = false;
                rects.Add(new SpriteRect
                {
                    name = name,
                    rect = want,
                    alignment = SpriteAlignment.Custom,
                    pivot = pivot,
                    border = Vector4.zero,
                    spriteID = old != null ? old.spriteID : GUID.Generate(),
                });
            }
        }
        if (existing.Length != rects.Count) rectsOk = false;

        if (settingsOk && rectsOk) return false;
        if (!rectsOk)
        {
            dp.SetSpriteRects(rects.ToArray());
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

    static AnimationClip EnsureClip(ClipDef def, Sprite[] sprites)
    {
        string path = AnimDir + "/" + def.clip + ".anim";
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        // One key per frame. Unity gives the last sprite key a full frame, so length = n/fps and normalizedTime >= 1 means "finished".
        var keys = new ObjectReferenceKeyframe[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
            keys[i] = new ObjectReferenceKeyframe { time = i / def.fps, value = sprites[i] };

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null && ClipMatches(clip, binding, keys, def)) return clip;
        if (clip == null)
        {
            clip = new AnimationClip { name = def.clip };
            AssetDatabase.CreateAsset(clip, path);
        }
        else
        {
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) AnimationUtility.SetObjectReferenceCurve(clip, b, null);
            clip.ClearCurves();
        }
        clip.frameRate = def.fps;
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = def.loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static bool ClipMatches(AnimationClip clip, EditorCurveBinding binding, ObjectReferenceKeyframe[] keys, ClipDef def)
    {
        if (!Mathf.Approximately(clip.frameRate, def.fps)) return false;
        if (AnimationUtility.GetAnimationClipSettings(clip).loopTime != def.loop) return false;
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
        foreach (var def in Clips)
        {
            if (!clips.TryGetValue(def.clip, out var clip)) continue;
            var st = sm.AddState(def.clip, new Vector3(300f, 60f * i++, 0f));
            st.motion = clip;
            if (def.clip == "Idle") idle = st;
        }
        if (idle != null) sm.defaultState = idle;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }
}
#endif
