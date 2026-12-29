using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// A human hand shown instead of the controller. The grip closes the middle, ring and little finger and the thumb,
/// the trigger bends the index finger. The hand stops at walls, tables and other furniture instead of going through
/// them (only the picture stops; pointing and grabbing still follow the real controller).
/// </summary>
public class HandVisual : MonoBehaviour
{
    [Serializable]
    public class Finger
    {
        public Transform[] joints;
        [Tooltip("Bend of each joint with the finger closed (degrees).")]
        public float closed = 70f;
        [Tooltip("Bend of each joint with the hand at rest.")]
        public float rest = 12f;
        public bool usesTrigger;
        [HideInInspector] public Quaternion[] straight;
    }

    [SerializeField] Finger[] fingers;
    [SerializeField] InputActionReference grip;
    [SerializeField] InputActionReference trigger;
    [SerializeField] float fingerSpeed = 14f;

    [Header("Collision")]
    [Tooltip("Middle of the palm, in this object's space.")]
    [SerializeField] Vector3 palm;
    [SerializeField] float palmRadius = 0.035f;
    [Tooltip("Further from the controller than this the hand jumps back to it.")]
    [SerializeField] float maxLag = 0.45f;

    static readonly RaycastHit[] Hits = new RaycastHit[16];

    Transform controller;
    Vector3 restPosition;   // pose under the controller
    Quaternion restRotation;
    Vector3 lastPalm;       // in the rig's space, so teleporting and turning do not count as hand movement
    float gripValue, triggerValue;

    void Awake()
    {
        controller = transform.parent;
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
        foreach (var f in fingers)
        {
            f.straight = new Quaternion[f.joints.Length];
            for (int i = 0; i < f.joints.Length; i++) f.straight[i] = f.joints[i].localRotation;
        }
    }

    void OnEnable() => lastPalm = ToRig(controller.TransformPoint(restPosition + restRotation * palm));

    void LateUpdate()
    {
        float k = 1f - Mathf.Exp(-fingerSpeed * Time.deltaTime);
        gripValue = Mathf.Lerp(gripValue, Read(grip), k);
        triggerValue = Mathf.Lerp(triggerValue, Read(trigger), k);
        foreach (var f in fingers)
        {
            float bend = Mathf.Lerp(f.rest, f.closed, f.usesTrigger ? triggerValue : gripValue);
            for (int i = 0; i < f.joints.Length; i++) f.joints[i].localRotation = f.straight[i] * Quaternion.Euler(bend, 0f, 0f);
        }

        Quaternion rotation = controller.rotation * restRotation;
        Vector3 target = controller.TransformPoint(restPosition + restRotation * palm);
        Vector3 from = controller.parent != null ? controller.parent.TransformPoint(lastPalm) : lastPalm;
        Vector3 at = (target - from).sqrMagnitude > maxLag * maxLag ? target : Slide(from, target);
        lastPalm = ToRig(at);
        transform.SetPositionAndRotation(at - rotation * palm, rotation);
    }

    Vector3 ToRig(Vector3 world) => controller.parent != null ? controller.parent.InverseTransformPoint(world) : world;

    static float Read(InputActionReference action) => action != null && action.action != null ? Mathf.Clamp01(action.action.ReadValue<float>()) : 0f;

    /// <summary>Moves the palm towards the target, stopping at solid things and sliding along them.</summary>
    Vector3 Slide(Vector3 from, Vector3 to)
    {
        const float skin = 0.003f;
        for (int pass = 0; pass < 3; pass++)
        {
            Vector3 move = to - from;
            float length = move.magnitude;
            if (length < 1e-5f) return from;
            if (!Blocked(from, move / length, length + skin, out var hit)) return to;
            from += move / length * Mathf.Max(0f, hit.distance - skin);
            to = from + Vector3.ProjectOnPlane(to - from, hit.normal);
        }
        return from;
    }

    bool Blocked(Vector3 from, Vector3 direction, float length, out RaycastHit nearest)
    {
        nearest = default;
        float best = float.PositiveInfinity;
        int n = Physics.SphereCastNonAlloc(from, palmRadius, direction, Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = Hits[i];
            if (h.distance <= 0f || h.distance >= best) continue; // 0 = already touching at the start
            if (h.collider is CharacterController || h.collider.attachedRigidbody != null) continue; // the player, things to pick up
            if (h.collider.GetComponentInParent<XRBaseInteractable>() is XRBaseInteractable i2 && !(i2 is UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable)) continue; // buttons, levers
            best = h.distance;
            nearest = h;
        }
        return best < float.PositiveInfinity;
    }
}
