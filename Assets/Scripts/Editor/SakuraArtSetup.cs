#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Sprites and materials produced by SakuraArtSetup.EnsureAll for the Sakura Falls builder.</summary>
public struct SakuraArt
{
    public Sprite background;
    /// <summary>Parallel to SakuraLayout.Occluders.</summary>
    public Sprite[] occluders;
    public Sprite lakeMask, waterfallMask, lightRays;
    public Sprite ripple, droplet, petal, mist;
    public Material shimmer, waterfall, additive;
}

/// <summary>
/// Sakura Falls art. The painted source is only read (decoded from its bytes); its importer is set to a single Point
/// sprite at SakuraLayout.Ppu. Generated under Assets/Art/Generated/Sakura/: occluder cuts (Occ_*: polygon bbox, alpha 0
/// outside, pivot at the ground point), masks for the shimmer / waterfall / light-ray overlays, the ripple / droplet /
/// petal / mist sprites and the three effect materials. Idempotent: files are rewritten only when their bytes differ and
/// importer settings / material values are fixed only when wrong. Also writes the measurement crops.
/// </summary>
public static class SakuraArtSetup
{
    public const string SourcePath = "Assets/Art/Sakura Waterfall Lake in Bloom.png";
    public const string OutDir = SceneBuilderCommon.GeneratedDir + "/Sakura";
    public const string MatDir = OutDir + "/Materials";
    const string MeasureDir = "Temp/sakura_measure";
    const string CutSheetPath = "Temp/Screenshots/sakura_cuts.jpg";

    static int changed;

    [MenuItem("Tools/Sakura/Rebuild Art")]
    static void RebuildMenu() { EnsureAll(); WriteCutSheet(); }

    public static SakuraArt EnsureAll()
    {
        changed = 0;
        var art = new SakuraArt();
        EnsureFolder(OutDir);
        EnsureFolder(MatDir);

        int ppu = SakuraLayout.Ppu;
        EnsureImport(SourcePath, ppu, FilterMode.Point, null, 2048);
        art.background = AssetDatabase.LoadAssetAtPath<Sprite>(SourcePath);

        if (Load(SourcePath, out var src, out int w, out int h))
        {
            if (w != SakuraLayout.ImageW || h != SakuraLayout.ImageH)
                Debug.LogWarning("[SakuraArtSetup] Source is " + w + "x" + h + ", layout expects " + SakuraLayout.ImageW + "x" + SakuraLayout.ImageH);
            var occ = SakuraLayout.Occluders;
            art.occluders = new Sprite[occ.Length];
            for (int i = 0; i < occ.Length; i++)
                art.occluders[i] = WriteCut(occ[i].name, src, w, h, occ[i].polygon, occ[i].ground, occ[i].warmKey, occ[i].keepAll);

            art.lakeMask = WriteMask("Sakura_LakeMask", src, w, h, SakuraLayout.Lake, MaskKind.Blueness, null);
            art.waterfallMask = WriteMask("Sakura_WaterfallMask", src, w, h, SakuraLayout.WaterfallColumnMask, MaskKind.Brightness, SakuraLayout.WaterfallBase);
            art.lightRays = WriteMask("Sakura_LightRays", src, w, h, SakuraLayout.LightShafts, MaskKind.Rays, null);
        }
        else art.occluders = new Sprite[0];

        art.ripple = WriteGenerated("Sakura_Ripple", 64, 32, 64, FilterMode.Bilinear, RipplePixel);
        art.droplet = WriteGenerated("Sakura_Droplet", 16, 16, 64, FilterMode.Bilinear, (x, y, gw, gh) => SoftDot(x, y, gw, gh, 1f));
        art.mist = WriteGenerated("Sakura_Mist", 32, 32, 32, FilterMode.Bilinear, (x, y, gw, gh) => SoftDot(x, y, gw, gh, 1.6f));
        art.petal = WriteGenerated("Sakura_Petal", 12, 8, 48, FilterMode.Point, PetalPixel);

        art.shimmer = EnsureMaterial("SakuraShimmer", "Demo/WaterShimmer", m =>
        {
            SetTex(m, "_MainTex", art.lakeMask != null ? art.lakeMask.texture : null);
            SetColor(m, "_Color", new Color(0.8f, 0.95f, 1f, 1f));
            SetFloat(m, "_Intensity", 0.1f);
            SetFloat(m, "_Scale", 0.6f);
            SetFloat(m, "_Speed", 0.25f);
            SetFloat(m, "_Distort", 0.15f);
            SetFloat(m, "_Sharpness", 8f);
        });
        art.waterfall = EnsureMaterial("SakuraWaterfall", "Demo/WaterfallStreaks", m =>
        {
            SetTex(m, "_MainTex", art.waterfallMask != null ? art.waterfallMask.texture : null);
            SetColor(m, "_Color", new Color(0.9f, 0.97f, 1f, 1f));
            SetFloat(m, "_Intensity", 0.35f);
            SetFloat(m, "_Columns", 24f);
            SetFloat(m, "_Speed", 1.6f);
        });
        art.additive = EnsureMaterial("SakuraAdditive", "Demo/SpriteAdditive", m =>
        {
            SetTex(m, "_MainTex", art.lightRays != null ? art.lightRays.texture : null);
        });

        if (changed > 0) AssetDatabase.SaveAssets();
        Debug.Log("[SakuraArtSetup] Ensured background, " + art.occluders.Length + " occluders, 3 masks, 4 sprites, 3 materials. changed=" + changed);
        return art;
    }

    // ---------------- geometry ----------------

    /// <summary>Pixel bounding box (top-down) of a polygon, clamped to the image.</summary>
    public static RectInt Bounds(Vector2[] poly)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var p in poly) { x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
        int ix0 = Mathf.Clamp(Mathf.FloorToInt(x0), 0, SakuraLayout.ImageW), iy0 = Mathf.Clamp(Mathf.FloorToInt(y0), 0, SakuraLayout.ImageH);
        int ix1 = Mathf.Clamp(Mathf.CeilToInt(x1), 0, SakuraLayout.ImageW), iy1 = Mathf.Clamp(Mathf.CeilToInt(y1), 0, SakuraLayout.ImageH);
        return new RectInt(ix0, iy0, ix1 - ix0, iy1 - iy0);
    }

    /// <summary>Even-odd point in polygon.</summary>
    public static bool Inside(Vector2[] poly, float x, float y)
    {
        bool c = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            var a = poly[i]; var b = poly[j];
            if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) c = !c;
        }
        return c;
    }

    /// <summary>Distance from a point to the nearest edge of a closed polygon.</summary>
    static float EdgeDistance(Vector2[] poly, float x, float y)
    {
        var p = new Vector2(x, y);
        float best = float.MaxValue;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j], ab = poly[i] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
        }
        return Mathf.Sqrt(best);
    }

    // ---------------- occluder cuts ----------------

    static bool Warm(Color32 c) => c.r > c.b - 8 && !(c.g > c.r + 4);

    /// <summary>Copies the source pixels inside the polygon into a bbox-sized PNG (alpha 0 outside). warmKey keeps only
    /// warm pixels plus a 1 px ring around them. Pivot = ground point, PPU = layout PPU, Point.</summary>
    static Sprite WriteCut(string name, Color32[] src, int w, int h, Vector2[] poly, Vector2 ground, bool warmKey, Vector2[] keepAll)
    {
        var r = Bounds(poly);
        var inside = new bool[r.width * r.height];
        var o = new Color32[r.width * r.height];
        for (int y = 0; y < r.height; y++)
        for (int x = 0; x < r.width; x++)
            inside[y * r.width + x] = Inside(poly, r.x + x + 0.5f, r.y + y + 0.5f);
        for (int y = 0; y < r.height; y++)
        for (int x = 0; x < r.width; x++)
        {
            int i = y * r.width + x;
            if (!inside[i]) continue;
            var c = src[(r.y + y) * w + r.x + x];
            // Never keep open water: a cut of it would hide the shimmer and ripples drawn on the Ground layer.
            if (c.b - Mathf.Max(c.r, c.g) > 60) continue;
            bool keep = true;
            if (warmKey && !(keepAll != null && Inside(keepAll, r.x + x + 0.5f, r.y + y + 0.5f)))
            {
                keep = Warm(c);
                for (int dy = -1; dy <= 1 && !keep; dy++)
                for (int dx = -1; dx <= 1 && !keep; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= r.width || ny >= r.height || !inside[ny * r.width + nx]) continue;
                    var n = src[(r.y + ny) * w + r.x + nx];
                    if (Warm(n) && n.r > 120) keep = true; // ring only around bright blossom / trunk pixels
                }
            }
            if (keep) o[i] = new Color32(c.r, c.g, c.b, 255);
        }
        var pivot = new Vector2((ground.x - r.x) / r.width, (r.yMax - ground.y) / r.height);
        return WriteSprite(name, EncodePng(o, r.width, r.height), SakuraLayout.Ppu, FilterMode.Point, pivot);
    }

    // ---------------- masks ----------------

    enum MaskKind { Blueness, Brightness, Rays }

    /// <summary>White mask over the polygon bbox (alpha from the source colour inside the polygon). Bilinear, layout PPU.
    /// Pivot = the given pixel, or the bbox centre.</summary>
    static Sprite WriteMask(string name, Color32[] src, int w, int h, Vector2[] poly, MaskKind kind, Vector2? pivotPx)
    {
        var r = Bounds(poly);
        var o = new Color32[r.width * r.height];
        var islands = SakuraLayout.Islands;
        for (int y = 0; y < r.height; y++)
        for (int x = 0; x < r.width; x++)
        {
            float fx = r.x + x + 0.5f, fy = r.y + y + 0.5f;
            if (!Inside(poly, fx, fy)) continue;
            var c = src[(r.y + y) * w + r.x + x];
            float a;
            if (kind == MaskKind.Blueness)
            {
                bool island = false;
                foreach (var isl in islands) if (Inside(isl.points, fx, fy)) { island = true; break; }
                if (island) continue;
                // Water is b - max(r,g) ~ 80-100; purple rock ~40-55 and pink petals < 0, so both stay near 0.
                a = Mathf.Clamp01((c.b - Mathf.Max(c.r, c.g) - 45f) / 40f);
                // Feather 12 px inside the outline so the shimmer has no hard line where the outline crosses water.
                if (a > 0f) a *= Mathf.SmoothStep(0f, 1f, EdgeDistance(poly, fx, fy) / 12f);
                o[y * r.width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            else
            {
                float l = (c.r + c.g + c.b) / (3f * 255f);
                if (kind == MaskKind.Brightness)
                {
                    a = Mathf.Clamp01((l - 0.4f) / 0.4f);
                    o[y * r.width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
                else
                {
                    // Rays: the shaft's own colour at half strength, alpha from how much brighter than the water it is.
                    a = Mathf.Clamp01((l - 0.42f) / 0.3f);
                    o[y * r.width + x] = new Color32((byte)(c.r / 2), (byte)(c.g / 2), (byte)(c.b / 2), (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }
        var pp = pivotPx ?? new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
        var pivot = new Vector2((pp.x - r.x) / r.width, (r.yMax - pp.y) / r.height);
        return WriteSprite(name, EncodePng(o, r.width, r.height), SakuraLayout.Ppu, FilterMode.Bilinear, pivot);
    }

    // ---------------- generated sprites ----------------

    delegate Color32 PixelFn(int x, int y, int w, int h);

    static Sprite WriteGenerated(string name, int w, int h, int ppu, FilterMode filter, PixelFn fn)
    {
        var o = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            o[y * w + x] = fn(x, y, w, h);
        return WriteSprite(name, EncodePng(o, w, h), ppu, filter, new Vector2(0.5f, 0.5f));
    }

    static float EllipseDist(int x, int y, int w, int h)
    {
        float dx = (x + 0.5f - w * 0.5f) / (w * 0.5f), dy = (y + 0.5f - h * 0.5f) / (h * 0.5f);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Soft ellipse ring: gaussian band at 0.78 of the radius, faint fill inside.</summary>
    static Color32 RipplePixel(int x, int y, int w, int h)
    {
        float d = EllipseDist(x, y, w, h);
        float ring = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.11f, 2f));
        float a = d >= 1f ? 0f : Mathf.Clamp01(ring + 0.06f * (1f - d));
        return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
    }

    static Color32 SoftDot(int x, int y, int w, int h, float power)
    {
        float d = EllipseDist(x, y, w, h);
        float a = d >= 1f ? 0f : Mathf.Pow(1f - Mathf.SmoothStep(0f, 1f, d), power);
        return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
    }

    // 12x8 petal, top-down rows: '.' clear, 'o' outline, 'p' pink, 'l' light, 'd' deep.
    static readonly string[] Petal =
    {
        "....oooo....",
        "..oollppoo..",
        ".olllpppddo.",
        "olllppppdddo",
        "olllppppdddo",
        ".olppppdddo.",
        "..oopppdoo..",
        "....oooo....",
    };

    static Color32 PetalPixel(int x, int y, int w, int h)
    {
        switch (Petal[y][x])
        {
            case 'o': return new Color32(214, 110, 158, 255);
            case 'p': return new Color32(255, 176, 208, 255);
            case 'l': return new Color32(255, 222, 236, 255);
            case 'd': return new Color32(240, 140, 182, 255);
            default: return new Color32(255, 255, 255, 0);
        }
    }

    // ---------------- files, importers, materials ----------------

    static Sprite WriteSprite(string name, byte[] bytes, int ppu, FilterMode filter, Vector2 pivot)
    {
        string path = OutDir + "/" + name + ".png";
        if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))
        {
            File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            changed++;
        }
        EnsureImport(path, ppu, filter, pivot, 2048);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>Single sprite, uncompressed, no mipmaps, clamp, FullRect mesh; pivot null = centre.</summary>
    static void EnsureImport(string path, int ppu, FilterMode filter, Vector2? pivot, int maxSize)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("[SakuraArtSetup] No TextureImporter for " + path); return; }
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        int align = pivot.HasValue ? (int)SpriteAlignment.Custom : (int)SpriteAlignment.Center;
        bool ok = ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single
            && Mathf.Approximately(ti.spritePixelsPerUnit, ppu) && ti.filterMode == filter
            && ti.textureCompression == TextureImporterCompression.Uncompressed && !ti.mipmapEnabled
            && ti.wrapMode == TextureWrapMode.Clamp && ti.maxTextureSize == maxSize && ti.alphaIsTransparency
            && s.spriteAlignment == align && s.spriteMeshType == SpriteMeshType.FullRect
            && (!pivot.HasValue || Vector2.Distance(s.spritePivot, pivot.Value) < 1e-5f);
        if (ok) return;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = ppu;
        ti.filterMode = filter;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = maxSize;
        ti.alphaIsTransparency = true;
        ti.ReadTextureSettings(s);
        s.spriteAlignment = align;
        s.spriteMeshType = SpriteMeshType.FullRect;
        if (pivot.HasValue) s.spritePivot = pivot.Value;
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
        changed++;
    }

    static Material EnsureMaterial(string name, string shaderName, System.Action<Material> configure)
    {
        string path = MatDir + "/" + name + ".mat";
        var shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogWarning("[SakuraArtSetup] Shader " + shaderName + " not found."); return null; }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
            changed++;
        }
        else if (m.shader != shader) { m.shader = shader; EditorUtility.SetDirty(m); changed++; }
        configure(m);
        return m;
    }

    static void SetFloat(Material m, string prop, float v)
    {
        if (!m.HasProperty(prop) || Mathf.Approximately(m.GetFloat(prop), v)) return;
        m.SetFloat(prop, v); EditorUtility.SetDirty(m); changed++;
    }

    static void SetColor(Material m, string prop, Color v)
    {
        if (!m.HasProperty(prop) || m.GetColor(prop) == v) return;
        m.SetColor(prop, v); EditorUtility.SetDirty(m); changed++;
    }

    static void SetTex(Material m, string prop, Texture v)
    {
        if (!m.HasProperty(prop) || m.GetTexture(prop) == v) return;
        m.SetTexture(prop, v); EditorUtility.SetDirty(m); changed++;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ---------------- cut contact sheet ----------------

    /// <summary>Occluder cuts on magenta, packed in rows, downscaled to at most 1280 wide (JPEG q85).</summary>
    public static void WriteCutSheet()
    {
        if (!Load(SourcePath, out var src, out int w, out int h)) return;
        var occ = SakuraLayout.Occluders;
        const int gap = 8;
        int sheetW = gap, sheetH = 0, rowH = 0, rowW = gap;
        var places = new Vector2Int[occ.Length];
        var rects = new RectInt[occ.Length];
        for (int i = 0; i < occ.Length; i++)
        {
            rects[i] = Bounds(occ[i].polygon);
            if (rowW + rects[i].width + gap > 1900) { sheetH += rowH + gap; rowW = gap; rowH = 0; }
            places[i] = new Vector2Int(rowW, sheetH + gap);
            rowW += rects[i].width + gap;
            rowH = Mathf.Max(rowH, rects[i].height);
            sheetW = Mathf.Max(sheetW, rowW);
        }
        sheetH += rowH + gap * 2;
        var sheet = new Color32[sheetW * sheetH];
        for (int i = 0; i < sheet.Length; i++) sheet[i] = new Color32(255, 0, 255, 255);
        for (int i = 0; i < occ.Length; i++)
        {
            var path = OutDir + "/" + occ[i].name + ".png";
            if (!Load(path, out var cut, out int cw, out int ch)) continue;
            for (int y = 0; y < ch; y++)
            for (int x = 0; x < cw; x++)
            {
                var c = cut[y * cw + x];
                if (c.a == 0) continue;
                sheet[(places[i].y + y) * sheetW + places[i].x + x] = c;
            }
        }
        float scale = Mathf.Min(1f, 1280f / sheetW, 1600f / sheetH);
        int ow = Mathf.RoundToInt(sheetW * scale), oh = Mathf.RoundToInt(sheetH * scale);
        var o = new Color32[ow * oh];
        for (int y = 0; y < oh; y++)
        for (int x = 0; x < ow; x++)
            o[y * ow + x] = sheet[Mathf.Min(sheetH - 1, (int)(y / scale)) * sheetW + Mathf.Min(sheetW - 1, (int)(x / scale))];
        Directory.CreateDirectory(Path.GetDirectoryName(CutSheetPath));
        File.WriteAllBytes(CutSheetPath, EncodeJpg(o, ow, oh, 85));
        Debug.Log("[SakuraArtSetup] Wrote " + CutSheetPath + " (" + ow + "x" + oh + ").");
    }

    // ---------------- measurement crops ----------------

    [MenuItem("Tools/Sakura/Write Measure Crops")]
    public static void WriteMeasureCrops()
    {
        if (!Load(SourcePath, out var src, out int w, out int h)) return;
        Directory.CreateDirectory(MeasureDir);
        WriteCrop("grid1280", src, w, h, new RectInt(0, 0, w, h), 1280f / w, 0, 50, 100);
        WriteCrop("waterfall", src, w, h, Rect(740, 930, 0, 220), 2f, 10, 50, 50);
        WriteCrop("bigtree", src, w, h, Rect(1060, 1620, 0, 460), 2f, 10, 50, 50);
        WriteCrop("cliff_tr", src, w, h, Rect(930, 1200, 100, 300), 2f, 10, 50, 50);
        WriteCrop("plateau", src, w, h, Rect(1300, 1671, 400, 720), 2f, 10, 50, 50);
        WriteCrop("steps_bc", src, w, h, Rect(950, 1220, 760, 941), 2f, 10, 50, 50);
        WriteCrop("left", src, w, h, Rect(0, 500, 150, 941), 2f, 10, 50, 50);
        WriteCrop("rim_bottom", src, w, h, Rect(0, 1671, 820, 941), 1f, 0, 50, 100);
        WriteCrop("top", src, w, h, Rect(150, 790, 0, 260), 2f, 10, 50, 50);
        WriteCrop("bottom_mid", src, w, h, Rect(250, 1000, 620, 941), 2f, 10, 50, 50);
        WriteCrop("bottom_right", src, w, h, Rect(1150, 1671, 600, 941), 2f, 10, 50, 50);
        Debug.Log("[SakuraArtSetup] Wrote measure crops to " + MeasureDir + " (source " + w + "x" + h + ").");
    }

    static RectInt Rect(int x0, int x1, int y0, int y1) => new RectInt(x0, y0, x1 - x0, y1 - y0);

    /// <summary>Nearest-neighbour scaled crop (top-down source px), capped at 1280 wide / 1600 tall, with a fine grid
    /// every `fine` px, a strong grid every `strong` px and source-pixel labels every `label` px. JPEG q85.</summary>
    static void WriteCrop(string name, Color32[] src, int w, int h, RectInt r, float scale, int fine, int strong, int label)
    {
        scale = Mathf.Min(scale, 1280f / r.width, 1600f / r.height);
        int ow = Mathf.RoundToInt(r.width * scale), oh = Mathf.RoundToInt(r.height * scale);
        var o = new Color32[ow * oh]; // top-down
        for (int y = 0; y < oh; y++)
        for (int x = 0; x < ow; x++)
        {
            int sx = Mathf.Clamp(r.x + (int)(x / scale), 0, w - 1), sy = Mathf.Clamp(r.y + (int)(y / scale), 0, h - 1);
            o[y * ow + x] = src[sy * w + sx];
        }
        void VLine(int sx, Color32 c)
        {
            int x = Mathf.RoundToInt((sx - r.x) * scale);
            if (x < 0 || x >= ow) return;
            for (int y = 0; y < oh; y++) o[y * ow + x] = Lerp(o[y * ow + x], c);
        }
        void HLine(int sy, Color32 c)
        {
            int y = Mathf.RoundToInt((sy - r.y) * scale);
            if (y < 0 || y >= oh) return;
            for (int x = 0; x < ow; x++) o[y * ow + x] = Lerp(o[y * ow + x], c);
        }
        var fineC = new Color32(255, 255, 255, 70);
        var strongC = new Color32(255, 255, 0, 170);
        if (fine > 0)
        {
            for (int sx = (r.x / fine) * fine; sx <= r.xMax; sx += fine) VLine(sx, fineC);
            for (int sy = (r.y / fine) * fine; sy <= r.yMax; sy += fine) HLine(sy, fineC);
        }
        for (int sx = (r.x / strong) * strong; sx <= r.xMax; sx += strong) VLine(sx, strongC);
        for (int sy = (r.y / strong) * strong; sy <= r.yMax; sy += strong) HLine(sy, strongC);
        for (int sx = ((r.x + label - 1) / label) * label; sx <= r.xMax; sx += label)
            DrawNumber(o, ow, oh, Mathf.RoundToInt((sx - r.x) * scale) + 2, 2, sx);
        for (int sy = ((r.y + label - 1) / label) * label; sy <= r.yMax; sy += label)
            DrawNumber(o, ow, oh, 2, Mathf.RoundToInt((sy - r.y) * scale) + 2, sy);
        File.WriteAllBytes(MeasureDir + "/" + name + ".jpg", EncodeJpg(o, ow, oh, 85));
    }

    static Color32 Lerp(Color32 d, Color32 s)
    {
        float a = s.a / 255f;
        return new Color32((byte)(d.r + (s.r - d.r) * a), (byte)(d.g + (s.g - d.g) * a), (byte)(d.b + (s.b - d.b) * a), 255);
    }

    static readonly string[] Digits =
    {
        "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
        "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111",
    };

    /// <summary>3x5 bitmap digits at 2x with a black box behind them, top-left at (x, y) in top-down output px.</summary>
    static void DrawNumber(Color32[] o, int ow, int oh, int x, int y, int value)
    {
        string s = value.ToString();
        const int k = 2;
        int bw = s.Length * 4 * k + k, bh = 7 * k;
        for (int yy = 0; yy < bh; yy++)
        for (int xx = 0; xx < bw; xx++)
        {
            int px = x + xx - k, py = y + yy - k;
            if (px >= 0 && py >= 0 && px < ow && py < oh) o[py * ow + px] = new Color32(0, 0, 0, 255);
        }
        for (int i = 0; i < s.Length; i++)
        {
            string g = Digits[s[i] - '0'];
            for (int gy = 0; gy < 5; gy++)
            for (int gx = 0; gx < 3; gx++)
            {
                if (g[gy * 3 + gx] != '1') continue;
                for (int dy = 0; dy < k; dy++)
                for (int dx = 0; dx < k; dx++)
                {
                    int px = x + i * 4 * k + gx * k + dx, py = y + gy * k + dy;
                    if (px >= 0 && py >= 0 && px < ow && py < oh) o[py * ow + px] = new Color32(255, 255, 255, 255);
                }
            }
        }
    }

    // ---------------- pixel IO ----------------

    /// <summary>Decodes a PNG from disk (not through the importer) into top-down pixels.</summary>
    public static bool Load(string path, out Color32[] px, out int w, out int h)
    {
        px = null; w = h = 0;
        if (!File.Exists(path)) { Debug.LogWarning("[SakuraArtSetup] " + path + " not found."); return false; }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(path))) { Debug.LogWarning("[SakuraArtSetup] Could not decode " + path); return false; }
            w = tex.width; h = tex.height;
            var raw = tex.GetPixels32(); // row 0 = bottom
            px = new Color32[w * h];
            for (int y = 0; y < h; y++) System.Array.Copy(raw, (h - 1 - y) * w, px, y * w, w);
            return true;
        }
        finally { Object.DestroyImmediate(tex); }
    }

    static Texture2D ToTexture(Color32[] topDown, int w, int h)
    {
        var px = new Color32[topDown.Length];
        for (int y = 0; y < h; y++) System.Array.Copy(topDown, (h - 1 - y) * w, px, y * w, w);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply(false);
        return tex;
    }

    public static byte[] EncodeJpg(Color32[] topDown, int w, int h, int quality)
    {
        var tex = ToTexture(topDown, w, h);
        try { return tex.EncodeToJPG(quality); }
        finally { Object.DestroyImmediate(tex); }
    }

    public static byte[] EncodePng(Color32[] topDown, int w, int h)
    {
        var tex = ToTexture(topDown, w, h);
        try { return tex.EncodeToPNG(); }
        finally { Object.DestroyImmediate(tex); }
    }
}
#endif
