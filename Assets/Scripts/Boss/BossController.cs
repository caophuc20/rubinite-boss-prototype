using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum BossState { Intro, Idle, Telegraph, Execute, Recover, PhaseTransition, Dead }

[Serializable]
public class BossAttackSettings
{
    public float moveSpeed = 1.6f;
    public float idleTime = 1.2f;
    public float recoverTime = 1.1f;

    [Header("Charge dash")]
    public float chargeTelegraph = 0.8f;
    public float chargeSpeed = 18f;
    public float chargeLength = 10f;
    public float chargeWidth = 1.6f;

    [Header("Radial burst")]
    public float burstTelegraph = 0.7f;
    public int burstCount = 12;
    public int burstWaves = 1;
    public float burstWaveGap = 0.35f;
    public float burstSpeed = 6f;

    [Header("Ground slam")]
    public float slamTelegraph = 1.0f;
    public float slamRadius = 3.2f;

    public static BossAttackSettings Phase2()
    {
        return new BossAttackSettings
        {
            moveSpeed = 2.2f, idleTime = 0.6f, recoverTime = 0.6f,
            chargeTelegraph = 0.55f, chargeSpeed = 22f,
            burstCount = 16, burstWaves = 2,
            slamTelegraph = 0.7f, slamRadius = 3.8f,
        };
    }
}

/// <summary>Boss state machine with three telegraphed attacks, a phase-2 transition and a phase-2 combo.</summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BossController : MonoBehaviour
{
    public string DisplayName = "Carmine Warden";
    public BossAttackSettings phase1 = new BossAttackSettings();
    public BossAttackSettings phase2 = BossAttackSettings.Phase2();
    public float introTime = 1f;
    public float approachDistance = 4f;
    public float contactRadius = 1.2f;
    public float comboGap = 0.25f;

    [Header("References")]
    public Transform player;
    public BossHealth health;
    public BossWeakPoints weakPoints;
    public SpriteRenderer bodyRenderer;
    public Transform body;
    public Transform eye;
    public Animator animator;
    [Tooltip("Holds the hurtbox and weak points; its x scale mirrors them when the sprite flips.")]
    public Transform flipRoot;

    [Header("Animation")]
    public float chargeAnimSpeed = 2f;
    [Tooltip("Attack1 frame where the flame leaves the staff (projectiles spawn).")]
    public int burstReleaseFrame = 3;
    [Tooltip("Attack2 frame where the swing hits the ground (slam resolves).")]
    public int slamImpactFrame = 5;
    public float attackClipFps = 10f;
    public Color phase2Tint = new Color(1f, 0.72f, 0.78f, 1f);

    public BossState State { get; private set; } = BossState.Intro;

    static readonly int HIdle = Animator.StringToHash("Idle");
    static readonly int HRun = Animator.StringToHash("Run");
    static readonly int HJump = Animator.StringToHash("Jump");
    static readonly int HFall = Animator.StringToHash("Fall");
    static readonly int HAttack1 = Animator.StringToHash("Attack1");
    static readonly int HAttack2 = Animator.StringToHash("Attack2");
    static readonly int HTakeHit = Animator.StringToHash("TakeHit");
    static readonly int HDeath = Animator.StringToHash("Death");
    static readonly int FlashId = Shader.PropertyToID("_FlashAmount");

    enum Attack { Charge, Burst, Slam, Combo }

    BossAttackSettings S => health != null && health.IsPhase2 && phase2Applied ? phase2 : phase1;

    Rigidbody2D rb;
    Vector2 desiredVelocity;
    Vector2 facing = Vector2.down;
    bool pendingPhase2, phase2Applied, hitWall, charging;
    Vector2 chargeDir;
    float chargeSpeedNow;
    Color baseColor;
    float flashUntil;
    Coroutine brain;
    readonly List<Attack> history = new List<Attack>();
    ChargeThreat chargeThreat;
    Paralyzable paralysis;
    Func<bool> stunnedFn;
    float animSpeed = 1f;
    RigidbodyConstraints2D constraints0;
    Material flashMat;
    bool hasFlash;
    int currentAnim, oneShotFrame;
    bool oneShot, returnToIdle;

    class ChargeThreat : IThreat
    {
        public BossController boss;
        public bool Contains(Vector2 p)
        {
            if (boss.Stunned) return false; // a paralysed charge does not connect
            Vector2 to = p - boss.rb.position;
            float along = Vector2.Dot(to, boss.chargeDir);
            float perp = Mathf.Abs(boss.chargeDir.x * to.y - boss.chargeDir.y * to.x);
            return along >= -0.5f && along <= boss.contactRadius + 2f && perp <= boss.contactRadius + 0.3f;
        }
        public float TimeToHit => 0.1f; // inside the 2-unit look-ahead the dash connects almost immediately
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (health == null) health = GetComponent<BossHealth>();
        if (weakPoints == null) weakPoints = GetComponent<BossWeakPoints>();
        if (player == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }
        if (bodyRenderer != null)
        {
            if (animator == null) animator = bodyRenderer.GetComponent<Animator>();
            hasFlash = bodyRenderer.sharedMaterial != null && bodyRenderer.sharedMaterial.HasProperty(FlashId);
            if (hasFlash) flashMat = bodyRenderer.material; // one instance for the one boss
            baseColor = bodyRenderer.color;
        }
        chargeThreat = new ChargeThreat { boss = this };
        constraints0 = rb.constraints;
        stunnedFn = () => Stunned;
        paralysis = GetComponent<Paralyzable>();
        if (paralysis != null) paralysis.canParalyze = CanBeParalyzed;
    }

    void OnEnable()
    {
        if (health != null)
        {
            health.OnPhase2 += HandlePhase2;
            health.OnDied += HandleDied;
            health.OnDamaged += HandleDamaged;
        }
        if (paralysis != null) { paralysis.OnParalyzed += HandleParalyzed; paralysis.OnRecovered += HandleRecovered; }
    }

    void Start()
    {
        if (GameManager.Instance != null) GameManager.Instance.OnStateChanged += HandleGameState;
        brain = StartCoroutine(Brain());
    }

    void OnDisable()
    {
        if (health != null)
        {
            health.OnPhase2 -= HandlePhase2;
            health.OnDied -= HandleDied;
            health.OnDamaged -= HandleDamaged;
        }
        if (paralysis != null) { paralysis.OnParalyzed -= HandleParalyzed; paralysis.OnRecovered -= HandleRecovered; }
        if (GameManager.Instance != null) GameManager.Instance.OnStateChanged -= HandleGameState;
        StopCharge();
    }

    // ---------- electrified paralysis (Paralyzable, applied by the player's ultimate form) ----------

    /// <summary>Paralysed: the brain's timers, the charge, turning, attacks, telegraphs and the animator all hold.</summary>
    public bool Stunned => paralysis != null && paralysis.IsParalyzed;

    bool CanBeParalyzed() => State != BossState.PhaseTransition && State != BossState.Dead
        && (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing);

    void HandleParalyzed()
    {
        rb.linearVelocity = Vector2.zero;
        rb.constraints = RigidbodyConstraints2D.FreezeAll;
        if (animator != null) animator.speed = 0f;
    }

    void HandleRecovered()
    {
        rb.constraints = constraints0;
        if (animator != null) animator.speed = animSpeed;
    }

    // ---------- event handlers ----------

    void HandlePhase2() => pendingPhase2 = true;

    void HandleDamaged(float amount)
    {
        flashUntil = Time.time + (amount >= 5f ? 0.12f : 0.06f);
        // Big hits (weak-point shatter) flinch only outside attacks, so attack animations stay in sync with their hits.
        if (amount >= 5f && !Stunned && (State == BossState.Intro || State == BossState.Idle || State == BossState.Recover))
            PlayOnce(HTakeHit, true);
    }

    void HandleDied()
    {
        Halt();
        State = BossState.Dead;
        PlayOnce(HDeath, false); // non-looping clip: the Animator holds the last frame
        SetFlash(false);
        if (bodyRenderer != null) bodyRenderer.color = baseColor;
        StartCoroutine(DeathFade());
    }

    void HandleGameState(GameState s)
    {
        if (s == GameState.Lost) { Halt(); State = BossState.Idle; PlayLoop(HIdle); }
    }

    void Halt()
    {
        if (brain != null) StopCoroutine(brain);
        brain = null;
        StopCharge();
        if (paralysis != null) paralysis.Clear();
        desiredVelocity = Vector2.zero;
        rb.linearVelocity = Vector2.zero;
        AttackTelegraph.ClearAll();
        BossProjectile.ClearAll();
        if (weakPoints != null) weakPoints.HideAll();
        // An interrupted Slam hop or windup jitter would otherwise leave the body (and the held Death frame) offset.
        if (body != null) body.localPosition = Vector3.zero;
    }

    void StopCharge()
    {
        charging = false;
        ThreatRegistry.Unregister(chargeThreat);
    }

    // ---------- main loop ----------

    IEnumerator Brain()
    {
        State = BossState.Intro;
        PlayLoop(HIdle);
        yield return Wait(introTime);

        while (true)
        {
            if (pendingPhase2) yield return PhaseTransition();

            State = BossState.Idle;
            while (Frozen || Stunned) { HoldFrozen(); yield return null; }
            float t = 0f;
            while (t < S.idleTime && !pendingPhase2)
            {
                if (Frozen || Stunned) { HoldFrozen(); yield return null; continue; }
                Vector2 to = PlayerPos - rb.position;
                Face(to);
                desiredVelocity = to.magnitude > approachDistance ? to.normalized * S.moveSpeed : Vector2.zero;
                Locomotion(desiredVelocity.sqrMagnitude > 0.0001f);
                t += Time.deltaTime;
                yield return null;
            }
            desiredVelocity = Vector2.zero;
            if (pendingPhase2) continue;

            switch (ChooseAttack())
            {
                case Attack.Charge: yield return Charge(); break;
                case Attack.Burst: yield return Burst(); break;
                case Attack.Slam: yield return Slam(); break;
                case Attack.Combo:
                    yield return Charge();
                    yield return Wait(comboGap);
                    yield return Charge();
                    yield return Wait(comboGap);
                    yield return Slam();
                    break;
            }

            if (pendingPhase2) continue; // transition right after the current attack
            State = BossState.Recover;
            desiredVelocity = Vector2.zero;
            yield return Wait(S.recoverTime);
        }
    }

    Attack ChooseAttack()
    {
        var options = new List<(Attack a, float w)>
        {
            (Attack.Charge, 1f),
            (Attack.Burst, 1f),
            (Attack.Slam, Vector2.Distance(PlayerPos, rb.position) < S.slamRadius + 1f ? 2f : 0.6f),
        };
        if (phase2Applied) options.Add((Attack.Combo, 1.2f));

        // Never the same attack three times in a row.
        if (history.Count >= 2 && history[history.Count - 1] == history[history.Count - 2])
            options.RemoveAll(o => o.a == history[history.Count - 1]);

        float total = 0f;
        foreach (var o in options) total += o.w;
        float r = UnityEngine.Random.value * total;
        Attack pick = options[options.Count - 1].a;
        foreach (var o in options)
        {
            if (r < o.w) { pick = o.a; break; }
            r -= o.w;
        }
        history.Add(pick);
        if (history.Count > 4) history.RemoveAt(0);
        return pick;
    }

    // ---------- attacks ----------

    IEnumerator Charge()
    {
        var s = S;
        State = BossState.Telegraph;
        desiredVelocity = Vector2.zero;
        Vector2 dir = PlayerPos - rb.position;
        if (dir.sqrMagnitude < 0.01f) dir = facing;
        dir.Normalize();
        Face(dir);
        PlayOnce(HJump, false); // lean/wind-up pose, held for the rest of the telegraph

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        AttackTelegraph.SpawnBox(rb.position + dir * (s.chargeLength * 0.5f), new Vector2(s.chargeWidth, s.chargeLength),
            angle, s.chargeTelegraph, false).Paused = stunnedFn;
        yield return Windup(s.chargeTelegraph);

        State = BossState.Execute;
        PlayLoop(HRun, chargeAnimSpeed);
        chargeDir = dir;
        chargeSpeedNow = s.chargeSpeed;
        hitWall = false;
        charging = true;
        ThreatRegistry.Register(chargeThreat);
        Vector2 start = rb.position;
        float maxTime = s.chargeLength / s.chargeSpeed + 0.3f;
        float elapsed = 0f;
        while (Stunned || (charging && !hitWall && Vector2.Distance(start, rb.position) < s.chargeLength && elapsed < maxTime))
        {
            if (!Stunned) elapsed += Time.deltaTime; // paralysed: the dash halts (FixedUpdate) and resumes afterwards
            yield return null;
        }
        StopCharge();
        rb.linearVelocity = Vector2.zero;
        PlayOnce(HFall, true); // brake pose, then back to Idle
        if (hitWall && CameraShake.Instance != null) CameraShake.Instance.Shake(0.15f, 0.2f);
    }

    IEnumerator Burst()
    {
        var s = S;
        State = BossState.Telegraph;
        desiredVelocity = Vector2.zero;
        Vector2 aim = PlayerPos - rb.position;
        if (aim.sqrMagnitude < 0.01f) aim = facing;
        Face(aim);
        PlayLoop(HIdle);
        float baseAngle = Mathf.Atan2(aim.y, aim.x);
        AttackTelegraph.SpawnCircle(rb.position, 1.8f, s.burstTelegraph, true, false).Paused = stunnedFn;
        // Start Attack1 so its release frame lands when the projectiles spawn. Total telegraph time is unchanged.
        float lead = Mathf.Min(s.burstTelegraph, burstReleaseFrame / attackClipFps);
        yield return Windup(s.burstTelegraph - lead);
        PlayOnce(HAttack1, true);
        yield return Windup(lead);

        State = BossState.Execute;
        float step = Mathf.PI * 2f / s.burstCount;
        for (int w = 0; w < s.burstWaves; w++)
        {
            float offset = baseAngle + (w % 2 == 1 ? step * 0.5f : 0f);
            for (int i = 0; i < s.burstCount; i++)
            {
                float a = offset + i * step;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                BossProjectile.Spawn(rb.position + d * 1.2f, d, s.burstSpeed);
            }
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.1f, 0.12f);
            if (w < s.burstWaves - 1) yield return Wait(s.burstWaveGap);
        }
        yield return Wait(0.2f);
    }

    IEnumerator Slam()
    {
        var s = S;
        State = BossState.Telegraph;
        desiredVelocity = Vector2.zero;
        Face(PlayerPos - rb.position);
        Vector2 center = rb.position;
        float radius = s.slamRadius;
        var tele = AttackTelegraph.SpawnCircle(center, radius, s.slamTelegraph);
        tele.Paused = stunnedFn;
        tele.OnHit += () =>
        {
            if (player != null && Vector2.Distance(player.position, center) <= radius)
            {
                var ph = player.GetComponent<PlayerHealth>();
                if (ph != null) ph.TryDamage(1, groundOnly: true);
            }
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.3f, 0.3f);
            var lib = SpriteLibrary.Instance;
            ShapeFX.Spawn(lib.Ring, center, new Color(1f, 0.6f, 0.4f, 0.9f), 0.5f, radius * 2.2f, 0.35f, -45);
            ShapeFX.Spawn(lib.Circle, center, new Color(1f, 0.3f, 0.2f, 0.35f), radius * 2f, radius * 2.1f, 0.25f, -46);
        };

        // Hop up during the windup, then slam down at hit time.
        // Jump plays during the rise; Attack2 starts early enough that its impact frame lands when the telegraph resolves.
        float lead = Mathf.Min(s.slamTelegraph, slamImpactFrame / attackClipFps);
        bool swung = s.slamTelegraph - lead <= 0f;
        PlayOnce(swung ? HAttack2 : HJump, swung);
        float t = 0f;
        Vector3 bodyBase = body != null ? body.localPosition : Vector3.zero;
        while ((t < s.slamTelegraph || Stunned) && State != BossState.Dead)
        {
            if (Stunned) { yield return null; continue; } // the hop holds mid-air with the telegraph
            t += Time.deltaTime;
            if (!swung && t >= s.slamTelegraph - lead) { swung = true; PlayOnce(HAttack2, true); }
            float k = t / s.slamTelegraph;
            if (body != null) body.localPosition = bodyBase + Vector3.up * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.9f;
            yield return null;
        }
        if (body != null) body.localPosition = bodyBase;
        State = BossState.Execute;
        yield return Wait(0.15f);
    }

    IEnumerator Windup(float seconds)
    {
        float t = 0f;
        while (t < seconds || Stunned)
        {
            if (Stunned) { yield return null; continue; } // paralysed: no progress, no jitter
            t += Time.deltaTime;
            if (body != null)
            {
                float shake = 0.05f * Mathf.Sin(Time.time * 60f);
                body.localPosition = new Vector3(shake, body.localPosition.y, 0f);
            }
            yield return null;
        }
        if (body != null) body.localPosition = new Vector3(0f, body.localPosition.y, 0f);
    }

    IEnumerator PhaseTransition()
    {
        pendingPhase2 = false;
        State = BossState.PhaseTransition;
        if (paralysis != null) paralysis.End(); // ends like a natural recovery (EMP fade-out, immunity); refused until the transition is over
        desiredVelocity = Vector2.zero;
        if (health != null) health.Invulnerable = true;
        if (weakPoints != null) weakPoints.HideAll();
        AttackTelegraph.ClearAll();
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.4f, 0.5f);
        ShapeFX.Spawn(SpriteLibrary.Instance.Ring, rb.position + Vector2.up * 0.9f, new Color(1f, 0.2f, 0.2f, 1f), 1f, 8f, 0.8f);

        // A multiply tint of (1, 0.15, 0.2) would blacken the purple art, so the sprite gets a light rose tint instead.
        baseColor = hasFlash ? phase2Tint : new Color(1f, 0.15f, 0.2f, 1f);
        if (bodyRenderer != null) bodyRenderer.color = baseColor;
        float t = 0f;
        int flinches = 0;
        while (t < 1.2f)
        {
            if (t >= flinches * 0.4f) { flinches++; PlayOnce(HTakeHit, false); }
            t += Time.deltaTime;
            SetFlash(Mathf.Repeat(t * 8f, 1f) > 0.5f);
            yield return null;
        }
        SetFlash(false);
        PlayLoop(HIdle);
        phase2Applied = true;
        if (health != null) health.Invulnerable = false;
    }

    IEnumerator DeathFade()
    {
        // The animated sprite stays visible on its last Death frame; only the other renderers (shadow, marks) fade.
        var renderers = new List<SpriteRenderer>(GetComponentsInChildren<SpriteRenderer>());
        if (animator != null) renderers.Remove(bodyRenderer);
        var cols = new Color[renderers.Count];
        for (int i = 0; i < renderers.Count; i++) cols[i] = renderers[i].color;
        for (int k = 0; k < 6; k++)
            ShapeFX.Spawn(SpriteLibrary.Instance.Ring, rb.position + Vector2.up * 0.9f, new Color(1f, 0.8f, 0.6f, 1f), 0.5f, 4f + k, 0.6f + k * 0.1f);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.5f, 0.6f);
        float t = 0f;
        while (t < 1.5f)
        {
            t += Time.deltaTime;
            float a = 1f - t / 1.5f;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null) continue;
                var c = cols[i]; c.a *= a;
                renderers[i].color = c;
            }
            yield return null;
        }
        foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
    }

    // ---------- helpers ----------

    /// <summary>Admin panel freeze: the brain holds in Idle (no moving, no new attacks) once the current attack is over.</summary>
    public bool Frozen => AdminCheats.FreezeBoss;

    void HoldFrozen()
    {
        desiredVelocity = Vector2.zero;
        if (!Stunned) Locomotion(false); // paralysed: the animator holds its frame
    }

    /// <summary>WaitForSeconds that does not count paralysed frames, and never returns while paralysed.</summary>
    IEnumerator Wait(float seconds)
    {
        float t = 0f;
        while (true)
        {
            if (Stunned) { yield return null; continue; }
            if (t >= seconds) yield break;
            t += Time.deltaTime;
            yield return null;
        }
    }

    Vector2 PlayerPos => player != null ? (Vector2)player.position : rb.position + Vector2.down;

    void Face(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        facing = dir.normalized;
        // Eye is a child of the body (body centre is ~1.3 above the feet).
        if (eye != null) eye.localPosition = new Vector3(facing.x * 0.6f, 0.15f + facing.y * 0.45f, 0f);
        // Art faces right. Dead zone so a player straight above/below doesn't flip every frame.
        if (Mathf.Abs(facing.x) > 0.1f) ApplyFacing(facing.x < 0f ? -1 : 1);
    }

    void ApplyFacing(int sign)
    {
        if (bodyRenderer != null) bodyRenderer.flipX = sign < 0;
        if (flipRoot != null) flipRoot.localScale = new Vector3(sign, 1f, 1f);
    }

    // ---------- animation ----------

    void PlayLoop(int hash, float speed = 1f)
    {
        if (animator == null) return;
        SetAnimSpeed(speed);
        if (!oneShot && currentAnim == hash) return;
        animator.Play(hash, 0, 0f);
        currentAnim = hash;
        oneShot = false;
        returnToIdle = false;
    }

    void PlayOnce(int hash, bool backToIdle)
    {
        if (animator == null) return;
        SetAnimSpeed(1f);
        animator.Play(hash, 0, 0f);
        currentAnim = hash;
        oneShot = true;
        returnToIdle = backToIdle;
        oneShotFrame = Time.frameCount;
    }

    // The speed the animator returns to after a paralysis (held at 0 meanwhile).
    void SetAnimSpeed(float speed)
    {
        animSpeed = speed;
        animator.speed = Stunned ? 0f : speed;
    }

    bool OneShotFinished()
    {
        if (animator == null || !oneShot || Time.frameCount <= oneShotFrame) return false;
        var info = animator.GetCurrentAnimatorStateInfo(0);
        return info.shortNameHash == currentAnim && info.normalizedTime >= 1f;
    }

    void Locomotion(bool moving)
    {
        if (animator == null || (oneShot && !OneShotFinished())) return;
        PlayLoop(moving ? HRun : HIdle);
    }

    void SetFlash(bool on)
    {
        if (hasFlash) flashMat.SetFloat(FlashId, on ? 1f : 0f);
        else if (bodyRenderer != null) bodyRenderer.color = on ? Color.white : baseColor;
    }

    void Update()
    {
        if (bodyRenderer != null && State != BossState.PhaseTransition && State != BossState.Dead)
        {
            SetFlash(Time.time < flashUntil);
            if (hasFlash) bodyRenderer.color = baseColor;
        }
        if (returnToIdle && !Stunned && State != BossState.Dead && State != BossState.Telegraph && OneShotFinished())
            PlayLoop(HIdle);
    }

    void FixedUpdate()
    {
        if (State == BossState.Dead || Stunned) { rb.linearVelocity = Vector2.zero; return; } // paralysed: no move, no contact hit
        if (charging)
        {
            rb.linearVelocity = chargeDir * chargeSpeedNow;
            if (player != null)
            {
                var hits = Physics2D.OverlapCircleAll(rb.position + Vector2.up * 0.3f, contactRadius);
                foreach (var h in hits)
                {
                    var ph = h.GetComponentInParent<PlayerHealth>();
                    if (ph != null) { ph.TryDamage(1); break; }
                }
            }
            return;
        }
        rb.linearVelocity = Frozen ? Vector2.zero : desiredVelocity;
    }

    void OnCollisionEnter2D(Collision2D c)
    {
        if (charging && !Stunned && c.rigidbody == null) hitWall = true; // static wall
    }

    void OnCollisionStay2D(Collision2D c)
    {
        if (charging && !Stunned && c.rigidbody == null) hitWall = true;
    }
}
