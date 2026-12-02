using System.Collections.Generic;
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

/// <summary>Standard 52-card deck.</summary>
public class Deck
{
    readonly List<Card> cards = new List<Card>(52);

    public int Count => cards.Count;

    public void Shuffle()
    {
        cards.Clear();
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
