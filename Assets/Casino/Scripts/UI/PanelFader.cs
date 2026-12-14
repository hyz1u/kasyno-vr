using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Fades a small 3D panel (background quads + TextMeshPro labels among its children) in and out
/// instead of popping. Children are switched off once fully faded out.
/// </summary>
public class PanelFader : MonoBehaviour
{
    [Tooltip("Seconds for a full fade in or out.")]
    [SerializeField] float fadeTime = 0.2f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    readonly List<TMP_Text> texts = new List<TMP_Text>();
    readonly List<Renderer> backgrounds = new List<Renderer>();
    readonly List<Color> backgroundColors = new List<Color>();
    MaterialPropertyBlock block;
    float alpha;
    bool target, initialized;

    /// <summary>True while any part of the panel can be seen (fading counts).</summary>
    public bool IsShowing => alpha > 0f;
    public bool Target => target;

    void Init()
    {
        if (initialized) return;
        initialized = true;
        block = new MaterialPropertyBlock();
        GetComponentsInChildren(true, texts);
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<TMP_Text>() != null) continue;
            var mat = r.sharedMaterial;
            if (mat == null || !mat.HasProperty(BaseColorId)) continue;
            backgrounds.Add(r);
            backgroundColors.Add(mat.GetColor(BaseColorId));
        }
    }

    /// <summary>Starts fading towards shown or hidden; <paramref name="instant"/> jumps straight there.</summary>
    public void Show(bool visible, bool instant = false)
    {
        Init();
        target = visible;
        if (instant) alpha = visible ? 1f : 0f;
        Apply();
    }

    void Update()
    {
        if (!initialized) return;
        float goal = target ? 1f : 0f;
        if (Mathf.Approximately(alpha, goal)) return;
        alpha = Mathf.MoveTowards(alpha, goal, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
        Apply();
    }

    void Apply()
    {
        bool active = alpha > 0f;
        foreach (Transform child in transform)
            if (child.gameObject.activeSelf != active) child.gameObject.SetActive(active);
        if (!active) return;

        // Ease so the fade feels quick but not linear.
        float a = alpha * alpha * (3f - 2f * alpha);
        foreach (var t in texts) t.alpha = a;
        for (int i = 0; i < backgrounds.Count; i++)
        {
            var c = backgroundColors[i];
            backgrounds[i].GetPropertyBlock(block);
            block.SetColor(BaseColorId, new Color(c.r, c.g, c.b, c.a * a));
            backgrounds[i].SetPropertyBlock(block);
        }
    }
}
