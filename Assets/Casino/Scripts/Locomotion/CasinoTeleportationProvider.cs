using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Teleportation with two comfort styles, chosen in the game menu (<see cref="LocomotionSettings"/>):
/// <list type="bullet">
/// <item><b>Blink</b>: the view fades to black for a moment, the player is moved, the view fades back in -
/// no visible jump, the most comfortable option.</item>
/// <item><b>Dash</b>: the player glides to the target in a fraction of a second (with a light dimming), which keeps
/// the sense of direction.</item>
/// </list>
/// Replaces the XRI <see cref="TeleportationProvider"/> on the rig (same component, the script swapped), so every
/// teleport area and anchor keeps working; the final placement and facing always go through the XRI provider.
/// </summary>
public class CasinoTeleportationProvider : TeleportationProvider
{
    public enum Mode { Blink, Dash }

    [Header("Casino")]
    [SerializeField] Mode mode = Mode.Blink;
    [SerializeField] float blinkFadeOut = 0.08f;
    [SerializeField] float blinkFadeIn = 0.16f;
    [Tooltip("Metres per second while dashing; long dashes are capped by Dash Max Time.")]
    [SerializeField] float dashSpeed = 16f;
    [SerializeField] float dashMaxTime = 0.3f;
    [Tooltip("How dark the view gets during a dash (0 = no dimming).")]
    [Range(0f, 1f)] [SerializeField] float dashDim = 0.35f;
    [Tooltip("Unlit transparent material for the fade quad in front of the eyes.")]
    [SerializeField] Material fadeMaterial;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    XROrigin origin;
    Renderer fade;
    MaterialPropertyBlock block;
    bool busy;

    public Mode TeleportMode { get => mode; set => mode = value; }

    /// <summary>True while a blink or dash is running.</summary>
    public bool IsTeleporting => busy;

    protected override void Awake()
    {
        base.Awake();
        origin = GetComponentInParent<XROrigin>();
        block = new MaterialPropertyBlock();
    }

    void Start() => CreateFade();

    public override bool QueueTeleportRequest(TeleportRequest teleportRequest)
    {
        if (busy || !isActiveAndEnabled) return false;
        StartCoroutine(mode == Mode.Dash ? DashRoutine(teleportRequest) : BlinkRoutine(teleportRequest));
        return true;
    }

    /// <summary>Moves the player's feet to <paramref name="feet"/>, facing <paramref name="yaw"/>, with a blink (loading a save).</summary>
    public void TeleportTo(Vector3 feet, float yaw)
    {
        StopAllCoroutines();
        busy = false;
        StartCoroutine(BlinkRoutine(new TeleportRequest
        {
            destinationPosition = feet,
            destinationRotation = Quaternion.Euler(0f, yaw, 0f),
            matchOrientation = MatchOrientation.TargetUpAndForward,
            requestTime = Time.time,
        }));
    }

    IEnumerator BlinkRoutine(TeleportRequest request)
    {
        busy = true;
        yield return Fade(0f, 1f, blinkFadeOut);
        yield return Apply(request);
        yield return Fade(1f, 0f, blinkFadeIn);
        busy = false;
    }

    IEnumerator DashRoutine(TeleportRequest request)
    {
        busy = true;
        if (origin != null && origin.Camera != null)
        {
            var body = origin.GetComponent<CharacterController>();
            bool bodyWasEnabled = body != null && body.enabled;
            if (body != null) body.enabled = false; // moved by hand below; the controller would fight it

            Vector3 start = Feet();
            Vector3 travel = request.destinationPosition - start;
            float duration = Mathf.Clamp(travel.magnitude / Mathf.Max(0.1f, dashSpeed), 0.06f, dashMaxTime);
            float moved = 0f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                SetFade(dashDim * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / duration)));
                origin.transform.position += travel * (k - moved);
                moved = k;
                yield return null;
            }
            origin.transform.position += travel * (1f - moved);
            Physics.SyncTransforms();
            if (body != null) body.enabled = bodyWasEnabled;
        }
        SetFade(0f);
        yield return Apply(request); // exact spot and the anchor's facing
        busy = false;
    }

    // Hands the request to the XRI provider and waits until it has been carried out.
    IEnumerator Apply(TeleportRequest request)
    {
        request.requestTime = Time.time;
        base.QueueTeleportRequest(request);
        for (float t = 0f; validRequest && t < 1f; t += Time.unscaledDeltaTime) yield return null;
        yield return null;
    }

    Vector3 Feet()
    {
        var cam = origin.Camera.transform.position;
        return new Vector3(cam.x, origin.transform.position.y, cam.z);
    }

    // ------------------------------------------------------------ fade

    void CreateFade()
    {
        if (fadeMaterial == null || origin == null || origin.Camera == null) return;
        var cam = origin.Camera;
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Teleport Fade";
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(cam.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, cam.nearClipPlane + 0.02f);
        quad.transform.localScale = Vector3.one * 2f;
        fade = quad.GetComponent<Renderer>();
        fade.sharedMaterial = fadeMaterial;
        fade.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fade.receiveShadows = false;
        SetFade(0f);
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetFade(to);
    }

    void SetFade(float alpha)
    {
        if (fade == null) return;
        fade.enabled = alpha > 0.001f;
        fade.GetPropertyBlock(block);
        block.SetColor(BaseColorId, new Color(0f, 0f, 0f, alpha));
        fade.SetPropertyBlock(block);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        busy = false;
        SetFade(0f);
    }
}
