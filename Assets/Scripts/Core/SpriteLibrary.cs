using UnityEngine;

/// <summary>Holds the placeholder shape sprites. Falls back to procedural sprites if a reference is missing.</summary>
public class SpriteLibrary : MonoBehaviour
{
    static SpriteLibrary instance;
    public static SpriteLibrary Instance
    {
        get
        {
            if (instance == null) instance = FindFirstObjectByType<SpriteLibrary>();
            if (instance == null) instance = new GameObject("SpriteLibrary").AddComponent<SpriteLibrary>();
            return instance;
        }
    }

    [SerializeField] Sprite square;
    [SerializeField] Sprite circle;
    [SerializeField] Sprite ring;
    [SerializeField] Sprite triangle;
    [SerializeField] Material spriteMaterial;
    [Tooltip("Unlit sprite material for gameplay-critical runtime shapes (telegraphs, projectiles, FX, spear), so 2D lights never dim them.")]
    [SerializeField] Material unlitMaterial;

    public Sprite Square => square != null ? square : (square = Generate(Shape.Square));
    public Sprite Circle => circle != null ? circle : (circle = Generate(Shape.Circle));
    public Sprite Ring => ring != null ? ring : (ring = Generate(Shape.Ring));
    public Sprite Triangle => triangle != null ? triangle : (triangle = Generate(Shape.Triangle));

    void Awake() { if (instance == null) instance = this; }
    void OnDestroy() { if (instance == this) instance = null; }

    public void Assign(Sprite sq, Sprite ci, Sprite ri, Sprite tr, Material mat, Material unlit = null)
    {
        square = sq; circle = ci; ring = ri; triangle = tr; spriteMaterial = mat; unlitMaterial = unlit;
    }

    /// <summary>unlit: use the unlit material when the library has one (otherwise the lit one).</summary>
    public static SpriteRenderer CreateShape(string name, Transform parent, Sprite s, Color c, Vector2 scale, int order, bool unlit = false)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = c;
        sr.sortingOrder = order;
        var lib = instance != null ? instance : FindFirstObjectByType<SpriteLibrary>();
        if (lib != null)
        {
            var m = unlit && lib.unlitMaterial != null ? lib.unlitMaterial : lib.spriteMaterial;
            if (m != null) sr.sharedMaterial = m;
        }
        return sr;
    }

    public enum Shape { Square, Circle, Ring, Triangle }

    /// <summary>64x64 white shape pixels; used by the procedural fallback and by the editor builder.</summary>
    public static Color32[] ShapePixels(Shape shape, int size = 64)
    {
        var px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float fx = x + 0.5f - r, fy = y + 0.5f - r;
            float d = Mathf.Sqrt(fx * fx + fy * fy);
            float a;
            switch (shape)
            {
                case Shape.Circle: a = Mathf.Clamp01(r - d); break;
                case Shape.Ring: a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - (r - 6f)); break;
                case Shape.Triangle:
                {
                    // Points up (+Y). Half-width shrinks linearly with height.
                    float t = (y + 0.5f) / size;
                    float half = (1f - t) * r;
                    a = Mathf.Clamp01(half - Mathf.Abs(fx));
                    break;
                }
                default: a = 1f; break;
            }
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        return px;
    }

    static Sprite Generate(Shape shape)
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(ShapePixels(shape, size));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
