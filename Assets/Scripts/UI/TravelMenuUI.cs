using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Map travel list (M, or E at a portal). Usable at any time, including mid boss fight. Choosing a row travels
/// immediately (no confirm step). The game is paused and player actions are blocked while the list is open.
/// </summary>
public class TravelMenuUI : MonoBehaviour
{
    public static TravelMenuUI Instance { get; private set; }

    public GameObject box;
    public Text titleText;
    public Text[] rows;
    public Text hintText;

    public const string Hint = "[W/S] Select   [E] Travel   [Esc/M] Close";

    static readonly Color RowColor = new Color(0.92f, 0.92f, 0.95f, 1f);
    static readonly Color SelectedColor = new Color(1f, 0.82f, 0.25f, 1f);
    static readonly Color HereColor = new Color(0.55f, 0.75f, 0.6f, 1f);
    static readonly Color DisabledColor = new Color(0.42f, 0.42f, 0.45f, 1f);

    public bool IsOpen { get; private set; }
    /// <summary>Index into TravelService.Maps, or -1 when no entry can be chosen.</summary>
    public int Selected { get; private set; } = -1;
    public string SelectedScene => Selected >= 0 ? TravelService.Maps[Selected].scene : null;

    InputAction toggle, up, down, confirm, cancel;
    int openedFrame = -1;
    string preselectScene, preselectSpawnId;

    void Awake()
    {
        Instance = this;
        toggle = new InputAction("MapToggle", InputActionType.Button, "<Keyboard>/m");
        up = new InputAction("MapUp", InputActionType.Button, "<Keyboard>/w");
        up.AddBinding("<Keyboard>/upArrow");
        down = new InputAction("MapDown", InputActionType.Button, "<Keyboard>/s");
        down.AddBinding("<Keyboard>/downArrow");
        confirm = new InputAction("MapConfirm", InputActionType.Button, "<Keyboard>/e");
        confirm.AddBinding("<Keyboard>/enter");
        confirm.AddBinding("<Keyboard>/numpadEnter");
        confirm.AddBinding("<Keyboard>/space");
        cancel = new InputAction("MapCancel", InputActionType.Button, "<Keyboard>/escape");
        if (box != null) box.SetActive(false);
    }

    void OnEnable() { toggle.Enable(); up.Enable(); down.Enable(); confirm.Enable(); cancel.Enable(); }

    void OnDisable()
    {
        toggle.Disable(); up.Disable(); down.Disable(); confirm.Disable(); cancel.Disable();
        if (IsOpen) Close();
    }

    void OnDestroy()
    {
        toggle?.Dispose(); up?.Dispose(); down?.Dispose(); confirm?.Dispose(); cancel?.Dispose();
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!IsOpen)
        {
            if (toggle.WasPressedThisFrame()) OpenList();
            return;
        }
        if (openedFrame == Time.frameCount) return;
        if (cancel.WasPressedThisFrame() || toggle.WasPressedThisFrame()) Close();
        else if (confirm.WasPressedThisFrame()) Confirm();
        else if (up.WasPressedThisFrame()) Step(-1);
        else if (down.WasPressedThisFrame()) Step(1);
    }

    static bool Selectable(int i)
    {
        var m = TravelService.Maps[i];
        return m.scene != TravelService.CurrentScene && TravelService.CanLoad(m.scene);
    }

    /// <summary>Opens the list (optionally with a portal's destination preselected and its arrival spawn id).</summary>
    public bool OpenList(string preselectScene = null, string preselectSpawnId = null)
    {
        if (IsOpen || InputGate.IsBlocked || TravelService.IsTraveling) return false;
        IsOpen = true;
        openedFrame = Time.frameCount;
        this.preselectScene = preselectScene;
        this.preselectSpawnId = preselectSpawnId;
        InputGate.Acquire(this);
        if (TimeController.Instance != null) TimeController.Instance.SetPaused(true);

        Selected = -1;
        var maps = TravelService.Maps;
        for (int i = 0; i < maps.Count; i++)
            if (maps[i].scene == preselectScene && Selectable(i)) { Selected = i; break; }
        if (Selected < 0)
            for (int i = 0; i < maps.Count; i++)
                if (Selectable(i)) { Selected = i; break; }

        if (box != null) box.SetActive(true);
        if (titleText != null) titleText.text = "MAP TRAVEL";
        if (hintText != null) hintText.text = Hint;
        Refresh();
        return true;
    }

    void Step(int dir)
    {
        var maps = TravelService.Maps;
        if (Selected < 0) return;
        for (int n = 1; n <= maps.Count; n++)
        {
            int i = ((Selected + dir * n) % maps.Count + maps.Count) % maps.Count;
            if (Selectable(i)) { Selected = i; break; }
        }
        Refresh();
    }

    void Refresh()
    {
        if (rows == null) return;
        var maps = TravelService.Maps;
        string current = TravelService.CurrentScene;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (row == null) continue;
            if (i >= maps.Count) { row.gameObject.SetActive(false); continue; }
            row.gameObject.SetActive(true);
            var m = maps[i];
            bool here = m.scene == current;
            bool loadable = TravelService.CanLoad(m.scene);
            bool selected = i == Selected;
            row.text = (selected ? ">  " : "    ") + m.label + (here ? "   (you are here)" : "");
            row.color = here ? HereColor : !loadable ? DisabledColor : selected ? SelectedColor : RowColor;
        }
    }

    /// <summary>Travels to the selected entry right away (closes the menu first).</summary>
    public bool Confirm()
    {
        if (!IsOpen || Selected < 0) return false;
        string scene = SelectedScene;
        string spawn = scene == preselectScene && !string.IsNullOrEmpty(preselectSpawnId) ? preselectSpawnId : ArrivalFor(scene);
        Close();
        return TravelService.Travel(scene, spawn);
    }

    static string ArrivalFor(string scene)
    {
        if (scene == "Village") return TravelService.CurrentScene == "SakuraFalls" ? "FromSakura" : "FromArena";
        if (scene == "BossArena") return "FromVillage";
        if (scene == "SakuraFalls") return "FromVillage";
        return SpawnPoint.DefaultId;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (box != null) box.SetActive(false);
        InputGate.Release(this);
        if (TimeController.Instance != null) TimeController.Instance.SetPaused(false);
    }
}
