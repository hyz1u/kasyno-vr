using UnityEngine;

/// <summary>
/// Small bar floating above a plate while it is being washed: how clean it already is, from red to green.
/// Created by <see cref="Plate"/>; hides a moment after the last scrub.
/// </summary>
public class DishProgressBar : MonoBehaviour
{
    const float Width = 0.16f, Height = 0.018f, Above = 0.13f, ShowSeconds = 1.5f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly Color Dirty = new Color(0.95f, 0.3f, 0.15f), Clean = new Color(0.3f, 0.95f, 0.35f);

    Transform plate, head;
    Renderer fill;
    MaterialPropertyBlock block;
    float hideAt;

    public static DishProgressBar Create(Transform plate, Material material)
    {
        var bar = new GameObject("Progress").AddComponent<DishProgressBar>();
        bar.transform.SetParent(plate, false);
        bar.plate = plate;
        bar.head = Camera.main != null ? Camera.main.transform : null;
        bar.block = new MaterialPropertyBlock();
        bar.SetColor(bar.Quad("Back", new Vector2(Width + 0.008f, Height + 0.008f), 0f, material), new Color(0.05f, 0.05f, 0.06f));
        bar.fill = bar.Quad("Fill", new Vector2(Width, Height), -0.001f, material);
        bar.gameObject.SetActive(false);
        return bar;
    }

    /// <summary>Shows how clean the plate is (0..1).</summary>
    public void Show(float clean)
    {
        fill.transform.localScale = new Vector3(Mathf.Max(0.001f, Width * clean), Height, 1f);
        fill.transform.localPosition = new Vector3(-Width * (1f - clean) / 2f, 0f, -0.001f);
        SetColor(fill, Color.Lerp(Dirty, Clean, clean));
        hideAt = Time.time + ShowSeconds;
        gameObject.SetActive(true);
    }

    void LateUpdate()
    {
        if (Time.time >= hideAt) { gameObject.SetActive(false); return; }
        transform.position = plate.position + Vector3.up * Above;
        if (head != null) transform.rotation = Quaternion.LookRotation(transform.position - head.position);
    }

    Renderer Quad(string name, Vector2 size, float z, Material material)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, z);
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = quad.GetComponent<Renderer>();
        r.sharedMaterial = material;
        return r;
    }

    void SetColor(Renderer r, Color c)
    {
        block.SetColor(BaseColorId, c);
        r.SetPropertyBlock(block);
    }
}
