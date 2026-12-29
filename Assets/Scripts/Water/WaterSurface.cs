using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A walkable water area: a lake trigger polygon minus optional excluded trigger polygons (island tops).
/// WaterWalker polls AnyContains at the feet every frame, so spawns and teleports are handled without trigger events.
/// </summary>
[RequireComponent(typeof(PolygonCollider2D))]
public class WaterSurface : MonoBehaviour
{
    [Tooltip("Areas inside the lake polygon that are not water (islands). Triggers, no solid collision.")]
    public PolygonCollider2D[] excluded;

    static readonly List<WaterSurface> all = new List<WaterSurface>();

    PolygonCollider2D lake;

    public PolygonCollider2D Lake => lake != null ? lake : (lake = GetComponent<PolygonCollider2D>());

    void Awake()
    {
        Lake.isTrigger = true;
    }

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDisable() { all.Remove(this); }

    /// <summary>True when the point is on the lake and not on an excluded area.</summary>
    public bool Contains(Vector2 p)
    {
        var l = Lake;
        if (l == null || !l.enabled || !l.OverlapPoint(p)) return false;
        if (excluded != null)
            foreach (var e in excluded)
                if (e != null && e.enabled && e.OverlapPoint(p)) return false;
        return true;
    }

    /// <summary>True when any enabled water surface contains the point; returns that surface.</summary>
    public static bool AnyContains(Vector2 p, out WaterSurface surface)
    {
        foreach (var s in all)
            if (s != null && s.Contains(p)) { surface = s; return true; }
        surface = null;
        return false;
    }

    public static bool AnyContains(Vector2 p) => AnyContains(p, out _);

    /// <summary>Rejection-samples a point on the water inside the lake bounds. False if no try hit the water.</summary>
    public bool RandomPointInside(out Vector2 point, int tries = 30)
    {
        var l = Lake;
        if (l != null)
        {
            var b = l.bounds;
            for (int i = 0; i < tries; i++)
            {
                var p = new Vector2(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y));
                if (Contains(p)) { point = p; return true; }
            }
        }
        point = transform.position;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => all.Clear();
}
