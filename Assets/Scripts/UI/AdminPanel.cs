using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Admin / debug control panel for testing and tuning (F1). Keyboard only: W/S or arrows select, A/D or left/right change
/// the value, E/Enter applies, PageUp/PageDown or 1-6 switch tabs, Esc/F1 close. Holds the InputGate while open (player
/// actions blocked, the inventory, travel menu and dialogue refuse to open) and is refused while one of them holds it or
/// during travel. Does not pause; the WORLD tab has a "Pause game" toggle, which closing the panel always turns off.
/// The settings live in AdminCheats (static, so they persist across travel). Disable the whole feature with
/// AdminPanel.Enabled = false: F1 is ignored, the overlays hide and every cheat reads as its default.
/// </summary>
public class AdminPanel : MonoBehaviour
{
    /// <summary>Master switch for the admin panel, its overlays and every AdminCheats value. On in all builds by default;
    /// set it to false (here, or from code before the first scene loads) to ship without it.</summary>
    public static bool Enabled = true;

    public static AdminPanel Instance { get; private set; }

    public GameObject box;
    public Text titleText;
    public Text tabsText;
    public Text[] rowLabels;
    public Text[] rowValues;
    public Text feedbackText;
    public Text hintText;

    public const string Title = "ADMIN PANEL (F1)";
    public const string Hint = "[W/S] Select   [A/D] Change   [E/Enter] Apply\n[PgUp/PgDn or 1-6] Tab   [Esc/F1] Close";
    public static readonly string[] TabNames = { "PLAYER", "ULTIMATE", "INVENTORY", "BOSS", "WORLD", "DEBUG" };
    const float FeedbackSeconds = 2f;
    const string ArenaOnly = "(arena only)";

    static readonly Color RowColor = new Color(0.92f, 0.92f, 0.95f, 1f);
    static readonly Color SelectedColor = new Color(1f, 0.82f, 0.25f, 1f);
    static readonly Color InfoColor = new Color(0.6f, 0.8f, 0.95f, 1f);
    static readonly Color DisabledColor = new Color(0.42f, 0.42f, 0.45f, 1f);

    static readonly float[] SpeedSteps = { 0.5f, 0.75f, 1f, 1.5f, 2f, 3f };
    static readonly float[] DamageSteps = { 0.5f, 1f, 2f, 5f, 10f };
    static readonly float[] TimeSteps = { 0.25f, 0.5f, 1f, 2f };
    static readonly float[] DurationSteps = { 0f, 5f, 10f, 20f, 30f, 60f };

    static int savedTab;

    public bool IsOpen { get; private set; }
    public int Tab { get; private set; }
    public int Selected { get; private set; }
    public string LastMessage { get; private set; }
    /// <summary>True while "Pause game" is on (only possible while the panel is open).</summary>
    public bool PausedByPanel { get; private set; }

    class Row
    {
        public string label;
        public Func<string> value;
        public Action<int> change;   // A/D (dir -1/+1); also E for toggles and cycles (+1)
        public Action activate;      // E for actions
        public Func<bool> enabled;   // null = always
        public bool info;            // readout only, never selected
        public string disabledNote;
        public bool Selectable => !info && (enabled == null || enabled());
    }

    readonly List<Row>[] tabs = new List<Row>[6];
    InputAction toggle, cancel, up, down, left, right, apply, prevTab, nextTab;
    InputAction[] tabKeys;
    int openedFrame = -1;
    float feedbackUntil;
    bool pendingUltimate;
    Collider2D noclipCollider;

    // Lazily found scene references (the panel is rebuilt with every scene).
    PlayerController player;
    PlayerHealth health;
    PlayerStamina stamina;
    PlayerMana mana;
    PlayerUltimate ultimate;
    FocusSystem focus;
    BossHealth boss;
    BossWeakPoints bossWeakPoints;
    bool bossSearched;

    static InputAction Button(string name, params string[] paths)
    {
        var a = new InputAction(name, InputActionType.Button, paths[0]);
        for (int i = 1; i < paths.Length; i++) a.AddBinding(paths[i]);
        return a;
    }

    void Awake()
    {
        Instance = this;
        toggle = Button("AdminToggle", "<Keyboard>/f1");
        cancel = Button("AdminClose", "<Keyboard>/escape");
        up = Button("AdminUp", "<Keyboard>/w", "<Keyboard>/upArrow");
        down = Button("AdminDown", "<Keyboard>/s", "<Keyboard>/downArrow");
        left = Button("AdminLeft", "<Keyboard>/a", "<Keyboard>/leftArrow");
        right = Button("AdminRight", "<Keyboard>/d", "<Keyboard>/rightArrow");
        apply = Button("AdminApply", "<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter");
        prevTab = Button("AdminPrevTab", "<Keyboard>/pageUp");
        nextTab = Button("AdminNextTab", "<Keyboard>/pageDown");
        tabKeys = new InputAction[TabNames.Length];
        for (int i = 0; i < tabKeys.Length; i++)
            tabKeys[i] = Button("AdminTab" + (i + 1), "<Keyboard>/" + (i + 1), "<Keyboard>/numpad" + (i + 1));
        BuildRows();
        Tab = Mathf.Clamp(savedTab, 0, tabs.Length - 1);
        if (box != null) box.SetActive(false);
    }

    IEnumerable<InputAction> AllActions()
    {
        yield return toggle; yield return cancel; yield return up; yield return down; yield return left; yield return right;
        yield return apply; yield return prevTab; yield return nextTab;
        foreach (var a in tabKeys) yield return a;
    }

    void OnEnable() { foreach (var a in AllActions()) a.Enable(); }

    void OnDisable()
    {
        foreach (var a in AllActions()) a.Disable();
        if (IsOpen) Close();
        RestoreNoclip();
    }

    void OnDestroy()
    {
        foreach (var a in AllActions()) a?.Dispose();
        RestoreNoclip();
        if (Instance == this) Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => savedTab = 0;

    // ---------------- references ----------------

    void FindRefs()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                health = player.GetComponent<PlayerHealth>();
                stamina = player.GetComponent<PlayerStamina>();
                mana = player.GetComponent<PlayerMana>();
                ultimate = player.GetComponent<PlayerUltimate>();
                focus = player.GetComponent<FocusSystem>();
            }
        }
        if (!bossSearched)
        {
            bossSearched = true;
            boss = FindFirstObjectByType<BossHealth>();
            if (boss != null) bossWeakPoints = boss.GetComponent<BossWeakPoints>();
        }
    }

    bool HasPlayer => player != null;
    bool HasBoss => boss != null;
    bool BossAlive => boss != null && !boss.IsDead;
    static bool HasLighting => SceneLighting.Instance != null;

    // ---------------- rows ----------------

    static string OnOff(bool b) => b ? "[ON]" : "[OFF]";
    static string Cycle(string s) => "<  " + s + "  >";
    static string X(float f) => f.ToString("0.##") + "x";

    static float Step(float[] steps, float current, int dir)
    {
        int i = 0;
        float best = float.MaxValue;
        for (int k = 0; k < steps.Length; k++)
        {
            float d = Mathf.Abs(steps[k] - current);
            if (d < best) { best = d; i = k; }
        }
        return steps[Mathf.Clamp(i + (dir < 0 ? -1 : 1), 0, steps.Length - 1)];
    }

    static float StepWrap(float[] steps, float current, int dir)
    {
        int i = Array.IndexOf(steps, current);
        if (i < 0) i = 0;
        return steps[((i + (dir < 0 ? -1 : 1)) % steps.Length + steps.Length) % steps.Length];
    }

    Row Toggle(string label, Func<bool> get, Action<bool> set, Func<bool> enabled = null, string note = null) => new Row
    {
        label = label, value = () => OnOff(get()), change = _ => set(!get()), enabled = enabled, disabledNote = note,
    };

    Row Act(string label, Action run, Func<bool> enabled = null, string note = null) => new Row
    {
        label = label, value = () => "", activate = run, enabled = enabled, disabledNote = note,
    };

    Row Info(string label, Func<string> value) => new Row { label = label, value = value, info = true };

    void BuildRows()
    {
        const string arenaOnly = ArenaOnly;
        tabs[0] = new List<Row>
        {
            Toggle("God mode", () => AdminCheats.GodMode, v => { AdminCheats.GodMode = v; Say("God mode " + (v ? "on" : "off")); }),
            Toggle("Infinite stamina", () => AdminCheats.InfiniteStamina, v =>
            {
                AdminCheats.InfiniteStamina = v;
                if (v && stamina != null) stamina.Fill();
                Say("Infinite stamina " + (v ? "on" : "off"));
            }),
            Toggle("Infinite mana", () => AdminCheats.InfiniteMana, v =>
            {
                AdminCheats.InfiniteMana = v;
                if (v && mana != null) mana.Add(mana.Max);
                Say("Infinite mana " + (v ? "on" : "off"));
            }),
            Act("Refill HP / Stamina / Mana", Refill, () => HasPlayer),
            new Row
            {
                label = "Move speed", value = () => Cycle(X(AdminCheats.MoveSpeedMultiplier)),
                change = d => { AdminCheats.MoveSpeedMultiplier = Step(SpeedSteps, AdminCheats.MoveSpeedMultiplier, d); Say("Move speed " + X(AdminCheats.MoveSpeedMultiplier)); },
            },
            new Row
            {
                label = "Damage", value = () => Cycle(X(AdminCheats.DamageMultiplier)),
                change = d => { AdminCheats.DamageMultiplier = Step(DamageSteps, AdminCheats.DamageMultiplier, d); Say("Damage " + X(AdminCheats.DamageMultiplier)); },
            },
            Toggle("Noclip (this scene)", () => AdminCheats.Noclip, v => { AdminCheats.Noclip = v; SyncNoclip(); Say("Noclip " + (v ? "on" : "off")); }, () => HasPlayer),
            Act("Teleport to spawn", TeleportToSpawn, () => HasPlayer),
            Act("Reset all cheats", () => { AdminCheats.ResetAll(); SyncNoclip(); Say("All cheats reset"); }),
        };
        tabs[1] = new List<Row>
        {
            Info("State", () => ultimate != null ? ultimate.State.ToString() : "-"),
            Act("Fill mana and activate", QueueUltimate, () => ultimate != null && ultimate.State == UltimateState.Idle),
            Act("End the form now", () => { ultimate.Cancel(); Say("Form ended"); }, () => ultimate != null && ultimate.IsInForm),
            new Row
            {
                label = "Duration override",
                value = () => Cycle(AdminCheats.UltimateDurationOverride > 0f ? AdminCheats.UltimateDurationOverride.ToString("0") + " s"
                    : "Off (" + (ultimate != null ? ultimate.formDuration.ToString("0") : "10") + " s)"),
                change = d =>
                {
                    AdminCheats.UltimateDurationOverride = StepWrap(DurationSteps, AdminCheats.UltimateDurationOverride, d);
                    Say("Duration " + (AdminCheats.UltimateDurationOverride > 0f ? AdminCheats.UltimateDurationOverride.ToString("0") + " s" : "off"));
                },
            },
        };
        tabs[2] = new List<Row>
        {
            Info("Slots used", () => Inventory.Stacks.Count + " / 12"),
            Act("Add 1 of each item", AddOneOfEach),
            Act("Reset to starting set", () => { Inventory.ResetToStartingSet(); Say("Inventory reset to the starting set"); }),
            Act("Clear inventory", () => { Inventory.Clear(); Say("Inventory cleared"); }),
        };
        tabs[3] = new List<Row>
        {
            Info("Boss HP", () => boss == null ? arenaOnly
                : boss.Current.ToString("0.#") + " / " + boss.Max.ToString("0") + (boss.IsPhase2 ? "   phase 2" : "   phase 1") + (boss.IsDead ? "   dead" : "")),
            Act("Set HP 100%", () => SetBossHp(1f), () => BossAlive, arenaOnly),
            Act("Set HP 50%", () => SetBossHp(0.5f), () => BossAlive, arenaOnly),
            Act("Set HP 10%", () => SetBossHp(0.1f), () => BossAlive, arenaOnly),
            Act("Force phase 2", ForcePhase2, () => BossAlive && !boss.IsPhase2, arenaOnly),
            Act("Kill boss", () => SetBossHp(0f), () => BossAlive, arenaOnly),
            Toggle("Freeze boss AI", () => AdminCheats.FreezeBoss, v => { AdminCheats.FreezeBoss = v; Say("Boss AI " + (v ? "frozen" : "running")); }, () => HasBoss, arenaOnly),
            Act("Expose all weak points", ExposeAll, () => BossAlive && bossWeakPoints != null, arenaOnly),
        };
        var world = new List<Row>();
        foreach (var m in TravelService.Maps)
        {
            var map = m;
            world.Add(Act("Travel to " + map.title, () => TravelTo(map.scene),
                () => map.scene != TravelService.CurrentScene && TravelService.CanLoad(map.scene) && !TravelService.IsTraveling, "(you are here)"));
        }
        world.Add(new Row
        {
            label = "Time scale", value = () => Cycle(X(AdminCheats.TimeScale)),
            change = d => { AdminCheats.TimeScale = Step(TimeSteps, AdminCheats.TimeScale, d); Say("Time scale " + X(AdminCheats.TimeScale)); },
        });
        world.Add(Toggle("Pause game", () => PausedByPanel, SetPause, () => TimeController.Instance != null));
        world.Add(Toggle("Lights (this scene)", () => HasLighting && SceneLighting.Instance.lightsEnabled, v => { SceneLighting.Instance.SetLights(v); Say("Lights " + (v ? "on" : "off")); }, () => HasLighting));
        world.Add(Toggle("Shadows (this scene)", () => HasLighting && SceneLighting.Instance.shadowsEnabled, v => { SceneLighting.Instance.SetShadows(v); Say("Shadows " + (v ? "on" : "off")); }, () => HasLighting));
        world.Add(Toggle("Rain (this scene)", () => HasLighting && SceneLighting.Instance.rainEnabled, v => { SceneLighting.Instance.SetRain(v); Say("Rain " + (v ? "on" : "off")); },
            () => HasLighting && SceneLighting.Instance.rain != null, "(no rain layer)"));
        world.Add(Toggle("Caustics (this scene)", () => HasLighting && SceneLighting.Instance.causticsEnabled, v => { SceneLighting.Instance.SetCaustics(v); Say("Caustics " + (v ? "on" : "off")); },
            () => HasLighting && SceneLighting.Instance.HasCaustics, "(no caustics)"));
        world.Add(Act("Restart scene", RestartScene, () => !TravelService.IsTraveling));
        tabs[4] = world;
        tabs[5] = new List<Row>
        {
            Toggle("FPS / frame time", () => AdminCheats.ShowFps, v => { AdminCheats.ShowFps = v; Say("FPS overlay " + (v ? "on" : "off")); }),
            Toggle("Show colliders", () => AdminCheats.ShowColliders, v => { AdminCheats.ShowColliders = v; Say("Collider outlines " + (v ? "on" : "off")); }),
            Toggle("Position / state readout", () => AdminCheats.ShowReadout, v => { AdminCheats.ShowReadout = v; Say("Readout " + (v ? "on" : "off")); }),
        };
    }

    // ---------------- entry actions ----------------

    void Say(string msg)
    {
        LastMessage = msg;
        if (feedbackText == null) return;
        feedbackText.text = msg;
        feedbackUntil = Time.unscaledTime + FeedbackSeconds;
    }

    void Refill()
    {
        if (health != null && health.IsDead) { Say("The player is dead"); return; }
        if (health != null) health.Heal(health.Max);
        if (stamina != null) stamina.Fill();
        if (mana != null) mana.Add(mana.Max);
        Say("HP, stamina and mana refilled");
    }

    void TeleportToSpawn()
    {
        var spawn = SpawnPoint.Find(SpawnPoint.DefaultId);
        if (spawn == null) { Say("No spawn point in this scene"); return; }
        Vector2 pos = spawn.transform.position;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.position = pos; rb.linearVelocity = Vector2.zero; }
        player.transform.position = new Vector3(pos.x, pos.y, player.transform.position.z);
        var follow = FindFirstObjectByType<CameraFollow2D>();
        if (follow != null) follow.SnapToTarget();
        Say("Teleported to the spawn point");
    }

    /// <summary>Applies AdminCheats.Noclip to the player's solid collider; restores the collider it disabled when off.</summary>
    void SyncNoclip()
    {
        if (AdminCheats.Noclip)
        {
            var c = player != null ? player.bodyCollider : null;
            if (c == null || noclipCollider == c) return;
            RestoreNoclip();
            if (c.enabled) { c.enabled = false; noclipCollider = c; }
        }
        else RestoreNoclip();
    }

    void RestoreNoclip()
    {
        if (noclipCollider != null) noclipCollider.enabled = true;
        noclipCollider = null;
    }

    void QueueUltimate()
    {
        pendingUltimate = true;
        Close();
    }

    /// <summary>Runs the queued "Fill mana and activate" once the panel's gate change is over (TryActivate refuses in that
    /// frame and while the gate is held).</summary>
    void RunPendingUltimate()
    {
        if (!pendingUltimate || Time.frameCount <= InputGate.LastChangeFrame) return;
        pendingUltimate = false;
        if (ultimate == null || mana == null) return;
        mana.Add(mana.Max);
        bool ok = ultimate.TryActivate();
        LastMessage = ok ? "Ultimate activated" : "Ultimate refused (cannot act now)";
        if (!ok && health != null)
            DamageNumber.Spawn((Vector2)health.transform.position + Vector2.up * 1.4f, "Ultimate refused", DisabledColor, 0.8f);
    }

    void AddOneOfEach()
    {
        int added = 0;
        foreach (var def in ItemDatabase.All)
            if (Inventory.Count(def.id) < def.maxStack && Inventory.Add(def.id, 1)) added++;
        Say(added > 0 ? "Added 1 of " + added + " item(s)" : "Every item is at its max stack");
    }

    void SetBossHp(float f01)
    {
        if (boss == null) return;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) { Say("The round is over"); return; }
        boss.AdminSetHealth01(f01);
        Say(f01 <= 0f ? "Boss killed" : "Boss HP set to " + Mathf.RoundToInt(f01 * 100f) + "%");
    }

    void ForcePhase2()
    {
        if (boss == null) return;
        SetBossHp(Mathf.Min(boss.Current / boss.Max, boss.phase2Threshold));
        if (boss.IsPhase2) Say("Phase 2 forced");
    }

    void ExposeAll()
    {
        float duration = focus != null ? focus.exposeDuration : 4.5f;
        int n = bossWeakPoints.points != null ? bossWeakPoints.points.Length : 0;
        bossWeakPoints.Expose(n, duration);
        Say("Exposed " + n + " weak point(s) for " + duration.ToString("0.#") + " s");
    }

    void TravelTo(string scene)
    {
        Close();
        if (!TravelService.Travel(scene, SpawnPoint.DefaultId)) LastMessage = "Travel refused";
        else LastMessage = "Traveling to " + scene;
    }

    void SetPause(bool on)
    {
        if (TimeController.Instance == null) return;
        PausedByPanel = on;
        TimeController.Instance.SetPaused(on);
        Say(on ? "Game paused" : "Game resumed");
    }

    void RestartScene()
    {
        Close();
        LastMessage = "Restarting " + TravelService.CurrentScene;
        if (GameManager.Instance != null) GameManager.Instance.Restart();
        else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------------- open / close / input ----------------

    public bool CanOpen => Enabled && !IsOpen && !InputGate.IsBlocked && !TravelService.IsTraveling;

    public bool Open()
    {
        if (!CanOpen) return false;
        FindRefs();
        IsOpen = true;
        openedFrame = Time.frameCount;
        InputGate.Acquire(this);
        if (box != null) box.SetActive(true);
        if (titleText != null) titleText.text = Title;
        if (hintText != null) hintText.text = Hint;
        if (feedbackText != null) feedbackText.text = "";
        SetTab(Tab);
        return true;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (PausedByPanel)
        {
            PausedByPanel = false;
            if (TimeController.Instance != null) TimeController.Instance.SetPaused(false);
        }
        if (box != null) box.SetActive(false);
        InputGate.Release(this);
    }

    public void SetTab(int t)
    {
        Tab = ((t % tabs.Length) + tabs.Length) % tabs.Length;
        savedTab = Tab;
        Selected = -1;
        MoveSelection(1);
        Refresh();
    }

    /// <summary>Moves the highlight to the next selectable row (wraps; skips readouts and greyed rows).</summary>
    public void MoveSelection(int dir)
    {
        var rows = tabs[Tab];
        int n = rows.Count;
        int start = Selected >= 0 ? Selected : dir > 0 ? -1 : 0;
        for (int k = 1; k <= n; k++)
        {
            int i = ((start + dir * k) % n + n) % n;
            if (rows[i].Selectable) { Selected = i; Refresh(); return; }
        }
        Selected = -1;
        Refresh();
    }

    /// <summary>A/D on the selected row: cycles a value or flips a toggle.</summary>
    public void Change(int dir)
    {
        var row = Current;
        if (row == null || row.change == null) return;
        row.change(dir);
        Refresh();
    }

    /// <summary>E/Enter on the selected row: runs an action, or flips a toggle / steps a value forward.</summary>
    public void Activate()
    {
        var row = Current;
        if (row == null) return;
        if (row.activate != null) row.activate();
        else if (row.change != null) row.change(1);
        if (IsOpen) Refresh();
    }

    /// <summary>Selects the row whose label starts with the given text on the current tab (tests and tooling).</summary>
    public bool SelectRow(string label)
    {
        var rows = tabs[Tab];
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].label.StartsWith(label, StringComparison.OrdinalIgnoreCase) && rows[i].Selectable) { Selected = i; Refresh(); return true; }
        return false;
    }

    /// <summary>Displayed value of a row on the current tab, or null.</summary>
    public string RowValue(string label)
    {
        foreach (var r in tabs[Tab])
            if (r.label.StartsWith(label, StringComparison.OrdinalIgnoreCase)) return RowText(r);
        return null;
    }

    Row Current => Selected >= 0 && Selected < tabs[Tab].Count && tabs[Tab][Selected].Selectable ? tabs[Tab][Selected] : null;

    string RowText(Row r)
    {
        bool on = r.info || r.enabled == null || r.enabled();
        if (!on && r.disabledNote == ArenaOnly && HasBoss) return boss.IsDead ? "(boss defeated)" : boss.IsPhase2 ? "(already phase 2)" : "";
        if (!on && !string.IsNullOrEmpty(r.disabledNote)) return r.disabledNote;
        return r.value != null ? r.value() : "";
    }

    void Update()
    {
        if (!Enabled)
        {
            if (IsOpen) Close();
            RestoreNoclip();
            return;
        }
        FindRefs();
        SyncNoclip();
        RunPendingUltimate();
        if (feedbackText != null && feedbackText.text.Length > 0 && Time.unscaledTime >= feedbackUntil) feedbackText.text = "";

        if (!IsOpen)
        {
            if (toggle.WasPressedThisFrame()) Open();
            return;
        }
        if (openedFrame == Time.frameCount) return;
        if (cancel.WasPressedThisFrame() || toggle.WasPressedThisFrame()) { Close(); return; }
        if (apply.WasPressedThisFrame()) Activate();
        else if (up.WasPressedThisFrame()) MoveSelection(-1);
        else if (down.WasPressedThisFrame()) MoveSelection(1);
        else if (left.WasPressedThisFrame()) Change(-1);
        else if (right.WasPressedThisFrame()) Change(1);
        else if (prevTab.WasPressedThisFrame()) SetTab(Tab - 1);
        else if (nextTab.WasPressedThisFrame()) SetTab(Tab + 1);
        else
            for (int i = 0; i < tabKeys.Length; i++)
                if (tabKeys[i].WasPressedThisFrame()) { SetTab(i); break; }
        if (IsOpen) Refresh();
    }

    void Refresh()
    {
        if (!IsOpen) return;
        // The selected row was greyed out (e.g. the form ended) or a row became selectable: move to the next usable row.
        if (Current == null && tabs[Tab].Exists(r => r.Selectable)) { MoveSelection(1); return; }
        if (tabsText != null)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < TabNames.Length; i++)
            {
                if (i > 0) sb.Append("  ");
                string s = (i + 1) + " " + TabNames[i];
                sb.Append(i == Tab ? "<color=#FFD140>" + s + "</color>" : s);
            }
            tabsText.text = sb.ToString();
        }
        if (rowLabels == null) return;
        var rows = tabs[Tab];
        for (int i = 0; i < rowLabels.Length; i++)
        {
            var label = rowLabels[i];
            var value = rowValues != null && i < rowValues.Length ? rowValues[i] : null;
            bool show = i < rows.Count;
            if (label != null && label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
            if (value != null && value.gameObject.activeSelf != show) value.gameObject.SetActive(show);
            if (!show) continue;
            var r = rows[i];
            bool selected = i == Selected;
            bool on = r.info || r.enabled == null || r.enabled();
            var c = !on ? DisabledColor : r.info ? InfoColor : selected ? SelectedColor : RowColor;
            if (label != null) { label.text = (selected ? ">  " : "    ") + r.label; label.color = c; }
            if (value != null) { value.text = RowText(r); value.color = c; }
        }
    }
}
