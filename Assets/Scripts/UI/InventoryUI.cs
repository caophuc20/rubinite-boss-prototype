using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Inventory panel (I or Tab): a 4x3 slot grid, WASD/arrows select, E/Enter uses, Esc/I closes. The game is paused and
/// player actions are blocked while it is open. Refused while another panel holds the InputGate, during travel, when the
/// player is dead or the arena round is over. Also owns the quick-use keys (1 Healing Draught, 2 Stamina Tonic,
/// 3 Mana Potion), active under the same conditions while the panel is closed.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    public GameObject box;
    public Text titleText;
    public Image[] slotBgs;
    public Text[] slotNames;
    public Text[] slotCounts;
    public Text descText;
    public Text feedbackText;
    public Text hintText;
    [Header("Player")]
    public PlayerHealth health;
    public PlayerStamina stamina;
    public PlayerMana mana;

    public const int Columns = 4;
    public const string Hint = "[WASD] Select   [E] Use   [Esc/I] Close";
    const float FeedbackSeconds = 1.5f;

    static readonly Color SlotColor = new Color(0.18f, 0.18f, 0.22f, 0.95f);
    static readonly Color SelectedColor = new Color(1f, 0.82f, 0.25f, 0.9f);
    static readonly Color EmptyColor = new Color(0.12f, 0.12f, 0.12f, 0.8f);
    static readonly Color TextColor = new Color(0.92f, 0.92f, 0.95f, 1f);
    static readonly Color SelectedTextColor = new Color(0.1f, 0.08f, 0.04f, 1f);
    static readonly Color UsedColor = new Color(0.5f, 1f, 0.55f, 1f);
    static readonly Color NotUsedColor = new Color(0.8f, 0.8f, 0.85f, 1f);

    public bool IsOpen { get; private set; }
    /// <summary>Index into Inventory.Stacks, or -1 when the inventory is empty.</summary>
    public int Selected { get; private set; } = -1;
    public string LastMessage { get; private set; }

    InputAction toggle, up, down, left, right, use, cancel, quick1, quick2, quick3;
    int openedFrame = -1;
    float feedbackUntil;

    public bool CanOpen => !IsOpen && !InputGate.IsBlocked && !TravelService.IsTraveling && (health == null || !health.IsDead)
        && (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing);

    static InputAction Button(string name, params string[] paths)
    {
        var a = new InputAction(name, InputActionType.Button, paths[0]);
        for (int i = 1; i < paths.Length; i++) a.AddBinding(paths[i]);
        return a;
    }

    void Awake()
    {
        Instance = this;
        toggle = Button("InventoryToggle", "<Keyboard>/i", "<Keyboard>/tab");
        up = Button("InventoryUp", "<Keyboard>/w", "<Keyboard>/upArrow");
        down = Button("InventoryDown", "<Keyboard>/s", "<Keyboard>/downArrow");
        left = Button("InventoryLeft", "<Keyboard>/a", "<Keyboard>/leftArrow");
        right = Button("InventoryRight", "<Keyboard>/d", "<Keyboard>/rightArrow");
        use = Button("InventoryUse", "<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter");
        cancel = Button("InventoryCancel", "<Keyboard>/escape");
        quick1 = Button("QuickUse1", "<Keyboard>/1", "<Keyboard>/numpad1");
        quick2 = Button("QuickUse2", "<Keyboard>/2", "<Keyboard>/numpad2");
        quick3 = Button("QuickUse3", "<Keyboard>/3", "<Keyboard>/numpad3");
        if (health == null) health = FindFirstObjectByType<PlayerHealth>();
        if (stamina == null && health != null) stamina = health.GetComponent<PlayerStamina>();
        if (mana == null && health != null) mana = health.GetComponent<PlayerMana>();
        if (box != null) box.SetActive(false);
        Inventory.OnChanged += Refresh;
    }

    InputAction[] AllActions => new[] { toggle, up, down, left, right, use, cancel, quick1, quick2, quick3 };

    void OnEnable() { foreach (var a in AllActions) a.Enable(); }

    void OnDisable()
    {
        foreach (var a in AllActions) a.Disable();
        if (IsOpen) Close();
    }

    void OnDestroy()
    {
        Inventory.OnChanged -= Refresh;
        foreach (var a in AllActions) a?.Dispose();
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (feedbackText != null && feedbackText.text.Length > 0 && Time.unscaledTime >= feedbackUntil) feedbackText.text = "";
        if (!IsOpen)
        {
            if (toggle.WasPressedThisFrame()) Open();
            else if (quick1.WasPressedThisFrame()) QuickUse(ItemDatabase.HealingDraught);
            else if (quick2.WasPressedThisFrame()) QuickUse(ItemDatabase.StaminaTonic);
            else if (quick3.WasPressedThisFrame()) QuickUse(ItemDatabase.ManaPotion);
            return;
        }
        if (openedFrame == Time.frameCount) return;
        if (cancel.WasPressedThisFrame() || toggle.WasPressedThisFrame()) Close();
        else if (use.WasPressedThisFrame()) UseSelected();
        else if (up.WasPressedThisFrame()) Move(-Columns);
        else if (down.WasPressedThisFrame()) Move(Columns);
        else if (left.WasPressedThisFrame()) Move(-1);
        else if (right.WasPressedThisFrame()) Move(1);
    }

    public bool Open()
    {
        if (!CanOpen) return false;
        IsOpen = true;
        openedFrame = Time.frameCount;
        InputGate.Acquire(this);
        if (TimeController.Instance != null) TimeController.Instance.SetPaused(true);
        Selected = Inventory.Stacks.Count > 0 ? Mathf.Clamp(Selected, 0, Inventory.Stacks.Count - 1) : -1;
        if (box != null) box.SetActive(true);
        if (titleText != null) titleText.text = "INVENTORY";
        if (hintText != null) hintText.text = Hint;
        if (feedbackText != null) feedbackText.text = "";
        Refresh();
        return true;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (box != null) box.SetActive(false);
        InputGate.Release(this);
        if (TimeController.Instance != null) TimeController.Instance.SetPaused(false);
    }

    /// <summary>Moves the highlight by delta slots, clamped to the filled slots.</summary>
    public void Move(int delta)
    {
        int n = Inventory.Stacks.Count;
        if (n == 0) { Selected = -1; Refresh(); return; }
        int next = Selected + delta;
        if (next >= 0 && next < n) Selected = next;
        Refresh();
    }

    /// <summary>Uses the highlighted item (panel open). Returns true when an item was consumed.</summary>
    public bool UseSelected()
    {
        if (!IsOpen || Selected < 0 || Selected >= Inventory.Stacks.Count) return false;
        bool ok = Inventory.TryUse(Inventory.Stacks[Selected].def.id, health, stamina, mana, out string msg);
        ShowFeedback(msg);
        Refresh();
        return ok;
    }

    /// <summary>Quick use from the field (1/2/3). Shows the result as floating text above the player.</summary>
    public bool QuickUse(string id)
    {
        if (!CanOpen) return false;
        bool ok = Inventory.TryUse(id, health, stamina, mana, out string msg);
        LastMessage = msg;
        if (health != null)
            DamageNumber.Spawn((Vector2)health.transform.position + Vector2.up * 1.4f, msg, ok ? UsedColor : NotUsedColor, 0.8f);
        return ok;
    }

    void ShowFeedback(string msg)
    {
        LastMessage = msg;
        if (feedbackText == null) return;
        feedbackText.text = msg;
        feedbackUntil = Time.unscaledTime + FeedbackSeconds;
    }

    void Refresh()
    {
        var stacks = Inventory.Stacks;
        if (Selected >= stacks.Count) Selected = stacks.Count - 1;
        if (Selected < 0 && stacks.Count > 0 && IsOpen) Selected = 0;
        if (slotBgs == null) return;
        for (int i = 0; i < slotBgs.Length; i++)
        {
            bool filled = i < stacks.Count;
            bool selected = filled && i == Selected;
            if (slotBgs[i] != null) slotBgs[i].color = selected ? SelectedColor : filled ? SlotColor : EmptyColor;
            var c = selected ? SelectedTextColor : TextColor;
            if (slotNames != null && i < slotNames.Length && slotNames[i] != null)
            {
                slotNames[i].text = filled ? stacks[i].def.name : "";
                slotNames[i].color = c;
            }
            if (slotCounts != null && i < slotCounts.Length && slotCounts[i] != null)
            {
                slotCounts[i].text = filled ? "x" + stacks[i].count : "";
                slotCounts[i].color = c;
            }
        }
        if (descText != null) descText.text = Selected >= 0 && Selected < stacks.Count ? stacks[Selected].def.description : "Empty";
    }
}
