using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum GameState { Playing, Won, Lost }
public enum SceneMode { BossArena, Village }

/// <summary>
/// BossArena mode: owns the win/lose state and the R-to-restart action (end screen only; during play R is the player's
/// ultimate, and a press in the frame the state changed never restarts, so one press never does both).
/// Village mode: no boss, state stays Playing, R never restarts and the player cannot take damage.
/// R restart also resets the inventory to the starting set and ends the ultimate form.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public SceneMode mode = SceneMode.BossArena;
    public PlayerHealth playerHealth;
    public BossHealth bossHealth;

    public GameState State { get; private set; } = GameState.Playing;
    public event Action<GameState> OnStateChanged;

    InputAction restartAction;
    int stateChangedFrame = -1;

    void Awake()
    {
        Instance = this;
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (mode == SceneMode.BossArena && bossHealth == null) bossHealth = FindFirstObjectByType<BossHealth>();
        if (mode == SceneMode.Village && playerHealth != null) playerHealth.Invulnerable = true;
        restartAction = new InputAction("Restart", InputActionType.Button, "<Keyboard>/r");
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    void OnEnable()
    {
        restartAction.Enable();
        if (playerHealth != null) playerHealth.OnDied += HandlePlayerDied;
        if (bossHealth != null) bossHealth.OnDied += HandleBossDied;
    }

    void OnDisable()
    {
        restartAction.Disable();
        if (playerHealth != null) playerHealth.OnDied -= HandlePlayerDied;
        if (bossHealth != null) bossHealth.OnDied -= HandleBossDied;
    }

    void OnDestroy()
    {
        restartAction?.Dispose();
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (mode == SceneMode.BossArena && State != GameState.Playing && Time.frameCount > stateChangedFrame
            && !InputGate.IsBlocked && restartAction.WasPressedThisFrame())
            Restart();
    }

    void HandlePlayerDied() => SetState(GameState.Lost);
    void HandleBossDied() => SetState(GameState.Won);

    void SetState(GameState s)
    {
        if (State != GameState.Playing) return;
        State = s;
        stateChangedFrame = Time.frameCount;
        OnStateChanged?.Invoke(s);
    }

    public void Restart()
    {
        if (playerHealth != null && playerHealth.TryGetComponent(out PlayerUltimate ultimate)) ultimate.Cancel();
        Inventory.ResetToStartingSet();
        if (TimeController.Instance != null) TimeController.Instance.ResetTime();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
