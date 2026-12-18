using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Baccarat for casino tokens. Two hands are dealt, GRACZ (player) and BANKIER (banker); the one nearer to 9 wins.
/// Cards 2-9 count their number, aces 1, tens and pictures 0; only the last digit of the total counts.
/// <list type="bullet">
/// <item><b>Punto Banco</b>: the player bets on GRACZ (1:1), BANKIER (1:1 minus 5% commission) or REMIS (8:1);
/// both hands are played by the fixed third-card rules. On a tie GRACZ and BANKIER bets are returned.</item>
/// <item><b>Chemin de fer</b>: the player holds the GRACZ hand against the bank held by one of the bots and decides
/// whether to draw with a total of 5; the bank plays by the banker's table. Winning pays 1:1, a tie returns the
/// stake. When the bank loses it passes to the next bot.</item>
/// </list>
/// The table buttons (<see cref="PressButton"/>) call the public On...Pressed methods.
/// </summary>
public class BaccaratTable : MonoBehaviour, ICasinoGame
{
    public enum Variant { PuntoBanco, CheminDeFer }

    const int BetPlayer = 0, BetBanker = 1, BetTie = 2;
    static readonly string[] BetNames = { "GRACZ", "BANKIER", "REMIS" };

    [SerializeField] Variant variant;
    [SerializeField] string[] botNames = { "Dominik", "Mateusz" };

    [Header("Rules")]
    [SerializeField] int decks = 8;
    [SerializeField] int[] betSizes = { 5, 10, 25, 50, 100 };
    [SerializeField] int maxBetPerArea = 500;
    [Range(0f, 0.2f)] [SerializeField] float bankerCommission = 0.05f;
    [SerializeField] float dealDelay = 0.55f;

    [Header("Layout")]
    [SerializeField] Transform playerCards;
    [SerializeField] Transform bankerCards;
    [Tooltip("Where the chips lie for GRACZ, BANKIER and REMIS (Chemin de fer uses the first one).")]
    [SerializeField] Transform[] betAreas;
    [SerializeField] Transform playerSpot;
    [SerializeField] float rulesDistance = 1.6f;
    [SerializeField] Vector2 cardSize = new Vector2(0.075f, 0.105f);

    [Header("Visuals")]
    [SerializeField] Material cardFront;
    [SerializeField] Material cardBack;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] int[] chipValues = { 1, 5, 10, 25, 100 };
    [SerializeField] Material[] chipMaterials;

    [Header("Displays")]
    [SerializeField] TMP_Text[] botLabels;
    [SerializeField] TMP_Text statusLabel;
    [SerializeField] TMP_Text playerTotalLabel;
    [SerializeField] TMP_Text bankerTotalLabel;
    [SerializeField] TMP_Text betButtonLabel;
    [SerializeField] TMP_Text drawButtonLabel;
    [SerializeField] TMP_Text standButtonLabel;
    [SerializeField] FloatingPanel popup;
    [SerializeField] FloatingPanel rulesPanel;
    [SerializeField] FloatingPanel resultPanel;
    [SerializeField] float resultSeconds = 15f;
    [SerializeField] Transform head;

    readonly Deck shoe = new Deck();
    readonly List<Card> player = new List<Card>();
    readonly List<Card> banker = new List<Card>();
    readonly int[] stakes = new int[3];
    readonly Transform[] chipStacks = new Transform[3];
    readonly string[] botBets = new string[2];
    readonly int[] botStakes = new int[2];
    readonly int[] botBetOn = new int[2];
    Transform holder;
    int betIndex = 1;
    int bankHolder; // Chemin de fer: the bot holding the bank
    bool handRunning, showingRules, awaitingChoice;
    bool? drawChoice;

    bool Chemin => variant == Variant.CheminDeFer;
    string VariantName => Chemin ? "Chemin de fer" : "Punto Banco";
    public string GameTitle => "Baccarat " + VariantName;
    public bool RoundInProgress => handRunning || stakes[0] + stakes[1] + stakes[2] > 0;
    string RulesKey => "Casino_BaccaratRulesSeen_" + variant;
    int Bet => betSizes[Mathf.Clamp(betIndex, 0, betSizes.Length - 1)];

    // ------------------------------------------------------------ card values

    public static int Value(Card c) => c.rank == 14 ? 1 : c.rank >= 10 ? 0 : c.rank;

    public static int Total(List<Card> cards)
    {
        int sum = 0;
        foreach (var c in cards) sum += Value(c);
        return sum % 10;
    }

    /// <summary>
    /// The banker's third-card table: does the banker draw with <paramref name="bankerTotal"/> when the player drew
    /// a third card worth <paramref name="playerThird"/> (-1 = the player stood)?
    /// </summary>
    public static bool BankerDraws(int bankerTotal, int playerThird)
    {
        if (playerThird < 0) return bankerTotal <= 5;
        switch (bankerTotal)
        {
            case 0: case 1: case 2: return true;
            case 3: return playerThird != 8;
            case 4: return playerThird >= 2 && playerThird <= 7;
            case 5: return playerThird >= 4 && playerThird <= 7;
            case 6: return playerThird == 6 || playerThird == 7;
            default: return false;
        }
    }

    int CommissionPercent => Mathf.RoundToInt(bankerCommission * 100f);

    /// <summary>
    /// Commission on a winning BANKIER stake, in whole tokens rounded up (5% of 100 = 5, of 25 = 2, of 5 = 1).
    /// Integer maths: a float product such as 100 * 0.95f can land just under a whole number.
    /// </summary>
    public int Commission(int stake) => (stake * CommissionPercent + 99) / 100;

    // ------------------------------------------------------------ lifecycle

    void Awake()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        holder = new GameObject("Cards").transform;
        holder.SetParent(transform, false);
        shoe.Shuffle(decks);
        SetStatus(Chemin ? "Wybierz STAWKĘ i naciśnij BANCO." : "Postaw na GRACZA, BANKIERA lub REMIS i naciśnij ROZDAJ.");
        RefreshButtons();
        for (int i = 0; i < botLabels.Length; i++) SetBotLabel(i, "");
    }

    void OnEnable() { if (rulesPanel != null) rulesPanel.Closed += OnRulesClosed; }
    void OnDisable() { if (rulesPanel != null) rulesPanel.Closed -= OnRulesClosed; }

    void Update()
    {
        if (head == null || playerSpot == null || rulesPanel == null || showingRules || rulesPanel.IsVisible) return;
        if (PlayerPrefs.GetInt(RulesKey, 0) == 1) return;
        Vector3 d = head.position - playerSpot.position;
        d.y = 0f;
        if (d.sqrMagnitude < rulesDistance * rulesDistance) ShowRules();
    }

    // ------------------------------------------------------------ buttons

    public void OnRulesPressed() => ShowRules();

    public void OnBetSizePressed()
    {
        if (handRunning) { Popup("Stawkę zmienisz po rozdaniu."); return; }
        betIndex = (betIndex + 1) % betSizes.Length;
        RefreshButtons();
    }

    public void OnBetPlayerPressed() => AddBet(BetPlayer);
    public void OnBetBankerPressed() => AddBet(BetBanker);
    public void OnBetTiePressed() => AddBet(BetTie);

    public void OnClearPressed()
    {
        if (handRunning) { Popup("Rozdanie trwa."); return; }
        int refund = stakes[0] + stakes[1] + stakes[2];
        if (refund == 0) return;
        for (int i = 0; i < 3; i++) stakes[i] = 0;
        TokenManager.Add(refund);
        RebuildChips();
        SetStatus("Zakłady zdjęte (" + refund + " żet. wraca do ciebie).");
    }

    public void OnDealPressed()
    {
        if (handRunning) { Popup("Rozdanie jeszcze trwa."); return; }
        if (Chemin)
        {
            if (!TokenManager.TrySpend(Bet)) { Popup("Za mało żetonów!\nStawka to " + Bet + " żet.\nKup żetony w kasie przy barze."); return; }
            stakes[BetPlayer] = Bet;
            RebuildChips();
        }
        else if (stakes[0] + stakes[1] + stakes[2] == 0) { Popup("Najpierw postaw zakład:\nGRACZ, BANKIER albo REMIS."); return; }
        StartCoroutine(HandRoutine());
    }

    public void OnDrawPressed() { if (awaitingChoice) drawChoice = true; }
    public void OnStandPressed() { if (awaitingChoice) drawChoice = false; }

    void AddBet(int area)
    {
        if (Chemin) return;
        if (handRunning) { Popup("Zakłady są zamknięte - trwa rozdanie."); return; }
        int bet = Bet;
        if (stakes[area] + bet > maxBetPerArea) { Popup("Na jedno pole możesz postawić najwyżej " + maxBetPerArea + " żet."); return; }
        if (!TokenManager.TrySpend(bet)) { Popup("Za mało żetonów!\nKup żetony w kasie przy barze."); return; }
        stakes[area] += bet;
        RebuildChips();
        SetStatus("Na " + BetNames[area] + ": " + stakes[area] + " żet.  <size=80%>Naciśnij ROZDAJ.</size>");
    }

    // ------------------------------------------------------------ hand

    IEnumerator HandRoutine()
    {
        handRunning = true;
        if (resultPanel != null) resultPanel.Hide();
        foreach (Transform t in holder) Destroy(t.gameObject);
        player.Clear();
        banker.Clear();
        SetTotals();
        if (shoe.Count < 20) { SetStatus("Krupier tasuje karty..."); shoe.Shuffle(decks); yield return new WaitForSeconds(1.2f); }
        PlaceBotBets();

        SetStatus("Rozdanie...");
        // Player, banker, player, banker.
        for (int i = 0; i < 2; i++)
        {
            Deal(player, playerCards); yield return new WaitForSeconds(dealDelay);
            Deal(banker, bankerCards); yield return new WaitForSeconds(dealDelay);
        }

        var notes = new List<string>();
        int p = Total(player), b = Total(banker);
        int playerThird = -1;
        if (p >= 8 || b >= 8)
            notes.Add("<b>" + (p >= 8 && b >= 8 ? "Obie ręce mają" : p >= 8 ? "Gracz ma" : "Bankier ma") + " naturalną " + Mathf.Max(p, b) +
                      "</b> - nikt nie dobiera trzeciej karty.");
        else
        {
            bool draw;
            if (Chemin && p == 5)
            {
                awaitingChoice = true;
                drawChoice = null;
                RefreshButtons();
                SetStatus("<color=#FFD24A>Masz 5 - dobierasz czy stoisz?</color>\n<size=80%>DOBIERZ albo STÓJ</size>");
                while (drawChoice == null) yield return null;
                awaitingChoice = false;
                RefreshButtons();
                draw = drawChoice.Value;
                notes.Add("Gracz (ty) miał 5 i " + (draw ? "zdecydował się dobrać." : "postanowił stać."));
            }
            else
            {
                draw = p <= 5;
                notes.Add("Gracz miał " + p + (draw ? " - dobiera trzecią kartę (0-5 zawsze dobiera)." : " - stoi (6 i 7 stoją)."));
            }
            if (draw)
            {
                yield return new WaitForSeconds(dealDelay * 0.5f);
                Deal(player, playerCards);
                playerThird = Value(player[2]);
                yield return new WaitForSeconds(dealDelay);
            }

            bool bankerDraws = BankerDraws(b, playerThird);
            notes.Add("Bankier miał " + b + (playerThird < 0
                ? (bankerDraws ? " - dobiera (gracz stał, a bankier dobiera przy 0-5)." : " - stoi (gracz stał, a bankier stoi przy 6-7).")
                : (bankerDraws ? " - dobiera, bo trzecia karta gracza to " + playerThird + " (tabela bankiera)."
                               : " - stoi, bo trzecia karta gracza to " + playerThird + " (tabela bankiera).")));
            if (bankerDraws)
            {
                yield return new WaitForSeconds(dealDelay * 0.5f);
                Deal(banker, bankerCards);
                yield return new WaitForSeconds(dealDelay);
            }
        }

        yield return new WaitForSeconds(0.4f);
        Settle(notes);
        handRunning = false;
        RefreshButtons();
    }

    void Settle(List<string> notes)
    {
        int p = Total(player), b = Total(banker);
        int winner = p > b ? BetPlayer : b > p ? BetBanker : BetTie;
        string winnerText = winner == BetPlayer ? "<color=#6AA8FF>WYGRYWA GRACZ</color>" :
                            winner == BetBanker ? "<color=#FF6A5A>WYGRYWA BANKIER</color>" : "<color=#7CFC7C>REMIS</color>";

        int staked = stakes[0] + stakes[1] + stakes[2], returned = 0;
        var lines = new List<string>();
        for (int area = 0; area < 3; area++)
        {
            int s = stakes[area];
            if (s == 0) continue;
            int pay = 0;
            string why;
            if (Chemin)
            {
                pay = winner == BetPlayer ? s * 2 : winner == BetTie ? s : 0;
                why = winner == BetPlayer ? "pokonałeś bank (1:1)" : winner == BetTie ? "remis - stawka wraca" : "bank wygrał";
            }
            else if (area == BetTie)
            {
                pay = winner == BetTie ? s * 9 : 0;
                why = winner == BetTie ? "remis płaci 8:1" : "nie było remisu";
            }
            else if (winner == BetTie) { pay = s; why = "remis - zakład wraca"; }
            else if (winner == area)
            {
                int fee = area == BetBanker ? Commission(s) : 0;
                pay = s * 2 - fee;
                why = area == BetBanker ? "1:1 minus prowizja " + CommissionPercent + "%: " + fee + " żet." : "1:1";
            }
            else why = "przegrany zakład";
            returned += pay;
            lines.Add((Chemin ? "BANCO" : BetNames[area]) + " " + s + " żet. → " +
                      (pay > s ? "<color=#7CFC7C>+" + (pay - s) + "</color>" : pay == s ? "<color=#B0B0B0>zwrot</color>" : "<color=#FF6A5A>-" + s + "</color>") +
                      " <size=85%>(" + why + ")</size>");
        }
        if (returned > 0) TokenManager.Add(returned);
        int net = returned - staked;

        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>WYNIK ROZDANIA - ").Append(VariantName.ToUpper()).Append("</color></b>\n\n");
        sb.Append("<b>").Append(Chemin ? "Gracz (ty)" : "Gracz").Append(":</b> ").Append(CardView.Text(player)).Append(" = <b>").Append(p).Append("</b>\n");
        sb.Append("<b>").Append(Chemin ? "Bank (" + BotName(bankHolder) + ")" : "Bankier").Append(":</b> ").Append(CardView.Text(banker)).Append(" = <b>").Append(b).Append("</b>\n");
        sb.Append("<b>").Append(winnerText).Append("</b>\n\n<size=85%>");
        foreach (var n in notes) sb.Append("• ").Append(n).Append('\n');
        sb.Append("</size>\n");
        foreach (var l in lines) sb.Append(l).Append('\n');
        sb.Append("<b>Razem: ").Append(net > 0 ? "<color=#FFD24A>+" + net : net < 0 ? "<color=#FF6A5A>" + net : "<color=#B0B0B0>0").Append(" żet.</color></b>");

        // Bots.
        var bots = new List<string>();
        for (int i = 0; i < 2 && i < botNames.Length; i++)
        {
            if (Chemin)
            {
                SetBotLabel(i, i == bankHolder ? "BANK" : "");
                continue;
            }
            string res = botBetOn[i] == winner ? "wygrywa" : winner == BetTie ? "zwrot" : "przegrywa";
            SetBotLabel(i, botBets[i] + " - " + res);
            bots.Add(BotName(i) + ": " + botBets[i] + " - " + res);
        }
        if (Chemin && winner == BetPlayer)
        {
            int prev = bankHolder;
            bankHolder = (bankHolder + 1) % Mathf.Max(1, Mathf.Min(2, botNames.Length));
            sb.Append("\n<size=80%><color=#B0B0B0>Bank przegrał - przechodzi od ").Append(BotName(prev)).Append(" do ").Append(BotName(bankHolder)).Append(".</color></size>");
            for (int i = 0; i < 2; i++) SetBotLabel(i, i == bankHolder ? "BANK" : "");
        }
        if (bots.Count > 0) sb.Append("\n<size=75%><color=#B0B0B0>").Append(string.Join("   |   ", bots)).Append("</color></size>");

        for (int i = 0; i < 3; i++) stakes[i] = 0;
        RebuildChips();
        SetTotals();
        if (net > 0) CasinoAudio.PlayRoundWon(transform.position + Vector3.up);
        SetStatus(StripTags(winnerText) + " (" + p + " : " + b + ")  " + (net > 0 ? "+" : "") + net + " żet.\n<size=80%>" +
                  (Chemin ? "Naciśnij BANCO, aby zagrać dalej." : "Postaw nowe zakłady i naciśnij ROZDAJ.") + "</size>");
        if (resultPanel != null) resultPanel.Show(sb.ToString(), resultSeconds);
        else Popup(sb.ToString(), resultSeconds);
    }

    void PlaceBotBets()
    {
        for (int i = 0; i < 2 && i < botNames.Length; i++)
        {
            if (Chemin) { SetBotLabel(i, i == bankHolder ? "BANK" : "obserwuje"); continue; }
            float r = Random.value;
            botBetOn[i] = r < 0.47f ? BetBanker : r < 0.92f ? BetPlayer : BetTie;
            botStakes[i] = betSizes[Random.Range(0, betSizes.Length)];
            botBets[i] = BetNames[botBetOn[i]] + " " + botStakes[i];
            SetBotLabel(i, botBets[i]);
        }
    }

    // ------------------------------------------------------------ visuals

    void Deal(List<Card> hand, Transform anchor)
    {
        var card = shoe.Draw();
        hand.Add(card);
        var view = CardView.Spawn(card, true, holder, cardSize, cardFront, cardBack, font);
        int i = hand.Count - 1;
        // The third card lies turned sideways, as dealt in a casino.
        bool third = i == 2;
        float x = third ? cardSize.x * 1.075f + cardSize.y * 0.5f + 0.01f : (i - 0.5f) * cardSize.x * 1.15f;
        view.transform.position = anchor.TransformPoint(new Vector3(x, 0.0005f * i, 0f));
        view.transform.rotation = anchor.rotation * (third ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity);
        SetTotals();
    }

    void SetTotals()
    {
        if (playerTotalLabel != null) playerTotalLabel.text = (Chemin ? "GRACZ (TY)" : "GRACZ") + (player.Count > 0 ? "\n<size=150%><b>" + Total(player) + "</b></size>" : "");
        if (bankerTotalLabel != null) bankerTotalLabel.text = (Chemin ? "BANK" : "BANKIER") + (banker.Count > 0 ? "\n<size=150%><b>" + Total(banker) + "</b></size>" : "");
    }

    void RebuildChips()
    {
        for (int i = 0; i < 3; i++)
        {
            if (chipStacks[i] != null) Destroy(chipStacks[i].gameObject);
            chipStacks[i] = null;
            if (stakes[i] <= 0 || betAreas == null || i >= betAreas.Length || betAreas[i] == null) continue;
            chipStacks[i] = ChipStack.Build(transform, betAreas[i].position, betAreas[i].rotation, stakes[i], chipValues, chipMaterials, font);
        }
    }

    void RefreshButtons()
    {
        if (betButtonLabel != null) betButtonLabel.text = "STAWKA\n" + Bet;
        const string off = "<color=#8A8A8A>";
        if (drawButtonLabel != null) drawButtonLabel.text = awaitingChoice ? "DOBIERZ" : off + "DOBIERZ</color>";
        if (standButtonLabel != null) standButtonLabel.text = awaitingChoice ? "STÓJ" : off + "STÓJ</color>";
    }

    string BotName(int i) => i < botNames.Length ? botNames[i] : "Gracz " + (i + 1);

    void SetBotLabel(int i, string state)
    {
        if (botLabels == null || i >= botLabels.Length || botLabels[i] == null) return;
        botLabels[i].text = BotName(i) + (string.IsNullOrEmpty(state) ? "" : "\n<size=75%>" + state + "</size>");
    }

    void SetStatus(string text) { if (statusLabel != null) statusLabel.text = text; }
    void Popup(string text, float seconds = 3.5f) { if (popup != null) popup.Show(text, seconds); }

    static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");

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
        sb.Append("<b><color=#FFD24A>BACCARAT ").Append(VariantName.ToUpper()).Append(" - JAK ZAGRAĆ</color></b>\n<size=78%>\n");
        sb.Append("Krupier rozdaje dwie ręce: <color=#6AA8FF>GRACZ</color> i <color=#FF6A5A>BANKIER</color>. Wygrywa ta, która ma bliżej 9. ")
          .Append("Karty 2-9 liczą się według numeru, as za 1, a 10, J, Q i K za 0. Liczy się tylko ostatnia cyfra sumy (7 + 8 = 15, czyli 5).\n\n");
        if (Chemin)
        {
            sb.Append("<b>1.</b> Przyciskiem <color=#FFD24A>STAWKA</color> wybierz stawkę i naciśnij <color=#7CFC7C>BANCO</color> - grasz ręką GRACZA przeciwko bankowi, który trzyma jeden z graczy przy stole.\n");
            sb.Append("<b>2.</b> Gdy masz <b>5</b>, sam decydujesz: <color=#7CFC7C>DOBIERZ</color> albo <color=#FF6A5A>STÓJ</color>. Przy 0-4 dobierasz zawsze, przy 6-7 stoisz.\n");
            sb.Append("<b>3.</b> Bank gra według tabeli bankiera. Wygrana płaci <b>1:1</b>, remis zwraca stawkę.\n");
            sb.Append("<b>4.</b> Gdy bank przegra, przechodzi do następnego gracza przy stole.\n");
        }
        else
        {
            sb.Append("<b>1.</b> Przyciskiem <color=#FFD24A>STAWKA</color> wybierz wartość żetonu, potem stawiaj przyciskami <color=#6AA8FF>GRACZ</color>, <color=#FF6A5A>BANKIER</color> lub <color=#7CFC7C>REMIS</color> (możesz na kilka naraz).\n");
            sb.Append("<b>2.</b> Naciśnij <color=#6AA8FF>ROZDAJ</color>. Obie ręce grają według stałych zasad - nic nie musisz decydować.\n");
            sb.Append("<b>Wypłaty:</b> GRACZ 1:1, BANKIER 1:1 minus ").Append(CommissionPercent).Append("% prowizji, REMIS 8:1. Przy remisie zakłady na GRACZA i BANKIERA wracają.\n");
            sb.Append("<color=#B0B0B0>Prowizję zaokrąglamy w górę do pełnego żetonu (od 5 żet. to 1 żet., od 100 żet. - 5).</color>\n");
        }
        sb.Append("\n<b>Trzecia karta:</b> przy 8 lub 9 (naturalna) nikt nie dobiera. Gracz dobiera przy 0-5. Bankier dobiera przy 0-2, ")
          .Append("a przy 3-6 zależy to od trzeciej karty gracza (pokazujemy to w podsumowaniu rozdania).\n");
        sb.Append("<color=#B0B0B0>Talia: ").Append(decks).Append(" talii.</color></size>");
        return sb.ToString();
    }
}
