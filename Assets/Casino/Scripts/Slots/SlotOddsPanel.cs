using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Small odds table hanging above a controller. Visible only while the player stands
/// near a <see cref="SlotMachine"/>; turns to face the headset like <see cref="WristWallet"/>.
/// </summary>
public class SlotOddsPanel : MonoBehaviour
{
    [SerializeField] TMP_Text label;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform head;
    [Tooltip("Controller the panel hangs from; falls back to the parent.")]
    [SerializeField] Transform anchor;
    [SerializeField] Vector3 worldOffset = new Vector3(0f, 0.14f, 0f);
    [Tooltip("Horizontal distance from the headset to a slot machine at which the table appears.")]
    [SerializeField] float showDistance = 1.5f;

    SlotMachine[] machines;
    SlotMachine shown;

    void Awake()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (anchor == null) anchor = transform.parent;
        machines = FindObjectsByType<SlotMachine>(FindObjectsSortMode.None);
        SetVisible(false);
    }

    void LateUpdate()
    {
        if (head == null) return;
        SlotMachine nearest = Nearest();
        if (nearest != shown)
        {
            shown = nearest;
            SetVisible(shown != null);
            if (shown != null && label != null) label.text = OddsText(shown);
        }
        if (shown == null) return;

        if (anchor != null) transform.position = anchor.position + worldOffset;
        Vector3 away = transform.position - head.position;
        if (away.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(away, head.up);
    }

    SlotMachine Nearest()
    {
        SlotMachine best = null;
        float bestSqr = showDistance * showDistance;
        foreach (var m in machines)
        {
            Vector3 d = m.transform.position - head.position;
            d.y = 0f;
            if (d.sqrMagnitude <= bestSqr) { bestSqr = d.sqrMagnitude; best = m; }
        }
        return best;
    }

    void SetVisible(bool visible)
    {
        foreach (Transform child in transform) child.gameObject.SetActive(visible);
    }

    static string OddsText(SlotMachine machine)
    {
        var odds = machine.GetOdds();
        var symbols = machine.Symbols;
        var sb = new StringBuilder();
        sb.Append("<b>SZANSE</b> (zakład ").Append(machine.Bet).Append(" żet.)\n");
        for (int i = 0; i < symbols.Length; i++)
        {
            var s = symbols[i];
            sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(s.color)).Append('>')
              .Append(s.label).Append(' ').Append(s.label).Append(' ').Append(s.label).Append("</color>")
              .Append("<pos=48%>").Append(Percent(odds.tripleOfSymbol[i]))
              .Append("<pos=78%>x").Append(s.tripleMultiplier).Append('\n');
        }
        sb.Append("para<pos=48%>").Append(Percent(odds.pair))
          .Append("<pos=78%>").Append(machine.PairMultiplier == 1 ? "zwrot" : "x" + machine.PairMultiplier).Append('\n');
        sb.Append("<color=#FFD24A>wypłata<pos=48%>").Append(Percent(odds.triple + odds.pair)).Append("</color>\n");
        sb.Append("<color=#AAAAAA>RTP<pos=48%>").Append(Percent(odds.rtp)).Append("</color>");
        return sb.ToString();
    }

    static string Percent(double p) => (p * 100).ToString(p < 0.1 ? "0.00" : "0.0") + "%";
}
