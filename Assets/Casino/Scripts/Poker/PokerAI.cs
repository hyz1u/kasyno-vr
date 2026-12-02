using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum PokerMove { Fold, CheckCall, Raise }

/// <summary>Simple bot: estimates its hand strength (0..1), compares it with the pot odds and adds a bit of noise.</summary>
public static class PokerAI
{
    public static PokerMove Decide(bool omaha, IList<Card> hole, IList<Card> board, int toCall, int pot, bool canRaise)
    {
        float s = Strength(omaha, hole, board) + Random.Range(-0.08f, 0.08f);
        float potOdds = toCall > 0 ? toCall / (float)(pot + toCall) : 0f;

        if (canRaise && s > 0.78f) return PokerMove.Raise;
        if (toCall == 0)
        {
            if (canRaise && (s > 0.6f ? Random.value < 0.5f : Random.value < 0.06f)) return PokerMove.Raise; // value bet or bluff
            return PokerMove.CheckCall;
        }
        if (s >= potOdds + 0.12f || Random.value < 0.05f) return PokerMove.CheckCall;
        return PokerMove.Fold;
    }

    static readonly float[] CategoryStrength = { 0.2f, 0.45f, 0.62f, 0.72f, 0.8f, 0.84f, 0.9f, 0.96f, 0.99f };

    public static float Strength(bool omaha, IList<Card> hole, IList<Card> board)
    {
        if (board.Count < 3) return omaha ? OmahaPreflop(hole) : TwoCardStrength(hole[0], hole[1]);

        int score = HandEvaluator.Best(omaha, hole, board);
        int category = HandEvaluator.Category(score);
        float s = CategoryStrength[category];
        if (category == HandEvaluator.Pair) s += (((score >> 16) & 0xF) - 8) / 6f * 0.1f;

        // A pair or two pair lying on the board belongs to everyone.
        int boardPairs = board.GroupBy(c => c.rank).Count(g => g.Count() >= 2);
        if (!omaha && boardPairs > 0 && category >= HandEvaluator.Pair && category <= boardPairs) s = 0.3f;
        if (omaha) s -= 0.05f; // Omaha hands run stronger on average
        return Mathf.Clamp01(s);
    }

    static float TwoCardStrength(Card a, Card b)
    {
        int hi = Mathf.Max(a.rank, b.rank), lo = Mathf.Min(a.rank, b.rank);
        if (hi == lo) return 0.55f + (hi - 2) / 12f * 0.4f;
        float s = (hi + lo - 4) / 24f * 0.55f;
        if (a.suit == b.suit) s += 0.06f;
        if (hi - lo == 1) s += 0.04f;
        else if (hi - lo == 2) s += 0.02f;
        if (hi >= 12) s += 0.04f;
        return s;
    }

    static float OmahaPreflop(IList<Card> hole)
    {
        float best = 0f;
        for (int i = 0; i < hole.Count; i++)
            for (int j = i + 1; j < hole.Count; j++)
                best = Mathf.Max(best, TwoCardStrength(hole[i], hole[j]));
        bool suited = hole.GroupBy(c => c.suit).Any(g => g.Count() >= 2);
        return best * 0.9f + (suited ? 0.03f : 0f);
    }
}
