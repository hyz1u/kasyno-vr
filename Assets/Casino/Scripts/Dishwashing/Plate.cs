using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A plate that starts dirty and gets cleaned by scrubbing it with a <see cref="Sponge"/>.
/// The dirt level is shown by food scraps lying on the plate, which come off one by one where the sponge rubs, and by
/// tinting the plate's renderers.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Plate : MonoBehaviour
{
    [Range(0f, 1f)] public float dirtiness = 1f;
    [Tooltip("Plate counts as clean at or below this dirt level.")]
    [SerializeField] float cleanThreshold = 0.03f;
    [SerializeField] Color dirtyColor = new Color(0.42f, 0.30f, 0.17f);
    [SerializeField] Color cleanColor = Color.white;
    [Tooltip("Renderers tinted by dirt. Empty = all child renderers.")]
    [SerializeField] Renderer[] tintedRenderers;

    [Header("Food scraps")]
    [SerializeField] Mesh scrapMesh;
    [Tooltip("One is picked at random for every scrap.")]
    [SerializeField] Material[] scrapMaterials;
    [SerializeField] int scrapCount = 24;
    [Tooltip("Radius of the part of the plate covered with scraps, and the height of its surface.")]
    [SerializeField] float scrapRadius = 0.1f;
    [SerializeField] float surfaceHeight = 0.016f;

    [Header("Washing")]
    [Tooltip("Dirt that comes off the first time the plate is dipped in the sink.")]
    [SerializeField] float dipAmount = 0.3f;
    [SerializeField] Material progressMaterial;

    DishProgressBar progress;
    bool dipped;

    readonly List<Transform> scraps = new List<Transform>();

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    MaterialPropertyBlock block;
    MaterialPropertyBlock Block => block ??= new MaterialPropertyBlock();

    public event Action<Plate> Cleaned;

    public bool IsClean => dirtiness <= cleanThreshold;

    /// <summary>Set once the plate has been handed in, so it is never paid for twice.</summary>
    public bool Collected { get; set; }

    void Awake()
    {
        if (tintedRenderers == null || tintedRenderers.Length == 0)
            tintedRenderers = GetComponentsInChildren<Renderer>();
        SpawnScraps();
        progress = DishProgressBar.Create(transform, progressMaterial);
        UpdateVisual();
    }

    public void SetDirtiness(float value)
    {
        dirtiness = Mathf.Clamp01(value);
        RemoveScraps(transform.position);
        UpdateVisual();
    }

    /// <summary>Rubs off <paramref name="amount"/> of the dirt; scraps nearest to <paramref name="at"/> (the sponge) go first.</summary>
    public void Scrub(float amount, Vector3 at)
    {
        if (IsClean || amount <= 0f) return;
        dirtiness = Mathf.Clamp01(dirtiness - amount);
        if (IsClean)
        {
            dirtiness = 0f;
            Cleaned?.Invoke(this);
        }
        RemoveScraps(at);
        UpdateVisual();
        progress.Show(1f - dirtiness);
    }

    void OnTriggerEnter(Collider other)
    {
        if (dipped || other.GetComponent<SinkWater>() == null) return;
        dipped = true;
        Scrub(dipAmount, transform.position);
    }

    // Scattered over the plate: mostly small crumbs, every third one a flat smear.
    void SpawnScraps()
    {
        if (scrapMesh == null || scrapMaterials == null || scrapMaterials.Length == 0) return;
        for (int i = 0; i < scrapCount; i++)
        {
            var scrap = new GameObject("Scrap").transform;
            scrap.SetParent(transform, false);
            Vector2 p = UnityEngine.Random.insideUnitCircle * scrapRadius * (i % 3 == 0 ? 0.75f : 1f); // smears stay clear of the rim
            bool smear = i % 3 == 0;
            Vector3 size = smear ? new Vector3(UnityEngine.Random.Range(0.045f, 0.075f), 0.004f, UnityEngine.Random.Range(0.028f, 0.045f))
                                 : new Vector3(1f, 0.6f, 0.8f) * UnityEngine.Random.Range(0.011f, 0.019f);
            scrap.localPosition = new Vector3(p.x, surfaceHeight, p.y);
            scrap.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            scrap.localScale = size;
            scrap.gameObject.AddComponent<MeshFilter>().sharedMesh = scrapMesh;
            scrap.gameObject.AddComponent<MeshRenderer>().sharedMaterial = scrapMaterials[UnityEngine.Random.Range(0, scrapMaterials.Length)];
            scraps.Add(scrap);
        }
    }

    // Keeps as many scraps as there is dirt left.
    void RemoveScraps(Vector3 at)
    {
        int keep = IsClean ? 0 : Mathf.CeilToInt(dirtiness * scrapCount);
        while (scraps.Count > keep)
        {
            int nearest = 0;
            for (int i = 1; i < scraps.Count; i++)
                if ((scraps[i].position - at).sqrMagnitude < (scraps[nearest].position - at).sqrMagnitude) nearest = i;
            Destroy(scraps[nearest].gameObject);
            scraps.RemoveAt(nearest);
        }
    }

    void UpdateVisual()
    {
        var color = Color.Lerp(cleanColor, dirtyColor, dirtiness);
        foreach (var r in tintedRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(Block);
            Block.SetColor(BaseColorId, color);
            Block.SetColor(ColorId, color);
            r.SetPropertyBlock(Block);
        }
    }

    void OnValidate()
    {
        if (Application.isPlaying) UpdateVisual();
    }
}
