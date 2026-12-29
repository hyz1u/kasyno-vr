using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Grabbable sponge. Dip it in the sink water to wet it, then rub it over a plate
/// to clean it; moving the plate against the sponge works too. Both hands feel the scrubbing. Dropped somewhere, it
/// returns to its place by the sink. Needs a trigger collider (slightly bigger than the solid one)
/// to detect plates and the water.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Sponge : MonoBehaviour
{
    [Tooltip("Dirt removed per metre of movement between the sponge and the plate.")]
    [SerializeField] float scrubPerMetre = 0.8f;
    [Tooltip("Sponge must move at least this fast (m/s) to scrub.")]
    [SerializeField] float minScrubSpeed = 0.05f;
    [Tooltip("Faster movement doesn't scrub faster (stops instant cleaning when the sponge snaps into the hand).")]
    [SerializeField] float maxScrubSpeed = 1.2f;
    [SerializeField] bool requireWater = true;
    [Tooltip("How long (s) the sponge stays wet after leaving the water.")]
    [SerializeField] float wetDuration = 60f;

    [Header("Lost sponge")]
    [Tooltip("Lying this far below or away from its place, the sponge goes back there...")]
    [SerializeField] float lostBelow = 0.4f;
    [SerializeField] float lostDistance = 1.2f;
    [Tooltip("...after this many seconds.")]
    [SerializeField] float returnDelay = 2f;

    [Header("Look")]
    [SerializeField] Renderer spongeRenderer;
    [SerializeField] Color dryColor = new Color(1f, 0.85f, 0.25f);
    [SerializeField] Color wetColor = new Color(0.75f, 0.58f, 0.10f);

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    MaterialPropertyBlock block;
    MaterialPropertyBlock Block => block ??= new MaterialPropertyBlock();
    XRGrabInteractable grab;
    Rigidbody body;
    Vector3 homePosition;
    Quaternion homeRotation;
    float lostSince = -1f;

    Plate touching, lastPlate; // the plate under the sponge now, and in the previous frame
    float touchedAt = -1f;
    Vector3 lastOnPlate;       // the sponge in that plate's space
    float speed, nextPulse;
    float wetUntil = -1f;

    public bool IsWet => !requireWater || Time.time < wetUntil;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        homePosition = transform.position;
        homeRotation = transform.rotation;
    }

    void Update()
    {
        ScrubPlate();
        ReturnWhenLost();

        if (spongeRenderer != null)
        {
            float wet = requireWater ? Mathf.Clamp01((wetUntil - Time.time) / wetDuration) : 1f;
            spongeRenderer.GetPropertyBlock(Block);
            Block.SetColor(BaseColorId, Color.Lerp(dryColor, wetColor, wet));
            spongeRenderer.SetPropertyBlock(Block);
        }
    }

    void OnTriggerStay(Collider other)
    {
        if (other.GetComponentInParent<SinkWater>() != null)
        {
            wetUntil = Time.time + wetDuration;
            return;
        }

        var plate = other.GetComponentInParent<Plate>();
        if (plate == null) return;
        touching = plate;
        touchedAt = Time.time;
    }

    // Measured in the plate's space, so rubbing with either hand counts, held (kinematic) or not.
    void ScrubPlate()
    {
        var plate = Time.time - touchedAt < 0.1f ? touching : null;
        if (plate != null)
        {
            Vector3 onPlate = plate.transform.InverseTransformPoint(transform.position);
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float instant = plate == lastPlate ? Mathf.Min((onPlate - lastOnPlate).magnitude / dt, maxScrubSpeed) : 0f;
            speed = Mathf.Lerp(speed, instant, 0.5f);
            lastOnPlate = onPlate;
            if (IsWet && speed >= minScrubSpeed && !plate.IsClean)
            {
                plate.Scrub(speed * scrubPerMetre * Time.deltaTime, transform.position);
                Feel(plate);
            }
        }
        else speed = 0f;
        lastPlate = plate;
    }

    void Feel(Plate plate)
    {
        bool finished = plate.IsClean;
        if (!finished && Time.time < nextPulse) return;
        nextPulse = Time.time + 0.05f;
        float strength = finished ? 0.8f : Mathf.Lerp(0.1f, 0.35f, speed / maxScrubSpeed);
        float seconds = finished ? 0.2f : 0.05f;
        Pulse(grab, strength, seconds);
        Pulse(plate.GetComponent<XRGrabInteractable>(), strength, seconds);
    }

    static void Pulse(XRGrabInteractable held, float strength, float seconds)
    {
        if (held == null) return;
        foreach (var interactor in held.interactorsSelecting)
            if (interactor is XRBaseInputInteractor hand) hand.SendHapticImpulse(strength, seconds);
    }

    void ReturnWhenLost()
    {
        Vector3 away = transform.position - homePosition;
        bool lost = (grab == null || !grab.isSelected) && (away.y < -lostBelow || new Vector2(away.x, away.z).magnitude > lostDistance);
        if (!lost) { lostSince = -1f; return; }
        if (lostSince < 0f) lostSince = Time.time;
        if (Time.time - lostSince < returnDelay) return;
        lostSince = -1f;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.position = homePosition;
        body.rotation = homeRotation;
        transform.SetPositionAndRotation(homePosition, homeRotation);
    }
}
