using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// Semi-transparent text panel that floats in front of the headset and lazily follows the view.
/// Used for win pop-ups (auto-hide after a few seconds) and for rule sheets / summaries that the player
/// closes with any button on either controller, so it works on every headset (Quest, Pico, Index, Vive wands,
/// Windows Mixed Reality): the bindings use the generic XR usages, not one vendor's button names.
/// </summary>
public class FloatingPanel : MonoBehaviour
{
    const string CloseHint = "<size=75%><color=#B0B0B0>Naciśnij dowolny przycisk na kontrolerze, aby zamknąć</color></size>";

    // Generic XR usages (every OpenXR controller profile maps its buttons to some of these) plus the
    // control names of the common profiles, for devices that do not report usages.
    static readonly string[] CloseBindings =
    {
        "<XRController>{PrimaryButton}", "<XRController>{SecondaryButton}",
        "<XRController>{TriggerButton}", "<XRController>{GripButton}",
        "<XRController>{MenuButton}", "<XRController>{Primary2DAxisClick}", "<XRController>{Secondary2DAxisClick}",
        "<XRController>/primaryButton", "<XRController>/secondaryButton",
        "<XRController>/triggerPressed", "<XRController>/gripPressed", "<XRController>/menu",
        "<XRController>/thumbstickClicked", "<XRController>/trackpadClicked", "<XRController>/touchpadClicked",
        "<Keyboard>/x", "<Keyboard>/escape", // desktop testing / device simulator
    };

    [SerializeField] TMP_Text label;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform head;
    [SerializeField] float distance = 0.9f;
    [Tooltip("Height relative to the eyes.")]
    [SerializeField] float heightOffset = -0.12f;
    [SerializeField] float followSpeed = 3f;
    [Tooltip("The player can close the panel with any controller button.")]
    [FormerlySerializedAs("closeWithLeftPrimary")]
    [SerializeField] bool closable;
    [Tooltip("Presses this soon after the panel appears are ignored (the press that opened it, a button held down).")]
    [SerializeField] float closeDelay = 0.5f;

    /// <summary>Raised when the panel hides, either by timeout or by the close button.</summary>
    public event Action Closed;

    public bool IsVisible { get; private set; }

    InputAction closeAction;
    float hideAt = float.PositiveInfinity;
    float shownAt;

    void Awake()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (closable)
        {
            closeAction = AnyButtonAction();
        }
        SetChildrenActive(false);
    }

    /// <summary>An action that fires for any controller button. The caller enables and disposes it.</summary>
    public static InputAction AnyButtonAction()
    {
        // Pass-through: every control fires on its own, so a second button works while another is held.
        var action = new InputAction("Any Button", InputActionType.PassThrough);
        foreach (var path in CloseBindings) action.AddBinding(path);
        return action;
    }

    void OnEnable()
    {
        if (closeAction == null) return;
        closeAction.performed += OnClosePressed;
        closeAction.Enable();
    }

    void OnDisable()
    {
        if (closeAction == null) return;
        closeAction.performed -= OnClosePressed;
        closeAction.Disable();
    }

    void OnDestroy() => closeAction?.Dispose();

    /// <summary>Shows the text; hides itself after <paramref name="seconds"/> (0 = until closed).</summary>
    public void Show(string text, float seconds = 0f)
    {
        if (label != null) label.text = closable ? text + "\n\n" + CloseHint : text;
        hideAt = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
        shownAt = Time.time;
        if (!IsVisible) SnapToView();
        IsVisible = true;
        SetChildrenActive(true);
    }

    public void Hide()
    {
        if (!IsVisible) return;
        IsVisible = false;
        SetChildrenActive(false);
        Closed?.Invoke();
    }

    void OnClosePressed(InputAction.CallbackContext ctx)
    {
        if (!IsVisible || Time.time - shownAt < closeDelay) return;
        if (!ctx.ReadValueAsButton()) return; // the press, not the release
        Hide();
    }

    void Update()
    {
        if (IsVisible && Time.time >= hideAt) Hide();
    }

    void LateUpdate()
    {
        if (!IsVisible || head == null) return;
        transform.position = Vector3.Lerp(transform.position, TargetPosition(), 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        FaceHead();
    }

    void SnapToView()
    {
        if (head == null) return;
        transform.position = TargetPosition();
        FaceHead();
    }

    Vector3 TargetPosition()
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        return head.position + forward.normalized * distance + Vector3.up * heightOffset;
    }

    // +Z points away from the head, so the text (at local -Z) faces the player.
    void FaceHead()
    {
        Vector3 away = transform.position - head.position;
        if (away.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    void SetChildrenActive(bool active)
    {
        foreach (Transform child in transform) child.gameObject.SetActive(active);
    }
}
