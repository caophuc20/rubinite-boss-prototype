#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the lightning frames (Assets/Art/VFX/VFX1..VFX6/Frames/*.png) with the settings of LightningVfxPostprocessor
/// and writes Assets/Art/VFX/Generated/LightningVfxSet.asset. Only reimports frames whose settings are wrong; the source
/// PNGs are never modified. Also loads the pvfx sheets under Assets/Art/lightning (thunderclap, emp-shock-ring,
/// storm-field, volt-step-trail, overcharge-aura; imported and sliced by AmbientArtSetup) into the set with their
/// manifest ms. Called by SceneBuilderCommon.BuildPlayer; menu Tools/Lightning VFX/Rebuild Import.
/// </summary>
public static class LightningVfxSetup
{
    public const string Root = "Assets/Art/VFX";
    public const string GeneratedDir = Root + "/Generated";
    public const string SetPath = GeneratedDir + "/LightningVfxSet.asset";
    const string AdditiveMatPath = GeneratedDir + "/LightningAdditive.mat";
    const string SpriteUnlitMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    // Index 1..6 = VFX1..VFX6 (index 0 unused).
    public static readonly float[] PPU = { 0f, 64f, 64f, 80f, 80f, 56f, 100f };
    public static readonly Vector2[] Pivot =
    {
        Vector2.zero,
        new Vector2(0.5f, 0.5f),  // VFX1 summon: centred on the body
        new Vector2(0.07f, 0.5f), // VFX2 slash: left end of the content (starts at the hitbox start)
        new Vector2(0.5f, 0.13f), // VFX3 hit bolt: the impact starburst
        new Vector2(0.5f, 0.08f), // VFX4 dissipate bolt: the bolt tip
        new Vector2(0.5f, 0.5f),  // VFX5 aura ring: centre
        new Vector2(0.5f, 0.5f),  // VFX6 trail: centre
    };
    static readonly int[] ExpectedFrames = { 0, 4, 4, 5, 5, 4, 8 };
    static readonly Regex FramePath = new Regex(@"^Assets/Art/VFX/VFX([1-6])/Frames/[^/]+\.png$");
    static readonly Regex FrameNumber = new Regex(@"frame(\d+)", RegexOptions.IgnoreCase);

    /// <summary>1..6 for a lightning frame path, otherwise -1.</summary>
    public static int VfxIndex(string path)
    {
        var m = FramePath.Match(path.Replace('\\', '/'));
        return m.Success ? int.Parse(m.Groups[1].Value) : -1;
    }

    [MenuItem("Tools/Lightning VFX/Rebuild Import")]
    public static void RebuildMenu() => EnsureAll();

    public static LightningVfxSet EnsureAll()
    {
        int reimported = 0;
        var frames = new Sprite[7][];
        var counts = new List<string>();
        for (int v = 1; v <= 6; v++)
        {
            string dir = Root + "/VFX" + v + "/Frames";
            var paths = new List<string>();
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir, "*.png"))
                {
                    string p = f.Replace('\\', '/');
                    if (VfxIndex(p) == v) paths.Add(p);
                }
            paths.Sort((a, b) => Number(a).CompareTo(Number(b)));
            var list = new List<Sprite>();
            foreach (var p in paths)
            {
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                if (!Matches(ti, v)) { ti.SaveAndReimport(); reimported++; }
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (sp != null) list.Add(sp);
            }
            frames[v] = list.ToArray();
            counts.Add("VFX" + v + "=" + list.Count);
            if (list.Count != ExpectedFrames[v])
                Debug.LogWarning("[LightningVfxSetup] VFX" + v + " has " + list.Count + " frames, expected " + ExpectedFrames[v]);
        }

        if (!AssetDatabase.IsValidFolder(GeneratedDir)) AssetDatabase.CreateFolder(Root, "Generated");
        var set = AssetDatabase.LoadAssetAtPath<LightningVfxSet>(SetPath);
        bool created = false;
        if (set == null) { set = ScriptableObject.CreateInstance<LightningVfxSet>(); AssetDatabase.CreateAsset(set, SetPath); created = true; }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SpriteUnlitMat);
        bool changed = created
            | Assign(ref set.summon, frames[1]) | Assign(ref set.slash, frames[2]) | Assign(ref set.strike, frames[3])
            | Assign(ref set.dissipate, frames[4]) | Assign(ref set.aura, frames[5]) | Assign(ref set.trail, frames[6]);
        if (set.material != mat) { set.material = mat; changed = true; }
        var add = EnsureAdditiveMaterial();
        if (set.additiveMaterial != add) { set.additiveMaterial = add; changed = true; }

        // pvfx sheets under Assets/Art/lightning (sliced from manifest.json by AmbientArtSetup).
        changed |= AssignClip(AmbientArtSetup.Thunderclap, ref set.thunderclap, ref set.thunderclapMs, counts);
        changed |= AssignClip(AmbientArtSetup.EmpShockRing, ref set.empRing, ref set.empRingMs, counts);
        changed |= AssignClip(AmbientArtSetup.StormField, ref set.stormField, ref set.stormFieldMs, counts);
        changed |= AssignClip(AmbientArtSetup.VoltStepTrail, ref set.voltStep, ref set.voltStepMs, counts);
        changed |= AssignClip(AmbientArtSetup.OverchargeAura, ref set.overcharge, ref set.overchargeMs, counts);
        if (changed) { EditorUtility.SetDirty(set); AssetDatabase.SaveAssets(); }
        Debug.Log("[LightningVfxSetup] reimported=" + reimported + " " + string.Join(" ", counts));
        return set;
    }

    static Material EnsureAdditiveMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(AdditiveMatPath);
        if (m != null) return m;
        var sh = Shader.Find("Demo/SpriteAdditive");
        if (sh == null) { Debug.LogWarning("[LightningVfxSetup] shader Demo/SpriteAdditive not found"); return null; }
        m = new Material(sh) { name = "LightningAdditive" };
        AssetDatabase.CreateAsset(m, AdditiveMatPath);
        return m;
    }

    static int Number(string path)
    {
        var m = FrameNumber.Match(Path.GetFileNameWithoutExtension(path));
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }

    static bool Matches(TextureImporter ti, int v)
    {
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        return ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single
            && Mathf.Approximately(ti.spritePixelsPerUnit, PPU[v])
            && s.spriteAlignment == (int)SpriteAlignment.Custom && (s.spritePivot - Pivot[v]).sqrMagnitude < 1e-6f
            && s.spriteMeshType == SpriteMeshType.FullRect
            && ti.filterMode == FilterMode.Point && !ti.mipmapEnabled
            && ti.textureCompression == TextureImporterCompression.Uncompressed
            && ti.wrapMode == TextureWrapMode.Clamp && ti.alphaIsTransparency;
    }

    static bool AssignClip(string effect, ref Sprite[] frames, ref float[] ms, List<string> counts)
    {
        if (!File.Exists(AmbientArtSetup.SheetPath(effect)))
        {
            Debug.LogWarning("[LightningVfxSetup] " + AmbientArtSetup.SheetPath(effect) + " missing");
            counts.Add(effect + "=0");
            return false;
        }
        var clip = AmbientArtSetup.Load(effect);
        var f = clip.Valid ? clip.frames : new Sprite[0];
        counts.Add(effect + "=" + f.Length + "f/" + (clip.ms != null && clip.ms.Length > 0 ? clip.ms[0] : 0) + "ms");
        bool changed = Assign(ref frames, f);
        var newMs = clip.Valid ? clip.ms : new float[0];
        if (ms == null || ms.Length != newMs.Length || !System.Linq.Enumerable.SequenceEqual(ms, newMs)) { ms = newMs; changed = true; }
        return changed;
    }

    static bool Assign(ref Sprite[] field, Sprite[] value)
    {
        if (field != null && field.Length == value.Length)
        {
            bool same = true;
            for (int i = 0; i < value.Length; i++) if (field[i] != value[i]) { same = false; break; }
            if (same) return false;
        }
        field = value;
        return true;
    }
}
#endif
