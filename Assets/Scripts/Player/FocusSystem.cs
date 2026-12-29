using System;
using UnityEngine;

/// <summary>
/// Hold Focus to study the current focus target (nearest observable IFocusTarget in its range).
/// Observation builds while focusing; a full meter exposes the target's weak points.
/// Getting hit while focusing interrupts focus and removes part of the meter.
/// </summary>
public class FocusSystem : MonoBehaviour
{
    public float drainPerSecond = 0.25f;
    public float interruptPenalty = 0.5f;
    public float exposeDuration = 4.5f;

    [Header("References")]
    public PlayerInputHandler input;
    public PlayerController controller;
    [Tooltip("Optional ring around the player shown while focusing.")]
    public SpriteRenderer focusAura;

    public float Observation01 { get; private set; }
    public bool IsFocusing { get; private set; }
    /// <summary>Target being studied this frame, or null when nothing observable is in range.</summary>
    public IFocusTarget CurrentTarget { get; private set; }
    public event Action OnMeterFull;
    public event Action OnInterrupted;

    bool interruptLatched; // focus cancelled until Shift is released and pressed again
    IFocusTarget lastTarget; // last non-null target; the meter resets only when a different target is picked

    static readonly Color MarkOff = new Color(1f, 1f, 1f, 0.18f);
    static readonly Color MarkOn = new Color(0.3f, 1f, 1f, 1f);

    void Awake()
    {
        if (input == null) input = GetComponent<PlayerInputHandler>();
        if (controller == null) controller = GetComponent<PlayerController>();
    }

    public void AddObservation(float amount01)
    {
        SelectTarget();
        if (CurrentTarget == null || Exposed) return;
        Observation01 = Mathf.Clamp01(Observation01 + amount01);
        if (Observation01 >= 1f) Fill();
    }

    public void Interrupt()
    {
        Observation01 = Mathf.Max(0f, Observation01 - interruptPenalty);
        interruptLatched = true;
        IsFocusing = false;
        OnInterrupted?.Invoke();
    }

    bool Exposed
    {
        get
        {
            var wp = CurrentTarget?.WeakPoints;
            return wp != null && wp.AnyExposed;
        }
    }

    void SelectTarget()
    {
        var current = CurrentTarget;
        bool currentAlive = current != null && Contains(current);
        if (currentAlive && current.WeakPoints != null && current.WeakPoints.AnyExposed) return;

        IFocusTarget best = null;
        float bestDist = float.MaxValue;
        Vector2 p = transform.position;
        var all = FocusTargets.All;
        for (int i = 0; i < all.Count; i++)
        {
            var t = all[i];
            if (t == null || !t.Observable) continue;
            float d = Vector2.Distance(p, t.FocusPosition);
            if (d > t.ObserveRange || d >= bestDist) continue;
            bestDist = d;
            best = t;
        }

        if (best == current) return;
        if (currentAlive) SetMarksEnabled(current, false);
        CurrentTarget = best;
        if (best != null && best != lastTarget)
        {
            Observation01 = 0f;
            lastTarget = best;
        }
    }

    static bool Contains(IFocusTarget t)
    {
        var all = FocusTargets.All;
        for (int i = 0; i < all.Count; i++) if (all[i] == t) return true;
        return false;
    }

    static void SetMarksEnabled(IFocusTarget t, bool on)
    {
        var marks = t.ObservationMarks;
        if (marks == null) return;
        foreach (var m in marks) if (m != null) m.enabled = on;
    }

    void Update()
    {
        bool held = input != null && input.FocusHeld;
        if (!held) interruptLatched = false;
        IsFocusing = held && !interruptLatched && controller != null && controller.CanAct && !controller.IsJumping;

        SelectTarget();
        bool exposed = Exposed;
        if (!exposed)
        {
            if (IsFocusing && CurrentTarget != null)
            {
                Observation01 += Time.deltaTime / Mathf.Max(0.01f, CurrentTarget.FillTime);
                if (Observation01 >= 1f) Fill();
            }
            else if (!IsFocusing)
            {
                Observation01 = Mathf.Max(0f, Observation01 - drainPerSecond * Time.deltaTime);
            }
        }

        UpdateVisuals(exposed);
    }

    void Fill()
    {
        Observation01 = 0f;
        var wp = CurrentTarget?.WeakPoints;
        if (wp != null) wp.Expose(CurrentTarget.ExposeCount, exposeDuration);
        OnMeterFull?.Invoke();
    }

    void UpdateVisuals(bool exposed)
    {
        var marks = CurrentTarget?.ObservationMarks;
        if (marks != null)
        {
            int n = marks.Length;
            for (int i = 0; i < n; i++)
            {
                var m = marks[i];
                if (m == null) continue;
                bool show = !exposed && (IsFocusing || Observation01 > 0f) && CurrentTarget.Observable;
                m.enabled = show;
                float segment = Mathf.Clamp01(Observation01 * n - i);
                m.color = Color.Lerp(MarkOff, MarkOn, segment);
            }
        }
        if (focusAura != null)
        {
            focusAura.enabled = IsFocusing;
            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 10f);
            focusAura.transform.localScale = Vector3.one * 1.4f * pulse;
        }
    }
}
