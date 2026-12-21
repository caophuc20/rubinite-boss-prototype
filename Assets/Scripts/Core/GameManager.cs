using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum GameState { Playing, Won, Lost }
public enum SceneMode { BossArena, Village }

/// <summary>
/// BossArena mode: owns the win/lose state and the R-to-restart action.
/// Village mode: no boss, state stays Playing, R does nothing and the player cannot take damage.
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
        if (mode == SceneMode.BossArena && State != GameState.Playing && !InputGate.IsBlocked && restartAction.WasPressedThisFrame())
            Restart();
    }

    void HandlePlayerDied() => SetState(GameState.Lost);
    void HandleBossDied() => SetState(GameState.Won);

    void SetState(GameState s)
    {
        if (State != GameState.Playing) return;
        State = s;
        OnStateChanged?.Invoke(s);
    }

    public void Restart()
    {
        if (TimeController.Instance != null) TimeController.Instance.ResetTime();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
