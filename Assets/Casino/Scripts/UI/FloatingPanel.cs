using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Semi-transparent text panel that floats in front of the headset and lazily follows the view.
/// Used for win pop-ups (auto-hide after a few seconds) and for rule sheets that the player closes
/// with the left controller's primary button (X).
/// </summary>
public class FloatingPanel : MonoBehaviour
{
    [SerializeField] TMP_Text label;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform head;
    [SerializeField] float distance = 0.9f;
    [Tooltip("Height relative to the eyes.")]
    [SerializeField] float heightOffset = -0.12f;
    [SerializeField] float followSpeed = 3f;
    [Tooltip("Close the panel with the left controller's primary button (X).")]
    [SerializeField] bool closeWithLeftPrimary;
    [SerializeField] string closeHint = "<size=75%><color=#B0B0B0>Naciśnij X na lewym kontrolerze, aby zamknąć</color></size>";

    /// <summary>Raised when the panel hides, either by timeout or by the close button.</summary>
    public event Action Closed;

    public bool IsVisible { get; private set; }

    InputAction closeAction;
    float hideAt = float.PositiveInfinity;

    void Awake()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (closeWithLeftPrimary)
        {
            closeAction = new InputAction("Close Panel", InputActionType.Button);
            closeAction.AddBinding("<XRController>{LeftHand}/primaryButton");
            closeAction.AddBinding("<Keyboard>/x"); // desktop testing / device simulator
        }
        SetChildrenActive(false);
    }

    void OnEnable() => closeAction?.Enable();
    void OnDisable() => closeAction?.Disable();
    void OnDestroy() => closeAction?.Dispose();

    /// <summary>Shows the text; hides itself after <paramref name="seconds"/> (0 = until closed).</summary>
    public void Show(string text, float seconds = 0f)
    {
        if (label != null) label.text = closeWithLeftPrimary ? text + "\n\n" + closeHint : text;
        hideAt = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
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

    void Update()
    {
        if (!IsVisible) return;
        if (Time.time >= hideAt) Hide();
        else if (closeAction != null && closeAction.WasPressedThisFrame()) Hide();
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
