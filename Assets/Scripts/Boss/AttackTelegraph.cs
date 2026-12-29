using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Red translucent warning area. Fades in until hit time, then raises OnHit and destroys itself.
/// Registers as an IThreat so the player can perfect-dodge it.
/// </summary>
public class AttackTelegraph : MonoBehaviour, IThreat
{
    enum Kind { Circle, Box }

    static readonly List<AttackTelegraph> live = new List<AttackTelegraph>();
    static readonly Color Red = new Color(1f, 0.12f, 0.12f, 1f);

    Kind kind;
    float radius;
    Vector2 size;
    float hitAt, spawnedAt;
    bool isThreat;
    SpriteRenderer area, fill;

    public event Action OnHit;
    public float TimeToHit => hitAt - Time.time;
    /// <summary>While this returns true the telegraph is frozen (its fill and hit time hold) and is not a threat.
    /// Set by BossController to its paralysis.</summary>
    public Func<bool> Paused;
    bool IsPaused => Paused != null && Paused();

    public static AttackTelegraph SpawnCircle(Vector2 c, float r, float delay, bool ringOnly = false, bool isThreat = true)
    {
        var t = Create("Telegraph_Circle", c, 0f, delay, isThreat);
        t.kind = Kind.Circle;
        t.radius = r;
        var lib = SpriteLibrary.Instance;
        t.area = SpriteLibrary.CreateShape("Area", t.transform, ringOnly ? lib.Ring : lib.Circle, Red, Vector2.one * r * 2f, -50, unlit: true);
        t.fill = SpriteLibrary.CreateShape("Fill", t.transform, ringOnly ? lib.Ring : lib.Circle, Red, Vector2.zero, -49, unlit: true);
        t.Refresh();
        return t;
    }

    public static AttackTelegraph SpawnBox(Vector2 c, Vector2 size, float angleDeg, float delay, bool isThreat = true)
    {
        var t = Create("Telegraph_Box", c, angleDeg, delay, isThreat);
        t.kind = Kind.Box;
        t.size = size;
        var lib = SpriteLibrary.Instance;
        t.area = SpriteLibrary.CreateShape("Area", t.transform, lib.Square, Red, size, -50, unlit: true);
        t.fill = SpriteLibrary.CreateShape("Fill", t.transform, lib.Square, Red, new Vector2(size.x, 0f), -49, unlit: true);
        t.Refresh();
        return t;
    }

    static AttackTelegraph Create(string name, Vector2 c, float angle, float delay, bool isThreat)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(c, Quaternion.Euler(0f, 0f, angle));
        var t = go.AddComponent<AttackTelegraph>();
        t.spawnedAt = Time.time;
        t.hitAt = Time.time + Mathf.Max(0.01f, delay);
        t.isThreat = isThreat;
        live.Add(t);
        if (isThreat) ThreatRegistry.Register(t);
        return t;
    }

    public static void ClearAll()
    {
        for (int i = live.Count - 1; i >= 0; i--)
            if (live[i] != null) Destroy(live[i].gameObject);
        live.Clear();
    }

    public bool Contains(Vector2 p)
    {
        if (IsPaused) return false;
        Vector2 local = Quaternion.Inverse(transform.rotation) * (p - (Vector2)transform.position);
        if (kind == Kind.Circle) return local.sqrMagnitude <= radius * radius;
        return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.y) <= size.y * 0.5f;
    }

    void Refresh()
    {
        float k = Mathf.Clamp01((Time.time - spawnedAt) / Mathf.Max(0.01f, hitAt - spawnedAt));
        var c = Red;
        c.a = Mathf.Lerp(0.15f, 0.5f, k);
        area.color = c;
        var f = Red;
        f.a = 0.35f;
        fill.color = f;
        if (kind == Kind.Circle) fill.transform.localScale = Vector3.one * radius * 2f * k;
        else
        {
            // Box fills from its near end (local -Y) toward the far end.
            fill.transform.localScale = new Vector3(size.x, size.y * k, 1f);
            fill.transform.localPosition = new Vector3(0f, -size.y * 0.5f * (1f - k), 0f);
        }
    }

    void Update()
    {
        if (IsPaused)
        {
            // Shift both ends so the fill progress and TimeToHit hold where they were.
            spawnedAt += Time.deltaTime;
            hitAt += Time.deltaTime;
            return;
        }
        Refresh();
        if (Time.time >= hitAt)
        {
            OnHit?.Invoke();
            Destroy(gameObject);
            enabled = false;
        }
    }

    void OnDestroy()
    {
        live.Remove(this);
        if (isThreat) ThreatRegistry.Unregister(this);
    }
}
