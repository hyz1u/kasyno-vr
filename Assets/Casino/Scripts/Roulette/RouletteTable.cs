using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// European roulette (single zero, 37 pockets) played for casino tokens.
/// The player picks a chip value, points at fields of the layout to bet (<see cref="BetSpot"/>), then presses
/// SPIN: the wheel speeds up, the ball runs around the track against it, slows down, drops over the apron, bounces
/// over the frets and settles in the winning pocket. The result is announced on the pop-up and on the board.
/// Bets: 0-36 straight (35:1), columns and dozens (2:1), 1-18 / even / red / black / odd / 19-36 (1:1).
/// On zero every bet except a straight bet on 0 loses.
/// The geometry is built by "Casino/Zbuduj stół do ruletki".
/// </summary>
public class RouletteTable : MonoBehaviour, IBetTable, ICasinoGame
{
    /// <summary>Pocket order around a European wheel, clockwise seen from above.</summary>
    public static readonly int[] WheelOrder =
        { 0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26 };

    static readonly HashSet<int> Reds = new HashSet<int> { 1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36 };

    public const int SpotCount = 49;
    public const int ColumnSpot = 37, DozenSpot = 40, LowSpot = 43, EvenSpot = 44, RedSpot = 45, BlackSpot = 46, OddSpot = 47, HighSpot = 48;
    public const float Step = 360f / 37f;

    [Header("Wheel")]
    [Tooltip("Wheel frame; the ball moves in its local space (Y up, angle 0 along +Z, clockwise from above).")]
    [SerializeField] Transform wheel;
    [Tooltip("Rotating part with the pockets; pocket i (WheelOrder[i]) is at angle i * 360/37.")]
    [SerializeField] Transform rotor;
    [SerializeField] Transform ball;
    [SerializeField] float ballRadius = 0.011f;
    [SerializeField] float trackRadius = 0.381f;
    [SerializeField] float trackHeight = 0.086f;
    [SerializeField] float apronOuter = 0.355f;
    [SerializeField] float apronInner = 0.30f;
    [SerializeField] float apronOuterHeight = 0.08f;
    [SerializeField] float apronInnerHeight = 0.05f;
    [SerializeField] float bandRadius = 0.265f;
    [SerializeField] float pocketRadius = 0.225f;
    [SerializeField] float pocketHeight = 0.047f;

    [Header("Spin feel")]
    [SerializeField] float spinTime = 8.5f;
    [SerializeField] int ballTurns = 7;
    [Tooltip("Where the croupier launches the ball, as a wheel angle.")]
    [SerializeField] float launchAngle = 90f;
    [SerializeField] float idleWheelSpeed = 14f;
    [SerializeField] float spinWheelBoost = 80f;
    [SerializeField] float wheelBoostDecay = 5f;
    [SerializeField] int bounces = 5;

    [Header("Bets")]
    [SerializeField] int[] chipValues = { 1, 5, 10, 25, 100 };
    [Tooltip("One material per chip value, same order.")]
    [SerializeField] Material[] chipMaterials;
    [SerializeField] Material dollyMaterial;
    [SerializeField] int maxBetPerSpot = 500;
    [SerializeField] BetSpot[] spots;

    [Header("Displays")]
    [SerializeField] TMP_Text boardLabel;
    [SerializeField] TMP_Text chipButtonLabel;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] FloatingPanel popup;
    [SerializeField] float popupSeconds = 6f;
    [SerializeField] FloatingPanel rulesPanel;
    [Tooltip("Where the player stands; the rules appear the first time the headset comes this close.")]
    [SerializeField] Transform playerSpot;
    [SerializeField] float rulesDistance = 1.6f;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform head;

    const string RulesKey = "Casino_RouletteRulesSeen";

    readonly int[] stakes = new int[SpotCount];
    readonly int[] lastStakes = new int[SpotCount];
    readonly Transform[] chipStacks = new Transform[SpotCount];
    readonly List<int> history = new List<int>();
    Transform chipHolder, dolly;
    int chipIndex = 1;
    float rotorAngle, wheelBoost;
    bool spinning, showingRules;
    bool ballInPocket;
    float ballPocketAngle;
    string status = "Postaw zakłady i naciśnij KRĘĆ.";
    AudioSource tickSource;

    public static bool IsRed(int n) => Reds.Contains(n);

    public static string ColorName(int n) => n == 0 ? "ZIELONE" : IsRed(n) ? "CZERWONE" : "CZARNE";

    public static string Colored(int n, string text) =>
        "<color=" + (n == 0 ? "#3CD070" : IsRed(n) ? "#FF4A4A" : "#E8E8E8") + ">" + text + "</color>";

    /// <summary>Whether a bet on <paramref name="spot"/> wins when the ball lands on <paramref name="n"/>.</summary>
    public static bool Covers(int spot, int n)
    {
        if (spot <= 36) return n == spot;
        if (n == 0) return false;
        if (spot < DozenSpot) return (n - 1) % 3 == spot - ColumnSpot;
        if (spot < LowSpot) return (n - 1) / 12 == spot - DozenSpot;
        switch (spot)
        {
            case LowSpot: return n <= 18;
            case EvenSpot: return n % 2 == 0;
            case RedSpot: return IsRed(n);
            case BlackSpot: return !IsRed(n);
            case OddSpot: return n % 2 == 1;
            default: return n >= 19;
        }
    }

    /// <summary>What a winning bet returns per token staked, the stake included.</summary>
    public static int Payout(int spot) => spot <= 36 ? 36 : spot < LowSpot ? 3 : 2;

    public static string SpotName(int spot)
    {
        if (spot <= 36) return "numer " + spot;
        if (spot < DozenSpot) return (spot - ColumnSpot + 1) + ". kolumna";
        if (spot < LowSpot) { int d = spot - DozenSpot; return (d * 12 + 1) + "-" + (d * 12 + 12); }
        switch (spot)
        {
            case LowSpot: return "1-18";
            case EvenSpot: return "parzyste";
            case RedSpot: return "czerwone";
            case BlackSpot: return "czarne";
            case OddSpot: return "nieparzyste";
            default: return "19-36";
        }
    }

    int ChipValue => chipValues[Mathf.Clamp(chipIndex, 0, chipValues.Length - 1)];
    public string GameTitle => "Ruletka";
    public bool RoundInProgress => spinning || TotalStake() > 0;

    int TotalStake()
    {
        int sum = 0;
        foreach (int s in stakes) sum += s;
        return sum;
    }

    void Awake()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        chipHolder = new GameObject("Chips").transform;
        chipHolder.SetParent(transform, false);
        tickSource = CasinoAudio.CreateSource(ball != null ? ball.gameObject : gameObject);

        rotorAngle = Random.Range(0f, 360f);
        ballInPocket = true;
        ballPocketAngle = Random.Range(0, 37) * Step;
        RefreshBoard();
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
        // The wheel never stops completely, as in a real casino; a spin gives it a push that fades out.
        rotorAngle = Mathf.Repeat(rotorAngle + (idleWheelSpeed + wheelBoost) * Time.deltaTime, 360f);
        wheelBoost *= Mathf.Exp(-Time.deltaTime / wheelBoostDecay);
        if (rotor != null) rotor.localRotation = Quaternion.Euler(0f, rotorAngle, 0f);
        if (ballInPocket) PlaceBall(rotorAngle + ballPocketAngle, pocketRadius, pocketHeight + ballRadius);

        // First visit: explain how to play.
        if (head == null || playerSpot == null || rulesPanel == null || showingRules || rulesPanel.IsVisible) return;
        if (PlayerPrefs.GetInt(RulesKey, 0) == 1) return;
        Vector3 d = head.position - playerSpot.position;
        d.y = 0f;
        if (d.sqrMagnitude < rulesDistance * rulesDistance) ShowRules();
    }

    // ------------------------------------------------------------ buttons

    public void OnSpinPressed()
    {
        if (spinning) { Popup("Kulka jest już w grze."); return; }
        if (TotalStake() == 0) { Popup("Najpierw postaw zakład:\nwskaż pole na stole i naciśnij spust."); return; }
        StartCoroutine(SpinRoutine());
    }

    public void OnChipPressed()
    {
        chipIndex = (chipIndex + 1) % chipValues.Length;
        RefreshBoard();
    }

    public void OnClearPressed()
    {
        if (spinning) { Popup("Zakłady są zamknięte, kulka jest w grze."); return; }
        int refund = TotalStake();
        if (refund == 0) return;
        for (int i = 0; i < SpotCount; i++) stakes[i] = 0;
        TokenManager.Add(refund);
        RebuildAllChips();
        SetStatus("Zakłady zdjęte (" + refund + " żet. wraca do ciebie).");
    }

    public void OnRepeatPressed()
    {
        if (spinning) { Popup("Zakłady są zamknięte, kulka jest w grze."); return; }
        int total = 0;
        foreach (int s in lastStakes) total += s;
        if (total == 0) { Popup("Nie ma jeszcze poprzednich zakładów."); return; }
        if (!TokenManager.TrySpend(total)) { Popup("Za mało żetonów, żeby powtórzyć zakłady (" + total + " żet.)."); return; }
        for (int i = 0; i < SpotCount; i++) stakes[i] += lastStakes[i];
        HideDolly();
        RebuildAllChips();
        SetStatus("Powtórzono zakłady: " + total + " żet.");
    }

    public void OnRulesPressed() => ShowRules();

    /// <summary>Puts one chip of the selected value on a field.</summary>
    public void PlaceBet(int spot)
    {
        if (spot < 0 || spot >= SpotCount) return;
        if (spinning) { Popup("Zakłady są zamknięte, kulka jest w grze."); return; }
        int chip = ChipValue;
        if (stakes[spot] + chip > maxBetPerSpot) { Popup("Na jedno pole możesz postawić najwyżej " + maxBetPerSpot + " żet."); return; }
        if (!TokenManager.TrySpend(chip)) { Popup("Za mało żetonów!\nKup żetony w kasie przy barze."); return; }
        stakes[spot] += chip;
        HideDolly();
        RebuildChips(spot);
        CasinoAudio.PlayTick(tickSource, 0.35f);
        SetStatus("Postawiono " + chip + " żet. na: " + SpotName(spot) + ".");
    }

    // ------------------------------------------------------------ spin

    IEnumerator SpinRoutine()
    {
        spinning = true;
        System.Array.Copy(stakes, lastStakes, SpotCount);
        SetStatus("Krupier puszcza kulkę... <color=#FF6A5A>Koniec zakładów!</color>");

        int result = Random.Range(0, 37);
        float target = System.Array.IndexOf(WheelOrder, result) * Step; // pocket angle on the rotor
        wheelBoost += spinWheelBoost;
        ballInPocket = false;

        // The ball's angle relative to the rotor runs down to the target pocket and stops there relative to it,
        // so it lands without a jump and is then carried by the wheel.
        float startRel = launchAngle - rotorAngle;
        float distance = ballTurns * 360f + Mathf.Repeat(startRel - target, 360f);

        for (float t = 0f; t < spinTime; t += Time.deltaTime)
        {
            float u = t / spinTime;
            float rel = startRel - distance * (1f - Mathf.Pow(1f - u, 3f));
            BallPath(u, out float r, out float y, out float jitter, out _);
            float world = rotorAngle + rel + jitter;
            PlaceBall(world, r, y);
            yield return null;
        }

        ballPocketAngle = target;
        ballInPocket = true;
        yield return new WaitForSeconds(0.6f);

        Settle(result);
        spinning = false;
    }

    /// <summary>
    /// Radius, height and angular wobble of the ball at time <paramref name="u"/> (0..1) of a spin:
    /// rolling on the track, then sliding down the apron, then bouncing over the frets into the pocket.
    /// </summary>
    void BallPath(float u, out float r, out float y, out float jitter, out int bounce)
    {
        const float drop = 0.56f, land = 0.68f, settle = 0.9f;
        jitter = 0f;
        bounce = -1;
        if (u < drop)
        {
            r = trackRadius;
            y = trackHeight + ballRadius;
            return;
        }
        if (u < land)
        {
            float s = (u - drop) / (land - drop);
            r = Mathf.Lerp(trackRadius, bandRadius + 0.02f, s * s);
            y = SurfaceHeight(r) + ballRadius;
            return;
        }
        if (u < settle)
        {
            float s = (u - land) / (settle - land);
            float fade = (1f - s) * (1f - s);
            float phase = s * bounces * Mathf.PI;
            bounce = Mathf.Min(bounces - 1, (int)(s * bounces));
            r = Mathf.Lerp(bandRadius + 0.02f, pocketRadius, Mathf.SmoothStep(0f, 1f, s)) + 0.018f * Mathf.Sin(phase * 1.3f) * fade;
            y = SurfaceHeight(r) + ballRadius + 0.03f * Mathf.Abs(Mathf.Sin(phase)) * fade;
            jitter = 9f * Mathf.Sin(phase * 0.7f) * fade;
            return;
        }
        r = pocketRadius;
        y = pocketHeight + ballRadius;
    }

    /// <summary>Height of the bowl surface under the ball at a radius.</summary>
    float SurfaceHeight(float r)
    {
        if (r >= apronOuter) return Mathf.Lerp(apronOuterHeight, trackHeight, Mathf.InverseLerp(apronOuter, trackRadius, r));
        if (r >= apronInner) return Mathf.Lerp(apronInnerHeight, apronOuterHeight, Mathf.InverseLerp(apronInner, apronOuter, r));
        if (r >= bandRadius) return apronInnerHeight;
        return pocketHeight;
    }

    void PlaceBall(float angle, float r, float y)
    {
        if (ball == null) return;
        float a = angle * Mathf.Deg2Rad;
        ball.localPosition = new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
    }

    void Settle(int result)
    {
        int staked = 0, won = 0;
        var winners = new List<string>();
        for (int i = 0; i < SpotCount; i++)
        {
            if (stakes[i] == 0) continue;
            staked += stakes[i];
            if (!Covers(i, result)) continue;
            int pay = stakes[i] * Payout(i);
            won += pay;
            winners.Add(SpotName(i) + " (+" + (pay - stakes[i]) + ")");
        }
        if (won > 0) TokenManager.Add(won);
        for (int i = 0; i < SpotCount; i++) stakes[i] = 0;
        RebuildAllChips();
        ShowDolly(result);

        history.Insert(0, result);
        if (history.Count > 12) history.RemoveAt(history.Count - 1);

        string number = Colored(result, "<b>" + result + " " + ColorName(result) + "</b>");
        var sb = new StringBuilder();
        sb.Append("<size=75%>Wypadło</size>\n<size=130%>").Append(number).Append("</size>\n");
        int net = won - staked;
        if (won > 0)
        {
            sb.Append("Wygrywasz <color=#FFD24A>").Append(won).Append(" żet.</color>");
            sb.Append("\n<size=70%>Trafione: ").Append(string.Join(", ", winners)).Append("</size>");
            CasinoAudio.PlayRoundWon(transform.position + Vector3.up);
        }
        else sb.Append("<size=85%>Tym razem bez wygranej (").Append(net).Append(" żet.)</size>");
        Popup(sb.ToString(), popupSeconds);

        SetStatus("Wypadło " + number + ". " + (won > 0 ? "Wygrana: <color=#FFD24A>" + won + " żet.</color>" : "Brak wygranej.") +
                  "\n<size=80%>Postaw nowe zakłady (POWTÓRZ = te same).</size>");
    }

    // ------------------------------------------------------------ chips

    void RebuildAllChips()
    {
        for (int i = 0; i < SpotCount; i++) RebuildChips(i);
        RefreshBoard();
    }

    void RebuildChips(int spot)
    {
        if (chipStacks[spot] != null) { Destroy(chipStacks[spot].gameObject); chipStacks[spot] = null; }
        RefreshBoard();
        int amount = stakes[spot];
        var field = FindSpot(spot);
        if (amount == 0 || field == null) return;

        chipStacks[spot] = ChipStack.Build(chipHolder, FieldTop(field), transform.rotation, amount, chipValues, chipMaterials, font);
    }

    BetSpot FindSpot(int spot)
    {
        if (spots == null) return null;
        foreach (var s in spots) if (s != null && s.Spot == spot) return s;
        return null;
    }

    static Vector3 FieldTop(BetSpot field)
    {
        var t = field.transform;
        return t.position + t.up * (t.lossyScale.y / 2f + 0.0005f);
    }

    void ShowDolly(int number)
    {
        var field = FindSpot(number);
        if (field == null) return;
        if (dolly == null)
        {
            dolly = new GameObject("Dolly").transform;
            dolly.SetParent(transform, false);
            var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(foot.GetComponent<Collider>());
            foot.transform.SetParent(dolly, false);
            foot.transform.localScale = new Vector3(0.024f, 0.012f, 0.024f);
            foot.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(knob.GetComponent<Collider>());
            knob.transform.SetParent(dolly, false);
            knob.transform.localScale = Vector3.one * 0.026f;
            knob.transform.localPosition = new Vector3(0f, 0.034f, 0f);
            if (dollyMaterial != null)
            {
                foot.GetComponent<Renderer>().sharedMaterial = dollyMaterial;
                knob.GetComponent<Renderer>().sharedMaterial = dollyMaterial;
            }
        }
        dolly.gameObject.SetActive(true);
        dolly.position = FieldTop(field);
        dolly.rotation = transform.rotation;
    }

    void HideDolly()
    {
        if (dolly != null) dolly.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------ displays

    void OnTokensChanged(int _) => RefreshBoard();

    void SetStatus(string text)
    {
        status = text;
        RefreshBoard();
    }

    void RefreshBoard()
    {
        if (chipButtonLabel != null) chipButtonLabel.text = "ŻETON\n" + ChipValue;
        if (boardLabel == null) return;
        // Printed on the felt behind the layout; the wallet itself is on the wrist, the chip value on its button.
        var sb = new StringBuilder();
        sb.Append("<size=80%>").Append(status).Append("</size>\n");
        sb.Append("<size=75%><color=#C8C8C8>Ostatnie numery:</color></size>  ");
        if (history.Count == 0) sb.Append("-");
        for (int i = 0; i < history.Count; i++)
            sb.Append(i == 0 ? "<size=125%><b>" : "<size=85%>").Append(Colored(history[i], history[i].ToString())).Append(i == 0 ? "</b></size>  " : "</size>  ");
        sb.Append("\n<size=80%>Twój zakład: <color=#FFD24A>").Append(TotalStake()).Append(" żet.</color></size>");
        boardLabel.text = sb.ToString();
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
        sb.Append("<b><color=#FFD24A>RULETKA EUROPEJSKA - JAK ZAGRAĆ</color></b>\n<size=80%>\n");
        sb.Append("<b>1.</b> Przyciskiem <color=#FFD24A>ŻETON</color> wybierz wartość żetonu (")
          .Append(string.Join(", ", System.Array.ConvertAll(chipValues, v => v.ToString()))).Append(" żet.).\n");
        sb.Append("<b>2.</b> Wskaż kontrolerem pole na stole (podświetli się) i naciśnij spust - kładziesz na nim żeton. ")
          .Append("Możesz obstawić kilka pól i dokładać żetony na to samo pole.\n");
        sb.Append("<b>3.</b> Naciśnij <color=#7CFC7C>KRĘĆ</color>. Krupier puszcza kulkę, a gdy wpadnie do przegródki, ")
          .Append("zobaczysz wylosowany numer i kolor. Wygrana trafia od razu do twoich żetonów.\n");
        sb.Append("<b>4.</b> <color=#FF6A5A>WYCZYŚĆ</color> zdejmuje zakłady przed obrotem (żetony wracają), ")
          .Append("<color=#FFD24A>POWTÓRZ</color> stawia te same zakłady co w poprzedniej grze.\n\n");
        sb.Append("<b>Wypłaty</b> (wygrana oprócz zwrotu stawki):\n");
        sb.Append("   pojedynczy numer 0-36 - <b>35 do 1</b>\n");
        sb.Append("   tuzin (1-12, 13-24, 25-36) lub kolumna (2 do 1) - <b>2 do 1</b>\n");
        sb.Append("   czerwone / czarne, parzyste / nieparzyste, 1-18 / 19-36 - <b>1 do 1</b>\n");
        sb.Append("Gdy wypadnie <color=#3CD070>0</color>, wygrywa tylko zakład na samo zero.\n");
        sb.Append("</size>");
        return sb.ToString();
    }
}
