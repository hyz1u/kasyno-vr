using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Plinko: the player pays a bet in tokens and drops a ball from the top of an upright board. On every row of pegs
/// the ball bounces left or right (50/50), so it lands in one of the slots at the bottom with binomial odds:
/// the middle slots are the most likely, the edges the rarest. Each slot pays a multiplier of the bet (some below 1x),
/// a fixed number of tokens or a fixed amount of dollars. Several balls may be falling at once.
/// The geometry is built by "Casino/Zbuduj plinko i szyld KASYNO".
/// </summary>
public class PlinkoMachine : MonoBehaviour, ICasinoGame
{
    public enum PrizeType { Multiplier, Tokens, Money }

    [System.Serializable]
    public class Prize
    {
        public PrizeType type;
        [Tooltip("Multiplier of the bet, or the number of tokens / dollars.")]
        public float value;
        public Color color;

        public Prize(PrizeType type, float value, Color color) { this.type = type; this.value = value; this.color = color; }

        /// <summary>Text printed on the slot.</summary>
        public string Label => type == PrizeType.Multiplier ? "x" + Format(value) : type == PrizeType.Tokens ? Format(value) + "\nŻET" : "$" + Format(value);

        public string Describe(int bet) => type == PrizeType.Multiplier
            ? "x" + Format(value) + " zakładu (" + Mathf.RoundToInt(bet * value) + " żet.)"
            : type == PrizeType.Tokens ? Format(value) + " żet." : "$" + Format(value);

        /// <summary>Value in tokens (one token is worth one dollar).</summary>
        public int Value(int bet) => type == PrizeType.Multiplier ? Mathf.RoundToInt(bet * value) : Mathf.RoundToInt(value);

        static string Format(float v) => v.ToString(v % 1f == 0f ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture);
    }

    [Header("Board (local space of 'board': X right, Y up, peg row 0 at the origin)")]
    [SerializeField] Transform board;
    [SerializeField] int rows = 12;
    [SerializeField] float pegSpacing = 0.1f;
    [SerializeField] float rowHeight = 0.1f;
    [SerializeField] float pegRadius = 0.008f;
    [Tooltip("Depth of the ball's centre in front of the board.")]
    [SerializeField] float ballDepth = -0.085f;
    [SerializeField] float slotFloor = -1.3f;
    [Tooltip("Hidden ball copied for every drop.")]
    [SerializeField] Transform ballTemplate;
    [SerializeField] float ballRadius = 0.022f;
    [SerializeField] float rowTime = 0.17f;
    [SerializeField] int maxBalls = 5;

    [Header("Prizes (one per slot, left to right; rows + 1 slots)")]
    [SerializeField] Prize[] prizes = DefaultPrizes();
    [SerializeField] int[] betSizes = { 10, 20, 50 };
    [Tooltip("Slot backgrounds, left to right, flashed when a ball lands.")]
    [SerializeField] Renderer[] slotRenderers;
    [Range(0f, 1f)] [SerializeField] float pegTickVolume = 0.25f;

    [Header("Displays")]
    [SerializeField] MarqueeLights lights;
    [SerializeField] TMP_Text betButtonLabel;
    [SerializeField] TMP_Text statusLabel;
    [SerializeField] FloatingPanel popup;
    [SerializeField] float popupSeconds = 5f;
    [SerializeField] FloatingPanel rulesPanel;
    [Tooltip("Where the player stands; the rules appear the first time the headset comes this close.")]
    [SerializeField] Transform playerSpot;
    [SerializeField] float rulesDistance = 1.6f;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform head;

    const string RulesKey = "Casino_PlinkoRulesSeen";
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    readonly List<string> history = new List<string>();
    readonly float[] slotFlashUntil = new float[32];
    int betIndex;
    int ballsInPlay;
    bool showingRules;
    AudioSource tickSource;
    MaterialPropertyBlock block;

    public Prize[] Prizes => prizes;
    public int Rows => rows;
    int Bet => betSizes[Mathf.Clamp(betIndex, 0, betSizes.Length - 1)];
    public string GameTitle => "Plinko";
    public bool RoundInProgress => ballsInPlay > 0;

    /// <summary>
    /// Middle slots pay little, the edges a lot. Fixed token and dollar prizes sit in between.
    /// About 88% back at a 10-token bet (the fixed prizes are worth relatively less at bigger bets).
    /// </summary>
    public static Prize[] DefaultPrizes()
    {
        var jackpot = new Color(0.85f, 0.1f, 0.15f);
        var high = new Color(0.95f, 0.45f, 0.08f);
        var mid = new Color(0.95f, 0.75f, 0.1f);
        var even = new Color(0.55f, 0.6f, 0.65f);
        var low = new Color(0.25f, 0.3f, 0.45f);
        var tokens = new Color(0.15f, 0.35f, 0.85f);
        var money = new Color(0.1f, 0.6f, 0.3f);
        return new[]
        {
            new Prize(PrizeType.Multiplier, 50f, jackpot),
            new Prize(PrizeType.Multiplier, 10f, high),
            new Prize(PrizeType.Tokens, 25f, tokens),
            new Prize(PrizeType.Multiplier, 2f, mid),
            new Prize(PrizeType.Multiplier, 1f, even),
            new Prize(PrizeType.Multiplier, 0.5f, low),
            new Prize(PrizeType.Money, 3f, money),
            new Prize(PrizeType.Multiplier, 0.5f, low),
            new Prize(PrizeType.Multiplier, 1f, even),
            new Prize(PrizeType.Multiplier, 2f, mid),
            new Prize(PrizeType.Money, 25f, money),
            new Prize(PrizeType.Multiplier, 10f, high),
            new Prize(PrizeType.Multiplier, 50f, jackpot),
        };
    }

    /// <summary>Chance of landing in slot <paramref name="k"/>: C(rows, k) / 2^rows.</summary>
    public static float SlotChance(int rows, int k)
    {
        double c = 1;
        for (int i = 0; i < k; i++) c = c * (rows - i) / (i + 1);
        return (float)(c / System.Math.Pow(2, rows));
    }

    void Awake()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        tickSource = CasinoAudio.CreateSource(board != null ? board.gameObject : gameObject);
        block = new MaterialPropertyBlock();
        MarqueeLights.EmissiveCopies(slotRenderers);
        if (ballTemplate != null) ballTemplate.gameObject.SetActive(false);
        if (prizes.Length != rows + 1) Debug.LogWarning("[Plinko] Liczba nagród musi być równa liczbie rzędów + 1.", this);
        RefreshLabels();
    }

    void OnEnable()
    {
        if (rulesPanel != null) rulesPanel.Closed += OnRulesClosed;
    }

    void OnDisable()
    {
        if (rulesPanel != null) rulesPanel.Closed -= OnRulesClosed;
    }

    void Update()
    {
        // Slots light up for a moment where a ball lands.
        if (slotRenderers != null)
            for (int k = 0; k < slotRenderers.Length && k < prizes.Length; k++)
            {
                if (slotRenderers[k] == null) continue;
                bool flash = Time.time < slotFlashUntil[k] && Mathf.Repeat(Time.time * 6f, 1f) < 0.6f;
                Color c = prizes[k].color;
                slotRenderers[k].GetPropertyBlock(block);
                block.SetColor(BaseColorId, flash ? Color.Lerp(c, Color.white, 0.5f) : c);
                block.SetColor(EmissionId, c * (flash ? 2.5f : 0.35f));
                slotRenderers[k].SetPropertyBlock(block);
            }

        if (head == null || playerSpot == null || rulesPanel == null || showingRules || rulesPanel.IsVisible) return;
        if (PlayerPrefs.GetInt(RulesKey, 0) == 1) return;
        Vector3 d = head.position - playerSpot.position;
        d.y = 0f;
        if (d.sqrMagnitude < rulesDistance * rulesDistance) ShowRules();
    }

    // ------------------------------------------------------------ buttons

    public void OnDropPressed()
    {
        if (ballsInPlay >= maxBalls) { Popup("Poczekaj, aż kulki spadną (najwyżej " + maxBalls + " naraz)."); return; }
        int bet = Bet;
        if (!TokenManager.TrySpend(bet)) { Popup("Za mało żetonów!\nZakład to " + bet + " żet.\nKup żetony w kasie przy barze."); return; }
        StartCoroutine(DropRoutine(bet));
    }

    public void OnBetPressed()
    {
        betIndex = (betIndex + 1) % betSizes.Length;
        RefreshLabels();
    }

    public void OnRulesPressed() => ShowRules();

    // ------------------------------------------------------------ ball

    Vector3 Peg(int row, int halfSteps) => new Vector3(halfSteps * pegSpacing / 2f, -row * rowHeight, 0f);

    IEnumerator DropRoutine(int bet)
    {
        ballsInPlay++;
        RefreshLabels();
        var ball = Instantiate(ballTemplate.gameObject, ballTemplate.parent).transform;
        ball.gameObject.SetActive(true);

        // Path: start above the top peg, then one bounce per row, half a peg spacing left or right each time.
        int pos = 0;
        float lift = pegRadius + ballRadius;
        Vector3 from = new Vector3(Random.Range(-0.01f, 0.01f), 0.2f, ballDepth);
        for (int r = 0; r <= rows; r++)
        {
            Vector3 to;
            float time, hop;
            if (r < rows)
            {
                int dir = r == 0 ? 0 : (Random.value < 0.5f ? -1 : 1);
                pos += dir;
                // Rest on top of the peg it hits.
                to = Peg(r, pos) + new Vector3(0f, lift, ballDepth);
                time = r == 0 ? 0.3f : rowTime;
                hop = r == 0 ? 0f : rowHeight * 0.35f;
            }
            else
            {
                pos += Random.value < 0.5f ? -1 : 1;
                to = new Vector3(pos * pegSpacing / 2f, slotFloor + ballRadius, ballDepth);
                time = 0.35f;
                hop = rowHeight * 0.3f;
            }

            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float u = t / time;
                float ease = r == 0 || r == rows ? u * u : u; // falls faster from the top and into the slot
                Vector3 p = Vector3.Lerp(from, to, ease);
                p.x = Mathf.Lerp(from.x, to.x, Mathf.SmoothStep(0f, 1f, u));
                p.y += 4f * hop * u * (1f - u);
                ball.localPosition = p;
                yield return null;
            }
            ball.localPosition = to;
            if (r < rows) CasinoAudio.PlayTick(tickSource, pegTickVolume);
            from = to;
        }

        // Small settle bounce in the slot.
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            ball.localPosition = from + Vector3.up * (0.025f * Mathf.Abs(Mathf.Sin(t / 0.25f * Mathf.PI * 2f)) * (1f - t / 0.25f));
            yield return null;
        }

        int slot = Mathf.Clamp((pos + rows) / 2, 0, prizes.Length - 1);
        Pay(slot, bet);
        yield return new WaitForSeconds(1.2f);
        Destroy(ball.gameObject);
        ballsInPlay--;
        RefreshLabels();
    }

    void Pay(int slot, int bet)
    {
        var prize = prizes[slot];
        int value = prize.Value(bet);
        if (prize.type == PrizeType.Money) MoneyManager.Add(value);
        else if (value > 0) TokenManager.Add(value);

        slotFlashUntil[slot] = Time.time + 2f;
        bool won = value > bet;
        bool big = prize.type == PrizeType.Multiplier && prize.value >= 10f;
        if (won)
        {
            CasinoAudio.PlayRoundWon(transform.position + Vector3.up * 1.5f);
            if (lights != null) lights.Celebrate(big ? 5f : 2.5f, big);
        }

        history.Insert(0, prize.Label.Replace("\n", " "));
        if (history.Count > 6) history.RemoveAt(history.Count - 1);

        var sb = new StringBuilder();
        sb.Append("<size=75%>Kulka wpadła na</size>\n<size=130%><b><color=#").Append(ColorUtility.ToHtmlStringRGB(Color.Lerp(prize.color, Color.white, 0.35f)))
          .Append(">").Append(prize.Label.Replace("\n", " ")).Append("</color></b></size>\n");
        if (prize.type == PrizeType.Money) sb.Append("Wygrywasz <color=#7CFC7C>$").Append(value).Append("</color> (gotówka)");
        else if (won) sb.Append("Wygrywasz <color=#FFD24A>").Append(value).Append(" żet.</color>");
        else if (value == bet) sb.Append("<size=85%>Odzyskujesz zakład (").Append(value).Append(" żet.)</size>");
        else sb.Append("<size=85%>Odzyskujesz ").Append(value).Append(" z ").Append(bet).Append(" żet.</size>");
        Popup(sb.ToString(), popupSeconds);
    }

    // ------------------------------------------------------------ displays

    void RefreshLabels()
    {
        if (betButtonLabel != null) betButtonLabel.text = "ZAKŁAD\n" + Bet;
        if (statusLabel == null) return;
        var sb = new StringBuilder();
        sb.Append("Zakład: <color=#FFD24A>").Append(Bet).Append(" żet.</color>");
        if (ballsInPlay > 0) sb.Append("   <size=80%>kulki w grze: ").Append(ballsInPlay).Append("</size>");
        sb.Append("\n<size=75%><color=#C8C8C8>Ostatnio:</color> ").Append(history.Count == 0 ? "-" : string.Join("  ", history)).Append("</size>");
        statusLabel.text = sb.ToString();
    }

    void Popup(string text, float seconds = 3.5f)
    {
        if (popup != null) popup.Show(text, seconds);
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

    string RulesText()
    {
        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>PLINKO - JAK ZAGRAĆ</color></b>\n<size=80%>\n");
        sb.Append("<b>1.</b> Przyciskiem <color=#FFD24A>ZAKŁAD</color> wybierz stawkę (")
          .Append(string.Join(", ", System.Array.ConvertAll(betSizes, b => b.ToString()))).Append(" żet.).\n");
        sb.Append("<b>2.</b> Naciśnij <color=#7CFC7C>UPUŚĆ</color> - kulka spada z góry i na każdym rzędzie kołków ")
          .Append("odbija się losowo w lewo albo w prawo. Możesz puścić kilka kulek naraz (każda kosztuje zakład).\n");
        sb.Append("<b>3.</b> Nagroda zależy od przegródki, do której wpadnie kulka:\n");
        sb.Append("   <b>x</b> - mnożnik zakładu (x0.5 zwraca połowę, x50 to główna wygrana),\n");
        sb.Append("   <b>ŻET</b> - stała liczba żetonów,   <b>$</b> - stała kwota gotówki do portfela.\n\n");
        sb.Append("<b>Szanse</b> (od środka do brzegu): ");
        int mid = rows / 2;
        for (int k = mid; k >= 0; k--)
        {
            float p = SlotChance(rows, k) * (k == mid ? 1f : 2f);
            sb.Append(k == mid ? "środek " : "").Append(p >= 0.01f ? (p * 100f).ToString("0") : (p * 100f).ToString("0.0#")).Append('%').Append(k > 0 ? ", " : "");
        }
        sb.Append("\n<color=#B0B0B0>Kulka najczęściej ląduje pośrodku, brzegi trafiają się rzadko.</color>");
        sb.Append("</size>");
        return sb.ToString();
    }
}
