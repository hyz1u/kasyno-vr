using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Generic VR push button: poke it or point and pull the trigger (the grip works too), then <see cref="onPressed"/> fires.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class PressButton : MonoBehaviour
{
    public UnityEvent onPressed;
    [Tooltip("Visual part that moves down when pressed.")]
    [SerializeField] Transform buttonCap;
    [SerializeField] float pressDepth = 0.01f;
    [SerializeField] float pressTime = 0.15f;

    XRSimpleInteractable interactable;
    Vector3 capRestPosition;
    float pressedUntil;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        if (buttonCap != null) capRestPosition = buttonCap.localPosition;
    }

    void OnEnable()
    {
        interactable.selectEntered.AddListener(OnSelect);
        interactable.activated.AddListener(OnTrigger);
    }

    void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnSelect);
        interactable.activated.RemoveListener(OnTrigger);
    }

    void OnSelect(SelectEnterEventArgs args) => Press();

    // The trigger while pointing; already pressed when it is being held with the grip or poked.
    void OnTrigger(ActivateEventArgs args) { if (!interactable.isSelected) Press(); }

    void Press()
    {
        pressedUntil = Time.time + pressTime;
        onPressed?.Invoke();
    }

    void Update()
    {
        if (buttonCap == null) return;
        float depth = Time.time < pressedUntil ? pressDepth : 0f;
        buttonCap.localPosition = capRestPosition - Vector3.up * depth;
    }
}
