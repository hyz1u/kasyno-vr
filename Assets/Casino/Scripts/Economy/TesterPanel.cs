using TMPro;
using UnityEngine;

/// <summary>
/// In-game test console: buttons that add money or tokens to the wallet, and a live readout.
/// Hidden in release builds (only the editor and development builds show it).
/// </summary>
public class TesterPanel : MonoBehaviour
{
    [SerializeField] TMP_Text label;
    [Tooltip("Hide the console in release builds.")]
    [SerializeField] bool onlyInDevelopmentBuilds = true;

    void Awake()
    {
        if (onlyInDevelopmentBuilds && !Application.isEditor && !Debug.isDebugBuild) gameObject.SetActive(false);
    }

    void OnEnable()
    {
        MoneyManager.MoneyChanged += OnChanged;
        TokenManager.TokensChanged += OnChanged;
        Refresh();
    }

    void OnDisable()
    {
        MoneyManager.MoneyChanged -= OnChanged;
        TokenManager.TokensChanged -= OnChanged;
    }

    public void AddMoney(int amount) => MoneyManager.Add(amount);
    public void AddTokens(int amount) => TokenManager.Add(amount);

    public void ResetWallet()
    {
        MoneyManager.SetMoney(0);
        TokenManager.SetTokens(0);
    }

    void OnChanged(int _) => Refresh();

    void Refresh()
    {
        if (label == null) return;
        label.text = "<b><color=#FFD24A>PANEL TESTERA</color></b>\n" +
                     "<size=70%><color=#B0B0B0>Dodaj pieniądze lub żetony przyciskami na konsoli.</color></size>\n" +
                     "<color=#7CFC7C>$" + MoneyManager.Money + "</color>   <color=#FFD24A>" + TokenManager.Tokens + " żet.</color>";
    }
}
