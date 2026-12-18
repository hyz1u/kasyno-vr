using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Bank craps for casino tokens; the player is always the shooter. Bets are placed by pointing at the fields of the
/// layout (<see cref="BetSpot"/>), the dice are thrown with RZUĆ: they fly across the table, bounce off the far wall,
/// tumble and settle showing the result.
/// <list type="bullet">
/// <item><b>LINIA</b> (pass line): on the come-out roll 7 or 11 wins, 2, 3 or 12 loses; any other sum becomes the
/// POINT, and then the point wins and 7 loses. Pays 1:1.</item>
/// <item><b>PRZECIW LINII</b> (don't pass): the opposite; 12 on the come-out is a push. Pays 1:1.</item>
/// <item><b>POLE</b> (field), one roll: 3, 4, 9, 10, 11 pay 1:1, 2 pays 2:1, 12 pays 3:1; 5-8 lose.</item>
/// <item><b>DOWOLNA 7</b>, one roll: 7 pays 4:1. <b>DOWOLNE CRAPS</b>, one roll: 2, 3 or 12 pays 7:1.</item>
/// </list>
/// Line bets are placed only on the come-out roll and stay until they are decided.
/// </summary>
public class CrapsTable : MonoBehaviour, IBetTable, ICasinoGame
{
    public const int Pass = 0, DontPass = 1, Field = 2, AnySeven = 3, AnyCraps = 4, SpotCount = 5;
    public static readonly string[] SpotNames = { "LINIA", "PRZECIW LINII", "POLE", "DOWOLNA 7", "DOWOLNE CRAPS" };
    public static readonly int[] PointNumbers = { 4, 5, 6, 8, 9, 10 };

    [Header("Dice (table space: the player at -Z, the far wall at +Z)")]
    [SerializeField] Transform[] dice;
    [SerializeField] float dieSize = 0.065f;
    [SerializeField] float surface = 0.806f;
    [SerializeField] float farWallZ = 0.6f;
    [SerializeField] Vector2 landingX = new Vector2(-0.4f, 0.4f);
    [SerializeField] Vector2 landingZ = new Vector2(0.02f, 0.28f);
    [SerializeField] float throwZ = -0.25f;

    [Header("Bets")]
    [SerializeField] int[] chipValues = { 1, 5, 10, 25, 100 };
    [SerializeField] Material[] chipMaterials;
    [SerializeField] int maxBetPerSpot = 500;
    [SerializeField] BetSpot[] spots;

    [Header("Point puck")]
    [SerializeField] Transform puck;
    [Tooltip("Point boxes 4, 5, 6, 8, 9, 10.")]
    [SerializeField] Transform[] pointBoxes;
    [SerializeField] Transform puckOff;
    [SerializeField] TMP_Text puckLabel;
    [SerializeField] Renderer puckTop;
    [SerializeField] Material puckOnMaterial;
    [SerializeField] Material puckOffMaterial;

    [Header("Displays")]
    [SerializeField] TMP_Text statusLabel;
    [SerializeField] TMP_Text historyLabel;
    [SerializeField] TMP_Text chipButtonLabel;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] FloatingPanel popup;
    [SerializeField] float popupSeconds = 6f;
    [SerializeField] FloatingPanel rulesPanel;
    [SerializeField] Transform playerSpot;
    [SerializeField] float rulesDistance = 1.6f;
    [SerializeField] Transform head;

    const string RulesKey = "Casino_CrapsRulesSeen";

    // Local face normals of a die: value i is shown when its normal points up.
    static readonly Vector3[] FaceNormals = { Vector3.zero, Vector3.up, Vector3.right, Vector3.forward, Vector3.back, Vector3.left, Vector3.down };

    readonly int[] stakes = new int[SpotCount];
    readonly Transform[] chipStacks = new Transform[SpotCount];
    readonly List<int> history = new List<int>();
    int chipIndex = 1;
    int point;
    bool rolling, showingRules;
    AudioSource tickSource;
    string status = "Postaw zakład (wskaż pole na stole) i naciśnij RZUĆ.";

    int ChipValue => chipValues[Mathf.Clamp(chipIndex, 0, chipValues.Length - 1)];
    public string GameTitle => "Craps";
    public bool RoundInProgress => rolling || System.Linq.Enumerable.Sum(stakes) > 0;

    /// <summary>Local rotation of a die (in table space) showing <paramref name="value"/> on top, turned by <paramref name="yaw"/>.</summary>
    public static Quaternion FaceUp(int value, float yaw) =>
        Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.FromToRotation(FaceNormals[value], Vector3.up);

    void Awake()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        tickSource = CasinoAudio.CreateSource(gameObject);
        UpdatePuck();
        Refresh();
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

    public void OnChipPressed()
    {
        chipIndex = (chipIndex + 1) % chipValues.Length;
        Refresh();
    }

    public void OnClearPressed()
    {
        if (rolling) { Popup("Kości są w powietrzu."); return; }
        int refund = 0;
        for (int i = 0; i < SpotCount; i++)
        {
            if ((i == Pass || i == DontPass) && point != 0) continue; // line bets stay until decided
            refund += stakes[i];
            stakes[i] = 0;
        }
        if (refund == 0) { if (point != 0) Popup("Zakłady na linię zostają do rozstrzygnięcia punktu."); return; }
        TokenManager.Add(refund);
        RebuildChips();
        SetStatus("Zakłady zdjęte (" + refund + " żet. wraca do ciebie)." + (point != 0 ? " Zakłady na linię zostają." : ""));
    }

    public void OnRollPressed()
    {
        if (rolling) return;
        int total = 0;
        foreach (int s in stakes) total += s;
        if (total == 0) { Popup("Najpierw postaw zakład:\nwskaż pole na stole i naciśnij spust."); return; }
        StartCoroutine(RollRoutine());
    }

    public void PlaceBet(int spot)
    {
        if (spot < 0 || spot >= SpotCount) return;
        if (rolling) { Popup("Poczekaj, aż kości się zatrzymają."); return; }
        if ((spot == Pass || spot == DontPass) && point != 0)
        {
            Popup("Na " + SpotNames[spot] + " stawiasz tylko przed rzutem otwierającym (gdy nie ma punktu).");
            return;
        }
        int chip = ChipValue;
        if (stakes[spot] + chip > maxBetPerSpot) { Popup("Na jedno pole możesz postawić najwyżej " + maxBetPerSpot + " żet."); return; }
        if (!TokenManager.TrySpend(chip)) { Popup("Za mało żetonów!\nKup żetony w kasie przy barze."); return; }
        stakes[spot] += chip;
        RebuildChips();
        CasinoAudio.PlayTick(tickSource, 0.35f);
        SetStatus("Postawiono " + chip + " żet. na: " + SpotNames[spot] + ".");
    }

    // ------------------------------------------------------------ roll

    IEnumerator RollRoutine()
    {
        rolling = true;
        SetStatus("Rzut!");
        int d1 = Random.Range(1, 7), d2 = Random.Range(1, 7);
        int[] values = { d1, d2 };

        // Each die: a throw towards the far wall, a bounce back off it and two small hops to its resting place.
        const float flight = 0.55f, rollTime = 0.75f;
        var from = new Vector3[2];
        var wall = new Vector3[2];
        var rest = new Vector3[2];
        var spin = new Vector3[2];
        var startRot = new Quaternion[2];
        var endRot = new Quaternion[2];
        float y = surface + dieSize / 2f;
        for (int i = 0; i < 2; i++)
        {
            from[i] = new Vector3(Random.Range(-0.15f, 0.15f) + (i == 0 ? -0.05f : 0.05f), surface + 0.18f, throwZ);
            rest[i] = new Vector3(Random.Range(landingX.x, landingX.y), y, Random.Range(landingZ.x, landingZ.y));
            if (i == 1 && Vector3.Distance(rest[0], rest[1]) < dieSize * 1.6f) rest[1].x += dieSize * 2f * (rest[1].x > 0f ? -1f : 1f);
            wall[i] = new Vector3(Mathf.Lerp(from[i].x, rest[i].x, 0.6f), y + 0.02f, farWallZ - dieSize / 2f);
            spin[i] = Random.onUnitSphere * Random.Range(900f, 1300f);
            startRot[i] = Random.rotation;
            endRot[i] = FaceUp(values[i], Random.Range(0f, 360f));
            dice[i].gameObject.SetActive(true);
        }

        for (float t = 0f; t < flight + rollTime; t += Time.deltaTime)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 p;
                if (t < flight)
                {
                    float u = t / flight;
                    p = Vector3.Lerp(from[i], wall[i], u);
                    p.y = Mathf.Lerp(from[i].y, wall[i].y, u) + 0.22f * 4f * u * (1f - u);
                }
                else
                {
                    float u = (t - flight) / rollTime;
                    p = Vector3.Lerp(wall[i], rest[i], 1f - (1f - u) * (1f - u));
                    // Two hops after the wall, the second smaller.
                    float hop = u < 0.5f ? 0.06f * Mathf.Sin(u / 0.5f * Mathf.PI) : 0.02f * Mathf.Sin((u - 0.5f) / 0.5f * Mathf.PI);
                    p.y = y + Mathf.Max(0f, hop);
                }
                dice[i].position = transform.TransformPoint(p);
                // Tumble, slowing down, and turn onto the result face during the last third.
                float total = flight + rollTime, k = t / total;
                Quaternion tumble = Quaternion.Euler(spin[i] * t * (1f - 0.5f * k)) * startRot[i];
                float settle = Mathf.Clamp01((k - 0.62f) / 0.38f);
                dice[i].rotation = transform.rotation * Quaternion.Slerp(tumble, endRot[i], settle * settle * (3f - 2f * settle));
            }
            yield return null;
        }
        for (int i = 0; i < 2; i++)
        {
            dice[i].position = transform.TransformPoint(rest[i]);
            dice[i].rotation = transform.rotation * endRot[i];
        }
        CasinoAudio.PlayTick(tickSource, 0.3f);
        yield return new WaitForSeconds(0.4f);

        Resolve(d1, d2);
        rolling = false;
    }

    void Resolve(int d1, int d2)
    {
        int sum = d1 + d2;
        var lines = new List<string>();
        int won = 0, lost = 0;

        void Win(int spot, int multiplier, string why)
        {
            int pay = stakes[spot] * multiplier;
            TokenManager.Add(pay);
            won += pay - stakes[spot];
            lines.Add("<color=#7CFC7C>" + SpotNames[spot] + " +" + (pay - stakes[spot]) + "</color> <size=85%>(" + why + ")</size>");
            stakes[spot] = 0;
        }
        void Lose(int spot, string why)
        {
            lost += stakes[spot];
            lines.Add("<color=#FF6A5A>" + SpotNames[spot] + " -" + stakes[spot] + "</color> <size=85%>(" + why + ")</size>");
            stakes[spot] = 0;
        }

        // One-roll bets.
        if (stakes[Field] > 0)
        {
            if (sum == 2) Win(Field, 3, "2 płaci 2:1");
            else if (sum == 12) Win(Field, 4, "12 płaci 3:1");
            else if (sum == 3 || sum == 4 || sum == 9 || sum == 10 || sum == 11) Win(Field, 2, sum + " jest na polu");
            else Lose(Field, sum + " nie ma na polu");
        }
        if (stakes[AnySeven] > 0) { if (sum == 7) Win(AnySeven, 5, "siódemka płaci 4:1"); else Lose(AnySeven, "nie wypadła 7"); }
        if (stakes[AnyCraps] > 0) { if (sum == 2 || sum == 3 || sum == 12) Win(AnyCraps, 8, "craps płaci 7:1"); else Lose(AnyCraps, "nie wypadło 2, 3 ani 12"); }

        // Line bets.
        string phase;
        if (point == 0)
        {
            if (sum == 7 || sum == 11)
            {
                phase = "Rzut otwierający: " + sum + " - <color=#7CFC7C>naturalna</color>, linia wygrywa.";
                if (stakes[Pass] > 0) Win(Pass, 2, "naturalna " + sum);
                if (stakes[DontPass] > 0) Lose(DontPass, "naturalna " + sum);
            }
            else if (sum == 2 || sum == 3 || sum == 12)
            {
                phase = "Rzut otwierający: " + sum + " - <color=#FF6A5A>craps</color>, linia przegrywa.";
                if (stakes[Pass] > 0) Lose(Pass, "craps " + sum);
                if (stakes[DontPass] > 0)
                {
                    if (sum == 12) lines.Add("<color=#B0B0B0>PRZECIW LINII - remis</color> <size=85%>(12 przy otwarciu, zakład zostaje)</size>");
                    else Win(DontPass, 2, "craps " + sum);
                }
            }
            else
            {
                point = sum;
                phase = "Ustalono <color=#FFD24A>PUNKT: " + sum + "</color>. Teraz rzucaj, aż wypadnie " + sum + " (linia wygrywa) albo 7 (linia przegrywa).";
            }
        }
        else if (sum == point)
        {
            phase = "Wypadł punkt " + point + " - <color=#7CFC7C>linia wygrywa</color>!";
            if (stakes[Pass] > 0) Win(Pass, 2, "trafiony punkt");
            if (stakes[DontPass] > 0) Lose(DontPass, "trafiony punkt");
            point = 0;
        }
        else if (sum == 7)
        {
            phase = "Siódemka przed punktem " + point + " - <color=#FF6A5A>linia przegrywa</color>, koniec serii.";
            if (stakes[Pass] > 0) Lose(Pass, "siódemka przed punktem");
            if (stakes[DontPass] > 0) Win(DontPass, 2, "siódemka przed punktem");
            point = 0;
        }
        else phase = "Punkt " + point + " nadal w grze - rzucaj dalej.";

        history.Insert(0, sum);
        if (history.Count > 12) history.RemoveAt(history.Count - 1);
        RebuildChips();
        UpdatePuck();

        var sb = new StringBuilder();
        sb.Append("<size=75%>Wypadło</size>\n<size=130%><b>").Append(d1).Append(" + ").Append(d2).Append(" = ").Append(sum).Append("</b></size>\n");
        sb.Append("<size=70%>").Append(phase).Append("</size>");
        foreach (var l in lines) sb.Append("\n<size=70%>").Append(l).Append("</size>");
        Popup(sb.ToString(), popupSeconds);
        if (won > 0) CasinoAudio.PlayRoundWon(transform.position + Vector3.up);

        string net = won > 0 || lost > 0 ? "  " + (won - lost >= 0 ? "+" : "") + (won - lost) + " żet." : "";
        SetStatus("Wypadło " + d1 + " + " + d2 + " = <b>" + sum + "</b>." + net + "\n<size=80%>" + StripTags(phase) + "</size>");
    }

    // ------------------------------------------------------------ displays

    void UpdatePuck()
    {
        if (puck == null) return;
        int index = System.Array.IndexOf(PointNumbers, point);
        var target = point != 0 && pointBoxes != null && index >= 0 && index < pointBoxes.Length ? pointBoxes[index] : puckOff;
        if (target != null) puck.position = target.position;
        if (puckLabel != null) { puckLabel.text = point != 0 ? "WŁ" : "WYŁ"; puckLabel.color = point != 0 ? Color.black : Color.white; }
        if (puckTop != null) puckTop.sharedMaterial = point != 0 ? puckOnMaterial : puckOffMaterial;
    }

    void RebuildChips()
    {
        for (int i = 0; i < SpotCount; i++)
        {
            if (chipStacks[i] != null) Destroy(chipStacks[i].gameObject);
            chipStacks[i] = null;
            var field = FindSpot(i);
            if (stakes[i] <= 0 || field == null) continue;
            var t = field.transform;
            chipStacks[i] = ChipStack.Build(transform, t.position + t.up * (t.lossyScale.y / 2f + 0.0005f), transform.rotation, stakes[i], chipValues, chipMaterials, font);
        }
        Refresh();
    }

    BetSpot FindSpot(int spot)
    {
        if (spots == null) return null;
        foreach (var s in spots) if (s != null && s.Spot == spot) return s;
        return null;
    }

    void SetStatus(string text)
    {
        status = text;
        Refresh();
    }

    void Refresh()
    {
        if (chipButtonLabel != null) chipButtonLabel.text = "ŻETON\n" + ChipValue;
        int total = 0;
        foreach (int s in stakes) total += s;
        if (statusLabel != null)
            statusLabel.text = "<size=85%>" + status + "</size>\n<size=75%>" + (point != 0 ? "<color=#FFD24A>PUNKT: " + point + "</color>   " : "Rzut otwierający   ") +
                               "Twoje zakłady: <color=#FFD24A>" + total + " żet.</color></size>";
        if (historyLabel != null)
        {
            var sb = new StringBuilder("<size=80%><color=#C8C8C8>Ostatnie rzuty:</color></size>\n");
            if (history.Count == 0) sb.Append("-");
            for (int i = 0; i < history.Count; i++)
                sb.Append(i == 0 ? "<b><size=130%>" : "").Append(history[i] == 7 ? "<color=#FF6A5A>7</color>" : history[i].ToString()).Append(i == 0 ? "</size></b>" : "").Append("  ");
            historyLabel.text = sb.ToString();
        }
    }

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

    // Short lines, so the panel's auto-size gives the same font size as the rules of the other games.
    string RulesText()
    {
        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>CRAPS (KOŚCI) - JAK ZAGRAĆ</color></b>\n<size=80%>\n");
        sb.Append("<b>1.</b> <color=#FFD24A>ŻETON</color> - wybierz wartość żetonu.\n");
        sb.Append("<b>2.</b> Wskaż pole na stole i naciśnij spust.\n");
        sb.Append("<b>3.</b> <color=#7CFC7C>RZUĆ KOŚĆMI</color> - liczy się suma dwóch kości.\n\n");
        sb.Append("<b>LINIA</b> (1:1): w pierwszym rzucie 7 lub 11 wygrywa,\n2, 3 lub 12 przegrywa. Inna suma to <color=#FFD24A>PUNKT</color>:\n");
        sb.Append("rzucasz dalej - punkt wygrywa, 7 przegrywa.\n");
        sb.Append("<b>PRZECIW LINII</b> (1:1): odwrotnie, 12 na start to remis.\n\n");
        sb.Append("<b>Zakłady na jeden rzut:</b>\n");
        sb.Append("<b>POLE</b> - 3, 4, 9, 10, 11 płacą 1:1, 2 płaci 2:1, 12 płaci 3:1\n");
        sb.Append("<b>DOWOLNA 7</b> - 4:1     <b>DOWOLNE CRAPS</b> (2, 3, 12) - 7:1\n\n");
        sb.Append("<color=#B0B0B0>Najczęstsza suma to 7.</color></size>");
        return sb.ToString();
    }
}
