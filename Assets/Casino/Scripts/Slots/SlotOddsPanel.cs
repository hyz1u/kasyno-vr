using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Small odds table hanging above a controller. Visible only while the player stands
/// near a <see cref="SlotMachine"/>; any controller button closes it until the player comes to a machine again. Turns to face the headset like <see cref="WristWallet"/>.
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
    PanelFader fader;
    InputAction closeAction;
    float shownAt;

    void Awake()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (anchor == null) anchor = transform.parent;
        machines = FindObjectsByType<SlotMachine>();
        fader = GetComponent<PanelFader>();
        if (fader == null) fader = gameObject.AddComponent<PanelFader>();
        closeAction = FloatingPanel.AnyButtonAction();
        fader.Show(false, instant: true);
    }

    void OnEnable() { closeAction.performed += OnClosePressed; closeAction.Enable(); }
    void OnDisable() { closeAction.performed -= OnClosePressed; closeAction.Disable(); }
    void OnDestroy() => closeAction?.Dispose();

    void OnClosePressed(InputAction.CallbackContext ctx)
    {
        if (!fader.Target || Time.time - shownAt < 0.5f || !ctx.ReadValueAsButton()) return;
        fader.Show(false); // "shown" stays set, so the table does not come back at the same machine
    }

    void LateUpdate()
    {
        if (head == null) return;
        SlotMachine nearest = Nearest();
        if (nearest != shown)
        {
            shown = nearest;
            // Keep the old text while it fades out; swap it only when there is a new machine.
            if (shown != null && label != null) label.text = OddsText(shown);
            shownAt = Time.time;
            fader.Show(shown != null);
        }
        if (!fader.IsShowing) return; // keep following the hand while fading out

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


    const string Gold = "#FFD24A", Grey = "#B0B0B0";

    /// <summary>
    /// Odds table: best symbols first, with the icons, the chance of each line and what it pays in tokens.
    /// 3-reel machines list three of a kind and the pair refund; 5-reel machines list runs of 3/4/5 from the left.
    /// </summary>
    static string OddsText(SlotMachine machine)
    {
        var symbols = machine.Symbols;
        int reels = machine.ReelCount, bet = machine.Bet;
        var order = new int[symbols.Length];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        System.Array.Sort(order, (a, b) => symbols[b].tripleMultiplier.CompareTo(symbols[a].tripleMultiplier));

        var sb = new StringBuilder();
        sb.Append("<b><color=").Append(Gold).Append('>').Append(machine.MachineName).Append("</color></b>\n");
        sb.Append("<size=72%><color=").Append(Grey).Append('>').Append(reels).Append(reels == 3 ? " bębny" : " bębnów")
          .Append("  •  zakład ").Append(bet).Append(" żet.</color></size>\n");

        if (reels == 3)
        {
            sb.Append("<size=68%><color=").Append(Grey).Append(">układ<pos=48%>szansa<pos=74%>wygrana</color></size>\n");
            foreach (int i in order)
            {
                string icon = Icon(symbols[i]);
                sb.Append(icon).Append(icon).Append(icon)
                  .Append("<pos=48%>").Append(Percent(machine.RunChance(i, 3)))
                  .Append("<pos=74%><color=").Append(Gold).Append('>').Append(bet * symbols[i].tripleMultiplier).Append("</color>\n");
            }
            sb.Append("<size=85%>dowolna para<pos=48%>").Append(Percent(machine.PairChance()))
              .Append("<pos=74%>").Append(machine.PairMultiplier == 1 ? "zwrot " + bet : (bet * machine.PairMultiplier).ToString()).Append("</size>\n");
        }
        else
        {
            sb.Append("<size=68%><color=").Append(Grey).Append(">takie same od lewego bębna</color></size>\n");
            // Columns: icon | pay for 3, 4, 5 in a row | chance of any of those. Kept tight so a larger font still fits.
            int[] col = { 14, 33, 54, 78 };
            sb.Append("<size=68%><color=").Append(Grey).Append("><pos=").Append(col[0]).Append("%>×3<pos=").Append(col[1])
              .Append("%>×4<pos=").Append(col[2]).Append("%>×5<pos=").Append(col[3]).Append("%>szansa</color></size>\n");
            foreach (int i in order)
            {
                double chance = 0;
                for (int run = 3; run <= reels; run++) chance += machine.RunChance(i, run);
                int pay = bet * symbols[i].tripleMultiplier;
                sb.Append(Icon(symbols[i]));
                for (int run = 3; run <= Mathf.Min(reels, 5); run++)
                    sb.Append("<pos=").Append(col[run - 3]).Append("%><color=").Append(Gold).Append('>')
                      .Append(pay * machine.RunFactor(run)).Append("</color>");
                sb.Append("<pos=").Append(col[3]).Append("%>").Append(Percent(chance)).Append('\n');
            }
        }

        sb.Append("<size=85%><color=").Append(Gold).Append(">szansa na wygraną: ").Append(Percent(machine.WinChance())).Append("</color></size>\n");
        sb.Append("<size=68%><color=").Append(Grey).Append(">średni zwrot (RTP): ").Append(Percent(machine.Rtp())).Append("\nDowolny przycisk - zamknij</color></size>");
        return sb.ToString();
    }

    static string Icon(SlotMachine.Symbol s) =>
        string.IsNullOrEmpty(s.spriteName)
            ? "<color=#" + ColorUtility.ToHtmlStringRGB(s.color) + ">" + s.label + "</color> "
            : "<sprite name=\"" + s.spriteName + "\">";

    static string Percent(double p)
    {
        if (p > 0 && p < 0.0001) return "<0.01%";
        return (p * 100).ToString(p < 0.1 ? "0.00" : "0.0") + "%";
    }
}
