using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Every visual of the lightning ultimate form (PlayerUltimate). Under the player's "UltimateFX" child (inside the player
/// SortingGroup, raised with the jump): the transform sequence (a VFX3 bolt strikes the player, then a VFX6 burst calls out
/// and the ring fades in), one spinning VFX5 ring behind the back and head for the whole form, the VFX2 slash that replaces
/// the thrust streak, the de-transform (the same sequence reversed: VFX6 backwards while the ring fades out, then VFX3
/// backwards) and a flickering cyan Light2D. In the world (pooled under a scene-root "UltimateFxPool"): a ring of VFX4 bolts
/// striking around the player at the transform and the de-transform (Y-sorted against the player by their ground tip),
/// small VFX2 sparks on the ground under the feet every trailSpacing units moved, and VFX3 bolts on the point a strike
/// lands. The ring has an additive glow copy over it (vfx.additiveMaterial). pvfx sheets (Assets/Art/lightning): when the
/// VFX3 impact lands on the feet a thunderclap plays on the player and an EMP shock ring expands on the ground (the EMP
/// ring also opens the de-transform); while Active a looping storm field (ground ring, under the player) and overcharge
/// aura (around the body) fade in, and fade out with the de-transform; every dash in the form leaves volt steps along
/// its path (world pool). Everything is created in Awake and hidden whenever the form ends.
/// </summary>
public class UltimateFx : MonoBehaviour
{
    public LightningVfxSet vfx;
    public PlayerUltimate ultimate;
    public PlayerController controller;
    public PlayerStrike strike;
    [Tooltip("The 'UltimateFX' child of the player (created if missing).")]
    public Transform fxRoot;

    [Header("Aura (VFX5): one ring behind the back and head")]
    [Tooltip("Body centre (light, slash).")]
    public float bodyCenterY = 0.7f;
    [Tooltip("Ring centre above the feet (upper body, between the chest and the top of the head).")]
    public float ringCenterY = 1.1f;
    public float auraFps = 10f;
    public float ringScale = 0.65f;
    public float ringAlpha = 1f;
    public int ringOrder = -2;
    [Tooltip("Additive copy of the ring frame drawn over it (vfx.additiveMaterial): brightens the ring toward white.")]
    public float ringGlowAlpha = 0.45f;
    [Tooltip("Glow size relative to the ring (slightly larger = a soft halo around the bolts).")]
    public float ringGlowScale = 1.06f;
    [Tooltip("Between the ring and the body (0).")]
    public int ringGlowOrder = -1;
    public float ringSpin = 200f;
    [Tooltip("y / x scale of the ring (1 = round).")]
    public float ringSquash = 1f;
    [Tooltip("Fade-in from the moment the VFX6 burst calls out.")]
    public float auraFadeIn = 0.35f;
    public float auraEndScale = 0.8f;

    [Header("Transform / de-transform: VFX3 strike on the player, VFX6 burst")]
    public float castStrikeFps = 16f;
    public Vector2 castStrikeOffset = new Vector2(0f, 0.05f);
    public int castStrikeOrder = 7;
    [Tooltip("Cast time at which the VFX6 burst calls out (VFX3 impact frame has landed).")]
    public float burstAt = 0.25f;
    public float burstFps = 16f;
    public float burstScale = 1.8f;
    [Tooltip("One VFX6 copy per angle, centred on the body: the sparks fill the whole burst.")]
    public float[] burstAngles = { 0f, 120f, 240f };
    public int burstOrder = 6;
    [Tooltip("Dissipate time at which the reversed VFX3 starts (after the reversed VFX6).")]
    public float dissipateStrikeAt = 0.42f;

    [Header("VFX4 ring of bolts around the player (transform and de-transform)")]
    public int ringBoltCount = 5;
    public float ringBoltRadius = 1.6f;
    [Tooltip("y / x of the bolt ring (3/4 view ellipse).")]
    public float ringBoltSquash = 0.5f;
    public float ringBoltScale = 0.7f;
    public float ringBoltFps = 14f;
    public float ringBoltStagger = 0.05f;
    public float ringBoltJitterDeg = 15f;
    public float ringBoltTiltDeg = 8f;
    [Tooltip("Same order as the player SortingGroup; sorted by the bolt tip (pivot) Y.")]
    public int ringBoltOrder = 0;
    [Tooltip("The de-transform ring plays VFX4 backwards: the bolts pull back up into the sky.")]
    public bool dissipateRingReverse = true;

    [Header("Transform impact (pvfx): thunderclap on the feet + EMP shock ring on the ground")]
    [Tooltip("VFX3 frame on which the impact starburst lands on the feet; the clap and the EMP ring start then (castImpactFrame / castStrikeFps).")]
    public int castImpactFrame = 2;
    [Tooltip("Thunderclap pivot (64,72) = the ground flash, put on the feet.")]
    public Vector2 clapOffset = Vector2.zero;
    public float clapScale = 1f;
    [Tooltip("In front of the body (0), the VFX6 burst (6) and the VFX3 strike (7).")]
    public int clapOrder = 8;
    public float clapShake = 0.18f, clapShakeTime = 0.15f;
    public float empScale = 1f;
    public float empAlpha = 1f;
    [Tooltip("World order on the Default layer: on the ground, under the player SortingGroup (0), above the spark trail (-30).")]
    public int empOrder = -28;
    public int empPool = 2;
    [Tooltip("Also play the EMP ring at the start of the de-transform (forward: the form breaking).")]
    public bool empOnDissipate = true;

    [Header("Storm field + overcharge aura (pvfx loops while the form is Active)")]
    [Tooltip("Storm field pivot (62,95) = the ground ring centre, on the feet; it stays on the ground during a jump.")]
    public Vector2 stormOffset = Vector2.zero;
    public float stormScale = 1f;
    public float stormAlpha = 0.85f;
    [Tooltip("Inside the player SortingGroup, behind the VFX5 ring (-2), its glow (-1) and the body (0).")]
    public int stormOrder = -3;
    [Tooltip("Overcharge pivot (32,34) = the circle centre, on the body centre; rises with the jump.")]
    public Vector2 overchargeOffset = new Vector2(0f, 0.7f);
    public float overchargeScale = 1f;
    public float overchargeAlpha = 0.9f;
    [Tooltip("In front of the body (0), below the slash (5).")]
    public int overchargeOrder = 4;
    [Tooltip("Fade-in once the form is Active; the fade-out follows the reversed VFX6 like the ring.")]
    public float loopFadeIn = 0.35f;

    [Header("Volt step trail on every dash in the form (pvfx)")]
    [Tooltip("Distance along the dash between two volt steps (the first one at the dash start).")]
    public float voltSpacing = 0.6f;
    public float voltScale = 1f;
    public float voltAlpha = 1f;
    public float voltYOffset = 0.15f;
    [Tooltip("World order on the Default layer: on the ground, under the player SortingGroup (0).")]
    public int voltOrder = -29;
    public int voltPool = 10;

    [Header("Slash (VFX2) / hit bolt (VFX3)")]
    public float slashFps = 28f;
    public int slashOrder = 5;
    public float strikeBoltFps = 18f;
    public int strikeBoltOrder = 25;
    public int strikeBoltPool = 3;

    [Header("Trail (VFX2): small sparks crackling on the ground under the feet while moving")]
    [Tooltip("Distance travelled between two sparks.")]
    public float trailSpacing = 0.5f;
    public float trailFps = 14f;
    public float trailFadeTail = 0.5f;
    [Tooltip("Height of the spark centre above the feet.")]
    public float trailYOffset = 0f;
    [Tooltip("Length scale (VFX2 is 4 u wide at 1).")]
    public float trailScale = 0.19f;
    [Tooltip("Thickness / length of the spark (flatter than the slash).")]
    public float trailThickness = 0.6f;
    [Tooltip("y / x of the ground in the 3/4 view: a spark along an up/down move is foreshortened by this much.")]
    public float trailGroundSquash = 0.5f;
    public float trailAlpha = 0.85f;
    [Tooltip("Random offset of each spark around the feet (x, y); the sparks follow the feet for their short life.")]
    public Vector2 trailJitter = new Vector2(0.1f, 0.04f);
    [Tooltip("World order on the Default layer: below the player SortingGroup (0), above the ground layers.")]
    public int trailOrder = -30;
    public int trailPool = 8;
    [Tooltip("A step longer than this is a teleport and does not leave a trail.")]
    public float teleportDistance = 2f;

    [Header("Light")]
    public Color lightColor = new Color(0.45f, 0.8f, 1f, 1f);
    public float lightIntensity = 1.2f;
    public float lightPulseIntensity = 3f;
    public float lightPulseRise = 0.08f;
    public float lightOuter = 3.2f, lightInner = 0.4f;
    public float lightFlicker = 0.25f, lightFlickerSpeed = 14f;

    SpriteFramePlayer ring, slash, castStrike, clap, storm, overcharge;
    SpriteFramePlayer[] burst, trail, bolts, ringBolts, emps, volts;
    SpriteRenderer ringGlow;
    Vector2[] trailShift;
    Light2D light2D;
    Transform poolRoot;
    int nextTrail, nextBolt, ringBoltNext, nextEmp, nextVolt;
    float phaseStart, trailAcc, ringStartAt, ringBoltT0, ringBoltAngle0, loopStartAt = -1f, voltTravel, voltNextAt;
    bool burstDone, dissStrikeDone, ringBoltReverse, clapDone, voltDashing;
    Vector2 lastPos, trailDir = Vector2.right, voltLastPos, voltLastSpawn, voltDir = Vector2.right;
    bool subscribed;

    public int TrailSpawned { get; private set; }
    public int EmpSpawned { get; private set; }
    public int VoltSpawned { get; private set; }
    /// <summary>Every object the world pool holds (fixed after Awake).</summary>
    public int PoolSize => trailPool + strikeBoltPool + ringBoltCount + empPool + voltPool;
    public SpriteFramePlayer Thunderclap => clap;
    public SpriteFramePlayer StormField => storm;
    public SpriteFramePlayer Overcharge => overcharge;
    public int ActiveTrailCount { get { int n = 0; if (trail != null) foreach (var t in trail) if (t.gameObject.activeSelf) n++; return n; } }
    public Transform PoolRoot => poolRoot;
    public Light2D FormLight => light2D;
    public SpriteRenderer RingGlow => ringGlow;

    void Awake()
    {
        if (ultimate == null) ultimate = GetComponent<PlayerUltimate>();
        if (controller == null) controller = GetComponent<PlayerController>();
        if (strike == null) strike = GetComponent<PlayerStrike>();
        if (fxRoot == null) fxRoot = transform.Find("UltimateFX");
        if (fxRoot == null) { fxRoot = new GameObject("UltimateFX").transform; fxRoot.SetParent(transform, false); }
        if (vfx == null) return;

        var center = new Vector2(0f, bodyCenterY);
        ring = Make("AuraRing", fxRoot, new Vector2(0f, ringCenterY), ringOrder, ringAlpha);
        if (vfx.additiveMaterial != null)
        {
            // Child of the ring: follows its spin, scale and visibility; the frame and alpha are copied in LateUpdate.
            var ggo = new GameObject("AuraRingGlow");
            ggo.transform.SetParent(ring.transform, false);
            ggo.transform.localScale = new Vector3(ringGlowScale, ringGlowScale, 1f);
            ringGlow = ggo.AddComponent<SpriteRenderer>();
            ringGlow.sharedMaterial = vfx.additiveMaterial;
            ringGlow.sortingOrder = ringGlowOrder;
            ringGlow.enabled = false;
        }
        castStrike = Make("SummonStrike", fxRoot, castStrikeOffset, castStrikeOrder, 1f);
        burst = new SpriteFramePlayer[Mathf.Max(1, burstAngles.Length)];
        for (int i = 0; i < burst.Length; i++)
        {
            burst[i] = Make("Burst_" + i, fxRoot, center, burstOrder, 1f);
            burst[i].transform.localRotation = Quaternion.Euler(0f, 0f, i < burstAngles.Length ? burstAngles[i] : 0f);
            burst[i].transform.localScale = new Vector3(burstScale, burstScale, 1f);
        }
        slash = Make("Slash", fxRoot, center, slashOrder, 1f);
        clap = Make("Thunderclap", fxRoot, clapOffset, clapOrder, 1f);
        clap.transform.localScale = new Vector3(clapScale, clapScale, 1f);
        storm = Make("StormField", fxRoot, stormOffset, stormOrder, stormAlpha);
        storm.transform.localScale = new Vector3(stormScale, stormScale, 1f);
        overcharge = Make("OverchargeAura", fxRoot, overchargeOffset, overchargeOrder, overchargeAlpha);
        overcharge.transform.localScale = new Vector3(overchargeScale, overchargeScale, 1f);

        var lgo = new GameObject("UltimateLight");
        lgo.transform.SetParent(fxRoot, false);
        lgo.transform.localPosition = center;
        light2D = lgo.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Point;
        light2D.blendStyleIndex = 0;
        light2D.color = lightColor;
        light2D.intensity = 0f;
        light2D.pointLightOuterRadius = lightOuter;
        light2D.pointLightInnerRadius = lightInner;
        light2D.falloffIntensity = 0.6f;
        light2D.shadowsEnabled = false;
        var layers = SortingLayer.layers;
        var ids = new int[layers.Length];
        for (int i = 0; i < layers.Length; i++) ids[i] = layers[i].id;
        light2D.targetSortingLayers = ids;
        lgo.SetActive(false);

        // World pool at the scene root: the sparks and bolts stay where they were left and die with the scene.
        poolRoot = new GameObject("UltimateFxPool").transform;
        trail = new SpriteFramePlayer[Mathf.Max(1, trailPool)];
        for (int i = 0; i < trail.Length; i++) trail[i] = Make("Trail_" + i, poolRoot, Vector2.zero, trailOrder, trailAlpha);
        trailShift = new Vector2[trail.Length];
        bolts = new SpriteFramePlayer[Mathf.Max(1, strikeBoltPool)];
        for (int i = 0; i < bolts.Length; i++) bolts[i] = Make("HitBolt_" + i, poolRoot, Vector2.zero, strikeBoltOrder, 1f);
        ringBolts = new SpriteFramePlayer[Mathf.Max(0, ringBoltCount)];
        for (int i = 0; i < ringBolts.Length; i++)
        {
            ringBolts[i] = Make("RingBolt_" + i, poolRoot, Vector2.zero, ringBoltOrder, 1f);
            ringBolts[i].Renderer.spriteSortPoint = SpriteSortPoint.Pivot; // Y-sort by the ground tip
            ringBolts[i].transform.localScale = new Vector3(ringBoltScale, ringBoltScale, 1f);
        }
        emps = new SpriteFramePlayer[Mathf.Max(1, empPool)];
        for (int i = 0; i < emps.Length; i++)
        {
            emps[i] = Make("EmpRing_" + i, poolRoot, Vector2.zero, empOrder, empAlpha);
            emps[i].transform.localScale = new Vector3(empScale, empScale, 1f);
        }
        volts = new SpriteFramePlayer[Mathf.Max(1, voltPool)];
        for (int i = 0; i < volts.Length; i++)
        {
            volts[i] = Make("VoltStep_" + i, poolRoot, Vector2.zero, voltOrder, voltAlpha);
            volts[i].transform.localScale = new Vector3(voltScale, voltScale, 1f);
        }
    }

    SpriteFramePlayer Make(string name, Transform parent, Vector2 localPos, int order, float alpha)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var sr = go.AddComponent<SpriteRenderer>();
        if (vfx.material != null) sr.sharedMaterial = vfx.material;
        sr.sortingOrder = order;
        sr.enabled = false;
        var fp = go.AddComponent<SpriteFramePlayer>();
        fp.baseAlpha = alpha;
        go.SetActive(false);
        return fp;
    }

    void OnEnable()
    {
        if (subscribed || ultimate == null || vfx == null) return;
        subscribed = true;
        ultimate.OnCastStarted += HandleCast;
        ultimate.OnFormStarted += HandleForm;
        ultimate.OnDissipateStarted += HandleDissipate;
        ultimate.OnEnded += HandleEnded;
        if (strike != null) { strike.OnStrikeStarted += HandleStrikeStarted; strike.OnStrikeLanded += HandleStrikeLanded; }
        if (controller != null) { controller.OnDodgeStarted += HandleDodgeStarted; controller.OnDodgeEnded += HandleDodgeEnded; }
    }

    void OnDisable()
    {
        if (subscribed)
        {
            subscribed = false;
            ultimate.OnCastStarted -= HandleCast;
            ultimate.OnFormStarted -= HandleForm;
            ultimate.OnDissipateStarted -= HandleDissipate;
            ultimate.OnEnded -= HandleEnded;
            if (strike != null) { strike.OnStrikeStarted -= HandleStrikeStarted; strike.OnStrikeLanded -= HandleStrikeLanded; }
            if (controller != null) { controller.OnDodgeStarted -= HandleDodgeStarted; controller.OnDodgeEnded -= HandleDodgeEnded; }
        }
        HideAll();
    }

    void OnDestroy()
    {
        if (poolRoot != null) Destroy(poolRoot.gameObject);
    }

    bool LightsAllowed => SceneLighting.Instance == null || SceneLighting.Instance.lightsEnabled;
    float BurstLife => vfx.trail.Length / Mathf.Max(0.01f, burstFps);

    // Transform, step 1: the VFX3 bolt strikes the player. Step 2 (burst, ring, VFX4 bolts) fires from LateUpdate at burstAt.
    void HandleCast()
    {
        phaseStart = Time.time;
        burstDone = false;
        clapDone = false;
        ringStartAt = -1f;
        ringBoltNext = ringBolts.Length;
        castStrike.Play(vfx.strike, castStrikeFps, false);
        if (light2D != null && LightsAllowed) { light2D.intensity = 0f; light2D.enabled = true; light2D.gameObject.SetActive(true); }
    }

    void StartBurst(bool reversed)
    {
        foreach (var b in burst) b.Play(vfx.trail, burstFps, false, 0, 0f, reversed);
        ringBoltNext = 0;
        ringBoltT0 = Time.time;
        ringBoltAngle0 = Random.Range(0f, 360f);
        ringBoltReverse = reversed && dissipateRingReverse;
    }

    void StartRing()
    {
        ringStartAt = Time.time;
        ring.transform.localRotation = Quaternion.identity;
        ring.Play(vfx.aura, auraFps, true);
        SetRing(ringScale, 0f);
    }

    // The VFX3 impact lands on the feet: thunderclap on the player, EMP shock ring on the ground, a small extra shake.
    void PlayImpact()
    {
        clapDone = true;
        clap.Play(vfx.thunderclap, LightningVfxSet.Fps(vfx.thunderclapMs), false);
        SpawnEmp();
        if (CameraShake.Instance != null && clapShake > 0f) CameraShake.Instance.Shake(clapShake, clapShakeTime);
    }

    void SpawnEmp()
    {
        var e = emps[nextEmp];
        nextEmp = (nextEmp + 1) % emps.Length;
        e.transform.position = transform.position;
        e.Play(vfx.empRing, LightningVfxSet.Fps(vfx.empRingMs), false);
        EmpSpawned++;
    }

    void StartLoops()
    {
        loopStartAt = Time.time;
        storm.Play(vfx.stormField, LightningVfxSet.Fps(vfx.stormFieldMs), true);
        overcharge.Play(vfx.overcharge, LightningVfxSet.Fps(vfx.overchargeMs), true);
        SetLoopAlpha(0f);
    }

    void SetLoopAlpha(float alpha01)
    {
        SetAlpha(storm, stormAlpha * alpha01);
        SetAlpha(overcharge, overchargeAlpha * alpha01);
    }

    static void SetAlpha(SpriteFramePlayer fp, float a)
    {
        fp.baseAlpha = a;
        var c = fp.Renderer.color; c.a = a; fp.Renderer.color = c;
    }

    void HandleForm()
    {
        phaseStart = Time.time;
        if (!clapDone) PlayImpact();
        if (!burstDone) { burstDone = true; StartBurst(false); }
        if (ringStartAt < 0f) StartRing();
        StartLoops();
        trailAcc = 0f;
        lastPos = transform.position;
        if (strike != null) strike.hideStreak = true;
    }

    // De-transform, step 1: VFX6 backwards with the VFX4 ring while the aura fades out. Step 2 (VFX3 backwards) in LateUpdate.
    void HandleDissipate()
    {
        phaseStart = Time.time;
        dissStrikeDone = false;
        castStrike.Stop();
        StartBurst(true);
        if (empOnDissipate) SpawnEmp();
    }

    // Volt step trail: every dash in the form (Active or Dissipating, like the perfect-dodge VFX1) leaves volt steps
    // along its path, the first at the start, then one every voltSpacing (LateUpdate), and one at the end.
    void HandleDodgeStarted()
    {
        if (ultimate == null || (ultimate.State != UltimateState.Active && ultimate.State != UltimateState.Dissipating)) return;
        voltDashing = true;
        voltTravel = 0f;
        voltNextAt = voltSpacing;
        voltLastPos = transform.position;
        voltDir = controller.Facing.sqrMagnitude > 1e-6f ? controller.Facing.normalized : Vector2.right;
        SpawnVolt(voltLastPos, voltDir);
    }

    void HandleDodgeEnded()
    {
        if (!voltDashing) return;
        voltDashing = false;
        Vector2 pos = transform.position;
        if ((pos - voltLastSpawn).magnitude >= voltSpacing * 0.5f) SpawnVolt(pos, voltDir);
    }

    void SpawnVolt(Vector2 feet, Vector2 dir)
    {
        var v = volts[nextVolt]; // round robin = the oldest is recycled when every step is busy
        nextVolt = (nextVolt + 1) % volts.Length;
        v.transform.position = feet + Vector2.up * voltYOffset;
        v.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        v.Renderer.flipY = dir.x < -0.01f; // a leftward step is mirrored, not upside down
        v.Play(vfx.voltStep, LightningVfxSet.Fps(vfx.voltStepMs), false);
        voltLastSpawn = feet;
        VoltSpawned++;
    }

    void HandleEnded(bool cancelled) => HideAll();

    void HandleStrikeStarted()
    {
        if (ultimate.State != UltimateState.Active && ultimate.State != UltimateState.Dissipating) return;
        Vector2 aim = strike.AimDirection;
        slash.transform.localPosition = new Vector3(0f, strike.centerHeight, 0f) + (Vector3)(aim * strike.tipDistance);
        slash.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
        slash.Play(vfx.slash, slashFps, false);
    }

    void HandleStrikeLanded(Vector2 point, bool weakPoint)
    {
        if (!ultimate.IsInForm || ultimate.State == UltimateState.Casting) return;
        var b = bolts[nextBolt];
        nextBolt = (nextBolt + 1) % bolts.Length;
        b.transform.position = point;
        b.Play(vfx.strike, strikeBoltFps, false);
    }

    void HideAll()
    {
        if (burst == null) return;
        // While the player is being disabled or destroyed, SetActive is not allowed: only hide the renderers.
        bool deactivate = gameObject.activeInHierarchy;
        StopFx(ring, deactivate); StopFx(slash, deactivate); StopFx(castStrike, deactivate);
        foreach (var s in burst) StopFx(s, deactivate);
        foreach (var t in trail) StopFx(t, deactivate);
        foreach (var b in bolts) StopFx(b, deactivate);
        foreach (var b in ringBolts) StopFx(b, deactivate);
        StopFx(clap, deactivate); StopFx(storm, deactivate); StopFx(overcharge, deactivate);
        foreach (var e in emps) StopFx(e, deactivate);
        foreach (var v in volts) StopFx(v, deactivate);
        if (ringGlow != null) ringGlow.enabled = false;
        ringBoltNext = ringBolts.Length;
        ringStartAt = -1f;
        loopStartAt = -1f;
        voltDashing = false;
        if (light2D != null)
        {
            if (deactivate) light2D.gameObject.SetActive(false);
            else light2D.enabled = false;
        }
        if (strike != null) strike.hideStreak = false;
    }

    // Null-safe: during scene teardown the pool may already be gone.
    static void StopFx(SpriteFramePlayer fp, bool deactivate) { if (fp != null) fp.Stop(deactivate); }

    void SetRing(float scale, float alpha01)
    {
        ring.transform.localScale = new Vector3(scale, scale * ringSquash, 1f);
        float a = ringAlpha * alpha01;
        ring.baseAlpha = a;
        var c = ring.Renderer.color; c.a = a; ring.Renderer.color = c;
        if (ringGlow != null)
        {
            ringGlow.enabled = ring.Renderer.enabled;
            ringGlow.sprite = ring.Renderer.sprite;
            ringGlow.color = new Color(1f, 1f, 1f, ringGlowAlpha * alpha01);
        }
    }

    void SpawnRingBolt(int i)
    {
        int n = ringBolts.Length;
        float ang = (ringBoltAngle0 + 360f * i / n + Random.Range(-ringBoltJitterDeg, ringBoltJitterDeg)) * Mathf.Deg2Rad;
        var b = ringBolts[i];
        b.transform.position = (Vector2)transform.position + new Vector2(Mathf.Cos(ang) * ringBoltRadius, Mathf.Sin(ang) * ringBoltRadius * ringBoltSquash);
        b.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-ringBoltTiltDeg, ringBoltTiltDeg));
        b.Renderer.flipX = Random.value < 0.5f;
        b.Play(vfx.dissipate, ringBoltFps, false, 0, 0f, ringBoltReverse);
    }

    void LateUpdate()
    {
        if (ultimate == null || ring == null || !ultimate.IsInForm) return;
        var p = fxRoot.localPosition;
        p.y = controller != null ? controller.JumpHeightNow : 0f;
        fxRoot.localPosition = p;

        float t = Time.time - phaseStart;
        var state = ultimate.State;

        // On the frame the VFX3 impact starburst shows (the time check is a fallback if the strike was cut short).
        if (state == UltimateState.Casting && !clapDone
            && ((castStrike.IsPlaying && !castStrike.Reversed && castStrike.CurrentFrame >= castImpactFrame)
                || t >= castImpactFrame / Mathf.Max(0.01f, castStrikeFps)))
            PlayImpact();
        if (state == UltimateState.Casting && !burstDone && t >= burstAt)
        {
            burstDone = true;
            StartBurst(false);
            StartRing();
        }
        if (state == UltimateState.Dissipating && !dissStrikeDone && t >= dissipateStrikeAt)
        {
            dissStrikeDone = true;
            castStrike.Play(vfx.strike, castStrikeFps, false, 0, 0f, true);
        }
        while (ringBoltNext < ringBolts.Length && Time.time >= ringBoltT0 + ringBoltNext * ringBoltStagger)
            SpawnRingBolt(ringBoltNext++);

        if (ringStartAt >= 0f)
        {
            float alpha = 1f, scaleK = 1f;
            if (state == UltimateState.Dissipating)
            {
                float k = Mathf.Clamp01(t / Mathf.Max(0.01f, BurstLife)); // fades out with the reversed VFX6
                alpha = 1f - k;
                scaleK = Mathf.Lerp(1f, auraEndScale, k);
            }
            else alpha = auraFadeIn > 0f ? Mathf.Clamp01((Time.time - ringStartAt) / auraFadeIn) : 1f;
            ring.transform.Rotate(0f, 0f, ringSpin * Time.deltaTime);
            SetRing(ringScale * scaleK, alpha);
        }

        if (loopStartAt >= 0f)
        {
            // Storm field + overcharge: in after the cast, out with the reversed VFX6 (the same curve as the ring).
            float alpha = state == UltimateState.Dissipating
                ? 1f - Mathf.Clamp01(t / Mathf.Max(0.01f, BurstLife))
                : loopFadeIn > 0f ? Mathf.Clamp01((Time.time - loopStartAt) / loopFadeIn) : 1f;
            SetLoopAlpha(alpha);
            storm.transform.localPosition = stormOffset - new Vector2(0f, p.y); // the ground ring stays on the ground
        }

        if (voltDashing)
        {
            Vector2 cur = transform.position;
            Vector2 seg = cur - voltLastPos;
            float len = seg.magnitude;
            if (len > 1e-5f && len < teleportDistance)
            {
                // Placed on the path actually travelled; oriented along the dash direction (stable when a wall deflects it).
                Vector2 segDir = seg / len;
                while (voltNextAt <= voltTravel + len)
                {
                    SpawnVolt(voltLastPos + segDir * (voltNextAt - voltTravel), voltDir);
                    voltNextAt += voltSpacing;
                }
                voltTravel += len;
            }
            voltLastPos = cur;
        }

        if (light2D != null && light2D.gameObject.activeSelf)
        {
            float baseI;
            if (state == UltimateState.Casting)
            {
                float cast = Mathf.Max(0.01f, ultimate.castDuration);
                baseI = t < lightPulseRise ? Mathf.Lerp(0f, lightPulseIntensity, t / lightPulseRise)
                    : Mathf.Lerp(lightPulseIntensity, lightIntensity, (t - lightPulseRise) / Mathf.Max(0.01f, cast - lightPulseRise));
            }
            else if (state == UltimateState.Dissipating)
                baseI = Mathf.Lerp(lightIntensity, 0f, ultimate.dissipateDuration > 0f ? t / ultimate.dissipateDuration : 1f);
            else baseI = lightIntensity;
            float n = Mathf.PerlinNoise(Time.time * lightFlickerSpeed, 7.3f) * 2f - 1f;
            light2D.intensity = Mathf.Max(0f, baseI * (1f + lightFlicker * n));
        }

        Vector2 pos = transform.position;
        if (state == UltimateState.Active)
        {
            Vector2 delta = pos - lastPos;
            float step = delta.magnitude;
            if (step < teleportDistance && step > 1e-5f)
            {
                trailAcc += step;
                trailDir = delta / step;
            }
            while (trailAcc >= trailSpacing)
            {
                trailAcc -= trailSpacing;
                SpawnTrail(pos, trailDir);
            }
        }
        lastPos = pos;
        // The sparks stay under the feet (they follow the player) instead of being left behind along the path.
        for (int i = 0; i < trail.Length; i++)
            if (trail[i].gameObject.activeSelf) trail[i].transform.position = pos + trailShift[i];
    }

    // A small VFX2 spark lying on the ground under the feet, along the movement (tip pointing back, as projected in the 3/4
    // view: an up/down spark is shorter). The VFX2 pivot is at the left end of the streak, so the transform is shifted
    // back by the rotated sprite centre to put the visual centre on the feet; the shared import is untouched.
    void SpawnTrail(Vector2 feet, Vector2 moveDir)
    {
        int idx = nextTrail;
        var s = trail[idx]; // round robin = the oldest is recycled when every spark is busy
        nextTrail = (nextTrail + 1) % trail.Length;
        Vector2 back = new Vector2(-moveDir.x, -moveDir.y * trailGroundSquash);
        float len = Mathf.Max(0.2f, back.magnitude);
        float sx = trailScale * len, sy = trailScale * trailThickness;
        var rot = Quaternion.Euler(0f, 0f, Mathf.Atan2(back.y, back.x) * Mathf.Rad2Deg);
        s.Renderer.flipY = Random.value < 0.5f;
        s.Play(vfx.slash, trailFps, false, 0, trailFadeTail);
        Vector2 c = s.Renderer.sprite != null ? (Vector2)s.Renderer.sprite.bounds.center : Vector2.zero;
        c.y = 0f; // symmetric with flipY
        s.transform.localScale = new Vector3(sx, sy, 1f);
        s.transform.rotation = rot;
        var jitter = new Vector2(Random.Range(-trailJitter.x, trailJitter.x), Random.Range(-trailJitter.y, trailJitter.y));
        trailShift[idx] = Vector2.up * trailYOffset + jitter - (Vector2)(rot * new Vector3(c.x * sx, 0f, 0f));
        s.transform.position = feet + trailShift[idx];
        TrailSpawned++;
    }
}
