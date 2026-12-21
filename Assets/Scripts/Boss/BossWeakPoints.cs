using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Owns the boss's weak points and exposes a random subset when the focus meter fills.</summary>
public class BossWeakPoints : MonoBehaviour
{
    public WeakPoint[] points;

    public bool AnyExposed
    {
        get
        {
            if (points == null) return false;
            foreach (var p in points) if (p != null && p.IsExposed) return true;
            return false;
        }
    }

    /// <summary>Longest remaining exposure time across open weak points.</summary>
    public float ExposedRemaining
    {
        get
        {
            float r = 0f;
            if (points != null) foreach (var p in points) if (p != null) r = Mathf.Max(r, p.Remaining);
            return r;
        }
    }

    public event Action OnExposed;
    public event Action OnAllClosed;

    void Awake()
    {
        if (points == null || points.Length == 0) points = GetComponentsInChildren<WeakPoint>(true);
        foreach (var p in points) if (p != null) p.OnClosed += HandleClosed;
    }

    void OnDestroy()
    {
        if (points == null) return;
        foreach (var p in points) if (p != null) p.OnClosed -= HandleClosed;
    }

    public void Expose(int count, float duration)
    {
        if (points == null || points.Length == 0) return;
        var pool = new List<WeakPoint>();
        foreach (var p in points) if (p != null && !p.IsExposed) pool.Add(p);
        count = Mathf.Min(count, pool.Count);
        if (count <= 0) return;
        for (int i = 0; i < count; i++)
        {
            int k = UnityEngine.Random.Range(0, pool.Count);
            pool[k].Expose(duration);
            pool.RemoveAt(k);
        }
        OnExposed?.Invoke();
    }

    public void HideAll()
    {
        if (points == null) return;
        foreach (var p in points) if (p != null) p.Close();
    }

    void HandleClosed(WeakPoint _)
    {
        if (!AnyExposed) OnAllClosed?.Invoke();
    }
}
