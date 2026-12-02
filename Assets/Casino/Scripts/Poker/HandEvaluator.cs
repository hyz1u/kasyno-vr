using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Poker hand ranking. A score packs the category (0 = high card ... 8 = straight flush) in bits 20+
/// and up to five tie-break ranks (4 bits each) below it, so a higher score is always a better hand.
/// </summary>
public static class HandEvaluator
{
    public const int HighCard = 0, Pair = 1, TwoPair = 2, Trips = 3, Straight = 4,
                     Flush = 5, FullHouse = 6, Quads = 7, StraightFlush = 8;

    static readonly string[] CategoryNames =
    {
        "Wysoka karta", "Para", "Dwie pary", "Trójka", "Strit", "Kolor", "Full", "Kareta", "Poker"
    };

    public static int Category(int score) => score >> 20;

    public static string Name(int score)
    {
        int category = Category(score);
        if (category == StraightFlush && ((score >> 16) & 0xF) == 14) return "Poker królewski";
        return CategoryNames[category];
    }

    /// <summary>Scores exactly five cards.</summary>
    public static int Evaluate5(IList<Card> c)
    {
        var ranks = c.Select(x => x.rank).OrderByDescending(r => r).ToArray();
        bool flush = c.All(x => x.suit == c[0].suit);

        int straightHigh = 0;
        if (ranks.Distinct().Count() == 5)
        {
            if (ranks[0] - ranks[4] == 4) straightHigh = ranks[0];
            else if (ranks[0] == 14 && ranks[1] == 5) straightHigh = 5; // A-2-3-4-5
        }

        // Ranks grouped by how often they appear, most frequent (then highest) first.
        var groups = ranks.GroupBy(r => r)
                          .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key)
                          .Select(g => (rank: g.Key, count: g.Count())).ToArray();
        var byGroup = groups.Select(g => g.rank).ToArray();

        if (straightHigh > 0 && flush) return Score(StraightFlush, straightHigh);
        if (groups[0].count == 4) return Score(Quads, byGroup);
        if (groups[0].count == 3 && groups[1].count == 2) return Score(FullHouse, byGroup);
        if (flush) return Score(Flush, ranks);
        if (straightHigh > 0) return Score(Straight, straightHigh);
        if (groups[0].count == 3) return Score(Trips, byGroup);
        if (groups[0].count == 2 && groups[1].count == 2) return Score(TwoPair, byGroup);
        if (groups[0].count == 2) return Score(Pair, byGroup);
        return Score(HighCard, ranks);
    }

    static int Score(int category, params int[] tieBreak)
    {
        int score = category << 20;
        for (int i = 0; i < tieBreak.Length && i < 5; i++) score |= tieBreak[i] << (16 - 4 * i);
        return score;
    }

    /// <summary>
    /// Best score for a player. Texas Hold'em: any five of hole + board.
    /// Omaha: exactly two hole cards and exactly three board cards. Needs at least 3 board cards.
    /// </summary>
    public static int Best(bool omaha, IList<Card> hole, IList<Card> board)
    {
        int best = -1;
        var hand = new Card[5];
        if (omaha)
        {
            foreach (var h in Combinations(hole.Count, 2))
            foreach (var b in Combinations(board.Count, 3))
            {
                hand[0] = hole[h[0]]; hand[1] = hole[h[1]];
                hand[2] = board[b[0]]; hand[3] = board[b[1]]; hand[4] = board[b[2]];
                best = System.Math.Max(best, Evaluate5(hand));
            }
        }
        else
        {
            var all = hole.Concat(board).ToList();
            foreach (var idx in Combinations(all.Count, 5))
            {
                for (int i = 0; i < 5; i++) hand[i] = all[idx[i]];
                best = System.Math.Max(best, Evaluate5(hand));
            }
        }
        return best;
    }

    static IEnumerable<int[]> Combinations(int n, int k)
    {
        var idx = Enumerable.Range(0, k).ToArray();
        while (true)
        {
            yield return idx;
            int i = k - 1;
            while (i >= 0 && idx[i] == n - k + i) i--;
            if (i < 0) yield break;
            idx[i]++;
            for (int j = i + 1; j < k; j++) idx[j] = idx[j - 1] + 1;
        }
    }
}
