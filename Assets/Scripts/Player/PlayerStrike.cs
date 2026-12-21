using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// J = lunging thrust toward the aim direction. Shatters an exposed weak point for heavy damage;
/// otherwise deals token damage (if it touches an IStrikeTarget) and leaves a long recovery.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerStrike : MonoBehaviour
{
    public float lungeDuration = 0.14f;
    public float lungeSpeed = 22f;
    public float tipDistance = 0.6f;
    public float tipRadius = 0.45f;
    public float centerHeight = 0.6f; // root is at the feet; strike from the body center
    public float recoveryOnHit = 0.15f;
    public float recoveryOnMiss = 0.45f;
    public float cooldown = 0.2f;
    public float tokenDamage = 0.25f;

    [Header("References")]
    public PlayerInputHandler input;
    public PlayerController controller;
    public Collider2D bodyCollider;

    public bool IsStriking { get; private set; }
    public event Action<bool> OnStrikeResolved;

    Rigidbody2D rb;
    Vector2 dir;
    float lungeEndsAt, nextStrikeAt;
    IStrikeTarget touchedTarget;
    SpriteRenderer spear;
    readonly List<Collider2D> ignored = new List<Collider2D>();

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (input == null) input = GetComponent<PlayerInputHandler>();
        if (controller == null) controller = GetComponent<PlayerController>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
        spear = SpriteLibrary.CreateShape("Spear", transform, SpriteLibrary.Instance.Square,
            new Color(1f, 1f, 0.85f, 0.95f), new Vector2(0.12f, 1.1f), 5, unlit: true);
        spear.enabled = false;
    }

    void OnEnable() { if (input != null) input.OnStrike += TryStrike; }
    void OnDisable()
    {
        if (input != null) input.OnStrike -= TryStrike;
        RestoreCollisions();
    }

    void TryStrike()
    {
        if (IsStriking || controller == null || !controller.CanAct || Time.time < nextStrikeAt) return;
        dir = input.Move.sqrMagnitude > 0.01f ? input.Move.normalized : controller.Facing;
        controller.SetFacing(dir);
        IsStriking = true;
        touchedTarget = null;
        lungeEndsAt = Time.time + lungeDuration;
        controller.ExternalMotion = true;
        spear.enabled = true;
        UpdateSpear();
    }

    Vector2 Tip => rb.position + Vector2.up * centerHeight + dir * tipDistance;

    void UpdateSpear()
    {
        spear.transform.localPosition = (Vector3)(Vector2.up * centerHeight + dir * (tipDistance + 0.1f));
        spear.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
    }

    void FixedUpdate()
    {
        if (!IsStriking) return;
        rb.linearVelocity = dir * lungeSpeed;
        UpdateSpear();

        var hits = Physics2D.OverlapCircleAll(Tip, tipRadius);
        WeakPoint best = null;
        float bestDist = float.MaxValue;
        foreach (var h in hits)
        {
            var wp = h.GetComponent<WeakPoint>();
            if (wp != null)
            {
                if (!wp.IsExposed) continue;
                float d = Vector2.Distance(Tip, wp.transform.position);
                if (d < bestDist) { bestDist = d; best = wp; }
                continue;
            }
            var target = h.GetComponentInParent<IStrikeTarget>();
            if (target != null && target.CanBeStruck)
            {
                touchedTarget = target;
                // Let the thrust pierce into the target so weak points on the body are reachable.
                if (bodyCollider != null && !h.isTrigger && !ignored.Contains(h))
                {
                    Physics2D.IgnoreCollision(bodyCollider, h, true);
                    ignored.Add(h);
                }
            }
        }

        if (best != null)
        {
            best.Shatter();
            if (TimeController.Instance != null) TimeController.Instance.HitStop(0.08f);
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.35f, 0.25f);
            EndLunge(true);
            return;
        }

        if (Time.time >= lungeEndsAt) EndLunge(false);
    }

    void EndLunge(bool shattered)
    {
        IsStriking = false;
        spear.enabled = false;
        controller.ExternalMotion = false;
        rb.linearVelocity = Vector2.zero;
        RestoreCollisions();

        if (!shattered)
        {
            if (touchedTarget != null && !(touchedTarget is UnityEngine.Object o && o == null)) touchedTarget.ReceiveStrike(tokenDamage, false, Tip);
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.08f, 0.1f);
            ShapeFX.Spawn(SpriteLibrary.Instance.Circle, Tip, new Color(1f, 1f, 1f, 0.5f), 0.3f, 0.6f, 0.15f);
        }

        float recovery = shattered ? recoveryOnHit : recoveryOnMiss;
        controller.LockMovement(recovery);
        nextStrikeAt = Time.time + recovery + cooldown;
        OnStrikeResolved?.Invoke(shattered);
    }

    void RestoreCollisions()
    {
        foreach (var c in ignored)
            if (c != null && bodyCollider != null) Physics2D.IgnoreCollision(bodyCollider, c, false);
        ignored.Clear();
    }
}
