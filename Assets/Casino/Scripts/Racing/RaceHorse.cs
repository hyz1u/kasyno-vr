using UnityEngine;

/// <summary>
/// Gallop animation of a horse built from primitives (moving along its local +X): the legs swing in a gallop
/// rhythm, the body bobs and the neck nods, all faster the faster the horse runs.
/// </summary>
public class RaceHorse : MonoBehaviour
{
    [Tooltip("Leg pivots at the hips/shoulders: front left, front right, back left, back right.")]
    [SerializeField] Transform[] legs;
    [SerializeField] Transform body;
    [SerializeField] Transform neck;
    [SerializeField] Transform tail;
    [SerializeField] float strideLength = 2.4f;
    [SerializeField] float legSwing = 38f;

    // Gallop: the legs land one after another (back left, back right, front left, front right).
    static readonly float[] LegPhase = { 0.5f, 0.6f, 0f, 0.1f };

    float phase;
    Vector3 bodyRest, neckRest;
    Quaternion tailRest;

    void Awake()
    {
        if (body != null) bodyRest = body.localPosition;
        if (neck != null) neckRest = neck.localEulerAngles;
        if (tail != null) tailRest = tail.localRotation;
    }

    /// <summary>Advances the animation for a horse running at <paramref name="speed"/> m/s.</summary>
    public void Animate(float speed, float dt)
    {
        phase = Mathf.Repeat(phase + speed / strideLength * dt, 1f);
        float amount = Mathf.Clamp01(speed / 6f);
        for (int i = 0; i < legs.Length && i < LegPhase.Length; i++)
        {
            if (legs[i] == null) continue;
            float a = Mathf.Sin((phase + LegPhase[i]) * Mathf.PI * 2f) * legSwing * amount;
            legs[i].localRotation = Quaternion.Euler(0f, 0f, a);
        }
        float s = Mathf.Sin(phase * Mathf.PI * 4f);
        if (body != null) body.localPosition = bodyRest + Vector3.up * (Mathf.Abs(s) * 0.06f * amount);
        if (neck != null) neck.localEulerAngles = neckRest + new Vector3(0f, 0f, s * 6f * amount);
        if (tail != null) tail.localRotation = tailRest * Quaternion.Euler(0f, 0f, Mathf.Sin(phase * Mathf.PI * 2f) * 12f * amount);
    }
}
