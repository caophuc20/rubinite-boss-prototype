using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Keyboard input defined in code (new Input System). WASD/arrows move, Space dodge, Left Shift focus, J strike, E interact.</summary>
public class PlayerInputHandler : MonoBehaviour
{
    public Vector2 Move { get; private set; }
    public bool FocusHeld { get; private set; }
    public event Action OnDodge;
    public event Action OnStrike;
    public event Action OnInteract;

    InputAction move, dodge, focus, strike, interact;

    void Awake()
    {
        move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

        dodge = new InputAction("Dodge", InputActionType.Button, "<Keyboard>/space");
        focus = new InputAction("Focus", InputActionType.Button, "<Keyboard>/leftShift");
        strike = new InputAction("Strike", InputActionType.Button, "<Keyboard>/j");
        interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");

        dodge.performed += _ => OnDodge?.Invoke();
        strike.performed += _ => OnStrike?.Invoke();
        interact.performed += _ => OnInteract?.Invoke();
    }

    void OnEnable()
    {
        move.Enable(); dodge.Enable(); focus.Enable(); strike.Enable(); interact.Enable();
    }

    void OnDisable()
    {
        move.Disable(); dodge.Disable(); focus.Disable(); strike.Disable(); interact.Disable();
        Move = Vector2.zero;
        FocusHeld = false;
    }

    void OnDestroy()
    {
        move?.Dispose(); dodge?.Dispose(); focus?.Dispose(); strike?.Dispose(); interact?.Dispose();
    }

    void Update()
    {
        Vector2 m = move.ReadValue<Vector2>();
        Move = m.sqrMagnitude > 1f ? m.normalized : m;
        FocusHeld = focus.IsPressed();
    }
}
