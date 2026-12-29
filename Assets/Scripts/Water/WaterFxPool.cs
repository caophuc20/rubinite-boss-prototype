using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scene-wide pool of water ripples on the Ground layer (the animated pixel-art ripple played once per instance, or the
/// static soft ellipse ring when no frames are set) and splash droplets (small dots that fly a fake-height arc and leave
/// a tiny static ring where they land). Everything is created in Awake; when a pool is
/// exhausted the oldest active item is recycled, so the object count never grows.
/// </summary>
public class WaterFxPool : MonoBehaviour
{
    public static WaterFxPool Instance { get; private set; }

    [Header("Assets")]
    [Tooltip("Animated ripple frames (Assets/Art/water-surface-ripples). Each ripple plays them once. Empty = rippleSprite.")]
    public Sprite[] rippleFrames;
    public float rippleFrameMs = 75f;
    [Tooltip("Static soft ring: droplet landing rings, and every ripple when rippleFrames is empty.")]
    public Sprite rippleSprite;
    public Sprite dropletSprite;
    [Tooltip("Unlit sprite material shared by ripples and droplets.")]
    public Material material;

    [Header("Ripples")]
    public int rippleCapacity = 40;
    public string rippleSortingLayer = "Ground";
    public int rippleSortingOrder = -80;
    [Tooltip("Animated ripples: fraction of the pass after which they fade out.")]
    [Range(0f, 0.95f)] public float animFadeStart = 0.5f;

    [Header("Droplets")]
    public int dropletCapacity = 64;
    public string dropletSortingLayer = "Default";
    public int dropletSortingOrder = 5;
    [Tooltip("World size of one droplet.")]
    public float dropletSize = 0.12f;
    public Color dropletColor = new Color(0.85f, 0.95f, 1f, 0.85f);
    public float dropletVzMin = 2.2f;
    public float dropletVzMax = 3.2f;
    public float gravity = 12f;

    [Header("Landing ripple")]
    public float landingRippleScale = 0.25f;
    public float landingRippleLife = 0.5f;
    public float landingRippleAlpha = 0.4f;
    public Color landingRippleColor = new Color(0.85f, 0.95f, 1f, 1f);

    public int ActiveRipples => activeRipples.Count;
    public int ActiveDroplets => activeDroplets.Count;
    public int RippleCapacity => rippleCapacity;
    public int DropletCapacity => dropletCapacity;
    /// <summary>GameObjects created by the pool since Awake (equals RippleCapacity + DropletCapacity).</summary>
    public int TotalInstantiated { get; private set; }

    class Ripple
    {
        public Transform t;
        public SpriteRenderer sr;
        public float age, life, s0, s1, alpha;
        public Color color;
        public bool animated;
    }

    float AnimFadeStart => Mathf.Clamp(animFadeStart, 0f, 0.95f);

    bool HasFrames => rippleFrames != null && rippleFrames.Length > 0 && rippleFrames[0] != null;
    /// <summary>Seconds of one pass through rippleFrames (0 without frames).</summary>
    public float RippleAnimLength => HasFrames ? rippleFrames.Length * Mathf.Max(1f, rippleFrameMs) / 1000f : 0f;

    class Droplet
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector2 ground, vel;
        public float height, vz;
    }

    readonly List<Ripple> freeRipples = new List<Ripple>();
    readonly List<Ripple> activeRipples = new List<Ripple>();
    readonly List<Droplet> freeDroplets = new List<Droplet>();
    readonly List<Droplet> activeDroplets = new List<Droplet>();

    void Awake()
    {
        Instance = this;
        for (int i = 0; i < rippleCapacity; i++)
        {
            var sr = CreateItem("Ripple", rippleSprite, rippleSortingLayer, rippleSortingOrder);
            freeRipples.Add(new Ripple { t = sr.transform, sr = sr });
        }
        for (int i = 0; i < dropletCapacity; i++)
        {
            var sr = CreateItem("Droplet", dropletSprite, dropletSortingLayer, dropletSortingOrder);
            freeDroplets.Add(new Droplet { t = sr.transform, sr = sr });
        }
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    SpriteRenderer CreateItem(string name, Sprite sprite, string layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.sharedMaterial = material;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        go.SetActive(false);
        TotalInstantiated++;
        return sr;
    }

    /// <summary>Starts a ripple at pos that grows from startScale to endScale and fades out. With rippleFrames it plays
    /// the frames once at rippleFrameMs (life is then one pass, the life argument is ignored); otherwise it shows the
    /// static rippleSprite for life seconds.</summary>
    public void SpawnRipple(Vector2 pos, float startScale, float endScale, float life, float alpha, Color color)
        => Spawn(pos, startScale, endScale, life, alpha, color, HasFrames);

    /// <summary>Static soft ring (rippleSprite) for life seconds, e.g. where a droplet lands.</summary>
    public void SpawnRing(Vector2 pos, float startScale, float endScale, float life, float alpha, Color color)
        => Spawn(pos, startScale, endScale, life, alpha, color, rippleSprite == null && HasFrames);

    void Spawn(Vector2 pos, float startScale, float endScale, float life, float alpha, Color color, bool animated)
    {
        if (rippleCapacity <= 0) return;
        Ripple r;
        if (freeRipples.Count > 0) { r = freeRipples[freeRipples.Count - 1]; freeRipples.RemoveAt(freeRipples.Count - 1); }
        else { r = activeRipples[0]; activeRipples.RemoveAt(0); }
        r.age = 0f;
        r.animated = animated;
        r.sr.sprite = animated ? rippleFrames[0] : rippleSprite;
        r.life = animated ? RippleAnimLength : Mathf.Max(0.05f, life);
        r.s0 = startScale;
        r.s1 = endScale;
        r.alpha = alpha;
        r.color = color;
        r.t.position = new Vector3(pos.x, pos.y, 0f);
        ApplyRipple(r, 0f);
        r.t.gameObject.SetActive(true);
        activeRipples.Add(r);
    }

    public void SpawnRipple(Vector2 pos, float startScale, float endScale, float life, float alpha)
        => SpawnRipple(pos, startScale, endScale, life, alpha, Color.white);

    /// <summary>Throws count droplets from pos in random directions with a horizontal speed in [speedMin, speedMax].</summary>
    public void SpawnDroplets(Vector2 pos, int count, float speedMin, float speedMax)
    {
        if (dropletCapacity <= 0) return;
        float scale = dropletSprite != null && dropletSprite.bounds.size.x > 0f ? dropletSize / dropletSprite.bounds.size.x : dropletSize;
        for (int i = 0; i < count; i++)
        {
            Droplet d;
            if (freeDroplets.Count > 0) { d = freeDroplets[freeDroplets.Count - 1]; freeDroplets.RemoveAt(freeDroplets.Count - 1); }
            else { d = activeDroplets[0]; activeDroplets.RemoveAt(0); }
            float ang = Random.Range(0f, Mathf.PI * 2f);
            // Flattened horizontally-vertically to match the top-down ellipse of the ripples.
            d.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.5f) * Random.Range(speedMin, speedMax);
            d.ground = pos;
            d.height = 0.05f;
            d.vz = Random.Range(dropletVzMin, dropletVzMax);
            d.t.localScale = new Vector3(scale, scale, 1f);
            d.sr.color = dropletColor;
            d.t.position = new Vector3(pos.x, pos.y + d.height, 0f);
            d.t.gameObject.SetActive(true);
            activeDroplets.Add(d);
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = activeDroplets.Count - 1; i >= 0; i--)
        {
            var d = activeDroplets[i];
            d.vz -= gravity * dt;
            d.height += d.vz * dt;
            d.ground += d.vel * dt;
            if (d.height <= 0f)
            {
                d.t.gameObject.SetActive(false);
                activeDroplets.RemoveAt(i);
                freeDroplets.Add(d);
                SpawnRing(d.ground, landingRippleScale * 0.35f, landingRippleScale, landingRippleLife, landingRippleAlpha, landingRippleColor);
                continue;
            }
            d.t.position = new Vector3(d.ground.x, d.ground.y + d.height, 0f);
        }

        for (int i = activeRipples.Count - 1; i >= 0; i--)
        {
            var r = activeRipples[i];
            r.age += dt;
            if (r.age >= r.life)
            {
                r.t.gameObject.SetActive(false);
                activeRipples.RemoveAt(i);
                freeRipples.Add(r);
                continue;
            }
            ApplyRipple(r, r.age / r.life);
        }
    }

    void ApplyRipple(Ripple r, float t)
    {
        float grow = 1f - (1f - t) * (1f - t);           // ease-out
        float s = Mathf.Lerp(r.s0, r.s1, grow);
        r.t.localScale = new Vector3(s, s, 1f);
        float fade;
        if (r.animated)
        {
            int n = rippleFrames.Length;
            r.sr.sprite = rippleFrames[Mathf.Min(n - 1, (int)(t * n))];
            // The sheet is a steady ring, so hold it bright and fade over the second half of the pass.
            fade = Mathf.Min(1f, t / 0.08f) * Mathf.Clamp01((1f - t) / (1f - AnimFadeStart));
        }
        else fade = Mathf.Min(1f, t / 0.1f) * (1f - t);   // quick fade-in, linear fade-out
        var c = r.color;
        c.a = r.alpha * fade;
        r.sr.color = c;
    }
}
