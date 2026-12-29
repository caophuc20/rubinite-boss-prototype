using UnityEngine;

/// <summary>
/// A fixed set of petal sprites resting on a WaterSurface. Each petal drifts slowly with a small sine bob, fades in,
/// lives lifeMin..lifeMax seconds (or until it drifts off the water), fades out and respawns at a random point on
/// the water. The sprites are created once in Start.
/// </summary>
public class DriftingPetals : MonoBehaviour
{
    public int count = 14;
    public Sprite sprite;
    public WaterSurface surface;
    public Material material;
    public string sortingLayer = "Ground";
    public int sortingOrder = -85;
    public Color color = new Color(1f, 0.82f, 0.9f, 0.95f);
    public float scale = 1f;

    [Header("Motion")]
    public float driftMin = 0.05f;
    public float driftMax = 0.15f;
    public float bobAmp = 0.03f;
    public float bobFreq = 0.6f;
    public float spinMax = 12f;

    [Header("Life")]
    public float lifeMin = 10f;
    public float lifeMax = 18f;
    public float fadeTime = 1.5f;

    class Petal
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector2 pos, vel;
        public float age, life, phase, angle, spin;
        public bool alive;
    }

    Petal[] petals;

    void Start()
    {
        petals = new Petal[Mathf.Max(0, count)];
        for (int i = 0; i < petals.Length; i++)
        {
            var go = new GameObject("Petal");
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (material != null) sr.sharedMaterial = material;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            var p = new Petal { t = go.transform, sr = sr };
            petals[i] = p;
            Respawn(p);
            if (p.alive) p.age = Random.Range(0f, p.life * 0.8f); // stagger so they do not fade together
        }
    }

    void Respawn(Petal p)
    {
        p.alive = surface != null && surface.RandomPointInside(out p.pos);
        p.t.gameObject.SetActive(p.alive);
        if (!p.alive) return;
        float ang = Random.Range(0f, Mathf.PI * 2f);
        p.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(driftMin, driftMax);
        p.age = 0f;
        p.life = Random.Range(lifeMin, lifeMax);
        p.phase = Random.Range(0f, Mathf.PI * 2f);
        p.angle = Random.Range(0f, 360f);
        p.spin = Random.Range(-spinMax, spinMax);
        Apply(p);
    }

    void Update()
    {
        if (petals == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        foreach (var p in petals)
        {
            if (!p.alive) { Respawn(p); continue; }
            p.age += dt;
            p.pos += p.vel * dt;
            p.angle += p.spin * dt;
            // Drifted onto land or an island: start fading out now.
            if (surface != null && !surface.Contains(p.pos)) p.age = Mathf.Max(p.age, p.life - fadeTime);
            if (p.age >= p.life) { Respawn(p); continue; }
            Apply(p);
        }
    }

    void Apply(Petal p)
    {
        float bob = bobAmp * Mathf.Sin(p.age * bobFreq * Mathf.PI * 2f + p.phase);
        p.t.position = new Vector3(p.pos.x, p.pos.y + bob, 0f);
        p.t.rotation = Quaternion.Euler(0f, 0f, p.angle);
        float f = fadeTime > 0f ? Mathf.Clamp01(Mathf.Min(p.age, p.life - p.age) / fadeTime) : 1f;
        var c = color;
        c.a *= f;
        p.sr.color = c;
    }
}
