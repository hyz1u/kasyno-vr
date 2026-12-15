using UnityEngine;

/// <summary>
/// Animated marquee: bulbs chase around a sign (a slow rainbow drifts through them), neon tubes breathe,
/// and <see cref="Celebrate"/> makes everything flash for a while (a win at the plinko, for example).
/// The bulbs are listed in order around the frame, so the chase runs around it.
/// </summary>
public class MarqueeLights : MonoBehaviour
{
    [SerializeField] Renderer[] bulbs;
    [SerializeField] Renderer[] neon;
    [SerializeField] Color bulbColor = new Color(1f, 0.78f, 0.35f);
    [Tooltip("How much a slow rainbow tints the chase (0 = plain gold bulbs).")]
    [Range(0f, 1f)] [SerializeField] float rainbow = 0.35f;
    [SerializeField] float chaseSpeed = 6f;
    [Tooltip("Every n-th bulb is lit in the chase.")]
    [Min(2)] [SerializeField] int chaseGap = 3;
    [SerializeField] float bulbIntensity = 4f;
    [SerializeField] float neonIntensity = 3f;
    [SerializeField] float neonPulseSpeed = 1.3f;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    MaterialPropertyBlock block;
    Color[] neonBase;
    float celebrateUntil;
    bool bigWin;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        EmissiveCopies(bulbs);
        EmissiveCopies(neon);
        if (neon == null) return;
        neonBase = new Color[neon.Length];
        for (int i = 0; i < neon.Length; i++)
            neonBase[i] = neon[i] != null && neon[i].sharedMaterial != null && neon[i].sharedMaterial.HasProperty(EmissionId)
                ? neon[i].sharedMaterial.GetColor(EmissionId) : Color.white;
    }

    /// <summary>Flash for <paramref name="seconds"/>; <paramref name="big"/> runs a fast rainbow instead of gold.</summary>
    public void Celebrate(float seconds, bool big)
    {
        celebrateUntil = Time.time + seconds;
        bigWin = big;
    }

    void Update()
    {
        float t = Time.time;
        bool celebrating = t < celebrateUntil;

        if (bulbs != null)
            for (int i = 0; i < bulbs.Length; i++)
            {
                if (bulbs[i] == null) continue;
                Color c;
                if (celebrating && bigWin) c = Color.HSVToRGB(Mathf.Repeat(t * 2f + i * 0.05f, 1f), 0.85f, 1f);
                else if (celebrating) c = Mathf.Repeat(t * 7f, 1f) < 0.5f ? bulbColor : bulbColor * 0.1f;
                else
                {
                    bool lit = (Mathf.FloorToInt(t * chaseSpeed) + i) % chaseGap == 0;
                    Color tint = Color.Lerp(bulbColor, Color.HSVToRGB(Mathf.Repeat(t * 0.05f + i * 0.01f, 1f), 0.7f, 1f), rainbow);
                    c = lit ? tint : tint * 0.15f;
                }
                Set(bulbs[i], c, bulbIntensity);
            }

        if (neon != null && neonBase != null)
            for (int i = 0; i < neon.Length; i++)
            {
                if (neon[i] == null) continue;
                float k = celebrating ? (Mathf.Repeat(t * 5f, 1f) < 0.5f ? 1.3f : 0.4f)
                                      : 0.75f + 0.25f * Mathf.Sin(t * neonPulseSpeed * Mathf.PI * 2f + i);
                Color c = neonBase[i] / Mathf.Max(0.01f, neonBase[i].maxColorComponent); // hue of the tube, intensity from here
                c.a = 1f;
                Set(neon[i], c, k * neonIntensity);
            }
    }

    /// <summary>
    /// Gives the renderers runtime copies of their materials with emission switched on, so the colours set through
    /// property blocks glow. (The shared assets stay as they are; in play mode their emission keyword is off.)
    /// </summary>
    public static void EmissiveCopies(Renderer[] renderers)
    {
        if (renderers == null) return;
        var copies = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (var r in renderers)
        {
            if (r == null || r.sharedMaterial == null) continue;
            var m = r.sharedMaterial;
            if (!copies.TryGetValue(m, out var copy))
            {
                copy = new Material(m) { name = m.name + " (glow)" };
                copy.EnableKeyword("_EMISSION");
                copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                copies[m] = copy;
            }
            r.sharedMaterial = copy;
        }
    }

    void Set(Renderer r, Color c, float intensity)
    {
        r.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        block.SetColor(EmissionId, c * intensity);
        r.SetPropertyBlock(block);
    }
}
