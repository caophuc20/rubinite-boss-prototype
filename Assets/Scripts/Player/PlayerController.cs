using System;
using UnityEngine;

/// <summary>Player movement, facing and dodge (dash with i-frames) including perfect-dodge detection.</summary>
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

    [Header("References")]
    public Transform facingIndicator;
    public PlayerInputHandler input;
    public FocusSystem focus;
    public PlayerHealth health;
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

    bool IsPlaying => GameManager.Instance == null || GameManager.Instance.State == GameState.Playing;

    Rigidbody2D rb;
    float lockedUntil, iFramesUntil, dodgeEndsAt, nextDodgeAt, nextPerfectAt;
    Vector2 dodgeDir;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (input == null) input = GetComponent<PlayerInputHandler>();
        if (focus == null) focus = GetComponent<FocusSystem>();
        if (health == null) health = GetComponent<PlayerHealth>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
    }

    void SetPassThrough(bool ignore)
    {
        if (bodyCollider == null || passThroughWhileDodging == null) return;
        foreach (var c in passThroughWhileDodging)
            if (c != null) Physics2D.IgnoreCollision(bodyCollider, c, ignore);
    }

    void OnEnable() { if (input != null) input.OnDodge += TryDodge; }
    void OnDisable() { if (input != null) input.OnDodge -= TryDodge; }

    public void LockMovement(float seconds)
    {
        lockedUntil = Mathf.Max(lockedUntil, Time.time + seconds);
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
        if (!CanAct || Time.time < nextDodgeAt) return;
        Vector2 dir = input.Move.sqrMagnitude > 0.01f ? input.Move.normalized : Facing;
        dodgeDir = dir;
        SetFacing(dir);
        IsDodging = true;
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

    void Update()
    {
        if (input == null) return;
        if (CanAct && input.Move.sqrMagnitude > 0.01f) SetFacing(input.Move);
    }

    void FixedUpdate()
    {
        if (IsDodging)
        {
            if (Time.time >= dodgeEndsAt) { IsDodging = false; SetPassThrough(false); }
            else { rb.linearVelocity = dodgeDir * dodgeSpeed; return; }
        }
        if (ExternalMotion) return;
        if (!CanAct) { rb.linearVelocity = Vector2.zero; return; }

        float speed = moveSpeed * (focus != null && focus.IsFocusing ? focusSpeedMultiplier : 1f);
        rb.linearVelocity = input.Move * speed;
    }
}
