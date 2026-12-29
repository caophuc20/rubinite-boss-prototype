using System;
using UnityEngine;

public enum UltimateState { Idle, Casting, Active, Dissipating }
public enum UltimateRefusal { NotReady, NotEnoughMana }

/// <summary>
/// Lightning ultimate form on R. Costs a full mana bar (refused with OnRefused(NotEnoughMana) otherwise, mana unchanged).
/// Idle -> Casting (rooted, i-frames) -> Active (buffs: move speed, strike damage, cheaper dash) -> Dissipating (buffs
/// still on) -> Idle. Mana does not regenerate from the cast until the form ends. Cancelled cleanly on death, end of the
/// fight, restart, scene travel and disable. Visuals live in UltimateFx, the HUD bar in GameHUD; both listen to the events.
/// Uses scaled time (pause and hit-stop freeze the form).
/// </summary>
public class PlayerUltimate : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("Transform: VFX3 strike, then the VFX6 burst and the VFX4 ring (UltimateFx).")]
    public float castDuration = 0.75f;
    public float formDuration = 10f;
    [Tooltip("De-transform: reversed VFX6, then reversed VFX3, with the VFX4 ring (UltimateFx).")]
    public float dissipateDuration = 0.75f;
    [Header("Buffs")]
    public float speedMultiplier = 1.25f;
    public float damageMultiplier = 1.5f;
    public float dashCostMultiplier = 0.5f;
    [Header("Cast feedback")]
    public float castShake = 0.3f;
    public float castShakeTime = 0.3f;

    [Header("References")]
    public PlayerInputHandler input;
    public PlayerController controller;
    public PlayerStrike strike;
    public PlayerStamina stamina;
    public PlayerMana mana;
    public PlayerHealth health;
    public FocusSystem focus;

    public UltimateState State { get; private set; } = UltimateState.Idle;
    public bool IsInForm => State != UltimateState.Idle;
    /// <summary>HUD bar: 1 while casting, the remaining form time 0..1 while active, 0 otherwise.</summary>
    public float FormRemaining01 => State == UltimateState.Casting ? 1f
        : State == UltimateState.Active && FormDuration > 0f ? Mathf.Clamp01((phaseEndsAt - Time.time) / FormDuration) : 0f;
    /// <summary>formDuration, or the admin panel's duration override when one is set (the serialized value is never written).</summary>
    public float FormDuration => AdminCheats.UltimateDurationOverride > 0f ? AdminCheats.UltimateDurationOverride : formDuration;
    /// <summary>Frame of the last successful activation (tests).</summary>
    public static int LastActivationFrame { get; private set; } = -1;

    public event Action OnCastStarted, OnFormStarted, OnDissipateStarted;
    /// <summary>Fired when the form is over; true when it was cancelled.</summary>
    public event Action<bool> OnEnded;
    public event Action<UltimateRefusal> OnRefused;

    Rigidbody2D rb;
    float phaseEndsAt;
    GameManager subscribedGm;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (input == null) input = GetComponent<PlayerInputHandler>();
        if (controller == null) controller = GetComponent<PlayerController>();
        if (strike == null) strike = GetComponent<PlayerStrike>();
        if (stamina == null) stamina = GetComponent<PlayerStamina>();
        if (mana == null) mana = GetComponent<PlayerMana>();
        if (health == null) health = GetComponent<PlayerHealth>();
        if (focus == null) focus = GetComponent<FocusSystem>();
    }

    void OnEnable()
    {
        if (input != null) input.OnUltimate += HandleUltimatePressed;
        if (health != null) health.OnDied += Cancel;
        if (strike != null) strike.OnTargetHit += HandleTargetHit;
    }

    void OnDisable()
    {
        if (input != null) input.OnUltimate -= HandleUltimatePressed;
        if (health != null) health.OnDied -= Cancel;
        if (strike != null) strike.OnTargetHit -= HandleTargetHit;
        Cancel();
    }

    void Start()
    {
        // GameManager.Awake may run after this Awake/OnEnable, so subscribe here.
        subscribedGm = GameManager.Instance;
        if (subscribedGm != null) subscribedGm.OnStateChanged += HandleGameState;
    }

    void OnDestroy()
    {
        if (subscribedGm != null) subscribedGm.OnStateChanged -= HandleGameState;
    }

    void HandleUltimatePressed() => TryActivate();
    void HandleGameState(GameState s) { if (s != GameState.Playing) Cancel(); }

    // Electrified paralysis: a strike landing in the form (Active or Dissipating, like the hit bolt) paralyses the enemy.
    void HandleTargetHit(Component target, Vector2 point, bool weakPoint)
    {
        if ((State != UltimateState.Active && State != UltimateState.Dissipating) || target == null) return;
        var p = target.GetComponentInParent<IParalyzable>();
        if (p != null) p.TryParalyze();
    }

    /// <summary>Starts the cast. Refused (silently, NotReady) while already in the form, while the player cannot act
    /// (not playing / end screen, dashing, striking, landing lag, dead, a panel open), mid-air, focusing, in the frame a
    /// panel opened or closed, and during scene travel. Refused with NotEnoughMana when the mana bar is not full.</summary>
    public bool TryActivate()
    {
        if (State != UltimateState.Idle || controller == null || mana == null || !controller.CanAct || controller.IsJumping
            || (focus != null && focus.IsFocusing) || InputGate.LastChangeFrame == Time.frameCount || TravelService.IsTraveling)
        {
            OnRefused?.Invoke(UltimateRefusal.NotReady);
            return false;
        }
        if (!mana.IsFull || !mana.TrySpend(mana.Max))
        {
            OnRefused?.Invoke(UltimateRefusal.NotEnoughMana);
            return false;
        }
        mana.RegenPaused = true;
        controller.LockMovement(castDuration);
        controller.GrantIFrames(castDuration);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        State = UltimateState.Casting;
        phaseEndsAt = Time.time + castDuration;
        LastActivationFrame = Time.frameCount;
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(castShake, castShakeTime);
        OnCastStarted?.Invoke();
        return true;
    }

    /// <summary>Ends the form at once (buffs off, regen back, visuals cleared by listeners). No-op when idle.</summary>
    public void Cancel()
    {
        if (State == UltimateState.Idle) return;
        RemoveBuffs();
        State = UltimateState.Idle;
        OnEnded?.Invoke(true);
    }

    void Update()
    {
        if (State == UltimateState.Idle) return;
        if (TravelService.IsTraveling) { Cancel(); return; }
        if (Time.time < phaseEndsAt) return;
        switch (State)
        {
            case UltimateState.Casting:
                ApplyBuffs();
                State = UltimateState.Active;
                phaseEndsAt = Time.time + FormDuration;
                OnFormStarted?.Invoke();
                break;
            case UltimateState.Active:
                State = UltimateState.Dissipating;
                phaseEndsAt = Time.time + dissipateDuration;
                OnDissipateStarted?.Invoke();
                break;
            case UltimateState.Dissipating:
                RemoveBuffs();
                State = UltimateState.Idle;
                OnEnded?.Invoke(false);
                break;
        }
    }

    void ApplyBuffs()
    {
        if (controller != null) controller.buffSpeedMultiplier = speedMultiplier;
        if (strike != null) strike.damageMultiplier = damageMultiplier;
        if (stamina != null) stamina.CostMultiplier = dashCostMultiplier;
    }

    void RemoveBuffs()
    {
        if (controller != null) controller.buffSpeedMultiplier = 1f;
        if (strike != null) strike.damageMultiplier = 1f;
        if (stamina != null) stamina.CostMultiplier = 1f;
        if (mana != null) mana.RegenPaused = false;
    }
}
