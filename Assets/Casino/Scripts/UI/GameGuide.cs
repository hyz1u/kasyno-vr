using System.Collections;
using System.Text;
using UnityEngine;

/// <summary>
/// The beginner's guide: what the game is about, the controls, how to earn money in the kitchen and where the
/// games are. Opens on its own a moment after the game starts (once the headset is tracked) and again from the
/// big button on the side of the kitchen fridge (<see cref="Show"/>).
/// </summary>
public class GameGuide : MonoBehaviour
{
    [SerializeField] FloatingPanel panel;
    [Tooltip("Seconds after the start before the guide opens, so the panel appears in front of the tracked headset.")]
    [SerializeField] float startDelay = 1.5f;
    [SerializeField] bool showOnStart = true;
    [Tooltip("Dollars paid for one clean plate (shown in the text).")]
    [SerializeField] int dollarsPerPlate = 5;

    IEnumerator Start()
    {
        if (!showOnStart) yield break;
        yield return new WaitForSeconds(startDelay);
        Show();
    }

    /// <summary>For the fridge button (<see cref="PressButton.onPressed"/>).</summary>
    public void Show()
    {
        if (panel != null) panel.Show(Text());
    }

    string Text()
    {
        var sb = new StringBuilder();
        sb.Append("<b><color=#FFD24A>SYMULATOR KASYNA</color></b>\n<size=78%>\n");
        sb.Append("Zaczynasz w kuchni kasyna bez grosza. Zarób na zmywaku, wymień pieniądze na żetony i spróbuj szczęścia w grach.\n\n");

        sb.Append("<b><color=#FFD24A>Sterowanie</color></b>\n");
        sb.Append("• <b>Przyciski i pola</b> - wskaż je promieniem z kontrolera i naciśnij spust (albo dotknij dłonią).\n");
        sb.Append("• <b>Chwytanie</b> - przycisk chwytu (grip) na boku kontrolera.\n");
        sb.Append("• <b>Teleport</b> - wychyl gałkę do przodu, wyceluj łuk w podłogę i puść. Turkusowe kółko przy grze ustawi cię od razu przodem do stołu.\n");
        sb.Append("• <b>Obrót</b> - gałka w lewo lub w prawo (o 45°), do tyłu - odwrót.\n");
        sb.Append("• <b>Menu</b> (zapis, wczytanie, blink / dash, płynny chód) - przycisk menu na kontrolerze albo przycisk MENU na lodówce.\n");
        sb.Append("• Na nadgarstku widzisz swój portfel: <color=#7CFC7C>dolary</color> i <color=#FFD24A>żetony</color>.\n\n");

        sb.Append("<b><color=#FFD24A>Jak zarobić pieniądze</color></b>\n");
        sb.Append("1. Weź brudny talerz ze stosu <b>BRUDNE</b>.\n");
        sb.Append("2. Zmocz gąbkę w zlewie i szoruj nią talerz, aż pasek nad nim się zapełni. Zanurzenie talerza w wodzie przyspiesza mycie.\n");
        sb.Append("3. Odłóż czysty talerz na zielone pole <b>ODDAJ CZYSTE</b> - dostajesz <color=#7CFC7C>$").Append(dollarsPerPlate).Append("</color>, a co piąty z rzędu premię.\n\n");

        sb.Append("<b><color=#FFD24A>Żetony i gry</color></b>\n");
        sb.Append("• Drzwiami z kuchni wejdziesz do sali głównej. W kasie przy barze <b>BAR • ŻETONY</b> kupisz żetony (1 żeton = $1) i wymienisz je z powrotem na dolary.\n");
        sb.Append("• <b>Automat</b> - złap wajchę przyciskiem chwytu i pociągnij ją w dół.\n");
        sb.Append("• W sali: automaty, ruletka i plinko. Po lewej pokój z kołem fortuny, a z niego w prawo pokój z crapsem (kości). ")
          .Append("Po prawej pokój z pokerem, za nim blackjack, a dalej baccarat. Na lewo od baru - wyścigi konne.\n");
        sb.Append("• Zaraz za drzwiami z kuchni stoi <b>drogowskaz</b> i <b>PLAN KASYNA</b> - pokażą ci drogę do każdej gry.\n");
        sb.Append("• Przy każdej grze jest przycisk <b>ZASADY</b>.\n\n");

        sb.Append("<color=#B0B0B0>Ten poradnik otworzysz ponownie dużym przyciskiem na boku lodówki.</color>");
        sb.Append("</size>");
        return sb.ToString();
    }
}
