using System;
using UnityEngine;

/// <summary>Player movement, facing, dodge (dash with i-frames) including perfect-dodge detection, and the jump
/// (a visual hop: the Visual child rises on a parabola while the feet root, collider and shadow stay on the ground).</summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5f;
    public float focusSpeedMultiplier = 0.4f;

    [Header("Dodge")]
    public float dodgeDuration = 0.18f;
    public float dodgeSpeed = 14f;
    public float dodgeExtraIFrames = 0.07f;
    public float dodgeCooldown = 0.45f;

    [Header("Perfect dodge")]
    public float perfectWindow = 0.22f;
    public float perfectFocusBonus = 0.4f;
    public float perfectCooldown = 1f;

    [Header("Jump")]
    public float jumpHeight = 0.9f;
    public float jumpDuration = 0.5f;
    [Tooltip("Movement lock after landing; also the earliest time the next jump can start.")]
    public float jumpLandingLag = 0.1f;
    [Tooltip("Visual height above which the player counts as airborne (avoids ground-only attacks such as the boss slam).")]
    public float airborneMinHeight = 0.2f;

    [Header("References")]
    public Transform facingIndicator;
    [Tooltip("Moved up during the jump. Falls back to the 'Visual' child.")]
    public Transform visual;
    public PlayerInputHandler input;
    public FocusSystem focus;
    public PlayerHealth health;
    [Tooltip("Pays for each dodge; a dodge without enough stamina does not happen.")]
    public PlayerStamina stamina;
    public Collider2D bodyCollider;
    [Tooltip("Colliders the player passes through while dodging (the boss body).")]
    public Collider2D[] passThroughWhileDodging;

    public Vector2 Facing { get; private set; } = Vector2.down;
    public bool IsDodging { get; private set; }
    public bool IsInvulnerable => Time.time < iFramesUntil;
    /// <summary>True while another component (the strike lunge) drives the velocity.</summary>
    public bool ExternalMotion { get; set; }
    public bool CanAct => IsPlaying && !IsDodging && !ExternalMotion && Time.time >= lockedUntil && (health == null || !health.IsDead) && !InputGate.IsBlocked;
    public event Action OnPerfectDodge;
    public event Action OnDodgeStarted, OnDodgeEnded;
    /// <summary>Multiplier on normal movement set by the ground under the player (WaterWalker); 1 everywhere else.
    /// Does not affect the dodge or the strike lunge.</summary>
    [NonSerialized] public float surfaceSpeedMultiplier = 1f;
    /// <summary>Multiplier on normal movement set by a buff (PlayerUltimate); 1 otherwise. Does not affect the dodge.</summary>
    [NonSerialized] public float buffSpeedMultiplier = 1f;

    public bool IsJumping { get; private set; }
    /// <summary>Jump progress 0..1 (0 when not jumping).</summary>
    public float JumpT01 => IsJumping && jumpDuration > 0f ? Mathf.Clamp01((Time.time - jumpStartedAt) / jumpDuration) : 0f;
    /// <summary>Current height of the Visual above its rest position.</summary>
    public float JumpHeightNow { get; private set; }
    public bool IsAirborne => IsJumping && JumpHeightNow > airborneMinHeight;
    /// <summary>True during the landing lag after a jump.</summary>
    public bool IsLanding => !IsJumping && Time.time < landingUntil;
    public event Action OnJumpStarted, OnJumpLanded;

    bool IsPlaying => GameManager.Instance == null || GameManager.Instance.State == GameState.Playing;

    Rigidbody2D rb;
    float lockedUntil, iFramesUntil, dodgeEndsAt, nextDodgeAt, nextPerfectAt;
    float jumpStartedAt, landingUntil, visualBaseY;
    Vector2 dodgeDir;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (input == null) input = GetComponent<PlayerInputHandler>();
        if (focus == null) focus = GetComponent<FocusSystem>();
        if (health == null) health = GetComponent<PlayerHealth>();
        if (stamina == null) stamina = GetComponent<PlayerStamina>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
        if (visual == null) visual = transform.Find("Visual");
        if (visual != null) visualBaseY = visual.localPosition.y;
    }

    void SetPassThrough(bool ignore)
    {
        if (bodyCollider == null || passThroughWhileDodging == null) return;
        foreach (var c in passThroughWhileDodging)
            if (c != null) Physics2D.IgnoreCollision(bodyCollider, c, ignore);
    }

    void OnEnable()
    {
        if (input != null) { input.OnDodge += TryDodge; input.OnJump += JumpPressed; }
        if (health != null) health.OnDied += HandleDied;
    }

    void OnDisable()
    {
        if (input != null) { input.OnDodge -= TryDodge; input.OnJump -= JumpPressed; }
        if (health != null) health.OnDied -= HandleDied;
    }

    public void LockMovement(float seconds)
    {
        lockedUntil = Mathf.Max(lockedUntil, Time.time + seconds);
    }

    /// <summary>Makes the player invulnerable for at least the given time (keeps a longer window already running).</summary>
    public void GrantIFrames(float seconds)
    {
        iFramesUntil = Mathf.Max(iFramesUntil, Time.time + seconds);
    }

    public void SetFacing(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Facing = dir.normalized;
        if (facingIndicator != null)
        {
            facingIndicator.localPosition = new Vector3(Facing.x * 0.6f, 0.6f + Facing.y * 0.6f, 0f);
            facingIndicator.localRotation = Quaternion.FromToRotation(Vector3.up, Facing);
        }
    }

    void TryDodge()
    {
        if (!CanAct || IsJumping || Time.time < nextDodgeAt || InputGate.LastChangeFrame == Time.frameCount) return;
        if (stamina != null && !stamina.TryConsumeDodge()) return;
        // Movement input wins; standing still dashes toward the cursor (or the facing when there is no mouse).
        Vector2 dir = input.Move.sqrMagnitude > 0.01f ? input.Move.normalized : input.AimDirection(rb.position + Vector2.up * 0.6f, Facing);
        dodgeDir = dir;
        SetFacing(dir);
        IsDodging = true;
        OnDodgeStarted?.Invoke();
        SetPassThrough(true);
        dodgeEndsAt = Time.time + dodgeDuration;
        iFramesUntil = Mathf.Max(iFramesUntil, dodgeEndsAt + dodgeExtraIFrames);
        nextDodgeAt = dodgeEndsAt + dodgeCooldown;
        ShapeFX.Spawn(SpriteLibrary.Instance.Circle, (Vector2)transform.position + Vector2.up * 0.45f,
            new Color(0.4f, 0.6f, 1f, 0.45f), 0.8f, 0.4f, 0.25f, 5);

        if (Time.time >= nextPerfectAt && ThreatRegistry.AnyImminent(rb.position, perfectWindow))
        {
            nextPerfectAt = Time.time + perfectCooldown;
            if (focus != null) focus.AddObservation(perfectFocusBonus);
            if (TimeController.Instance != null) TimeController.Instance.SlowMo(0.3f, 0.35f);
            ShapeFX.Spawn(SpriteLibrary.Instance.Ring, (Vector2)transform.position + Vector2.up * 0.45f,
                new Color(0.3f, 1f, 1f, 1f), 0.5f, 3.5f, 0.4f, 30, default, true);
            OnPerfectDodge?.Invoke();
        }
    }

    void JumpPressed() => TryJump();

    /// <summary>Starts a jump. Refused while it cannot act (dodging, striking or in strike recovery, landing lag, dead,
    /// a panel open, not playing), while already jumping or focusing, and in the frame a panel opened or closed.</summary>
    public bool TryJump()
    {
        if (IsJumping || !CanAct || (focus != null && focus.IsFocusing) || InputGate.LastChangeFrame == Time.frameCount) return false;
        IsJumping = true;
        jumpStartedAt = Time.time;
        JumpHeightNow = 0f;
        OnJumpStarted?.Invoke();
        return true;
    }

    void EndJump(bool landed)
    {
        if (!IsJumping) return;
        IsJumping = false;
        SetVisualHeight(0f);
        if (!landed) return;
        landingUntil = Time.time + jumpLandingLag;
        LockMovement(jumpLandingLag);
        OnJumpLanded?.Invoke();
    }

    void HandleDied() => EndJump(false);

    void SetVisualHeight(float h)
    {
        JumpHeightNow = h;
        if (visual == null) return;
        var p = visual.localPosition;
        p.y = visualBaseY + h;
        visual.localPosition = p;
    }

    void Update()
    {
        if (IsJumping)
        {
            if (health != null && health.IsDead) EndJump(false);
            else
            {
                float t = jumpDuration > 0f ? (Time.time - jumpStartedAt) / jumpDuration : 1f;
                if (t >= 1f) EndJump(true);
                else SetVisualHeight(4f * jumpHeight * t * (1f - t));
            }
        }
        if (input == null) return;
        if (CanAct && input.Move.sqrMagnitude > 0.01f) SetFacing(input.Move);
    }

    void FixedUpdate()
    {
        if (IsDodging)
        {
            if (Time.time >= dodgeEndsAt) { IsDodging = false; SetPassThrough(false); OnDodgeEnded?.Invoke(); }
            else { rb.linearVelocity = dodgeDir * dodgeSpeed; return; }
        }
        if (ExternalMotion) return;
        if (!CanAct) { rb.linearVelocity = Vector2.zero; return; }

        float speed = moveSpeed * (focus != null && focus.IsFocusing ? focusSpeedMultiplier : 1f) * surfaceSpeedMultiplier * buffSpeedMultiplier * AdminCheats.MoveSpeedMultiplier;
        rb.linearVelocity = input.Move * speed;
    }
}
