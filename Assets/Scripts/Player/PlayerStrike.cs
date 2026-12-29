using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Left mouse button = in-place thrust toward the mouse cursor (falls back to the facing). The player is rooted for the
/// active window and the recovery; a capsule hitbox reaches out along the aim. Shatters an exposed weak point for heavy
/// damage; otherwise deals token damage (if it touches an IStrikeTarget) and leaves a long recovery.
/// Refused while jumping (no air attack).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerStrike : MonoBehaviour
{
    [FormerlySerializedAs("lungeDuration")]
    [Tooltip("Active window: the hitbox is checked every physics step for this long.")]
    public float activeDuration = 0.14f;
    [Tooltip("Hitbox start, measured from the body center along the aim.")]
    public float tipDistance = 0.6f;
    [Tooltip("Hitbox half-width (capsule radius).")]
    public float tipRadius = 0.45f;
    [Tooltip("Hitbox far end from the body center. 4.1 = old lunge path (tipDistance 0.6 + 22 u/s x 0.14 s = 3.08) + tipRadius 0.45.")]
    public float attackReach = 4.1f;
    public float centerHeight = 0.6f; // root is at the feet; strike from the body center
    public float recoveryOnHit = 0.15f;
    public float recoveryOnMiss = 0.45f;
    public float cooldown = 0.2f;
    public float tokenDamage = 0.25f;
    [Tooltip("Shows the placeholder spear during the strike. Off for the sprite player, whose Attack frames draw the blade.")]
    public bool showSpear = true;

    [Header("References")]
    public PlayerInputHandler input;
    public PlayerController controller;
    public Collider2D bodyCollider;

    public bool IsStriking { get; private set; }
    public event Action<bool> OnStrikeResolved;
    public event Action OnStrikeStarted;
    /// <summary>Fired when a strike lands: (point, true) on a shattered weak point, (point, false) on a token hit.</summary>
    public event Action<Vector2, bool> OnStrikeLanded;
    /// <summary>Fired with OnStrikeLanded: (the shattered WeakPoint or the struck IStrikeTarget component, point, weakPoint).</summary>
    public event Action<Component, Vector2, bool> OnTargetHit;
    /// <summary>Multiplier on the weak point and token damage set by a buff (PlayerUltimate); 1 otherwise.</summary>
    [NonSerialized] public float damageMultiplier = 1f;
    /// <summary>Hides the thin thrust streak (the ultimate form draws its own slash).</summary>
    [NonSerialized] public bool hideStreak;
    public Vector2 AimDirection => dir;
    /// <summary>World position the strike starts from (feet + centerHeight).</summary>
    public Vector2 BodyCenter => Origin;

    Rigidbody2D rb;
    Vector2 dir;
    float activeEndsAt, nextStrikeAt;
    IStrikeTarget touchedTarget;
    Vector2 touchedPoint;
    SpriteRenderer spear, streak;
    static readonly Color StreakColor = new Color(1f, 1f, 0.9f, 0.55f);

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (input == null) input = GetComponent<PlayerInputHandler>();
        if (controller == null) controller = GetComponent<PlayerController>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
        spear = SpriteLibrary.CreateShape("Spear", transform, SpriteLibrary.Instance.Square,
            new Color(1f, 1f, 0.85f, 0.95f), new Vector2(0.12f, 1.1f), 5, unlit: true);
        spear.enabled = false;
        streak = SpriteLibrary.CreateShape("ThrustStreak", transform, SpriteLibrary.Instance.Square,
            StreakColor, new Vector2(0.08f, 1f), 5, unlit: true);
        streak.enabled = false;
    }

    void OnEnable() { if (input != null) input.OnStrike += TryStrike; }
    void OnDisable() { if (input != null) input.OnStrike -= TryStrike; }

    void TryStrike()
    {
        if (controller == null || input == null) return;
        TryStrikeToward(input.AimDirection(rb.position + Vector2.up * centerHeight, controller.Facing));
    }

    /// <summary>Starts a strike toward aimDir. Refused while striking, on cooldown, while the controller cannot act,
    /// while jumping, and in the frame a panel opened or closed.</summary>
    public bool TryStrikeToward(Vector2 aimDir)
    {
        if (IsStriking || controller == null || !controller.CanAct || controller.IsJumping || Time.time < nextStrikeAt) return false;
        if (InputGate.LastChangeFrame == Time.frameCount) return false;
        dir = aimDir.sqrMagnitude > 0.0001f ? aimDir.normalized : controller.Facing;
        controller.SetFacing(dir);
        IsStriking = true;
        touchedTarget = null;
        activeEndsAt = Time.time + activeDuration;
        controller.ExternalMotion = true; // blocks other actions; FixedUpdate holds the velocity at zero
        rb.linearVelocity = Vector2.zero;
        spear.enabled = showSpear;
        UpdateVisuals();
        OnStrikeStarted?.Invoke();
        return true;
    }

    Vector2 Origin => rb.position + Vector2.up * centerHeight;
    Vector2 ReachEnd => Origin + dir * attackReach;

    void UpdateVisuals()
    {
        spear.transform.localPosition = (Vector3)(Vector2.up * centerHeight + dir * (tipDistance + 0.1f));
        spear.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);

        // Thin streak along the hitbox, fading over the active window.
        float len = Mathf.Max(0.01f, attackReach - tipDistance);
        streak.enabled = !hideStreak;
        streak.transform.localPosition = (Vector3)(Vector2.up * centerHeight + dir * (tipDistance + len * 0.5f));
        streak.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
        streak.transform.localScale = new Vector3(0.08f, len, 1f);
        float k = activeDuration > 0f ? Mathf.Clamp01((activeEndsAt - Time.time) / activeDuration) : 0f;
        var c = StreakColor; c.a *= k;
        streak.color = c;
    }

    void FixedUpdate()
    {
        if (!IsStriking) return;
        rb.linearVelocity = Vector2.zero;
        UpdateVisuals();

        // Capsule from tipDistance - tipRadius to attackReach along the aim (same coverage the lunging tip circle swept).
        float start = Mathf.Max(0f, tipDistance - tipRadius);
        float length = Mathf.Max(attackReach - start, tipRadius * 2f);
        Vector2 center = Origin + dir * (start + length * 0.5f);
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        var hits = Physics2D.OverlapCapsuleAll(center, new Vector2(tipRadius * 2f, length), CapsuleDirection2D.Vertical, angle);

        WeakPoint best = null;
        float bestDist = float.MaxValue;
        foreach (var h in hits)
        {
            if (h == bodyCollider || h.transform.IsChildOf(transform)) continue;
            var wp = h.GetComponent<WeakPoint>();
            if (wp != null)
            {
                if (!wp.IsExposed) continue;
                float d = Vector2.Distance(Origin, wp.transform.position); // nearest along the thrust wins
                if (d < bestDist) { bestDist = d; best = wp; }
                continue;
            }
            var target = h.GetComponentInParent<IStrikeTarget>();
            if (target != null && target.CanBeStruck)
            {
                Vector2 p = h.ClosestPoint(Origin);
                if (touchedTarget == null || Vector2.Distance(Origin, p) < Vector2.Distance(Origin, touchedPoint))
                {
                    touchedTarget = target;
                    touchedPoint = p;
                }
            }
        }

        if (best != null)
        {
            Vector2 wpPos = best.transform.position;
            best.Shatter(damageMultiplier * AdminCheats.DamageMultiplier);
            OnStrikeLanded?.Invoke(wpPos, true);
            OnTargetHit?.Invoke(best, wpPos, true);
            if (TimeController.Instance != null) TimeController.Instance.HitStop(0.08f);
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.35f, 0.25f);
            EndStrike(true);
            return;
        }

        if (Time.time >= activeEndsAt) EndStrike(false);
    }

    void EndStrike(bool shattered)
    {
        IsStriking = false;
        spear.enabled = false;
        streak.enabled = false;
        controller.ExternalMotion = false;
        rb.linearVelocity = Vector2.zero;

        if (!shattered)
        {
            bool touched = touchedTarget != null && !(touchedTarget is UnityEngine.Object o && o == null);
            Vector2 fxAt = touched ? touchedPoint : ReachEnd;
            if (touched)
            {
                touchedTarget.ReceiveStrike(tokenDamage * damageMultiplier * AdminCheats.DamageMultiplier, false, fxAt);
                OnStrikeLanded?.Invoke(fxAt, false);
                OnTargetHit?.Invoke(touchedTarget as Component, fxAt, false);
            }
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.08f, 0.1f);
            ShapeFX.Spawn(SpriteLibrary.Instance.Circle, fxAt, new Color(1f, 1f, 1f, 0.5f), 0.3f, 0.6f, 0.15f);
        }

        // Rooted for the recovery: the controller zeroes the velocity while it cannot act.
        float recovery = shattered ? recoveryOnHit : recoveryOnMiss;
        controller.LockMovement(recovery);
        nextStrikeAt = Time.time + recovery + cooldown;
        OnStrikeResolved?.Invoke(shattered);
    }
}
