using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// NPC dialogue box (bottom centre) with an optional placeholder menu after the last line.
/// Keyboard only: E/Space/Enter advance, Esc closes. Blocks player actions while open (does not pause).
/// </summary>
public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }

    [Header("Dialogue box")]
    public GameObject box;
    public Text nameText;
    public Text bodyText;
    public Text hintText;
    [Header("Menu box")]
    public GameObject menuBox;
    public Text menuTitleText;
    public Text menuItemsText;
    public Text menuFooterText;
    public Text menuHintText;

    public bool IsOpen { get; private set; }
    public bool InMenu { get; private set; }
    public int LineIndex { get; private set; }
    public DialogueInteractable Speaker { get; private set; }

    InputAction advance, close;
    int openedFrame = -1;

    void Awake()
    {
        Instance = this;
        advance = new InputAction("DialogueAdvance", InputActionType.Button);
        advance.AddBinding("<Keyboard>/e");
        advance.AddBinding("<Keyboard>/space");
        advance.AddBinding("<Keyboard>/enter");
        advance.AddBinding("<Keyboard>/numpadEnter");
        close = new InputAction("DialogueClose", InputActionType.Button, "<Keyboard>/escape");
        Hide();
    }

    void OnEnable() { advance.Enable(); close.Enable(); }

    void OnDisable()
    {
        advance.Disable(); close.Disable();
        if (IsOpen) Close();
    }

    void OnDestroy()
    {
        advance?.Dispose(); close?.Dispose();
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!IsOpen || openedFrame == Time.frameCount) return;
        if (close.WasPressedThisFrame()) Close();
        else if (advance.WasPressedThisFrame()) Advance();
    }

    public void Open(DialogueInteractable speaker)
    {
        if (IsOpen || speaker == null) return;
        Speaker = speaker;
        IsOpen = true;
        InMenu = false;
        openedFrame = Time.frameCount;
        InputGate.Acquire(this);
        LineIndex = -1;
        Advance();
    }

    /// <summary>Next line; after the last line shows the menu (if any), else closes. In the menu it closes.</summary>
    public void Advance()
    {
        if (!IsOpen) return;
        if (InMenu) { Close(); return; }
        LineIndex++;
        var lines = Speaker.lines ?? new string[0];
        if (LineIndex >= lines.Length)
        {
            if (Speaker.hasMenu) ShowMenu();
            else Close();
            return;
        }
        if (box != null) box.SetActive(true);
        if (menuBox != null) menuBox.SetActive(false);
        if (nameText != null) nameText.text = Speaker.speakerName;
        if (bodyText != null) bodyText.text = lines[LineIndex];
        if (hintText != null)
        {
            bool last = LineIndex == lines.Length - 1 && !Speaker.hasMenu;
            hintText.text = last ? "[E/Space] Close" : "[E/Space] Next   [Esc] Close";
        }
    }

    void ShowMenu()
    {
        InMenu = true;
        if (box != null) box.SetActive(false);
        if (menuBox != null) menuBox.SetActive(true);
        if (menuTitleText != null) menuTitleText.text = Speaker.menuTitle;
        if (menuItemsText != null)
        {
            var sb = new System.Text.StringBuilder();
            if (Speaker.menuItems != null)
                foreach (var item in Speaker.menuItems) sb.Append("-  ").Append(item).Append('\n');
            menuItemsText.text = sb.ToString().TrimEnd('\n');
        }
        if (menuFooterText != null) menuFooterText.text = Speaker.menuFooter;
        if (menuHintText != null) menuHintText.text = "[E/Esc] Close";
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        InMenu = false;
        Speaker = null;
        Hide();
        InputGate.Release(this);
    }

    void Hide()
    {
        if (box != null) box.SetActive(false);
        if (menuBox != null) menuBox.SetActive(false);
    }
}
