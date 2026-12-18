using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Horse racing for casino tokens on the big screen of the racing room.
/// <b>Betting</b>: six horses with Polish names and odds are listed on the screen; the player points at a horse and
/// pulls the trigger to bet the chosen stake on it (<see cref="BetSpot"/>), any number of horses, then presses START.
/// <b>Race</b> (about 15 s): a 3D race filmed by its own camera onto the screen; the order of the finish is drawn
/// first (a horse wins with a chance matching its odds), then every horse gets a speed curve with random surges and
/// slow-downs that still brings it home in that order, so the lead changes during the race. The screen shows the
/// current order with each horse's odds and the progress. A winning bet pays stake x (odds + 1).
/// </summary>
public class HorseRace : MonoBehaviour, IBetTable, ICasinoGame
{
    public const int HorseCount = 6;

    static readonly string[] NamePool =
    {
        "Złota Strzała", "Wiatr Mazowsza", "Bursztynowy Grom", "Srebrna Grzywa", "Mgła nad Wisłą", "Dzielny Jasiek",
        "Iskra z Podhala", "Czarny Węgielek", "Szybki Bolek", "Rumak Tatrzański", "Huragan z Kaszub", "Promyk Słońca",
        "Wesoła Klacz", "Pędziwiatr", "Kasztanowy Książę", "Błyskawica",
    };

    [Header("Race")]
    [SerializeField] RaceHorse[] horses;
    [SerializeField] Transform raceRoot;
    [SerializeField] float startX = 0f;
    [SerializeField] float trackLength = 200f;
    [SerializeField] float raceSeconds = 15f;
    [SerializeField] Camera raceCamera;
    [SerializeField] Transform cameraRig;
    [Tooltip("Odds (x:1) handed out at random to the six horses each race; about 94% is paid back on average.")]
    [SerializeField] int[] oddsSet = { 2, 3, 4, 6, 10, 20 };
    [SerializeField] int[] stakes = { 5, 10, 25, 50, 100 };
    [SerializeField] int maxBetPerHorse = 500;
    [SerializeField] float resultSeconds = 7f;

    [Header("Screen")]
    [SerializeField] Renderer screen;
    [SerializeField] Material bettingMaterial;
    [SerializeField] Material raceMaterial;
    [SerializeField] GameObject bettingUi;
    [SerializeField] GameObject raceUi;
    [SerializeField] GameObject resultUi;
    [SerializeField] TMP_Text[] rowNames;
    [SerializeField] TMP_Text[] rowOdds;
    [SerializeField] TMP_Text[] rowBets;
    [SerializeField] TMP_Text totalLabel;
    [SerializeField] TMP_Text infoLabel;
    [SerializeField] TMP_Text leaderLabel;
    [Tooltip("Race order slots, first to sixth: the number on the jockey colour and the odds below.")]
    [SerializeField] Renderer[] slotSwatches;
    [SerializeField] TMP_Text[] slotNumbers;
    [SerializeField] TMP_Text[] slotOdds;
    [SerializeField] Transform progressFill;
    [SerializeField] TMP_Text resultLabel;
    [SerializeField] Color[] jockeyColors;

    [Header("Console and panels")]
    [SerializeField] TMP_Text stakeButtonLabel;
    [SerializeField] FloatingPanel popup;
    [SerializeField] FloatingPanel rulesPanel;
    [SerializeField] Transform playerSpot;
    [SerializeField] float rulesDistance = 2f;
    [SerializeField] Transform head;

    const string RulesKey = "Casino_RacingRulesSeen";
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    readonly string[] names = new string[HorseCount];
    readonly int[] odds = new int[HorseCount];
    readonly int[] bets = new int[HorseCount];
    readonly List<string> winners = new List<string>();
    int stakeIndex = 1;
    bool racing, showingRules;
    MaterialPropertyBlock block;

    int Stake => stakes[Mathf.Clamp(stakeIndex, 0, stakes.Length - 1)];
    public string GameTitle => "Wyścigi konne";
    public bool RoundInProgress => racing || bets.Sum() > 0;
    public static string OddsText(int o) => o + ":1";

    void Awake()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        block = new MaterialPropertyBlock();
        if (raceCamera != null) raceCamera.enabled = false;
        NewField();
        ShowBetting();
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

    public void OnStakePressed()
    {
        stakeIndex = (stakeIndex + 1) % stakes.Length;
        RefreshBetting();
    }

    public void OnClearPressed()
    {
        if (racing) { Popup("Wyścig trwa - zakłady są zamknięte."); return; }
        int refund = bets.Sum();
        if (refund == 0) return;
        for (int i = 0; i < HorseCount; i++) bets[i] = 0;
        TokenManager.Add(refund);
        RefreshBetting();
    }

    public void OnStartPressed()
    {
        if (racing) return;
        if (bets.Sum() == 0) { Popup("Najpierw postaw zakład:\nwskaż konia na ekranie i naciśnij spust."); return; }
        StartCoroutine(RaceRoutine());
    }

    /// <summary>Bets the chosen stake on horse <paramref name="spot"/> (0-5), from the screen rows.</summary>
    public void PlaceBet(int spot)
    {
        if (spot < 0 || spot >= HorseCount) return;
        if (racing) { Popup("Wyścig trwa - zakłady są zamknięte."); return; }
        if (bets[spot] + Stake > maxBetPerHorse) { Popup("Na jednego konia możesz postawić najwyżej " + maxBetPerHorse + " żet."); return; }
        if (!TokenManager.TrySpend(Stake)) { Popup("Za mało żetonów!\nKup żetony w kasie przy barze."); return; }
        bets[spot] += Stake;
        RefreshBetting();
    }

    // ------------------------------------------------------------ field and screens

    void NewField()
    {
        var pool = NamePool.OrderBy(_ => Random.value).Take(HorseCount).ToArray();
        var shuffled = oddsSet.OrderBy(_ => Random.value).ToArray();
        for (int i = 0; i < HorseCount; i++)
        {
            names[i] = pool[i];
            odds[i] = shuffled[i % shuffled.Length];
            bets[i] = 0;
        }
    }

    void ShowBetting()
    {
        if (screen != null) screen.sharedMaterial = bettingMaterial;
        if (bettingUi != null) bettingUi.SetActive(true);
        if (raceUi != null) raceUi.SetActive(false);
        if (resultUi != null) resultUi.SetActive(false);
        if (raceCamera != null) raceCamera.enabled = false;
        for (int i = 0; i < HorseCount && i < horses.Length; i++) PlaceHorse(i, 0f, 0f, 0f);
        RefreshBetting();
    }

    void RefreshBetting()
    {
        if (stakeButtonLabel != null) stakeButtonLabel.text = "STAWKA\n" + Stake;
        for (int i = 0; i < HorseCount; i++)
        {
            if (rowNames != null && i < rowNames.Length) rowNames[i].text = (i + 1) + "   " + names[i];
            if (rowOdds != null && i < rowOdds.Length) rowOdds[i].text = OddsText(odds[i]);
            if (rowBets != null && i < rowBets.Length) rowBets[i].text = bets[i] > 0 ? bets[i] + " żet." : "";
        }
        if (totalLabel != null) totalLabel.text = bets.Sum() + " żet.";
        // Fixed font size (no auto-size on the label) and fixed line breaks, so the text looks the same for every stake.
        if (infoLabel != null)
            infoLabel.text = "Stawka: <color=#7A1E1E><b>" + Stake + " żet.</b></color>  (przycisk STAWKA na pulpicie)\n\n" +
                             "Wskaż konia na ekranie i naciśnij spust -\nstawiasz na niego stawkę.\nMożesz obstawić kilka koni.\n" +
                             "Wygrana: stawka x (kurs + 1).\n\nNaciśnij <b>START WYŚCIGU</b> na pulpicie.\n\n" +
                             "<size=80%>Ostatnio wygrywali: " + (winners.Count == 0 ? "-" : string.Join(", ", winners)) + "</size>";
    }

    // ------------------------------------------------------------ race

    IEnumerator RaceRoutine()
    {
        racing = true;
        if (screen != null) screen.sharedMaterial = raceMaterial;
        if (bettingUi != null) bettingUi.SetActive(false);
        if (raceUi != null) raceUi.SetActive(true);
        if (resultUi != null) resultUi.SetActive(false);
        if (raceCamera != null) raceCamera.enabled = true;

        // The finishing order: each place drawn among the remaining horses by their chances (1 / (odds + 1)).
        var order = new List<int>();
        var left = Enumerable.Range(0, HorseCount).ToList();
        while (left.Count > 0)
        {
            float sum = left.Sum(h => 1f / (odds[h] + 1));
            float r = Random.value * sum;
            int pick = left[left.Count - 1];
            foreach (int h in left) { r -= 1f / (odds[h] + 1); if (r <= 0f) { pick = h; break; } }
            order.Add(pick);
            left.Remove(pick);
        }

        // Finishing times in that order, and speed curves with random surges: f(u) = u + sum a_k sin(k pi u),
        // which is 0 at the start, 1 at the finish and always rising (|a_k| k pi adds up to less than 1).
        var finish = new float[HorseCount];
        var amp = new float[HorseCount, 3];
        float time = raceSeconds;
        foreach (int h in order)
        {
            finish[h] = time;
            time += Random.Range(0.15f, 0.45f);
            amp[h, 0] = Random.Range(-0.08f, 0.08f);
            amp[h, 1] = Random.Range(-0.04f, 0.04f);
            amp[h, 2] = Random.Range(-0.027f, 0.027f);
        }

        float Progress(int h, float t)
        {
            float u = t / finish[h];
            if (u >= 1f) return 1f + (t - finish[h]) / finish[h] * 0.6f; // runs on past the post, slowing down
            float f = u;
            for (int k = 0; k < 3; k++) f += amp[h, k] * Mathf.Sin((k + 1) * Mathf.PI * u);
            return f;
        }

        float endTime = time + 1.5f;
        var prev = new float[HorseCount];
        for (float t = 0f; t < endTime; t += Time.deltaTime)
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float lead = 0f, sumX = 0f;
            for (int h = 0; h < HorseCount; h++)
            {
                float p = Progress(h, t);
                float speed = (p - prev[h]) * trackLength / dt;
                prev[h] = p;
                PlaceHorse(h, p, speed, dt);
                lead = Mathf.Max(lead, p);
                sumX += p;
            }
            MoveCamera(Mathf.Lerp(sumX / HorseCount, lead, 0.45f), dt);
            UpdateRaceUi(t);
            yield return null;
        }

        Settle(order);
        yield return new WaitForSeconds(resultSeconds);
        racing = false;
        NewField();
        ShowBetting();
    }

    void PlaceHorse(int h, float progress, float speed, float dt)
    {
        if (horses == null || h >= horses.Length || horses[h] == null) return;
        var t = horses[h].transform;
        var p = t.localPosition;
        t.localPosition = new Vector3(startX + progress * trackLength, p.y, p.z);
        if (dt > 0f) horses[h].Animate(speed, dt);
        if (progress == 0f && cameraRig != null) cameraRig.localPosition = new Vector3(startX + 6f, cameraRig.localPosition.y, cameraRig.localPosition.z);
    }

    void MoveCamera(float progress, float dt)
    {
        if (cameraRig == null) return;
        var p = cameraRig.localPosition;
        float target = startX + progress * trackLength + 3f;
        cameraRig.localPosition = new Vector3(Mathf.Lerp(p.x, target, 1f - Mathf.Exp(-3f * dt)), p.y, p.z);
    }

    void UpdateRaceUi(float t)
    {
        var ranking = Enumerable.Range(0, HorseCount).OrderByDescending(h => horses[h].transform.localPosition.x).ToArray();
        for (int place = 0; place < HorseCount; place++)
        {
            int h = ranking[place];
            if (slotNumbers != null && place < slotNumbers.Length) slotNumbers[place].text = (h + 1).ToString();
            if (slotOdds != null && place < slotOdds.Length) slotOdds[place].text = OddsText(odds[h]);
            if (slotSwatches != null && place < slotSwatches.Length && slotSwatches[place] != null && jockeyColors != null && h < jockeyColors.Length)
            {
                slotSwatches[place].GetPropertyBlock(block);
                block.SetColor(BaseColorId, jockeyColors[h]);
                slotSwatches[place].SetPropertyBlock(block);
            }
        }
        if (leaderLabel != null) leaderLabel.text = "PROWADZI: " + (ranking[0] + 1) + " " + names[ranking[0]];
        if (progressFill != null)
        {
            float lead = horses[ranking[0]].transform.localPosition.x;
            float k = Mathf.Clamp01((lead - startX) / trackLength);
            progressFill.localScale = new Vector3(Mathf.Max(0.001f, k), 1f, 1f);
        }
    }

    void Settle(List<int> order)
    {
        int win = order[0];
        int staked = bets.Sum(), paid = bets[win] * (odds[win] + 1);
        if (paid > 0) TokenManager.Add(paid);
        int net = paid - staked;

        winners.Insert(0, (win + 1) + " " + names[win]);
        if (winners.Count > 3) winners.RemoveAt(winners.Count - 1);

        var sb = new StringBuilder();
        sb.Append("<size=70%>ZWYCIĘZCA</size>\n<b><color=#FFD24A>").Append(win + 1).Append("  ").Append(names[win]).Append("</color></b>  <size=70%>kurs ")
          .Append(OddsText(odds[win])).Append("</size>\n<size=60%>");
        for (int place = 1; place < order.Count; place++) sb.Append(place + 1).Append(". ").Append(order[place] + 1).Append(' ').Append(names[order[place]]).Append("   ");
        sb.Append("</size>\n");
        if (staked > 0)
            sb.Append(paid > 0 ? "<color=#7CFC7C>Wygrywasz " + paid + " żet.</color>" : "<color=#FF8A7A>Twoje konie nie wygrały (-" + staked + " żet.)</color>");
        if (resultLabel != null) resultLabel.text = sb.ToString();
        if (resultUi != null) resultUi.SetActive(true);

        var pop = new StringBuilder();
        pop.Append("<size=75%>Wygrał koń nr ").Append(win + 1).Append("</size>\n<b>").Append(names[win]).Append("</b> <size=75%>(kurs ").Append(OddsText(odds[win])).Append(")</size>\n");
        if (paid > 0) pop.Append("Wygrywasz <color=#FFD24A>").Append(paid).Append(" żet.</color>").Append(net > 0 ? "" : " <size=70%>(" + net + " na wszystkich zakładach)</size>");
        else pop.Append("<size=85%>Bez wygranej (").Append(-staked).Append(" żet.)</size>");
        Popup(pop.ToString(), 6f);
        if (net > 0) CasinoAudio.PlayRoundWon(transform.position + Vector3.up * 1.5f);
        for (int i = 0; i < HorseCount; i++) bets[i] = 0;
    }

    void Popup(string text, float seconds = 3.5f) { if (popup != null) popup.Show(text, seconds); }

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
        sb.Append("<b><color=#FFD24A>WYŚCIGI KONNE - JAK ZAGRAĆ</color></b>\n<size=80%>\n");
        sb.Append("<b>1.</b> Przyciskiem <color=#FFD24A>STAWKA</color> na pulpicie wybierz stawkę.\n");
        sb.Append("<b>2.</b> Wskaż konia na ekranie i naciśnij spust.\nMożesz obstawić kilka koni.\n");
        sb.Append("<b>3.</b> Naciśnij <color=#7CFC7C>START WYŚCIGU</color>. Bieg trwa ok. 15 sekund.\n\n");
        sb.Append("<b>Kurs</b> mówi, ile zarabiasz: przy kursie 4:1 stawka 10 żet.\nzwraca 50 żet. (stawka x 5).\n");
        sb.Append("Niski kurs = faworyt, wysoki kurs = rzadko wygrywa.\n\n");
        sb.Append("Podczas biegu ekran pokazuje kolejność koni i ich kursy.\n");
        sb.Append("<color=#B0B0B0>WYCZYŚĆ zdejmuje zakłady przed startem.</color></size>");
        return sb.ToString();
    }
}
