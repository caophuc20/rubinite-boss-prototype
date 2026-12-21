using System.Collections.Generic;
using UnityEngine;

/// <summary>Straight-moving boss projectile. Hurts the player, is destroyed by walls. Registers as an IThreat.</summary>
public class BossProjectile : MonoBehaviour, IThreat
{
    static readonly List<BossProjectile> live = new List<BossProjectile>();

    public float radius = 0.25f;
    public float lifetime = 4f;
    public float threatWidth = 0.9f;

    Vector2 dir;
    float speed, dieAt;
    readonly List<Collider2D> results = new List<Collider2D>();
    ContactFilter2D filter;

    public static BossProjectile Spawn(Vector2 pos, Vector2 dir, float speed)
    {
        var go = new GameObject("BossProjectile");
        go.transform.position = pos;
        go.AddComponent<UnityEngine.Rendering.SortingGroup>(); // Y-sort as one unit from the ground point
        var lib = SpriteLibrary.Instance;
        // Root sits on the ground (sort pivot); the orb floats a little above its shadow.
        SpriteLibrary.CreateShape("Shadow", go.transform, lib.Circle, new Color(0f, 0f, 0f, 0.3f), new Vector2(0.45f, 0.2f), -40);
        var orb = SpriteLibrary.CreateShape("Orb", go.transform, lib.Circle, new Color(1f, 0.35f, 0.2f, 1f), Vector2.one * 0.5f, 0, unlit: true);
        orb.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        var core = SpriteLibrary.CreateShape("Core", orb.transform, lib.Circle, new Color(1f, 0.9f, 0.6f, 1f), Vector2.one * 0.5f, 1, unlit: true);
        core.transform.localPosition = Vector3.zero;

        var p = go.AddComponent<BossProjectile>();
        p.dir = dir.normalized;
        p.speed = speed;
        p.dieAt = Time.time + p.lifetime;
        p.filter = new ContactFilter2D { useTriggers = false };
        live.Add(p);
        ThreatRegistry.Register(p);
        return p;
    }

    public static void ClearAll()
    {
        for (int i = live.Count - 1; i >= 0; i--)
            if (live[i] != null) Destroy(live[i].gameObject);
        live.Clear();
    }

    public float TimeToHit
    {
        get
        {
            // Unknown target here; AnyImminent pairs it with Contains(p), so use the cached query.
            return lastAlong / Mathf.Max(0.01f, speed);
        }
    }

    float lastAlong = float.MaxValue;

    public bool Contains(Vector2 p)
    {
        Vector2 to = p - (Vector2)transform.position;
        float along = Vector2.Dot(to, dir);
        float perp = Mathf.Abs(dir.x * to.y - dir.y * to.x);
        lastAlong = along >= 0f ? along : float.MaxValue;
        return along >= -0.2f && perp <= threatWidth;
    }

    void Update()
    {
        if (Time.time >= dieAt) { Destroy(gameObject); return; }
        transform.position += (Vector3)(dir * speed * Time.deltaTime);

        int n = Physics2D.OverlapCircle(transform.position, radius, filter, results);
        for (int i = 0; i < n; i++)
        {
            var c = results[i];
            var ph = c.GetComponentInParent<PlayerHealth>();
            if (ph != null)
            {
                if (ph.TryDamage(1)) { Burst(); Destroy(gameObject); return; }
                continue; // dodging / i-frames: pass through
            }
            if (c.attachedRigidbody == null) { Burst(); Destroy(gameObject); return; } // static wall
        }
    }

    void Burst()
    {
        ShapeFX.Spawn(SpriteLibrary.Instance.Circle, (Vector2)transform.position + Vector2.up * 0.35f,
            new Color(1f, 0.5f, 0.3f, 0.8f), 0.4f, 0.9f, 0.15f);
    }

    void OnDestroy()
    {
        live.Remove(this);
        ThreatRegistry.Unregister(this);
    }
}
