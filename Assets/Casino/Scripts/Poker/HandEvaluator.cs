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
    public static int Best(bool omaha, IList<Card> hole, IList<Card> board) => Best(omaha, hole, board, null);

    /// <summary>As <see cref="Best(bool, IList{Card}, IList{Card})"/>, also filling <paramref name="bestFive"/> with the cards that make the hand.</summary>
    public static int Best(bool omaha, IList<Card> hole, IList<Card> board, List<Card> bestFive)
    {
        int best = -1;
        var hand = new Card[5];
        void Consider()
        {
            int score = Evaluate5(hand);
            if (score <= best) return;
            best = score;
            if (bestFive == null) return;
            bestFive.Clear();
            bestFive.AddRange(hand);
        }

        if (omaha)
        {
            foreach (var h in Combinations(hole.Count, 2))
            foreach (var b in Combinations(board.Count, 3))
            {
                hand[0] = hole[h[0]]; hand[1] = hole[h[1]];
                hand[2] = board[b[0]]; hand[3] = board[b[1]]; hand[4] = board[b[2]];
                Consider();
            }
        }
        else
        {
            var all = hole.Concat(board).ToList();
            foreach (var idx in Combinations(all.Count, 5))
            {
                for (int i = 0; i < 5; i++) hand[i] = all[idx[i]];
                Consider();
            }
        }
        return best;
    }

    // ------------------------------------------------------------ Polish descriptions

    // Indexed by rank (2..14).
    static readonly string[] Singular = { "", "", "dwójka", "trójka", "czwórka", "piątka", "szóstka", "siódemka", "ósemka", "dziewiątka", "dziesiątka", "walet", "dama", "król", "as" };
    static readonly string[] Plural = { "", "", "dwójki", "trójki", "czwórki", "piątki", "szóstki", "siódemki", "ósemki", "dziewiątki", "dziesiątki", "walety", "damy", "króle", "asy" };
    static readonly string[] SuitNames = { "pik", "kier", "karo", "trefl" };

    static int TieRank(int score, int i) => (score >> (16 - 4 * i)) & 0xF;
    static bool Masculine(int rank) => rank == 11 || rank == 13 || rank == 14; // walet, król, as
    static string Two(int rank) => (Masculine(rank) ? "dwa " : "dwie ") + Plural[rank];

    /// <summary>
    /// Short description of the hand, e.g. "Full: trzy damy i dwie siódemki" or "Strit: od piątki do dziewiątki".
    /// <paramref name="bestFive"/> (optional) names the suit of a flush.
    /// </summary>
    public static string Describe(int score, IList<Card> bestFive = null)
    {
        int a = TieRank(score, 0), b = TieRank(score, 1);
        string suit = bestFive != null && bestFive.Count > 0 ? " " + SuitNames[bestFive[0].suit] : "";
        switch (Category(score))
        {
            case StraightFlush:
                return a == 14
                    ? "Poker królewski: od dziesiątki do asa w jednym kolorze" + suit
                    : "Poker: strit w jednym kolorze" + suit + ", od " + Genitive(a == 5 ? 14 : a - 4) + " do " + Genitive(a);
            case Quads: return "Kareta: cztery " + Plural[a];
            case FullHouse: return "Full: trzy " + Plural[a] + " i " + Two(b);
            case Flush: return "Kolor" + suit + ": pięć kart w jednym kolorze, najwyższa " + Singular[a];
            case Straight: return "Strit: pięć kolejnych kart, od " + Genitive(a == 5 ? 14 : a - 4) + " do " + Genitive(a);
            case Trips: return "Trójka: trzy " + Plural[a];
            case TwoPair: return "Dwie pary: " + Two(a) + " i " + Two(b);
            case Pair: return "Para: " + Two(a);
            default: return "Wysoka karta: " + Singular[a];
        }
    }

    // "od dziesiątki do asa", "od piątki do dziewiątki"
    static string Genitive(int rank)
    {
        switch (rank)
        {
            case 11: return "waleta";
            case 12: return "damy";
            case 13: return "króla";
            case 14: return "asa";
            default: return Singular[rank].Substring(0, Singular[rank].Length - 1) + "i"; // dwójka -> dwójki
        }
    }

    /// <summary>Why <paramref name="winner"/> beats <paramref name="loser"/>, in a few words.</summary>
    public static string WhyBetter(int winner, int loser)
    {
        int cw = Category(winner), cl = Category(loser);
        if (winner == loser) return "Takie same układy – pula zostaje podzielona.";
        if (cw != cl) return CategoryNames[cw] + " bije " + CategoryNames[cl].ToLower() + " (silniejszy układ).";
        // Same kind of hand: the first differing tie-break rank decides.
        for (int i = 0; i < 5; i++)
        {
            int w = TieRank(winner, i), l = TieRank(loser, i);
            if (w == l) continue;
            bool kicker = (cw == Pair && i >= 1) || (cw == TwoPair && i >= 2) || (cw == Trips && i >= 1) || (cw == Quads && i >= 1) || cw == HighCard || cw == Flush;
            return "Oba układy to " + CategoryNames[cw].ToLower() + ". " +
                   (kicker ? "Zdecydowała wyższa dodatkowa karta (kicker): " : "Zdecydowała wyższa karta w układzie: ") +
                   Singular[w] + " (przeciw: " + Singular[l] + ").";
        }
        return "";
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
