using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Blackjack against the croupier, played for casino tokens, with two bots at the table playing their own hands.
/// <list type="bullet">
/// <item><b>Classic</b>: the croupier takes a face-down hole card and checks it for blackjack when showing an ace or a
/// ten; double on any first two cards.</item>
/// <item><b>European</b>: the croupier takes the second card only after the players are done (no hole card), so a
/// croupier blackjack also takes doubled and split bets; double only on 9, 10 or 11.</item>
/// </list>
/// Both: 6 decks, the croupier stands on every 17, blackjack pays 3:2, one split, split aces get one card each.
/// The table buttons (<see cref="PressButton"/>) call the public On...Pressed methods.
/// </summary>
public class BlackjackTable : MonoBehaviour, ICasinoGame
{
    public enum Variant { Classic, European }

    [SerializeField] Variant variant;
    [SerializeField] string[] botNames = { "Paweł", "Michał" };

    [Header("Rules")]
    [SerializeField] int decks = 6;
    [SerializeField] int[] betSizes = { 5, 10, 25, 50, 100 };
    [SerializeField] float dealDelay = 0.45f;
    [SerializeField] float botThinkTime = 0.8f;

    [Header("Layout")]
    [Tooltip("Where the player's hand lies (a split hand moves to the sides).")]
    [SerializeField] Transform playerCards;
    [SerializeField] Transform dealerCards;
    [Tooltip("One anchor per bot: the player's left bot first, then the right one.")]
    [SerializeField] Transform[] botCards;
    [Tooltip("Where the player stands; the rules appear when the headset comes this close.")]
    [SerializeField] Transform playerSpot;
    [SerializeField] float rulesDistance = 1.6f;
    [SerializeField] Vector2 cardSize = new Vector2(0.075f, 0.105f);
    [SerializeField] float splitOffset = 0.17f;

    [Header("Visuals")]
    [SerializeField] Material cardFront;
    [SerializeField] Material cardBack;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] int[] chipValues = { 1, 5, 10, 25, 100 };
    [SerializeField] Material[] chipMaterials;

    [Header("Displays")]
    [Tooltip("Name tags above the bots (same order as botCards).")]
    [SerializeField] TMP_Text[] botLabels;
    [SerializeField] TMP_Text statusLabel;
    [SerializeField] TMP_Text infoLabel;
    [SerializeField] TMP_Text betButtonLabel;
    [SerializeField] TMP_Text doubleButtonLabel;
    [SerializeField] TMP_Text splitButtonLabel;
    [SerializeField] FloatingPanel popup;
    [SerializeField] FloatingPanel rulesPanel;
    [SerializeField] FloatingPanel resultPanel;
    [SerializeField] float resultSeconds = 15f;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform head;

    enum Move { Hit, Stand, Double, Split }

    class Hand
    {
        public readonly List<Card> cards = new List<Card>();
        public readonly List<GameObject> views = new List<GameObject>();
        public Transform anchor;
        public Vector3 offset;      // in the anchor's space, for split hands
        public TextMeshPro label;   // total, next to the cards
        public Transform chips;
        public int bet;
        public bool done, doubled, fromSplit, splitAces;
        public string owner;
    }

    readonly Deck shoe = new Deck();
    readonly List<Hand> playerHands = new List<Hand>();
    readonly Hand[] botHands = new Hand[2];
    Hand dealer;
    Transform holder;
    int betIndex = 1;
    bool handRunning, showingRules, awaitingPlayer;
    Move? playerMove;
    bool holeHidden;

    bool European => variant == Variant.European;
    string VariantName => European ? "Blackjack europejski" : "Blackjack klasyczny";
    public string GameTitle => VariantName;
    public bool RoundInProgress => handRunning;
    string RulesKey => "Casino_BlackjackRulesSeen_" + variant;
    int Bet => betSizes[Mathf.Clamp(betIndex, 0, betSizes.Length - 1)];

    // ------------------------------------------------------------ card values

    static int Value(Card c) => c.rank == 14 ? 11 : Mathf.Min(c.rank, 10);

    /// <summary>Best total of a hand; <paramref name="soft"/> when an ace still counts as 11.</summary>
    static int Total(List<Card> cards, out bool soft)
    {
        int sum = 0, aces = 0;
        foreach (var c in cards)
        {
            sum += Value(c);
            if (c.rank == 14) aces++;
        }
        while (sum > 21 && aces > 0) { sum -= 10; aces--; }
        soft = aces > 0;
        return sum;
    }

    static int Total(List<Card> cards) => Total(cards, out _);

    static bool IsBlackjack(Hand h) => h.cards.Count == 2 && Total(h.cards) == 21 && !h.fromSplit;

    static string TotalText(List<Card> cards)
    {
        int t = Total(cards, out bool soft);
        if (t > 21) return "fura (" + t + ")";
        return soft && t < 21 ? (t - 10) + " / " + t : t.ToString();
    }

    // ------------------------------------------------------------ lifecycle

    void Awake()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        holder = new GameObject("Cards").transform;
        holder.SetParent(transform, false);
        shoe.Shuffle(decks);
        SetStatus("Wybierz STAWKĘ i naciśnij ROZDAJ.");
        RefreshButtons(null);
        RefreshInfo();
        for (int i = 0; i < botLabels.Length; i++) SetBotLabel(i, "");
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
        if (head == null || playerSpot == null || rulesPanel == null || showingRules || rulesPanel.IsVisible) return;
        if (PlayerPrefs.GetInt(RulesKey, 0) == 1) return;
        Vector3 d = head.position - playerSpot.position;
        d.y = 0f;
        if (d.sqrMagnitude < rulesDistance * rulesDistance) ShowRules();
    }

    // ------------------------------------------------------------ buttons

    public void OnDealPressed()
    {
        if (handRunning) { Popup("Rozdanie jeszcze trwa."); return; }
        StartCoroutine(HandRoutine());
    }

    public void OnBetPressed()
    {
        if (handRunning) { Popup("Stawkę zmienisz po rozdaniu."); return; }
        betIndex = (betIndex + 1) % betSizes.Length;
        RefreshInfo();
    }

    public void OnHitPressed() => PlayerChoose(Move.Hit);
    public void OnStandPressed() => PlayerChoose(Move.Stand);
    public void OnDoublePressed() => PlayerChoose(Move.Double);
    public void OnSplitPressed() => PlayerChoose(Move.Split);
    public void OnRulesPressed() => ShowRules();

    void PlayerChoose(Move move)
    {
        if (awaitingPlayer) playerMove = move;
        else if (!handRunning) Popup("Najpierw naciśnij ROZDAJ.");
    }

    // ------------------------------------------------------------ hand flow

    IEnumerator HandRoutine()
    {
        int bet = Bet;
        if (!TokenManager.TrySpend(bet))
        {
            Popup("Za mało żetonów!\nStawka to " + bet + " żet.\nKup żetony w kasie przy barze.");
            yield break;
        }
        handRunning = true;
        if (resultPanel != null) resultPanel.Hide();
        ClearTable();

        if (shoe.Count < decks * 52 / 4)
        {
            SetStatus("Krupier tasuje karty...");
            shoe.Shuffle(decks);
            yield return new WaitForSeconds(1.2f);
        }

        var player = NewHand(playerCards, "Ty", bet);
        playerHands.Add(player);
        for (int i = 0; i < botHands.Length; i++)
        {
            botHands[i] = botCards.Length > i && botCards[i] != null ? NewHand(botCards[i], BotName(i), betSizes[Random.Range(0, betSizes.Length)]) : null;
            SetBotLabel(i, "");
        }
        dealer = NewHand(dealerCards, "Krupier", 0);
        RefreshInfo();

        // Deal from the croupier's left (the player's right): right bot, player, left bot, croupier.
        SetStatus("Rozdanie...");
        var order = new List<Hand>();
        if (botHands[1] != null) order.Add(botHands[1]);
        order.Add(player);
        if (botHands[0] != null) order.Add(botHands[0]);
        for (int round = 0; round < 2; round++)
        {
            foreach (var h in order) { Deal(h, true); yield return new WaitForSeconds(dealDelay); }
            if (round == 0 || !European)
            {
                holeHidden = round == 1; // set first, so the total next to the cards keeps the hole card secret
                Deal(dealer, round == 0); // classic: the second card is the face-down hole card
                yield return new WaitForSeconds(dealDelay);
            }
        }

        // Classic: with an ace or a ten showing, the croupier checks the hole card for blackjack.
        bool dealerBlackjackKnown = false;
        if (!European && Value(dealer.cards[0]) >= 10)
        {
            SetStatus("Krupier sprawdza, czy ma blackjacka...");
            yield return new WaitForSeconds(1f);
            if (Total(dealer.cards) == 21)
            {
                RevealHole();
                dealerBlackjackKnown = true;
                SetStatus("Krupier ma blackjacka!");
                yield return new WaitForSeconds(1f);
            }
        }

        if (!dealerBlackjackKnown)
        {
            if (botHands[1] != null) yield return BotTurn(1);
            yield return PlayerTurn();
            if (botHands[0] != null) yield return BotTurn(0);
            yield return DealerTurn();
        }

        Settle();
        handRunning = false;
        RefreshButtons(null);
        RefreshInfo();
    }

    IEnumerator PlayerTurn()
    {
        for (int i = 0; i < playerHands.Count; i++)
        {
            var hand = playerHands[i];
            if (hand.cards.Count < 2) { Deal(hand, true); yield return new WaitForSeconds(dealDelay); }
            if (IsBlackjack(hand)) { hand.done = true; SetStatus("<color=#FFD24A>Blackjack!</color>"); yield return new WaitForSeconds(0.8f); continue; }

            while (!hand.done)
            {
                int total = Total(hand.cards);
                if (total >= 21 || hand.splitAces) { hand.done = true; break; }

                bool canDouble = hand.cards.Count == 2 && !hand.doubled && TokenManager.Tokens >= hand.bet &&
                                 (!European || (total >= 9 && total <= 11));
                bool canSplit = hand.cards.Count == 2 && playerHands.Count == 1 && Value(hand.cards[0]) == Value(hand.cards[1]) &&
                                TokenManager.Tokens >= hand.bet;
                RefreshButtons(hand, canDouble, canSplit);
                string which = playerHands.Count > 1 ? " (ręka " + (i + 1) + " z " + playerHands.Count + ")" : "";
                SetStatus("<color=#FFD24A>Twój ruch" + which + "</color>\n<size=80%>Masz " + TotalText(hand.cards) +
                          ", krupier pokazuje " + Value(dealer.cards[0]) + "</size>");

                playerMove = null;
                awaitingPlayer = true;
                while (playerMove == null) yield return null;
                awaitingPlayer = false;
                var move = playerMove.Value;
                if (move == Move.Double && !canDouble) { Popup(DoubleRefusal(hand)); continue; }
                if (move == Move.Split && !canSplit) { Popup("Rozdzielić możesz tylko dwie karty o tej samej wartości (raz na rozdanie)."); continue; }
                // The extra stake is taken now: tokens may have been spent elsewhere while the table waited.
                if ((move == Move.Double || move == Move.Split) && !TokenManager.TrySpend(hand.bet))
                {
                    Popup("Za mało żetonów - potrzebujesz jeszcze " + hand.bet + " żet.");
                    continue;
                }
                RefreshButtons(null);

                switch (move)
                {
                    case Move.Hit:
                        Deal(hand, true);
                        yield return new WaitForSeconds(dealDelay);
                        break;
                    case Move.Stand:
                        hand.done = true;
                        break;
                    case Move.Double:
                        hand.bet *= 2;
                        hand.doubled = true;
                        RebuildChips(hand);
                        Deal(hand, true);
                        hand.done = true;
                        yield return new WaitForSeconds(dealDelay);
                        break;
                    case Move.Split:
                        yield return Split(hand);
                        break;
                }
                RefreshInfo();
            }
            RefreshHandLabel(hand);
        }
        RefreshButtons(null);
    }

    string DoubleRefusal(Hand hand)
    {
        if (hand.cards.Count != 2) return "Podwoić możesz tylko na dwóch pierwszych kartach.";
        if (TokenManager.Tokens < hand.bet) return "Za mało żetonów, żeby podwoić stawkę.";
        return "W blackjacku europejskim podwajasz tylko przy 9, 10 lub 11.";
    }

    /// <summary>Splits the pair into two hands; the second stake has already been taken.</summary>
    IEnumerator Split(Hand hand)
    {
        var second = NewHand(hand.anchor, "Ty", hand.bet);
        second.fromSplit = hand.fromSplit = true;
        second.splitAces = hand.splitAces = hand.cards[0].rank == 14;
        second.offset = new Vector3(splitOffset, 0f, 0f);
        hand.offset = new Vector3(-splitOffset, 0f, 0f);

        second.cards.Add(hand.cards[1]);
        second.views.Add(hand.views[1]);
        hand.cards.RemoveAt(1);
        hand.views.RemoveAt(1);
        playerHands.Add(second);
        Layout(hand); Layout(second);
        RebuildChips(hand); RebuildChips(second);

        Deal(hand, true);
        yield return new WaitForSeconds(dealDelay);
        if (hand.splitAces)
        {
            Deal(second, true);
            yield return new WaitForSeconds(dealDelay);
            hand.done = second.done = true;
            SetStatus("Rozdzielone asy dostają po jednej karcie.");
            yield return new WaitForSeconds(0.8f);
        }
    }

    IEnumerator BotTurn(int i)
    {
        var hand = botHands[i];
        int up = Value(dealer.cards[0]);
        SetBotLabel(i, "myśli...");
        while (true)
        {
            int total = Total(hand.cards, out bool soft);
            // Simple basic strategy: hit soft 17 or less, hit hard 12-16 against a 7 or higher.
            bool hit = soft ? total <= 17 : total <= 11 || (total <= 16 && up >= 7);
            if (IsBlackjack(hand) || total >= 21 || !hit) break;
            yield return new WaitForSeconds(botThinkTime);
            Deal(hand, true);
        }
        SetBotLabel(i, IsBlackjack(hand) ? "Blackjack!" : TotalText(hand.cards));
        yield return new WaitForSeconds(botThinkTime * 0.6f);
    }

    IEnumerator DealerTurn()
    {
        SetStatus("Ruch krupiera");
        if (European) { Deal(dealer, true); yield return new WaitForSeconds(dealDelay); }
        else { RevealHole(); yield return new WaitForSeconds(dealDelay); }

        // The croupier only draws if somebody is still in the game.
        bool anyAlive = playerHands.Any(h => Total(h.cards) <= 21 && !IsBlackjack(h)) ||
                        botHands.Any(h => h != null && Total(h.cards) <= 21 && !IsBlackjack(h));
        if (European && IsBlackjack(dealer)) anyAlive = false;
        while (anyAlive && Total(dealer.cards) < 17)
        {
            yield return new WaitForSeconds(dealDelay);
            Deal(dealer, true);
        }
        yield return new WaitForSeconds(0.5f);
    }

    void RevealHole()
    {
        if (!holeHidden || dealer.views.Count < 2) return;
        holeHidden = false;
        CardView.SetFaceUp(dealer.views[1], dealer.cards[1], true, cardFront, cardBack);
        RefreshHandLabel(dealer);
    }

    // ------------------------------------------------------------ settling

    enum Outcome { Lose, Push, Win, Blackjack }

    Outcome Judge(Hand h, out string why)
    {
        int me = Total(h.cards), them = Total(dealer.cards);
        bool dealerBj = IsBlackjack(dealer);
        if (me > 21) { why = "Przekroczyłeś 21 (fura) - przegrywasz stawkę."; return Outcome.Lose; }
        if (IsBlackjack(h))
        {
            if (dealerBj) { why = "Ty i krupier macie blackjacka - remis, stawka wraca."; return Outcome.Push; }
            why = "Blackjack (as + karta za 10) wypłaca 3 do 2" + (h.bet % 2 == 1 ? " (zaokrąglone w dół do pełnego żetonu)." : "."); return Outcome.Blackjack;
        }
        if (dealerBj)
        {
            why = "Krupier ma blackjacka - przegrywasz." + (European && (h.doubled || h.fromSplit) ? " W wersji europejskiej przepadają też podwojenia i rozdzielenia." : "");
            return Outcome.Lose;
        }
        if (them > 21) { why = "Krupier przekroczył 21 - wygrywasz."; return Outcome.Win; }
        if (me > them) { why = "Twoje " + me + " jest bliżej 21 niż " + them + " krupiera."; return Outcome.Win; }
        if (me == them) { why = "Remis (po " + me + ") - stawka wraca do ciebie."; return Outcome.Push; }
        why = "Krupier ma " + them + ", a ty " + me + " - przegrywasz."; return Outcome.Lose;
    }

    void Settle()
    {
        RevealHole();
        int staked = 0, returned = 0;
        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>WYNIK ROZDANIA - ").Append(VariantName.ToUpper()).Append("</color></b>\n\n");
        sb.Append("<b>Krupier:</b> ").Append(CardView.Text(dealer.cards)).Append(" = <b>")
          .Append(IsBlackjack(dealer) ? "blackjack" : TotalText(dealer.cards)).Append("</b>\n\n");

        for (int i = 0; i < playerHands.Count; i++)
        {
            var h = playerHands[i];
            var outcome = Judge(h, out string why);
            int pay = outcome == Outcome.Blackjack ? h.bet + h.bet * 3 / 2 : outcome == Outcome.Win ? h.bet * 2 : outcome == Outcome.Push ? h.bet : 0;
            staked += h.bet;
            returned += pay;
            string verdict = outcome == Outcome.Lose ? "<color=#FF6A5A>PRZEGRANA</color>" :
                             outcome == Outcome.Push ? "<color=#B0B0B0>REMIS</color>" :
                             "<color=#7CFC7C>WYGRANA</color>";
            sb.Append("<b>").Append(playerHands.Count > 1 ? "Twoja ręka " + (i + 1) : "Twoja ręka").Append(":</b> ")
              .Append(CardView.Text(h.cards)).Append(" = <b>").Append(IsBlackjack(h) ? "blackjack" : TotalText(h.cards)).Append("</b>");
            if (h.doubled) sb.Append(" <size=80%>(podwojona)</size>");
            sb.Append("\n").Append(verdict).Append("  <size=85%>stawka ").Append(h.bet).Append(" żet.");
            if (pay - h.bet != 0) sb.Append(", ").Append(pay - h.bet > 0 ? "+" : "").Append(pay - h.bet).Append(" żet.");
            sb.Append("</size>\n<size=85%><i>").Append(why).Append("</i></size>\n\n");
            SetHandLabel(h, TotalText(h.cards) + "  " + verdict);
        }
        if (returned > 0) TokenManager.Add(returned);

        int net = returned - staked;
        sb.Append("<b>Razem: ").Append(net > 0 ? "<color=#FFD24A>+" + net : net < 0 ? "<color=#FF6A5A>" + net : "<color=#B0B0B0>0")
          .Append(" żet.</color></b>\n");

        var bots = new List<string>();
        for (int i = 0; i < botHands.Length; i++)
        {
            if (botHands[i] == null) continue;
            var o = Judge(botHands[i], out _);
            string res = o == Outcome.Lose ? "przegrywa" : o == Outcome.Push ? "remis" : "wygrywa";
            SetBotLabel(i, (IsBlackjack(botHands[i]) ? "Blackjack" : TotalText(botHands[i].cards)) + " - " + res);
            bots.Add(BotName(i) + ": " + (IsBlackjack(botHands[i]) ? "blackjack" : TotalText(botHands[i].cards)) + " - " + res);
        }
        if (bots.Count > 0) sb.Append("<size=75%><color=#B0B0B0>").Append(string.Join("   |   ", bots)).Append("</color></size>");

        if (net > 0) CasinoAudio.PlayRoundWon(transform.position + Vector3.up);
        SetStatus("Koniec rozdania (" + (net > 0 ? "+" : "") + net + " żet.)\n<size=80%>Naciśnij ROZDAJ, aby zagrać dalej.</size>");
        if (resultPanel != null) resultPanel.Show(sb.ToString(), resultSeconds);
        else Popup(sb.ToString(), resultSeconds);
    }

    // ------------------------------------------------------------ cards and chips

    Hand NewHand(Transform anchor, string owner, int bet)
    {
        var h = new Hand { anchor = anchor, owner = owner, bet = bet };
        if (bet > 0) RebuildChips(h);
        return h;
    }

    void Deal(Hand h, bool faceUp)
    {
        var card = shoe.Draw();
        h.cards.Add(card);
        h.views.Add(CardView.Spawn(card, faceUp, holder, cardSize, cardFront, cardBack, font));
        Layout(h);
        RefreshHandLabel(h);
    }

    // Cards overlap diagonally, as dealt on a real blackjack table.
    void Layout(Hand h)
    {
        if (h.anchor == null) return;
        for (int i = 0; i < h.views.Count; i++)
        {
            var t = h.views[i].transform;
            t.position = h.anchor.TransformPoint(h.offset + new Vector3(i * cardSize.x * 0.42f, 0.0006f * i, i * cardSize.y * 0.22f));
            t.rotation = h.anchor.rotation;
        }
        if (h.chips != null) h.chips.position = h.anchor.TransformPoint(h.offset + new Vector3(0f, 0f, -cardSize.y * 0.5f - 0.05f));
        RefreshHandLabel(h);
    }

    void RebuildChips(Hand h)
    {
        if (h.chips != null) Destroy(h.chips.gameObject);
        h.chips = null;
        if (h.bet <= 0 || h.anchor == null) return;
        h.chips = ChipStack.Build(holder, h.anchor.TransformPoint(h.offset + new Vector3(0f, 0f, -cardSize.y * 0.5f - 0.05f)),
                                  h.anchor.rotation, h.bet, chipValues, chipMaterials, font);
    }

    void RefreshHandLabel(Hand h)
    {
        if (h.cards.Count == 0) return;
        if (h == dealer && holeHidden) SetHandLabel(h, Value(h.cards[0]) + " + ?");
        else SetHandLabel(h, IsBlackjack(h) ? "<color=#FFD24A>Blackjack!</color>" : TotalText(h.cards));
    }

    // Total next to the cards, on the player's left of the hand.
    void SetHandLabel(Hand h, string text)
    {
        if (h.anchor == null) return;
        if (h.label == null)
        {
            h.label = new GameObject("Total").AddComponent<TextMeshPro>();
            h.label.transform.SetParent(holder, false);
            if (font != null) h.label.font = font;
            h.label.fontSize = 0.38f;
            h.label.fontStyle = FontStyles.Bold;
            h.label.alignment = TextAlignmentOptions.Right;
            h.label.textWrappingMode = TextWrappingModes.NoWrap;
            h.label.rectTransform.sizeDelta = new Vector2(0.16f, 0.04f);
            h.label.outlineWidth = 0.2f;
            h.label.outlineColor = Color.black;
        }
        h.label.transform.position = h.anchor.TransformPoint(h.offset + new Vector3(-cardSize.x * 0.5f - 0.09f, 0.002f, 0f));
        h.label.transform.rotation = h.anchor.rotation * Quaternion.Euler(90f, 0f, 0f);
        h.label.text = text;
    }

    void ClearTable()
    {
        foreach (Transform t in holder) Destroy(t.gameObject);
        playerHands.Clear();
        for (int i = 0; i < botHands.Length; i++) botHands[i] = null;
        dealer = null;
        holeHidden = false;
    }

    // ------------------------------------------------------------ displays

    string BotName(int i) => i < botNames.Length ? botNames[i] : "Gracz " + (i + 1);

    void SetBotLabel(int i, string state)
    {
        if (botLabels == null || i >= botLabels.Length || botLabels[i] == null) return;
        botLabels[i].text = BotName(i) + (string.IsNullOrEmpty(state) ? "" : "\n<size=75%>" + state + "</size>");
    }

    void RefreshButtons(Hand hand, bool canDouble = false, bool canSplit = false)
    {
        const string off = "#8A8A8A";
        if (doubleButtonLabel != null)
            doubleButtonLabel.text = hand != null && canDouble ? "PODWÓJ\n<size=75%>+" + hand.bet + "</size>" : "<color=" + off + ">PODWÓJ</color>";
        if (splitButtonLabel != null)
            splitButtonLabel.text = hand != null && canSplit ? "ROZDZIEL\n<size=75%>+" + hand.bet + "</size>" : "<color=" + off + ">ROZDZIEL</color>";
    }

    void RefreshInfo()
    {
        if (betButtonLabel != null) betButtonLabel.text = "STAWKA\n" + Bet;
        if (infoLabel == null) return;
        int onTable = playerHands.Sum(h => h.bet);
        infoLabel.text = "Stawka: " + Bet + " żet." + (handRunning && onTable > Bet ? "\n<size=80%>na stole: " + onTable + " żet.</size>" : "");
    }

    void OnTokensChanged(int _) => RefreshInfo();

    void SetStatus(string text)
    {
        if (statusLabel != null) statusLabel.text = text;
    }

    void Popup(string text, float seconds = 3.5f)
    {
        if (popup != null) popup.Show(text, seconds);
    }

    // ------------------------------------------------------------ rules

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

    string RulesText()
    {
        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>").Append(VariantName.ToUpper()).Append(" - JAK ZAGRAĆ</color></b>\n<size=78%>\n");
        sb.Append("<b>Cel:</b> mieć więcej punktów niż krupier, ale nie więcej niż 21. Karty 2-10 liczą się według numeru, ")
          .Append("J, Q, K za 10, as za 1 albo 11. As z kartą za 10 to <b>blackjack</b>.\n\n");
        sb.Append("<b>1.</b> Przyciskiem <color=#FFD24A>STAWKA</color> wybierz stawkę, potem naciśnij <color=#6AA8FF>ROZDAJ</color>.\n");
        sb.Append("<b>2.</b> W swoim ruchu wybierz:\n");
        sb.Append("   <color=#7CFC7C>DOBIERZ</color> - kolejna karta,   <color=#FF6A5A>STÓJ</color> - kończysz z tym, co masz,\n");
        sb.Append("   <color=#FFD24A>PODWÓJ</color> - podwajasz stawkę i dostajesz dokładnie jedną kartę")
          .Append(European ? " (tylko przy 9, 10 lub 11)" : "").Append(",\n");
        sb.Append("   <color=#FFD24A>ROZDZIEL</color> - dwie karty o tej samej wartości grają jako dwie ręce (druga stawka).\n");
        sb.Append("<b>3.</b> Krupier dobiera do 17 i staje. Kto bliżej 21, wygrywa.\n\n");
        sb.Append("<b>Wypłaty:</b> wygrana 1 do 1, blackjack 3 do 2, remis - stawka wraca.\n");
        sb.Append("<color=#B0B0B0>Wypłatę 3 do 2 zaokrąglamy w dół do pełnego żetonu (stawka 5 → +7).</color>\n");
        if (European)
            sb.Append("<b>Wersja europejska:</b> krupier bierze drugą kartę dopiero po graczach. ")
              .Append("Jeśli ma blackjacka, zabiera też podwojone i rozdzielone stawki.\n");
        else
            sb.Append("<b>Wersja klasyczna:</b> krupier ma jedną kartę zakrytą. Gdy pokazuje asa lub 10, ")
              .Append("od razu sprawdza blackjacka - wtedy tracisz tylko pierwszą stawkę.\n");
        sb.Append("<color=#B0B0B0>Talia: ").Append(decks).Append(" talii. Bez ubezpieczenia i poddania.</color>");
        sb.Append("</size>");
        return sb.ToString();
    }
}
