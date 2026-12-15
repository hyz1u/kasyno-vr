using TMPro;
using UnityEngine;

/// <summary>A stack of casino chips lying on a table, with the amount printed on top (roulette, blackjack).</summary>
public static class ChipStack
{
    const float Thickness = 0.0035f, Radius = 0.019f;
    const int MaxChips = 8;

    /// <summary>
    /// Builds a stack worth <paramref name="amount"/> from the largest chips down (<paramref name="values"/> ascending,
    /// one material per value). The stack's local Y is up and its amount label reads from its local -Z.
    /// </summary>
    public static Transform Build(Transform parent, Vector3 position, Quaternion rotation, int amount,
                                  int[] values, Material[] materials, TMP_FontAsset font)
    {
        var stack = new GameObject("Chips " + amount).transform;
        stack.SetParent(parent, false);
        stack.position = position;
        stack.rotation = rotation;

        int left = amount, count = 0;
        for (int c = values.Length - 1; c >= 0 && count < MaxChips; c--)
        {
            while (left >= values[c] && count < MaxChips)
            {
                left -= values[c];
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(disc.GetComponent<Collider>());
                disc.transform.SetParent(stack, false);
                disc.transform.localScale = new Vector3(Radius * 2f, Thickness / 2f, Radius * 2f);
                disc.transform.localPosition = new Vector3(0f, Thickness * (count + 0.5f), 0f);
                if (materials != null && c < materials.Length) disc.GetComponent<Renderer>().sharedMaterial = materials[c];
                count++;
            }
        }

        var label = new GameObject("Amount").AddComponent<TextMeshPro>();
        label.transform.SetParent(stack, false);
        label.transform.localPosition = new Vector3(0f, Thickness * count + 0.0008f, 0f);
        label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        label.rectTransform.sizeDelta = new Vector2(0.036f, 0.02f);
        if (font != null) label.font = font;
        label.fontSize = 0.13f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = Color.white;
        label.outlineWidth = 0.25f;
        label.outlineColor = Color.black;
        label.text = amount.ToString();
        return stack;
    }
}
