using System.Collections;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Wheel of fortune. <see cref="TrySpin"/> takes the spin cost in tokens, spins the wheel and pays
/// the prize under the pointer: money goes to <see cref="MoneyManager"/>, tokens to <see cref="TokenManager"/>.
/// Every segment is drawn the same size; its chance comes from its weight (shown on the odds board).
/// The geometry is built by the "Casino/Zbuduj pokój z kołem fortuny" menu; after changing the prizes
/// run "Casino/Odśwież segmenty koła fortuny".
/// </summary>
public class WheelOfFortune : MonoBehaviour, ICasinoGame
{
    public enum PrizeType { Money, Tokens }

    [System.Serializable]
    public class Prize
    {
        public PrizeType type = PrizeType.Money;
        [Min(1)] public int amount = 1;
        [Tooltip("Relative chance of the wheel stopping on this segment.")]
        [Min(0.01f)] public float weight = 1f;
        [Tooltip("Segment colour (applied by the Casino menu when the wheel is rebuilt).")]
        public Color color = Color.red;

        public Prize(PrizeType type, int amount, float weight, Color color)
        {
            this.type = type; this.amount = amount; this.weight = weight; this.color = color;
        }

        /// <summary>Text painted on the wheel.</summary>
        public string WheelLabel => type == PrizeType.Money ? "$" + amount : amount + " ŻET";
        public string Description => type == PrizeType.Money ? "$" + amount : amount + " żet.";
        /// <summary>Value in dollars, counting one token as one dollar (the exchange rate).</summary>
        public int Value => amount;
    }

    [Header("Wheel")]
    [Tooltip("Rotating disc. Spins around its local Z axis; segment i is under the pointer " +
             "when the disc has turned i * (360 / segments) degrees.")]
    [SerializeField] Transform wheel;
    [Tooltip("Flapper at the top that ticks as the pegs pass it.")]
    [SerializeField] Transform pointer;
    [SerializeField] Prize[] prizes = DefaultPrizes();

    [Header("Rules")]
    [Min(0)] [SerializeField] int spinCost = 50;
    [Tooltip("Prizes worth at least this much (in $) get the jackpot celebration.")]
    [SerializeField] int jackpotValue = 1000;

    [Header("Spin feel")]
    [SerializeField] float spinDuration = 6f;
    [SerializeField] int minTurns = 4;
    [SerializeField] int maxTurns = 6;
    [SerializeField] float pointerKick = 30f;

    [Header("Sound")]
    [Range(0f, 1f)] [SerializeField] float tickVolume = 0.6f;
    [Tooltip("Shortest time between two ticks, in seconds.")]
    [SerializeField] float minTickInterval = 0.045f;

    [Header("Lights (optional)")]
    [SerializeField] Renderer[] bulbs;
    [SerializeField] Color idleColor = new Color(1f, 0.75f, 0.3f);
    [SerializeField] Color winColor = new Color(1f, 0.85f, 0.2f);
    [SerializeField] float emissionIntensity = 4f;

    [Header("Displays (optional)")]
    [Tooltip("Pop-up in front of the player that announces the prize.")]
    [SerializeField] FloatingPanel popup;
    [SerializeField] float popupSeconds = 4f;
    [SerializeField] TMP_Text oddsLabel;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    float angle;           // degrees the disc has turned
    float kick;            // current pointer deflection
    int lastPeg;
    Quaternion pointerRest;
    float celebrateUntil;
    bool jackpot;
    MaterialPropertyBlock block;
    AudioSource tickSource;
    float lastTickTime = -1f;

    public bool IsSpinning { get; private set; }
    public int SpinCost => spinCost;
    public string GameTitle => "Koło fortuny";
    public bool RoundInProgress => IsSpinning;
    public Prize[] Prizes => prizes;
    public Transform Disc => wheel;

    public event System.Action SpinStarted;
    /// <summary>Raised when the wheel stops, with the prize it landed on.</summary>
    public event System.Action<Prize> SpinFinished;

    float Step => 360f / prizes.Length;

    public static Prize[] DefaultPrizes()
    {
        var money = new Color(0.05f, 0.5f, 0.2f);
        var red = new Color(0.75f, 0.06f, 0.12f);
        var blue = new Color(0.1f, 0.2f, 0.7f);
        var gold = new Color(1f, 0.75f, 0.15f);
        var black = new Color(0.05f, 0.05f, 0.06f);
        // Money and token segments alternate; big and small prizes are mixed around the wheel.
        return new[]
        {
            new Prize(PrizeType.Money,  1000, 0.15f, gold),
            new Prize(PrizeType.Tokens,    1, 14f,   red),
            new Prize(PrizeType.Money,    10, 10f,   money),
            new Prize(PrizeType.Tokens,   50, 8f,    blue),
            new Prize(PrizeType.Money,     1, 14f,   money),
            new Prize(PrizeType.Tokens,  250, 3f,    red),
            new Prize(PrizeType.Money,    25, 8f,    money),
            new Prize(PrizeType.Tokens,   10, 12f,   blue),
            new Prize(PrizeType.Money,   100, 3f,    money),
            new Prize(PrizeType.Tokens, 5000, 0.05f, black),
            new Prize(PrizeType.Money,     5, 12f,   money),
            new Prize(PrizeType.Tokens,   25, 10f,   blue),
            new Prize(PrizeType.Money,    50, 5f,    money),
            new Prize(PrizeType.Tokens, 1000, 0.6f,  red),
            new Prize(PrizeType.Money,   250, 1.2f,  money),
            new Prize(PrizeType.Tokens,  100, 5f,    blue),
        };
    }

    void Awake()
    {
        block = new MaterialPropertyBlock();
        MarqueeLights.EmissiveCopies(bulbs);
        // Ticks come from the pointer, where the pegs hit it.
        tickSource = CasinoAudio.CreateSource(pointer != null ? pointer.gameObject : gameObject);
        if (pointer != null) pointerRest = pointer.localRotation;

        var segments = wheel != null ? wheel.Find("Segments") : null;
        if (segments != null && segments.GetComponentsInChildren<MeshRenderer>().Count(r => r.name.StartsWith("Segment_")) != prizes.Length)
            Debug.LogWarning("[WheelOfFortune] Liczba segmentów na kole nie zgadza się z listą nagród - " +
                             "uruchom Casino/Odśwież segmenty koła fortuny.", this);

        angle = Random.Range(0, prizes.Length) * Step;
        lastPeg = PegIndex(angle);
        ApplyRotation();

        if (oddsLabel != null) oddsLabel.text = OddsText();
    }

    /// <summary>For UnityEvents (e.g. <see cref="PressButton.onPressed"/>).</summary>
    public void Spin() => TrySpin();

    /// <summary>Spins once if the wheel is idle and the player can pay the cost.</summary>
    [ContextMenu("Spin")]
    public bool TrySpin()
    {
        if (IsSpinning) return false;
        if (!TokenManager.TrySpend(spinCost))
        {
            Show("<color=#FF5A4A>Za mało żetonów!</color>\nObrót kosztuje " + spinCost + " żet.\nKup żetony w kasie.");
            return false;
        }
        StartCoroutine(SpinRoutine());
        return true;
    }

    IEnumerator SpinRoutine()
    {
        IsSpinning = true;
        celebrateUntil = 0f;
        SpinStarted?.Invoke();

        int result = PickPrize();
        // Land somewhere inside the segment, not always dead centre.
        float goal = result * Step + Random.Range(-0.35f, 0.35f) * Step;
        float from = angle;
        float to = goal + 360f * Mathf.Ceil((from - goal) / 360f) + 360f * Random.Range(minTurns, maxTurns + 1);

        for (float t = 0f; t < spinDuration; t += Time.deltaTime)
        {
            float u = t / spinDuration;
            angle = Mathf.Lerp(from, to, 1f - Mathf.Pow(1f - u, 4f));
            ApplyRotation();
            yield return null;
        }
        angle = to % 360f;
        lastPeg = PegIndex(angle);
        ApplyRotation();

        var prize = prizes[result];
        if (prize.type == PrizeType.Money) MoneyManager.Add(prize.amount);
        else TokenManager.Add(prize.amount);

        jackpot = prize.Value >= jackpotValue;
        celebrateUntil = Time.time + (jackpot ? 6f : 2.5f);
        CasinoAudio.PlayRoundWon(wheel != null ? wheel.position : transform.position);
        string won = "<size=140%><color=#FFD24A>" + prize.Description + "</color></size>";
        Show(jackpot ? "<color=#FFD24A><b>JACKPOT!</b></color>\nWygrywasz " + won + "!" : "Koło fortuny\nWygrywasz " + won + "!");

        IsSpinning = false;
        SpinFinished?.Invoke(prize);
    }

    void Update()
    {
        if (pointer != null)
        {
            int peg = PegIndex(angle);
            if (peg != lastPeg)
            {
                kick = pointerKick;
                lastPeg = peg;
                // "ding" for every peg passing the pointer, capped so a fast wheel does not turn into a buzz.
                if (IsSpinning && Time.time - lastTickTime >= minTickInterval)
                {
                    lastTickTime = Time.time;
                    CasinoAudio.PlayTick(tickSource, tickVolume);
                }
            }
            kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-14f * Time.deltaTime));
            // The wheel turns counter-clockwise (seen by the player), so pegs flick the tip to the left.
            pointer.localRotation = pointerRest * Quaternion.AngleAxis(-kick, Vector3.forward);
        }
        UpdateBulbs();
    }

    void UpdateBulbs()
    {
        if (bulbs == null || bulbs.Length == 0) return;
        float t = Time.time;
        bool celebrating = t < celebrateUntil;
        for (int i = 0; i < bulbs.Length; i++)
        {
            if (bulbs[i] == null) continue;
            Color c;
            if (celebrating && jackpot)
                c = Color.HSVToRGB(Mathf.Repeat(t * 1.5f + i * 0.05f, 1f), 0.9f, 1f);
            else if (celebrating)
                c = Mathf.Repeat(t * 6f, 1f) < 0.5f ? winColor : winColor * 0.1f;
            else
            {
                float speed = IsSpinning ? 20f : 4f;
                bool lit = Mathf.FloorToInt(t * speed + i) % 3 == 0;
                c = lit ? idleColor : idleColor * 0.12f;
            }
            bulbs[i].GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(EmissionId, c * emissionIntensity);
            bulbs[i].SetPropertyBlock(block);
        }
    }

    // Pegs sit on the segment borders, half a step either side of each segment centre.
    int PegIndex(float a) => Mathf.FloorToInt(a / Step + 0.5f);

    void ApplyRotation()
    {
        if (wheel != null) wheel.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
    }

    int PickPrize()
    {
        float total = prizes.Sum(p => p.weight);
        float roll = Random.value * total;
        for (int i = 0; i < prizes.Length; i++)
        {
            roll -= prizes[i].weight;
            if (roll <= 0f) return i;
        }
        return prizes.Length - 1;
    }

    /// <summary>Chance of each prize, in the order of <see cref="Prizes"/>.</summary>
    public float[] GetChances()
    {
        float total = prizes.Sum(p => p.weight);
        return prizes.Select(p => p.weight / total).ToArray();
    }

    /// <summary>Average prize value in $ per spin (1 token = $1).</summary>
    public float ExpectedValue()
    {
        var chances = GetChances();
        return prizes.Select((p, i) => chances[i] * p.Value).Sum();
    }

    [ContextMenu("Log Odds")]
    void LogOdds() => Debug.Log("[WheelOfFortune]\n" + OddsText(), this);

    string OddsText()
    {
        var chances = GetChances();
        var order = Enumerable.Range(0, prizes.Length)
            .OrderBy(i => prizes[i].type).ThenBy(i => prizes[i].amount);
        var sb = new StringBuilder("<b>SZANSE</b>\n<size=70%><color=#FFD24A>Koszt obrotu: ")
            .Append(spinCost).Append(" żet.</color>\n\n");
        foreach (int i in order)
        {
            string color = ColorUtility.ToHtmlStringRGB(prizes[i].type == PrizeType.Money
                ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.8f, 0.35f));
            sb.Append("<color=#").Append(color).Append('>').Append(prizes[i].Description).Append("</color>")
              .Append("<pos=55%>").Append((chances[i] * 100f).ToString(chances[i] < 0.01f ? "0.00" : "0.0")).Append("%\n");
        }
        float ev = ExpectedValue();
        sb.Append("\nŚrednia wygrana: ").Append(ev.ToString("0.0")).Append(" $/żet.");
        if (spinCost > 0) sb.Append("\nZwrot: ").Append((ev / spinCost * 100f).ToString("0")).Append("% kosztu obrotu");
        return sb.ToString();
    }

    void Show(string message)
    {
        if (popup != null) popup.Show(message, popupSeconds);
    }
}
