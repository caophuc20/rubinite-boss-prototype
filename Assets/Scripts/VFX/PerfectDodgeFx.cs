using UnityEngine;

/// <summary>
/// VFX1 burst on the player body when a perfect dodge triggers (PlayerController.OnPerfectDodge), only while the ultimate
/// form is on (PlayerUltimate Active or Dissipating, the states in which the form buffs apply). A small pool under the player's "PerfectDodgeFX" child (inside the player SortingGroup, in front of the
/// body), rotated to the dodge direction. Plays on unscaled time, so it runs at full speed through the 0.35 s slow-mo.
/// </summary>
public class PerfectDodgeFx : MonoBehaviour
{
    public LightningVfxSet vfx;
    public PlayerController controller;
    public PlayerUltimate ultimate;
    [Tooltip("The 'PerfectDodgeFX' child of the player (created if missing).")]
    public Transform fxRoot;

    [Tooltip("Body centre above the feet.")]
    public float bodyCenterY = 0.7f;
    public float fps = 10f;
    [Tooltip("VFX1 is 4 u wide at scale 1.")]
    public float scale = 0.6f;
    public float fadeTail = 0.35f;
    [Tooltip("In front of the body (0) inside the player SortingGroup.")]
    public int sortingOrder = 8;
    public bool rotateToDodge = true;
    public int poolSize = 2;

    SpriteFramePlayer[] pool;
    int next;

    public int Played { get; private set; }
    public SpriteFramePlayer[] Pool => pool;

    void Awake()
    {
        if (controller == null) controller = GetComponent<PlayerController>();
        if (ultimate == null) ultimate = GetComponent<PlayerUltimate>();
        if (fxRoot == null) fxRoot = transform.Find("PerfectDodgeFX");
        if (fxRoot == null) { fxRoot = new GameObject("PerfectDodgeFX").transform; fxRoot.SetParent(transform, false); }
        if (vfx == null) return;
        pool = new SpriteFramePlayer[Mathf.Max(1, poolSize)];
        for (int i = 0; i < pool.Length; i++)
        {
            var go = new GameObject("DodgeBurst_" + i);
            go.transform.SetParent(fxRoot, false);
            go.transform.localPosition = new Vector3(0f, bodyCenterY, 0f);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            if (vfx.material != null) sr.sharedMaterial = vfx.material;
            sr.sortingOrder = sortingOrder;
            sr.enabled = false;
            var fp = go.AddComponent<SpriteFramePlayer>();
            fp.unscaledTime = true;
            go.SetActive(false);
            pool[i] = fp;
        }
    }

    void OnEnable() { if (controller != null) controller.OnPerfectDodge += Play; }

    void OnDisable()
    {
        if (controller != null) controller.OnPerfectDodge -= Play;
        if (pool == null) return;
        bool deactivate = gameObject.activeInHierarchy; // SetActive is not allowed while the player is being disabled
        foreach (var fp in pool) if (fp != null) fp.Stop(deactivate);
    }

    void Play()
    {
        if (pool == null || vfx.summon == null || vfx.summon.Length == 0) return;
        if (ultimate == null || (ultimate.State != UltimateState.Active && ultimate.State != UltimateState.Dissipating)) return;
        var fp = pool[next];
        next = (next + 1) % pool.Length;
        Vector2 dir = controller != null ? controller.Facing : Vector2.right;
        float ang = rotateToDodge && dir.sqrMagnitude > 0.01f ? Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg : 0f;
        // Keep the bolt upright-ish: a leftward dodge mirrors the sprite instead of turning it upside down.
        bool left = rotateToDodge && dir.x < -0.01f;
        fp.Renderer.flipX = left;
        fp.transform.localRotation = Quaternion.Euler(0f, 0f, left ? ang - 180f : ang);
        fp.Play(vfx.summon, fps, false, 0, fadeTail);
        Played++;
    }
}
