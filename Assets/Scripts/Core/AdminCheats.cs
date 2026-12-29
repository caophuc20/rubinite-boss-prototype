using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Admin / debug cheat settings, set by AdminPanel (F1) and read by gameplay code at the point of use. Static, so they
/// persist across scene travel and scene reloads; reset to the defaults on every play-mode start / game launch and by
/// ResetAll(). Noclip is per scene: it is cleared on every scene load (the new player has its own, enabled collider).
/// Every getter returns its default while AdminPanel.Enabled is false. No serialized value is ever written.
/// </summary>
public static class AdminCheats
{
    static bool godMode, infiniteStamina, infiniteMana, noclip, freezeBoss, showFps, showColliders, showReadout;
    static float moveSpeedMultiplier = 1f, damageMultiplier = 1f, timeScale = 1f, ultimateDurationOverride;

    static bool On => AdminPanel.Enabled;

    /// <summary>The player ignores all damage (PlayerHealth.TryDamage), so it cannot die in the arena either.</summary>
    public static bool GodMode { get => On && godMode; set => godMode = value; }
    /// <summary>Dashes cost no stamina (PlayerStamina.TryConsumeDodge).</summary>
    public static bool InfiniteStamina { get => On && infiniteStamina; set => infiniteStamina = value; }
    /// <summary>Spending mana (the ultimate's full bar) leaves the bar unchanged (PlayerMana.TrySpend).</summary>
    public static bool InfiniteMana { get => On && infiniteMana; set => infiniteMana = value; }
    /// <summary>The player's solid collider is disabled by AdminPanel. Cleared on every scene load.</summary>
    public static bool Noclip { get => On && noclip; set => noclip = value; }
    /// <summary>BossController holds in Idle after the current attack (no moving, no new attacks).</summary>
    public static bool FreezeBoss { get => On && freezeBoss; set => freezeBoss = value; }
    public static bool ShowFps { get => On && showFps; set => showFps = value; }
    public static bool ShowColliders { get => On && showColliders; set => showColliders = value; }
    public static bool ShowReadout { get => On && showReadout; set => showReadout = value; }

    /// <summary>Multiplier on normal movement (PlayerController); 1 = off. Not applied to the dash.</summary>
    public static float MoveSpeedMultiplier { get => On ? moveSpeedMultiplier : 1f; set => moveSpeedMultiplier = value; }
    /// <summary>Multiplier on strike damage, weak point and token (PlayerStrike); 1 = off.</summary>
    public static float DamageMultiplier { get => On ? damageMultiplier : 1f; set => damageMultiplier = value; }
    /// <summary>Multiplier on TimeController's non-zero targets (normal and slow-mo); 1 = off.</summary>
    public static float TimeScale { get => On ? timeScale : 1f; set => timeScale = value; }
    /// <summary>Ultimate form duration in seconds (PlayerUltimate.FormDuration); 0 = off (serialized formDuration).</summary>
    public static float UltimateDurationOverride { get => On ? ultimateDurationOverride : 0f; set => ultimateDurationOverride = value; }

    public static void ResetAll()
    {
        godMode = infiniteStamina = infiniteMana = noclip = freezeBoss = false;
        showFps = showColliders = showReadout = false;
        moveSpeedMultiplier = damageMultiplier = timeScale = 1f;
        ultimateDurationOverride = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        ResetAll();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => noclip = false;
}
