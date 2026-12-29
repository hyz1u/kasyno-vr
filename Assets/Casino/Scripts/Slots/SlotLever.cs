using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// The pull lever of a slot machine. Grab it (or point at it) with the grip button and pull the hand down: the lever
/// follows, and once it is far enough down the machine spins. One spin per pull; let go and it swings back up.
/// Local space of this object: Y up, -Z towards the player; <see cref="arm"/> turns around X.
/// </summary>
public class SlotLever : XRBaseInteractable
{
    [Header("Lever")]
    [SerializeField] SlotMachine machine;
    [SerializeField] Transform arm;
    [SerializeField] Renderer ball;
    [SerializeField] float armLength = 0.3f;
    [SerializeField] float maxAngle = 75f;
    [Tooltip("The machine spins when the lever is pulled this far.")]
    [SerializeField] float spinAngle = 58f;
    [SerializeField] float returnSpeed = 220f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    MaterialPropertyBlock block;
    Transform hand;
    Vector3 grabPoint;
    float angle, grabAngle;
    bool spun;

    public float Angle => angle;

    protected override void Awake()
    {
        base.Awake();
        block = new MaterialPropertyBlock();
    }

    // A pull needs a grip: a fingertip only brushing the lever does not take hold of it.
    public override bool IsSelectableBy(IXRSelectInteractor interactor) => base.IsSelectableBy(interactor) && !(interactor is XRPokeInteractor);

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        hand = args.interactorObject.transform;
        grabPoint = transform.InverseTransformPoint(hand.position);
        grabAngle = angle;
        spun = false;
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        hand = null;
    }

    protected override void OnHoverEntered(HoverEnterEventArgs args) { base.OnHoverEntered(args); Highlight(true); }
    protected override void OnHoverExited(HoverExitEventArgs args) { base.OnHoverExited(args); Highlight(isHovered); }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
    {
        base.ProcessInteractable(phase);
        if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic) return;

        if (hand != null)
        {
            // How far the hand went down (and towards the player) since the grab, as travel along the lever's arc.
            Vector3 moved = transform.InverseTransformPoint(hand.position) - grabPoint;
            float pull = -moved.y + Mathf.Max(0f, -moved.z) * 0.5f;
            angle = Mathf.Clamp(grabAngle + pull / armLength * Mathf.Rad2Deg, 0f, maxAngle);
            if (!spun && angle >= spinAngle)
            {
                spun = true;
                if (hand.TryGetComponent<XRBaseInputInteractor>(out var input)) input.SendHapticImpulse(0.6f, 0.12f);
                if (machine != null) machine.TrySpin();
            }
        }
        else if (angle > 0f) angle = Mathf.MoveTowards(angle, 0f, returnSpeed * Time.deltaTime);

        if (arm != null) arm.localRotation = Quaternion.Euler(-angle, 0f, 0f);
    }

    void Highlight(bool on)
    {
        if (ball == null) return;
        if (!on) { ball.SetPropertyBlock(null); return; }
        block.SetColor(BaseColorId, Color.Lerp(ball.sharedMaterial.GetColor(BaseColorId), Color.white, 0.45f));
        ball.SetPropertyBlock(block);
    }
}
