using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>A playing card. Rank 2..14 (11 = J, 12 = Q, 13 = K, 14 = A), suit 0..3 (♠ ♥ ♦ ♣).</summary>
public readonly struct Card
{
    static readonly string[] SuitSymbols = { "♠", "♥", "♦", "♣" };

    public readonly int rank;
    public readonly int suit;

    public Card(int rank, int suit)
    {
        this.rank = rank;
        this.suit = suit;
    }

    public bool IsRed => suit == 1 || suit == 2;
    public string RankText => rank <= 10 ? rank.ToString() : "JQKA"[rank - 11].ToString();
    public string SuitText => SuitSymbols[suit];
    public override string ToString() => RankText + SuitText;
}

/// <summary>A deck (or a blackjack shoe of several decks) of 52-card decks.</summary>
public class Deck
{
    readonly List<Card> cards = new List<Card>(52);

    public int Count => cards.Count;

    public void Shuffle() => Shuffle(1);

    public void Shuffle(int decks)
    {
        cards.Clear();
        for (int d = 0; d < decks; d++)
            for (int s = 0; s < 4; s++)
                for (int r = 2; r <= 14; r++)
                    cards.Add(new Card(r, s));
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    public Card Draw()
    {
        var c = cards[cards.Count - 1];
        cards.RemoveAt(cards.Count - 1);
        return c;
    }
}

/// <summary>A card lying on a table: a thin box with the rank and suit printed on top when face up.</summary>
public static class CardView
{
    public static GameObject Spawn(Card card, bool faceUp, Transform parent, Vector2 size, Material front, Material back, TMP_FontAsset font)
    {
        var root = new GameObject("Card " + card);
        root.transform.SetParent(parent, false);

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        Object.Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = new Vector3(size.x, 0.002f, size.y);
        body.transform.localPosition = new Vector3(0f, 0.001f, 0f);

        var face = new GameObject("Face").AddComponent<TextMeshPro>();
        face.transform.SetParent(root.transform, false);
        face.transform.localPosition = new Vector3(0f, 0.0025f, 0f);
        face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lying face up, top edge along +Z
        face.rectTransform.sizeDelta = size * 0.9f;
        if (font != null) face.font = font;
        face.fontSize = 0.36f * size.x / 0.075f;
        face.alignment = TextAlignmentOptions.Center;
        face.textWrappingMode = TextWrappingModes.NoWrap;
        face.lineSpacing = -20f;
        face.fontStyle = FontStyles.Bold;

        SetFaceUp(root, card, faceUp, front, back);
        return root;
    }

    public static void SetFaceUp(GameObject view, Card card, bool faceUp, Material front, Material back)
    {
        var body = view.transform.Find("Body").GetComponent<Renderer>();
        body.sharedMaterial = faceUp ? front : back;
        var face = view.GetComponentInChildren<TextMeshPro>(true);
        face.gameObject.SetActive(faceUp);
        face.text = card.RankText + "\n<size=140%>" + card.SuitText + "</size>";
        face.color = card.IsRed ? new Color(0.8f, 0.05f, 0.1f) : new Color(0.05f, 0.05f, 0.08f);
    }

    /// <summary>Cards as rich text, red suits in red.</summary>
    public static string Text(IEnumerable<Card> cards)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in cards)
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(c.IsRed ? "<color=#FF6A5A>" : "<color=#FFFFFF>").Append(c).Append("</color>");
        }
        return sb.ToString();
    }
}
