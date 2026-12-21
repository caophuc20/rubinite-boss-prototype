using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Dojo board next to the training dummy: last hit, total, hit count and DPS over the last 5 s.
/// Resets itself 6 s after the last hit, or through ResetStats().</summary>
public class DamageTestReadout : MonoBehaviour
{
    public TrainingDummy dummy;
    public Text label;
    public float dpsWindow = 5f;
    public float autoResetAfter = 6f;
    public float refreshInterval = 0.1f;

    public float Total { get; private set; }
    public int Hits { get; private set; }
    public float LastHit { get; private set; }
    public bool LastWeak { get; private set; }

    /// <summary>Sum of damage dealt in the last dpsWindow seconds divided by dpsWindow.</summary>
    public float Dps
    {
        get
        {
            float from = Time.time - dpsWindow, sum = 0f;
            foreach (var e in log) if (e.time >= from) sum += e.dmg;
            return sum / dpsWindow;
        }
    }

    readonly List<(float time, float dmg)> log = new List<(float time, float dmg)>();
    float lastHitAt, nextRefresh;

    void OnEnable()
    {
        if (dummy != null) dummy.OnStruck += HandleStruck;
        Refresh();
    }

    void OnDisable()
    {
        if (dummy != null) dummy.OnStruck -= HandleStruck;
    }

    void HandleStruck(float amount, bool weak)
    {
        log.Add((Time.time, amount));
        Total += amount;
        Hits++;
        LastHit = amount;
        LastWeak = weak;
        lastHitAt = Time.time;
        Refresh();
    }

    public void ResetStats()
    {
        log.Clear();
        Total = 0f;
        Hits = 0;
        LastHit = 0f;
        LastWeak = false;
        Refresh();
    }

    void Update()
    {
        if (Hits > 0 && Time.time - lastHitAt >= autoResetAfter) ResetStats();
        if (Time.unscaledTime >= nextRefresh) Refresh();
    }

    void Refresh()
    {
        nextRefresh = Time.unscaledTime + refreshInterval;
        // Drop entries outside the DPS window so the list stays short.
        float from = Time.time - dpsWindow;
        log.RemoveAll(e => e.time < from);
        if (label == null) return;
        string last = Hits == 0 ? "-" : LastHit.ToString("0.##") + (LastWeak ? " (WEAK)" : "");
        label.text = "DAMAGE TEST\nLast: " + last + "\nTotal: " + Total.ToString("0.##") + "\nHits: " + Hits
            + "\nDPS (5s): " + Dps.ToString("0.00");
    }
}
