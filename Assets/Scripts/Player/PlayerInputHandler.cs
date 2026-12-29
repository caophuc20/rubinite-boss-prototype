using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Player input defined in code (new Input System). WASD/arrows move, left mouse button strike (toward the cursor),
/// right mouse button dash, Space jump, Left Shift focus, E interact, R ultimate (GameManager also reads R, for the restart on the end screen only). Keeps the OS cursor visible and unlocked; it is the aim marker.</summary>
public class PlayerInputHandler : MonoBehaviour
{
    public Vector2 Move { get; private set; }
    public bool FocusHeld { get; private set; }
    public event Action OnDodge;
    public event Action OnStrike;
    public event Action OnJump;
    public event Action OnInteract;
    public event Action OnUltimate;

    InputAction move, dodge, focus, strike, jump, interact, ultimate;
    Camera cam;

    void Awake()
    {
        move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

        dodge = new InputAction("Dodge", InputActionType.Button, "<Mouse>/rightButton");
        focus = new InputAction("Focus", InputActionType.Button, "<Keyboard>/leftShift");
        strike = new InputAction("Strike", InputActionType.Button, "<Mouse>/leftButton");
        jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
        ultimate = new InputAction("Ultimate", InputActionType.Button, "<Keyboard>/r");

        dodge.performed += _ => OnDodge?.Invoke();
        strike.performed += _ => OnStrike?.Invoke();
        jump.performed += _ => OnJump?.Invoke();
        interact.performed += _ => OnInteract?.Invoke();
        ultimate.performed += _ => OnUltimate?.Invoke();
    }

    void OnEnable()
    {
        move.Enable(); dodge.Enable(); focus.Enable(); strike.Enable(); jump.Enable(); interact.Enable(); ultimate.Enable();
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    void OnDisable()
    {
        move.Disable(); dodge.Disable(); focus.Disable(); strike.Disable(); jump.Disable(); interact.Disable(); ultimate.Disable();
        Move = Vector2.zero;
        FocusHeld = false;
    }

    void OnDestroy()
    {
        move?.Dispose(); dodge?.Dispose(); focus?.Dispose(); strike?.Dispose(); jump?.Dispose(); interact?.Dispose(); ultimate?.Dispose();
    }

    void Update()
    {
        Vector2 m = move.ReadValue<Vector2>();
        Move = m.sqrMagnitude > 1f ? m.normalized : m;
        FocusHeld = focus.IsPressed();
    }

    /// <summary>Unit direction from origin (world) to the mouse cursor in world space. Returns fallback when there is
    /// no mouse or camera, or the cursor is within 0.1 units of the origin.</summary>
    public Vector2 AimDirection(Vector2 origin, Vector2 fallback)
    {
        var mouse = Mouse.current;
        if (mouse == null) return fallback;
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
        if (cam == null) return fallback;
        Vector2 screen = mouse.position.ReadValue();
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        Vector2 d = (Vector2)world - origin;
        return d.sqrMagnitude < 0.01f ? fallback : d.normalized;
    }
}
