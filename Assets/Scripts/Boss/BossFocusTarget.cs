using UnityEngine;

/// <summary>Focus target adapter on the Boss root: observable at any distance while the boss is alive and vulnerable.</summary>
public class BossFocusTarget : MonoBehaviour, IFocusTarget
{
    public BossHealth health;
    public BossWeakPoints weakPoints;
    [Tooltip("Small marks above the boss that light up as observation builds.")]
    public SpriteRenderer[] marks;
    public float fillTimeP1 = 2.5f;
    public float fillTimeP2 = 2.0f;
    public int exposeCountP1 = 1;
    public int exposeCountP2 = 2;

    public Vector2 FocusPosition => transform.position;
    public float ObserveRange => float.PositiveInfinity;
    public bool Observable => health != null && !health.IsDead && !health.Invulnerable;
    public float FillTime => health != null && health.IsPhase2 ? fillTimeP2 : fillTimeP1;
    public int ExposeCount => health != null && health.IsPhase2 ? exposeCountP2 : exposeCountP1;
    public BossWeakPoints WeakPoints => weakPoints;
    public SpriteRenderer[] ObservationMarks => marks;

    void Awake()
    {
        if (health == null) health = GetComponent<BossHealth>();
        if (weakPoints == null) weakPoints = GetComponent<BossWeakPoints>();
    }

    void OnEnable() => FocusTargets.Register(this);
    void OnDisable() => FocusTargets.Unregister(this);
}
