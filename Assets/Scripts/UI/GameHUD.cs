using UnityEngine;
using UnityEngine.UI;

/// <summary>Optional boss bar with damage trail, player HP pips, stamina / mana bars, ultimate duration bar and refusal hint,
/// focus meter / exposed countdown, end screen and screen flash.</summary>
public class GameHUD : MonoBehaviour
{
    [Header("Boss")]
    public Text bossName;
    [Tooltip("Boss bar background; hidden together with bossName when there is no boss.")]
    public GameObject bossBarRoot;
    public Image bossFill;
    public Image bossTrail;
    [Header("Player")]
    public Image[] hpPips;
    [Header("Stamina / Mana")]
    public Image staminaFill;
    public Image manaFill;
    [Header("Ultimate")]
    [Tooltip("Duration row under the mana bar; shown only while the ultimate form is on.")]
    public GameObject ultimateBarRoot;
    public Image ultimateFill;
    [Header("Focus")]
    public Image focusFill;
    public Text focusLabel;
    [Header("End screen")]
    public GameObject endPanel;
    public Text endTitle;
    public Text endSub;
    [Header("Flash")]
    public Image flash;

    [Header("Sources")]
    public BossHealth bossHealth;
    public BossController bossController;
    public PlayerHealth playerHealth;
    public PlayerController playerController;
    public FocusSystem focus;
    public PlayerStamina stamina;
    public PlayerMana mana;
    public PlayerUltimate ultimate;

    static readonly Color StaminaColor = new Color(0.45f, 0.9f, 0.35f, 1f);
    static readonly Color StaminaLowColor = new Color(1f, 0.85f, 0.25f, 1f);
    static readonly Color StaminaRefusedColor = new Color(1f, 0.2f, 0.2f, 1f);
    static readonly Color ManaColor = new Color(0.3f, 0.5f, 1f, 1f);
    static readonly Color UltimateColor = new Color(0.35f, 0.95f, 1f, 1f);
    static readonly Color PipFull = new Color(0.95f, 0.25f, 0.3f, 1f);
    static readonly Color PipEmpty = new Color(0.3f, 0.3f, 0.32f, 1f);
    static readonly Color FocusColor = new Color(0.3f, 0.95f, 1f, 1f);
    static readonly Color ExposedColor = new Color(1f, 0.82f, 0.25f, 1f);

    float trailValue = 1f, trailHoldUntil;
    float flashAlpha, flashStart, flashDuration;
    Color flashColor;
    int lastHp = -1;
    float staminaFlashUntil, nextNoStaminaText;
    float manaFlashUntil, nextNoManaText;

    void Start()
    {
        if (bossName != null && bossController != null) bossName.text = bossController.DisplayName.ToUpperInvariant();
        if (bossHealth == null)
        {
            if (bossName != null) bossName.gameObject.SetActive(false);
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
        }
        if (endPanel != null) endPanel.SetActive(false);
        if (flash != null) flash.color = new Color(1f, 1f, 1f, 0f);
        if (bossHealth != null) { bossHealth.OnChanged += HandleBoss; HandleBoss(bossHealth.Current, bossHealth.Max); }
        if (playerHealth != null) { playerHealth.OnChanged += HandlePlayer; HandlePlayer(playerHealth.Current, playerHealth.Max); }
        if (playerController != null) playerController.OnPerfectDodge += HandlePerfectDodge;
        if (stamina != null) stamina.OnRefused += HandleStaminaRefused;
        if (ultimate != null) { ultimate.OnRefused += HandleUltimateRefused; ultimate.OnCastStarted += HandleUltimateCast; }
        if (ultimateBarRoot != null) ultimateBarRoot.SetActive(false);
        if (bossHealth != null) bossHealth.OnPhase2 += HandlePhase2;
        if (GameManager.Instance != null) GameManager.Instance.OnStateChanged += HandleState;
    }

    void OnDestroy()
    {
        if (bossHealth != null) { bossHealth.OnChanged -= HandleBoss; bossHealth.OnPhase2 -= HandlePhase2; }
        if (playerHealth != null) playerHealth.OnChanged -= HandlePlayer;
        if (playerController != null) playerController.OnPerfectDodge -= HandlePerfectDodge;
        if (stamina != null) stamina.OnRefused -= HandleStaminaRefused;
        if (ultimate != null) { ultimate.OnRefused -= HandleUltimateRefused; ultimate.OnCastStarted -= HandleUltimateCast; }
        if (GameManager.Instance != null) GameManager.Instance.OnStateChanged -= HandleState;
    }

    void HandleStaminaRefused()
    {
        staminaFlashUntil = Time.unscaledTime + 0.35f;
        if (Time.unscaledTime < nextNoStaminaText) return;
        nextNoStaminaText = Time.unscaledTime + 0.4f;
        DamageNumber.Spawn((Vector2)stamina.transform.position + Vector2.up * 1.4f, "No stamina", new Color(1f, 0.4f, 0.35f, 1f), 0.8f);
    }

    void HandleUltimateRefused(UltimateRefusal reason)
    {
        if (reason != UltimateRefusal.NotEnoughMana) return; // other refusals (mid-air, dashing, end screen...) are silent
        manaFlashUntil = Time.unscaledTime + 0.35f;
        if (Time.unscaledTime < nextNoManaText) return;
        nextNoManaText = Time.unscaledTime + 0.4f;
        DamageNumber.Spawn((Vector2)ultimate.transform.position + Vector2.up * 1.4f, "Not enough mana", new Color(0.45f, 0.7f, 1f, 1f), 0.8f);
    }

    void HandleUltimateCast() => FlashScreen(new Color(0.6f, 0.9f, 1f, 0.45f), 0.3f);

    void HandleBoss(float current, float max)
    {
        if (bossFill != null) bossFill.fillAmount = max > 0f ? current / max : 0f;
        trailHoldUntil = Time.unscaledTime + 0.4f;
    }

    void HandlePlayer(int current, int max)
    {
        if (hpPips == null) return;
        for (int i = 0; i < hpPips.Length; i++)
            if (hpPips[i] != null) hpPips[i].color = i < current ? PipFull : PipEmpty;
        // Red flash only when HP went down (not on the initial refresh or a heal).
        if (lastHp >= 0 && current < lastHp) FlashScreen(new Color(1f, 0.1f, 0.1f, 0.35f), 0.2f);
        lastHp = current;
    }

    void HandlePerfectDodge() => FlashScreen(new Color(1f, 1f, 1f, 0.5f), 0.15f);
    void HandlePhase2() => FlashScreen(new Color(1f, 0.2f, 0.2f, 0.4f), 0.4f);

    void HandleState(GameState s)
    {
        if (endPanel == null) return;
        endPanel.SetActive(s != GameState.Playing);
        if (endTitle != null)
        {
            endTitle.text = s == GameState.Won ? "VICTORY" : "YOU DIED";
            endTitle.color = s == GameState.Won ? ExposedColor : new Color(0.9f, 0.15f, 0.15f, 1f);
        }
        if (endSub != null) endSub.text = "Press R to restart";
    }

    public void FlashScreen(Color c, float seconds)
    {
        flashColor = c;
        flashAlpha = c.a;
        flashStart = Time.unscaledTime;
        flashDuration = Mathf.Max(0.01f, seconds);
    }

    void Update()
    {
        // Damage trail lags behind the real fill.
        if (bossTrail != null && bossFill != null)
        {
            if (Time.unscaledTime > trailHoldUntil)
                trailValue = Mathf.MoveTowards(trailValue, bossFill.fillAmount, Time.unscaledDeltaTime * 0.6f);
            if (trailValue < bossFill.fillAmount) trailValue = bossFill.fillAmount;
            bossTrail.fillAmount = trailValue;
        }

        if (staminaFill != null && stamina != null)
        {
            staminaFill.fillAmount = stamina.Max > 0f ? stamina.Current / stamina.Max : 0f;
            staminaFill.color = Time.unscaledTime < staminaFlashUntil ? StaminaRefusedColor
                : stamina.CanDodge ? StaminaColor : StaminaLowColor;
        }
        if (manaFill != null && mana != null)
        {
            manaFill.fillAmount = mana.Max > 0f ? mana.Current / mana.Max : 0f;
            manaFill.color = Time.unscaledTime < manaFlashUntil ? StaminaRefusedColor : ManaColor;
        }
        if (ultimateBarRoot != null && ultimate != null)
        {
            bool on = ultimate.IsInForm;
            if (ultimateBarRoot.activeSelf != on) ultimateBarRoot.SetActive(on);
            if (on && ultimateFill != null) { ultimateFill.fillAmount = ultimate.FormRemaining01; ultimateFill.color = UltimateColor; }
        }

        if (focusFill != null && focus != null)
        {
            var target = focus.CurrentTarget;
            var weakPoints = target?.WeakPoints;
            bool exposed = weakPoints != null && weakPoints.AnyExposed;
            if (exposed)
            {
                float rem = weakPoints.ExposedRemaining;
                focusFill.fillAmount = Mathf.Clamp01(rem / Mathf.Max(0.01f, focus.exposeDuration));
                focusFill.color = ExposedColor;
                if (focusLabel != null) { focusLabel.text = $"EXPOSED  {rem:0.0}s  -  STRIKE (LMB)"; focusLabel.color = ExposedColor; }
            }
            else if (target == null)
            {
                focusFill.fillAmount = focus.Observation01;
                focusFill.color = FocusColor * 0.7f;
                if (focusLabel != null) { focusLabel.text = "FOCUS  (no target)"; focusLabel.color = Color.white; }
            }
            else
            {
                focusFill.fillAmount = focus.Observation01;
                focusFill.color = focus.IsFocusing ? FocusColor : FocusColor * 0.7f;
                if (focusLabel != null)
                {
                    focusLabel.text = focus.IsFocusing ? "FOCUS  -  observing..." : "FOCUS  (hold Shift)";
                    focusLabel.color = Color.white;
                }
            }
        }

        if (flash != null)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - flashStart) / Mathf.Max(0.01f, flashDuration));
            var c = flashColor; c.a = flashAlpha * (1f - k);
            flash.color = c;
        }
    }
}
