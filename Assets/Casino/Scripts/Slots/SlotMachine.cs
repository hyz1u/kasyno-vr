using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Slot machine with 3 or more reels. <see cref="TrySpin"/> takes the bet in tokens, spins the reels and
/// stops them one after another. Payouts:
/// <list type="bullet">
/// <item>3 reels: three of a kind pays bet x symbol multiplier, any pair gives the bet back (pairMultiplier).</item>
/// <item>4+ reels: a run of 3, 4 or 5 equal symbols starting from the leftmost reel pays
/// bet x symbol multiplier x runFactors[run - 3].</item>
/// </list>
/// Symbols show as icons (materials) on the reel strip, falling back to their text label.
/// </summary>
public class SlotMachine : MonoBehaviour, ICasinoGame
{
    [System.Serializable]
    public class Symbol
    {
        [Tooltip("Name in the odds table, e.g. \"Wiśnie\".")]
        public string label = "7";
        [Tooltip("Sprite name in the SlotIcons sprite asset, for the odds table.")]
        public string spriteName = "";
        [Tooltip("Icon material on the reel strip; empty = draw the label as text.")]
        public Material icon;
        public Color color = Color.red;
        [Tooltip("Payout for a line of three, as a multiple of the bet.")]
        public int tripleMultiplier = 10;
        [Tooltip("Relative chance of this symbol landing on a reel.")]
        [Min(0.01f)] public float weight = 1f;
    }

    [SerializeField] string machineName = "AUTOMAT";

    [Header("Reels")]
    [Tooltip("Reel pivots, left to right. Each reel spins around its local X axis; the player looks along +Z.")]
    [SerializeField] Transform[] reels;
    [SerializeField] Symbol[] symbols;
    [SerializeField] float reelRadius = 0.12f;
    [SerializeField] float symbolSize = 0.088f;
    [SerializeField] float symbolFontSize = 1f;

    [Header("Rules")]
    [SerializeField] int bet = 5;
    [Tooltip("3-reel machines: any two equal symbols pay bet x this (1 = the bet back).")]
    [SerializeField] int pairMultiplier = 1;
    [Tooltip("4+ reel machines: payout factor for a run of 3, 4, 5... equal symbols from the left.")]
    [SerializeField] int[] runFactors = { 1, 4, 15 };
    [Tooltip("Extra chance per spin that all reels land on the same symbol (symbol still picked by weight).")]
    [Range(0f, 0.5f)] [SerializeField] float tripleChance = 0.03f;

    [Header("Spin feel")]
    [SerializeField] float spinSpeed = 900f;
    [SerializeField] float firstStopTime = 1.0f;
    [SerializeField] float stopInterval = 0.4f;

    [Header("Displays (optional)")]
    [SerializeField] TMP_Text resultLabel;

    static readonly Color WinColor = new Color(1f, 0.85f, 0.2f);
    static readonly Color IdleColor = new Color(0.9f, 0.9f, 0.9f);
    static readonly Color ErrorColor = new Color(1f, 0.3f, 0.25f);

    float[] progress;   // degrees each reel has turned (grows while spinning)
    int[] results;

    public bool IsSpinning { get; private set; }
    public int Bet => bet;
    public string MachineName => machineName;
    public string GameTitle => "Automat " + machineName;
    public bool RoundInProgress => IsSpinning;
    public int ReelCount => reels != null ? reels.Length : 0;
    public Symbol[] Symbols => symbols;
    public int PairMultiplier => pairMultiplier;
    public int[] RunFactors => runFactors;

    public event System.Action SpinStarted;
    /// <summary>Raised when the reels stop: payout amount and whether every reel shows the same symbol.</summary>
    public event System.Action<int, bool> SpinFinished;

    float Step => 360f / symbols.Length;

    void Awake()
    {
        progress = new float[reels.Length];
        results = new int[reels.Length];
        BuildSymbols();
        for (int i = 0; i < reels.Length; i++)
        {
            results[i] = Random.Range(0, symbols.Length);
            progress[i] = results[i] * Step;
            ApplyRotation(i);
        }
        Show("Zakład " + bet + " żet. - pociągnij wajchę", IdleColor);
    }

    /// <summary>Spins once if the machine is idle and the player can pay the bet.</summary>
    [ContextMenu("Spin")]
    public bool TrySpin()
    {
        if (IsSpinning) return false;
        if (!TokenManager.TrySpend(bet))
        {
            Show("Za mało żetonów! Kup je w kasie", ErrorColor);
            return false;
        }
        StartCoroutine(SpinRoutine());
        return true;
    }

    IEnumerator SpinRoutine()
    {
        IsSpinning = true;
        Show("Powodzenia...", IdleColor);
        SpinStarted?.Invoke();

        if (Random.value < tripleChance)
        {
            int s = PickSymbol();
            for (int i = 0; i < reels.Length; i++) results[i] = s;
        }
        else
        {
            for (int i = 0; i < reels.Length; i++) results[i] = PickSymbol();
        }

        int n = reels.Length;
        var settling = new bool[n];
        var settleStart = new float[n];
        var settleFrom = new float[n];
        var settleTo = new float[n];
        var settleDuration = new float[n];
        var done = new bool[n];
        int stopped = 0;
        float t = 0f;

        while (stopped < n)
        {
            t += Time.deltaTime;
            for (int i = 0; i < n; i++)
            {
                if (!settling[i])
                {
                    progress[i] += spinSpeed * Time.deltaTime;
                    if (t >= firstStopTime + i * stopInterval)
                    {
                        // Ease out onto the chosen symbol. Distance and duration are picked so the
                        // reel starts decelerating at its current speed (no visible jerk).
                        settling[i] = true;
                        settleStart[i] = t;
                        settleFrom[i] = progress[i];
                        float target = results[i] * Step;
                        float baseTurns = Mathf.Ceil((progress[i] + 90f - target) / 360f);
                        settleTo[i] = target + baseTurns * 360f;
                        settleDuration[i] = 3f * (settleTo[i] - settleFrom[i]) / spinSpeed;
                    }
                }
                else if (!done[i])
                {
                    float u = Mathf.Clamp01((t - settleStart[i]) / settleDuration[i]);
                    progress[i] = Mathf.Lerp(settleFrom[i], settleTo[i], 1f - Mathf.Pow(1f - u, 3f));
                    if (u >= 1f)
                    {
                        progress[i] = settleTo[i] % 360f;
                        done[i] = true;
                        stopped++;
                    }
                }
                ApplyRotation(i);
            }
            yield return null;
        }

        int run = RunFromLeft();
        bool allSame = run == n;
        int win = CalculateWin();
        if (win > 0)
        {
            TokenManager.Add(win);
            CasinoAudio.PlayRoundWon(transform.position + Vector3.up * 1.3f);
        }

        if (win <= 0) Show("Przegrana. Spróbuj jeszcze raz!", IdleColor);
        else if (n == 3 && !allSame) Show("Para - zwrot " + win + " żet.", IdleColor);
        else Show((allSame ? "JACKPOT! " : run + " w linii! ") + "+" + win + " żet.", WinColor);

        IsSpinning = false;
        SpinFinished?.Invoke(win, allSame);
        if (win > 0 && (allSame || n > 3 || win > bet)) StartCoroutine(BlinkResult(allSame ? 10 : 4));
    }

    IEnumerator BlinkResult(int blinks)
    {
        if (resultLabel == null) yield break;
        for (int i = 0; i < blinks * 2 && !IsSpinning; i++)
        {
            resultLabel.color = i % 2 == 0 ? Color.white : WinColor;
            yield return new WaitForSeconds(0.12f);
        }
        if (!IsSpinning) resultLabel.color = WinColor;
    }

    /// <summary>How many reels from the left show the same symbol as the first one.</summary>
    int RunFromLeft()
    {
        int run = 1;
        while (run < results.Length && results[run] == results[0]) run++;
        return run;
    }

    int CalculateWin()
    {
        int n = results.Length;
        if (n == 3)
        {
            int a = results[0], b = results[1], c = results[2];
            if (a == b && b == c) return bet * symbols[a].tripleMultiplier;
            if (a == b || b == c || a == c) return bet * pairMultiplier;
            return 0;
        }
        int run = RunFromLeft();
        if (run < 3) return 0;
        return bet * symbols[results[0]].tripleMultiplier * RunFactor(run);
    }

    public int RunFactor(int run)
    {
        if (runFactors == null || runFactors.Length == 0) return 1;
        return runFactors[Mathf.Clamp(run - 3, 0, runFactors.Length - 1)];
    }

    // ------------------------------------------------------------------ odds

    float TotalWeight()
    {
        float total = 0f;
        foreach (var s in symbols) total += s.weight;
        return total;
    }

    /// <summary>Chance of symbol <paramref name="s"/> filling exactly <paramref name="run"/> reels from the left
    /// (for run == reel count: every reel).</summary>
    public double RunChance(int s, int run) => RunChance(s, run, tripleChance);

    double RunChance(int s, int run, double b)
    {
        int n = reels.Length;
        double p = symbols[s].weight / TotalWeight();
        if (run >= n) return b * p + (1 - b) * System.Math.Pow(p, n);
        return (1 - b) * System.Math.Pow(p, run) * (1 - p);
    }

    /// <summary>3-reel machines: chance of exactly two equal symbols (anywhere).</summary>
    public double PairChance() => PairChance(tripleChance);

    double PairChance(double b)
    {
        double total = TotalWeight(), pair = 0;
        foreach (var s in symbols)
        {
            double p = s.weight / total;
            pair += 3 * p * p * (1 - p);
        }
        return (1 - b) * pair;
    }

    /// <summary>Chance that a spin pays anything.</summary>
    public double WinChance()
    {
        double sum = 0;
        int n = reels.Length;
        for (int s = 0; s < symbols.Length; s++)
            for (int run = 3; run <= n; run++)
                sum += RunChance(s, run);
        if (n == 3) sum += PairChance();
        return sum;
    }

    /// <summary>Return to player: average payout per token bet.</summary>
    public double Rtp() => Rtp(tripleChance);

    double Rtp(double b)
    {
        int n = reels.Length;
        double rtp = 0;
        for (int s = 0; s < symbols.Length; s++)
        {
            if (n == 3) { rtp += RunChance(s, 3, b) * symbols[s].tripleMultiplier; continue; }
            for (int run = 3; run <= n; run++)
                rtp += RunChance(s, run, b) * symbols[s].tripleMultiplier * RunFactor(run);
        }
        if (n == 3) rtp += PairChance(b) * pairMultiplier;
        return rtp;
    }

    /// <summary>Sets <see cref="tripleChance"/> so the machine returns about <paramref name="targetRtp"/> per token.</summary>
    public void TuneTripleChance(float targetRtp)
    {
        double lo = 0, hi = 0.5;
        if (Rtp(0) >= targetRtp) { tripleChance = 0f; return; }
        for (int i = 0; i < 40; i++)
        {
            double mid = (lo + hi) / 2;
            if (Rtp(mid) < targetRtp) lo = mid; else hi = mid;
        }
        tripleChance = (float)((lo + hi) / 2);
    }

    [ContextMenu("Log Odds")]
    public void LogOdds() =>
        Debug.Log($"[SlotMachine] {machineName}: RTP {Rtp():P1}, any win {WinChance():P1}, jackpot bonus {tripleChance:P2}", this);

    int PickSymbol()
    {
        float roll = Random.value * TotalWeight();
        for (int i = 0; i < symbols.Length; i++)
        {
            roll -= symbols[i].weight;
            if (roll <= 0f) return i;
        }
        return symbols.Length - 1;
    }

    // ------------------------------------------------------------------ visuals

    // Reels turn so symbols move downward past the window; symbol i faces the player
    // when the reel has turned i * Step degrees.
    void ApplyRotation(int reel) =>
        reels[reel].localRotation = Quaternion.AngleAxis(-progress[reel], Vector3.right);

    /// <summary>(Re)creates the symbol icons or labels around every reel.</summary>
    [ContextMenu("Rebuild Symbols")]
    public void BuildSymbols()
    {
        if (reels == null || symbols == null || symbols.Length == 0) return;
        Mesh quad = null;
        foreach (var reel in reels)
        {
            var holder = reel.Find("Symbols");
            if (holder != null && holder.childCount == symbols.Length) continue; // already built (saved with the scene)
            if (holder != null) DestroyImmediateSafe(holder.gameObject);

            holder = new GameObject("Symbols").transform;
            holder.SetParent(reel, false);
            for (int i = 0; i < symbols.Length; i++)
            {
                var rot = Quaternion.AngleAxis(i * Step, Vector3.right);
                var s = symbols[i];
                GameObject go;
                if (s.icon != null)
                {
                    if (quad == null) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                    go = new GameObject("Symbol_" + s.label, typeof(MeshFilter), typeof(MeshRenderer));
                    go.GetComponent<MeshFilter>().sharedMesh = quad;
                    var r = go.GetComponent<MeshRenderer>();
                    r.sharedMaterial = s.icon;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    go.transform.localScale = Vector3.one * symbolSize;
                }
                else
                {
                    go = new GameObject("Symbol_" + s.label);
                    StyleSymbol(go.AddComponent<TextMeshPro>(), s);
                }
                go.transform.SetParent(holder, false);
                go.transform.localPosition = rot * new Vector3(0f, 0f, -(reelRadius + 0.003f));
                go.transform.localRotation = rot;
            }
        }
    }

    // Auto-size keeps wide labels like "BAR" inside the drum instead of spilling onto the next reel.
    void StyleSymbol(TextMeshPro text, Symbol symbol)
    {
        text.text = symbol.label;
        text.color = symbol.color;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = symbolFontSize * 0.3f;
        text.fontSizeMax = symbolFontSize;
        text.rectTransform.sizeDelta = new Vector2(0.1f, 0.08f);
    }

    void Show(string message, Color color)
    {
        if (resultLabel == null) return;
        resultLabel.text = message;
        resultLabel.color = color;
    }

    static void DestroyImmediateSafe(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }
}
