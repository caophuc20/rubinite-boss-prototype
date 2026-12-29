using UnityEngine;

/// <summary>Single owner of Time.timeScale: pause, hit-stop and slow-mo, driven by unscaled time.</summary>
public class TimeController : MonoBehaviour
{
    public static TimeController Instance { get; private set; }

    float hitStopUntil;   // unscaled time
    float slowMoUntil;    // unscaled time
    float slowMoScale = 1f;
    bool paused;          // overrides hit-stop and slow-mo

    public bool IsPaused => paused;

    void Awake() { Instance = this; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Apply(1f);
    }

    public void HitStop(float seconds)
    {
        hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);
        Apply(0f);
    }

    public void SlowMo(float scale, float seconds)
    {
        slowMoScale = scale;
        slowMoUntil = Mathf.Max(slowMoUntil, Time.unscaledTime + seconds);
        if (!paused && Time.unscaledTime >= hitStopUntil) Apply(scale * AdminCheats.TimeScale);
    }

    public void SetPaused(bool p)
    {
        paused = p;
        Apply(CurrentTarget());
    }

    public void ResetTime()
    {
        hitStopUntil = 0f;
        slowMoUntil = 0f;
        slowMoScale = 1f;
        paused = false;
        Apply(1f);
    }

    void Update()
    {
        float target = CurrentTarget();
        if (!Mathf.Approximately(Time.timeScale, target)) Apply(target);
    }

    float CurrentTarget()
    {
        float now = Time.unscaledTime;
        float target;
        if (paused) target = 0f;
        else if (now < hitStopUntil) target = 0f;
        else if (now < slowMoUntil) target = slowMoScale;
        else target = 1f;
        return target * AdminCheats.TimeScale; // admin panel time scale; 1 = off, pause and hit-stop stay 0
    }

    static void Apply(float scale)
    {
        Time.timeScale = scale;
        Time.fixedDeltaTime = 0.02f * Mathf.Max(scale, 0.05f);
    }
}
