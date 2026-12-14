using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Fixed-limit poker table: the player against three bots, played for casino tokens.
/// Texas Hold'em (2 hole cards, any 5 of 7) or Omaha Hold'em (4 hole cards, exactly 2 + 3 from the board).
/// Blinds 5/10, bets of 10 before the turn and 20 on the turn and river, at most 4 bets per round.
/// The table buttons (<see cref="PressButton"/>) call the public On...Pressed methods.
/// The first time the player walks up to a variant, its rules are shown on a panel closed with X.
/// </summary>
public class PokerTable : MonoBehaviour
{
    public enum Variant { TexasHoldem, OmahaHoldem }

    [SerializeField] Variant variant;
    [SerializeField] string[] botNames = { "Dominik", "Kacper", "Mateusz" };

    [Header("Rules")]
    [SerializeField] int smallBlind = 5;
    [SerializeField] int bigBlind = 10;
    [SerializeField] int maxBetsPerRound = 4;
    [Tooltip("Bots sit down with roughly as many tokens as the player has (this much more or less, at random).")]
    [Range(0f, 0.5f)] [SerializeField] float botStackSpread = 0.2f;
    [Tooltip("Smallest bot stack, in big blinds.")]
    [SerializeField] int minBotStackBlinds = 5;
    [Tooltip("Walking this far from the table ends the session; the bots get new stacks next time.")]
    [SerializeField] float leaveDistance = 3f;
    [SerializeField] float botThinkTime = 0.9f;
    [SerializeField] float dealDelay = 0.35f;

    [Header("Layout")]
    [Tooltip("Where the player's hole cards lie (cards spread along its X axis).")]
    [SerializeField] Transform playerCards;
    [Tooltip("One anchor per bot for its hole cards.")]
    [SerializeField] Transform[] botCards;
    [SerializeField] Transform boardCards;
    [SerializeField] Transform dealerButton;
    [Tooltip("Where the player stands; the rules appear when the headset comes this close.")]
    [SerializeField] Transform playerSpot;
    [SerializeField] float rulesDistance = 1.6f;
    [SerializeField] Vector2 cardSize = new Vector2(0.075f, 0.105f);

    [Header("Visuals")]
    [SerializeField] Material cardFront;
    [SerializeField] Material cardBack;
    [SerializeField] TMP_FontAsset cardFont;

    [Header("Displays")]
    [SerializeField] TMP_Text[] botLabels;
    [SerializeField] TMP_Text statusLabel;
    [SerializeField] TMP_Text potLabel;
    [SerializeField] TMP_Text callButtonLabel;
    [SerializeField] TMP_Text raiseButtonLabel;
    [SerializeField] FloatingPanel popup;
    [SerializeField] FloatingPanel rulesPanel;
    [Tooltip("Larger panel for the end-of-hand summary (closed with X or after a while); falls back to the pop-up.")]
    [SerializeField] FloatingPanel resultPanel;
    [SerializeField] float resultSeconds = 15f;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform head;

    class Seat
    {
        public string name;
        public bool human;
        public int botStack;
        public readonly List<Card> hole = new List<Card>();
        public readonly List<GameObject> views = new List<GameObject>();
        public Transform cardAnchor;
        public bool folded, allIn, acted;
        public int roundBet, totalBet;
        public string lastAction = "";
    }

    Seat[] seats;
    readonly Deck deck = new Deck();
    readonly List<Card> board = new List<Card>();
    readonly List<GameObject> boardViews = new List<GameObject>();
    Transform cardHolder;
    int dealer = -1;
    int pot, currentBet, betsThisRound, street;
    bool handRunning, awaitingPlayer, showingRules;
    bool sessionActive; // the player has dealt at least one hand since walking up to the table
    PokerMove? playerMove;
    Seat toAct;

    bool Omaha => variant == Variant.OmahaHoldem;
    int HoleCount => Omaha ? 4 : 2;
    string VariantName => Omaha ? "Omaha Hold'em" : "Texas Hold'em";
    string RulesKey => "Casino_PokerRulesSeen_" + variant;

    void Awake()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        cardHolder = new GameObject("Cards").transform;
        cardHolder.SetParent(transform, false);

        seats = new Seat[1 + botNames.Length];
        seats[0] = new Seat { name = "Ty", human = true, cardAnchor = playerCards };
        for (int i = 0; i < botNames.Length; i++)
            seats[i + 1] = new Seat { name = botNames[i], cardAnchor = botCards[i] };

        if (dealerButton != null) dealerButton.gameObject.SetActive(false);
        SetStatus("Naciśnij ROZDAJ, aby zacząć.\n<size=80%>Ciemne " + smallBlind + "/" + bigBlind + " żet.</size>");
        RefreshLabels();
    }

    void OnEnable()
    {
        if (rulesPanel != null) rulesPanel.Closed += OnRulesClosed;
        TokenManager.TokensChanged += OnTokensChanged;
    }

    void OnDisable()
    {
        if (rulesPanel != null) rulesPanel.Closed -= OnRulesClosed;
        TokenManager.TokensChanged -= OnTokensChanged;
    }

    void Update()
    {
        if (head == null || playerSpot == null) return;
        Vector3 d = head.position - playerSpot.position;
        d.y = 0f;
        float sqr = d.sqrMagnitude;

        // Leaving the table ends the session: the bots' stacks are hidden and re-dealt next time.
        if (sessionActive && !handRunning && sqr > leaveDistance * leaveDistance)
        {
            sessionActive = false;
            foreach (var s in seats) { s.lastAction = ""; s.folded = false; }
            RefreshLabels();
        }

        // First visit to this variant: explain the rules.
        if (rulesPanel == null || showingRules || rulesPanel.IsVisible || PlayerPrefs.GetInt(RulesKey, 0) == 1) return;
        if (sqr < rulesDistance * rulesDistance) ShowRules();
    }

    /// <summary>About as many tokens as the player has now, so the bots cannot simply outlast a short stack.</summary>
    int SimilarStack()
    {
        int baseline = Mathf.Max(TokenManager.Tokens, bigBlind * minBotStackBlinds);
        int stack = Mathf.RoundToInt(baseline * Random.Range(1f - botStackSpread, 1f + botStackSpread) / smallBlind) * smallBlind;
        return Mathf.Max(stack, bigBlind * 2);
    }

    // ------------------------------------------------------------ buttons

    public void OnDealPressed()
    {
        if (handRunning) { Popup("Rozdanie jeszcze trwa."); return; }
        StartCoroutine(HandRoutine());
    }

    public void OnFoldPressed() => PlayerChoose(PokerMove.Fold);
    public void OnCallPressed() => PlayerChoose(PokerMove.CheckCall);
    public void OnRaisePressed() => PlayerChoose(PokerMove.Raise);
    public void OnRulesPressed() => ShowRules();

    void PlayerChoose(PokerMove move)
    {
        if (awaitingPlayer) playerMove = move;
        else if (!handRunning) Popup("Najpierw naciśnij ROZDAJ.");
    }

    void ShowRules()
    {
        if (rulesPanel == null) return;
        showingRules = true;
        rulesPanel.Show(RulesText());
    }

    void OnRulesClosed()
    {
        if (!showingRules) return;
        showingRules = false;
        PlayerPrefs.SetInt(RulesKey, 1);
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------ hand flow

    IEnumerator HandRoutine()
    {
        if (TokenManager.Tokens < bigBlind)
        {
            Popup("Za mało żetonów!\nDo gry potrzebujesz co najmniej " + bigBlind + " żet.\nKup żetony w kasie.");
            yield break;
        }
        handRunning = true;

        ClearTable();
        bool newSession = !sessionActive;
        sessionActive = true;
        foreach (var s in seats)
        {
            s.hole.Clear();
            s.folded = s.allIn = s.acted = false;
            s.roundBet = s.totalBet = 0;
            s.lastAction = "";
            if (s.human) continue;
            if (newSession) s.botStack = SimilarStack();
            else if (s.botStack < bigBlind)
            {
                s.botStack = SimilarStack();
                s.lastAction = "Dokupił żetony";
            }
        }
        board.Clear();
        pot = 0;
        deck.Shuffle();

        dealer = Next(dealer);
        int sb = Next(dealer), bb = Next(sb);
        PlaceDealerButton();
        Post(seats[sb], smallBlind, "Mała ciemna");
        Post(seats[bb], bigBlind, "Duża ciemna");
        currentBet = bigBlind;
        street = 0;
        RefreshLabels();

        for (int round = 0; round < HoleCount; round++)
        {
            for (int k = 0, i = Next(dealer); k < seats.Length; k++, i = Next(i))
            {
                var s = seats[i];
                s.hole.Add(deck.Draw());
                s.views.Add(SpawnCard(s.hole[s.hole.Count - 1], s.human));
                LayoutHole(s);
                yield return new WaitForSeconds(dealDelay * 0.4f);
            }
        }

        yield return BettingRound(Next(bb), preflop: true);

        string[] streetNames = { "Flop", "Turn", "River" };
        int[] streetCards = { 3, 1, 1 };
        for (int st = 0; st < 3 && ActiveCount() > 1; st++)
        {
            street = st + 1;
            for (int k = 0; k < streetCards[st]; k++)
            {
                board.Add(deck.Draw());
                boardViews.Add(SpawnCard(board[board.Count - 1], true));
                LayoutBoard();
                yield return new WaitForSeconds(dealDelay);
            }
            foreach (var s in seats) { s.roundBet = 0; if (!s.folded && !s.allIn) s.lastAction = ""; }
            currentBet = 0;
            SetStatus(streetNames[st]);
            RefreshLabels();
            yield return BettingRound(Next(dealer), preflop: false);
        }

        yield return Showdown();
        handRunning = false;
        RefreshLabels();
    }

    IEnumerator BettingRound(int first, bool preflop)
    {
        betsThisRound = preflop ? 1 : 0; // the big blind counts as the first bet
        int betSize = street >= 2 ? bigBlind * 2 : bigBlind;
        foreach (var s in seats) s.acted = false;

        for (int i = first, guard = 0; guard < 500; i = Next(i), guard++)
        {
            if (ActiveCount() <= 1 || RoundSettled()) break;
            var s = seats[i];
            if (s.folded || s.allIn || (s.acted && s.roundBet == currentBet)) continue;

            int toCall = currentBet - s.roundBet;
            bool canRaise = betsThisRound < maxBetsPerRound && Stack(s) > toCall &&
                            seats.Any(o => o != s && !o.folded && !o.allIn);
            toAct = s;
            RefreshLabels();

            PokerMove move;
            if (s.human)
            {
                SetButtonLabels(toCall, canRaise, betSize);
                SetStatus("<color=#FFD24A>Twój ruch</color>\n<size=80%>" +
                          (toCall > 0 ? "Do sprawdzenia: " + Mathf.Min(toCall, Stack(s)) + " żet." : "Możesz czekać") + "</size>");
                playerMove = null;
                awaitingPlayer = true;
                while (playerMove == null) yield return null;
                awaitingPlayer = false;
                move = playerMove.Value;
                if (move == PokerMove.Raise && !canRaise) move = PokerMove.CheckCall;
                SetButtonLabels(0, false, betSize);
            }
            else
            {
                SetStatus("Ruch: " + s.name);
                yield return new WaitForSeconds(botThinkTime);
                move = PokerAI.Decide(Omaha, s.hole, board, toCall, pot, canRaise);
            }

            Apply(s, move, toCall, betSize);
            toAct = null;
            RefreshLabels();
        }
    }

    bool RoundSettled()
    {
        var canAct = seats.Where(s => !s.folded && !s.allIn).ToList();
        if (canAct.Count == 0) return true;
        if (canAct.Count == 1 && canAct[0].roundBet >= currentBet && seats.Count(s => !s.folded) > 1 &&
            seats.Where(s => !s.folded && s != canAct[0]).All(s => s.allIn)) return true;
        return canAct.All(s => s.acted && s.roundBet == currentBet);
    }

    void Apply(Seat s, PokerMove move, int toCall, int betSize)
    {
        switch (move)
        {
            case PokerMove.Fold:
                if (toCall == 0) goto case PokerMove.CheckCall; // never fold when checking is free
                s.folded = true;
                s.lastAction = "Pas";
                foreach (var v in s.views) v.SetActive(false);
                break;

            case PokerMove.CheckCall:
                if (toCall == 0) s.lastAction = "Czeka";
                else
                {
                    int paid = Pay(s, toCall);
                    s.lastAction = s.allIn ? "All-in " + paid : "Sprawdza " + paid;
                }
                break;

            case PokerMove.Raise:
                bool opening = currentBet == 0;
                Pay(s, currentBet + betSize - s.roundBet);
                if (s.roundBet > currentBet)
                {
                    currentBet = s.roundBet;
                    betsThisRound++;
                    foreach (var o in seats) if (o != s) o.acted = false;
                }
                s.lastAction = s.allIn ? "All-in " + s.roundBet : (opening ? "Stawia " : "Podbija do ") + s.roundBet;
                break;
        }
        s.acted = true;
    }

    IEnumerator Showdown()
    {
        var contenders = seats.Where(s => !s.folded).ToList();
        var player = seats[0];
        int playerBefore = TokenManager.Tokens;
        string headline;

        if (contenders.Count == 1)
        {
            var w = contenders[0];
            Win(w, pot);
            if (w.human) CasinoAudio.PlayRoundWon(transform.position + Vector3.up);
            headline = w.human
                ? "Wszyscy spasowali!\nWygrywasz pulę: <color=#FFD24A>" + pot + " żet.</color>"
                : "Pulę (" + pot + " żet.) bierze " + w.name + ".";
            w.lastAction = "Wygrywa " + pot;
        }
        else
        {
            // Reveal and score.
            var scores = new Dictionary<Seat, int>();
            foreach (var s in contenders)
            {
                scores[s] = HandEvaluator.Best(Omaha, s.hole, board);
                s.lastAction = HandEvaluator.Name(scores[s]);
                for (int i = 0; i < s.views.Count; i++) SetFaceUp(s.views[i], s.hole[i], true);
            }
            RefreshLabels();
            yield return new WaitForSeconds(0.6f);

            // Main pot and side pots: each contribution level is shared by the best hand that covered it.
            var won = seats.ToDictionary(s => s, s => 0);
            var levels = seats.Select(s => s.totalBet).Where(b => b > 0).Distinct().OrderBy(b => b).ToList();
            int prev = 0;
            foreach (int level in levels)
            {
                int part = seats.Sum(s => Mathf.Min(s.totalBet, level) - Mathf.Min(s.totalBet, prev));
                var eligible = contenders.Where(s => s.totalBet >= level).ToList();
                if (eligible.Count == 0) eligible = contenders;
                int top = eligible.Max(s => scores[s]);
                var winners = eligible.Where(s => scores[s] == top).ToList();
                for (int k = 0; k < winners.Count; k++)
                    won[winners[k]] += part / winners.Count + (k == 0 ? part % winners.Count : 0);
                prev = level;
            }

            foreach (var kv in won) Win(kv.Key, kv.Value);
            pot = 0;
            ShowSummary(contenders, scores, won);
            SetStatus("Koniec rozdania.\n<size=80%>Naciśnij ROZDAJ, aby zagrać dalej.</size>");
            yield break;
        }

        pot = 0;
        int net = TokenManager.Tokens - playerBefore - player.totalBet;
        if (!player.folded) Popup(headline, 5f);
        else Popup(headline + "\n<size=80%>Spasowałeś (" + (net >= 0 ? "+" : "") + net + " żet.)</size>", 4f);
        SetStatus("Koniec rozdania.\n<size=80%>Naciśnij ROZDAJ, aby zagrać dalej.</size>");
    }

    /// <summary>
    /// End-of-hand summary: the board, every hand that reached the showdown (best five cards and what they make),
    /// who won what, and why the winning hand was better.
    /// </summary>
    void ShowSummary(List<Seat> contenders, Dictionary<Seat, int> scores, Dictionary<Seat, int> won)
    {
        var player = seats[0];
        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>WYNIK ROZDANIA - ").Append(VariantName.ToUpper()).Append("</color></b>\n");
        sb.Append("<size=85%>Karty na stole: ").Append(CardsText(board)).Append("</size>\n\n");

        if (won[player] > 0) CasinoAudio.PlayRoundWon(transform.position + Vector3.up);
        if (won[player] > 0) sb.Append("<b>Wygrywasz <color=#FFD24A>").Append(won[player]).Append(" żet.</color>!</b>\n\n");
        else if (player.folded) sb.Append("<b>Spasowałeś</b> - rozdanie rozstrzygnęło się bez ciebie.\n\n");
        else sb.Append("<b>Przegrywasz to rozdanie.</b>\n\n");

        var best = new List<Card>();
        foreach (var s in contenders.OrderByDescending(c => scores[c]))
        {
            HandEvaluator.Best(Omaha, s.hole, board, best);
            sb.Append("<b>").Append(s.human ? "<color=#7CFC7C>Ty</color>" : s.name).Append("</b>");
            if (won[s] > 0) sb.Append("  <color=#FFD24A>+").Append(won[s]).Append(" żet.</color>");
            sb.Append("\n<size=90%>").Append(HandEvaluator.Describe(scores[s], best)).Append("</size>\n");
            sb.Append("<size=80%><color=#B0B0B0>układ z kart:</color> ").Append(CardsText(OrderForDisplay(best)))
              .Append("   <color=#B0B0B0>w ręce:</color> ").Append(CardsText(s.hole)).Append("</size>\n");
        }
        foreach (var s in seats.Where(s => s.folded))
            sb.Append("<size=80%><color=#888888>").Append(s.human ? "Ty: spasowałeś" : s.name + ": spasował").Append("</color></size>\n");

        // Why the best hand won: compare it with the best hand that lost.
        int top = contenders.Max(s => scores[s]);
        var losers = contenders.Where(s => scores[s] < top).ToList();
        string why = losers.Count == 0
            ? HandEvaluator.WhyBetter(top, top)
            : HandEvaluator.WhyBetter(top, losers.Max(s => scores[s]));
        sb.Append("\n<i>").Append(why).Append("</i>");
        if (Omaha) sb.Append("\n<size=75%><color=#B0B0B0>W Omaha układ to zawsze dokładnie 2 karty z ręki i 3 ze stołu.</color></size>");

        if (resultPanel != null) resultPanel.Show(sb.ToString(), resultSeconds);
        else Popup(sb.ToString(), resultSeconds);
    }

    // Groups first (pairs, trips...), then by rank, so "Q Q Q 7 7" reads naturally.
    static List<Card> OrderForDisplay(List<Card> cards) =>
        cards.OrderByDescending(c => cards.Count(o => o.rank == c.rank)).ThenByDescending(c => c.rank).ToList();

    static string CardsText(IEnumerable<Card> cards) =>
        string.Join(" ", cards.Select(c => (c.IsRed ? "<color=#FF6A5A>" : "<color=#FFFFFF>") + c + "</color>"));

    // ------------------------------------------------------------ chips

    int Stack(Seat s) => s.human ? TokenManager.Tokens : s.botStack;

    int Pay(Seat s, int amount)
    {
        int paid = Mathf.Min(amount, Stack(s));
        if (paid <= 0) { if (Stack(s) == 0) s.allIn = true; return 0; }
        if (s.human) TokenManager.TrySpend(paid);
        else s.botStack -= paid;
        s.roundBet += paid;
        s.totalBet += paid;
        pot += paid;
        if (Stack(s) == 0) s.allIn = true;
        return paid;
    }

    void Post(Seat s, int amount, string what)
    {
        int paid = Pay(s, amount);
        s.lastAction = what + " " + paid;
    }

    void Win(Seat s, int amount)
    {
        if (amount <= 0) return;
        if (s.human) TokenManager.Add(amount);
        else s.botStack += amount;
    }

    int Next(int i) => (i + 1) % seats.Length;
    int ActiveCount() => seats.Count(s => !s.folded);

    // ------------------------------------------------------------ visuals

    void ClearTable()
    {
        foreach (var s in seats) { foreach (var v in s.views) Destroy(v); s.views.Clear(); }
        foreach (var v in boardViews) Destroy(v);
        boardViews.Clear();
    }

    GameObject SpawnCard(Card card, bool faceUp)
    {
        var root = new GameObject("Card " + card);
        root.transform.SetParent(cardHolder, false);

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = new Vector3(cardSize.x, 0.002f, cardSize.y);
        body.transform.localPosition = new Vector3(0f, 0.001f, 0f);

        var face = new GameObject("Face").AddComponent<TextMeshPro>();
        face.transform.SetParent(root.transform, false);
        face.transform.localPosition = new Vector3(0f, 0.0025f, 0f);
        face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lying face up, top edge away from the player
        face.rectTransform.sizeDelta = cardSize * 0.9f;
        if (cardFont != null) face.font = cardFont;
        face.fontSize = 0.36f;
        face.alignment = TextAlignmentOptions.Center;
        face.textWrappingMode = TextWrappingModes.NoWrap;
        face.lineSpacing = -20f;
        face.fontStyle = FontStyles.Bold;

        SetFaceUp(root, card, faceUp);
        return root;
    }

    void SetFaceUp(GameObject view, Card card, bool faceUp)
    {
        var body = view.transform.Find("Body").GetComponent<Renderer>();
        body.sharedMaterial = faceUp ? cardFront : cardBack;
        var face = view.GetComponentInChildren<TextMeshPro>(true);
        face.gameObject.SetActive(faceUp);
        face.text = card.RankText + "\n<size=140%>" + card.SuitText + "</size>";
        face.color = card.IsRed ? new Color(0.8f, 0.05f, 0.1f) : new Color(0.05f, 0.05f, 0.08f);
    }

    void LayoutHole(Seat s)
    {
        if (s.cardAnchor == null) return;
        float spacing = s.human ? cardSize.x * 1.12f : cardSize.x * 0.6f;
        for (int i = 0; i < s.views.Count; i++)
        {
            float x = (i - (HoleCount - 1) / 2f) * spacing;
            var t = s.views[i].transform;
            t.position = s.cardAnchor.TransformPoint(new Vector3(x, 0.0005f * i, 0f));
            t.rotation = s.cardAnchor.rotation;
        }
    }

    void LayoutBoard()
    {
        for (int i = 0; i < boardViews.Count; i++)
        {
            var t = boardViews[i].transform;
            t.position = boardCards.TransformPoint(new Vector3((i - 2) * cardSize.x * 1.15f, 0f, 0f));
            t.rotation = boardCards.rotation;
        }
    }

    void PlaceDealerButton()
    {
        if (dealerButton == null) return;
        var anchor = seats[dealer].cardAnchor;
        dealerButton.gameObject.SetActive(true);
        Vector3 p = anchor.TransformPoint(new Vector3(-(HoleCount / 2f + 0.5f) * cardSize.x * 1.15f - 0.04f, 0f, 0f));
        p.y = boardCards.position.y + 0.004f;
        dealerButton.position = p;
    }

    void RefreshLabels()
    {
        if (seats == null) return;
        for (int i = 0; i < botLabels.Length && i + 1 < seats.Length; i++)
        {
            var s = seats[i + 1];
            if (botLabels[i] == null) continue;
            string color = s.folded ? "#888888" : s == toAct ? "#FFD24A" : "#FFFFFF";
            string text = "<color=" + color + ">" + s.name + "</color>";
            // Chip counts only appear once the player has sat down and dealt.
            if (sessionActive) text += "\n<color=#FFD24A>" + s.botStack + " żet.</color>";
            if (!string.IsNullOrEmpty(s.lastAction)) text += "\n<size=80%>" + s.lastAction + "</size>";
            botLabels[i].text = text;
        }
        if (potLabel != null)
            potLabel.text = VariantName + "\n<color=#FFD24A>Pula: " + pot + " żet.</color>" +
                            "\n<size=70%>Twoje żetony: " + TokenManager.Tokens + "</size>";
    }

    void OnTokensChanged(int _) => RefreshLabels();

    void SetButtonLabels(int toCall, bool canRaise, int betSize)
    {
        if (callButtonLabel != null) callButtonLabel.text = toCall > 0 ? "SPRAWDŹ\n" + toCall : "CZEKAJ";
        if (raiseButtonLabel != null) raiseButtonLabel.text = canRaise ? "PODBIJ\n+" + betSize : "PODBIJ";
    }

    void SetStatus(string text)
    {
        if (statusLabel != null) statusLabel.text = text;
    }

    void Popup(string text, float seconds = 3.5f)
    {
        if (popup != null) popup.Show(text, seconds);
    }

    // ------------------------------------------------------------ rules

    string RulesText()
    {
        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>").Append(VariantName.ToUpper()).Append(" - ZASADY</color></b>\n<size=80%>\n");
        if (Omaha)
        {
            sb.Append("• Dostajesz <b>4 zakryte karty</b>. Na stół trafia 5 kart wspólnych: flop (3), turn (1) i river (1).\n");
            sb.Append("• Układ 5 kart tworzysz z <b>dokładnie 2</b> swoich kart i <b>dokładnie 3</b> kart ze stołu.\n");
        }
        else
        {
            sb.Append("• Dostajesz <b>2 zakryte karty</b>. Na stół trafia 5 kart wspólnych: flop (3), turn (1) i river (1).\n");
            sb.Append("• Układ 5 kart tworzysz z <b>dowolnych</b> kart: swoich 2 i 5 wspólnych.\n");
        }
        sb.Append("• Przed rozdaniem kart i po każdej odsłonie jest licytacja. Na stole masz przyciski:\n");
        sb.Append("   <color=#FF6A5A>PASUJ</color> - oddajesz karty i rezygnujesz z rozdania,\n");
        sb.Append("   <color=#7CFC7C>CZEKAJ / SPRAWDŹ</color> - wyrównujesz stawkę (albo czekasz, gdy nikt nie stawiał),\n");
        sb.Append("   <color=#FFD24A>PODBIJ</color> - podnosisz stawkę.\n");
        sb.Append("• Ciemne: ").Append(smallBlind).Append('/').Append(bigBlind).Append(" żet. Podbicie: ").Append(bigBlind)
          .Append(" żet. (przed flopem i na flopie), ").Append(bigBlind * 2).Append(" żet. (turn i river).\n");
        sb.Append("• Pulę wygrywa najlepszy układ albo ostatni gracz, który nie spasował.\n\n");
        sb.Append("<b>Układy</b> (od najsłabszego): wysoka karta, para, dwie pary, trójka, strit, kolor, full, kareta, poker.\n");
        sb.Append("</size>");
        return sb.ToString();
    }
}
