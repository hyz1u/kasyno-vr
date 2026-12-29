using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>A game whose layout has betting fields (<see cref="BetSpot"/>): roulette, craps.</summary>
public interface IBetTable
{
    void PlaceBet(int spot);
}

/// <summary>
/// One betting field of a table layout (roulette, craps). Point at it (or touch it) and press the trigger to put a
/// chip on it; the field lights up while the controller points at it.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class BetSpot : MonoBehaviour
{
    [Tooltip("The game (a component implementing IBetTable).")]
    [SerializeField] MonoBehaviour table;
    [Tooltip("Bet index, defined by the game (e.g. RouletteTable: 0-36 numbers, 37-39 columns, 40-42 dozens, 43-48 even-money bets).")]
    [SerializeField] int spot;
    [SerializeField] Renderer field;
    [SerializeField] Color hoverTint = new Color(1.6f, 1.6f, 1.3f, 1f);

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    XRSimpleInteractable interactable;
    MaterialPropertyBlock block;
    int hovers;

    public int Spot => spot;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        block = new MaterialPropertyBlock();
    }

    void OnEnable()
    {
        interactable.selectEntered.AddListener(OnSelect);
        interactable.activated.AddListener(OnTrigger);
        interactable.hoverEntered.AddListener(OnHoverEnter);
        interactable.hoverExited.AddListener(OnHoverExit);
    }

    void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnSelect);
        interactable.activated.RemoveListener(OnTrigger);
        interactable.hoverEntered.RemoveListener(OnHoverEnter);
        interactable.hoverExited.RemoveListener(OnHoverExit);
        hovers = 0;
        Tint(false);
    }

    void OnSelect(SelectEnterEventArgs args) => Bet();

    // The trigger while pointing; a chip is already down when the field is held with the grip or touched.
    void OnTrigger(ActivateEventArgs args) { if (!interactable.isSelected) Bet(); }

    void Bet()
    {
        if (table is IBetTable game) game.PlaceBet(spot);
    }

    void OnHoverEnter(HoverEnterEventArgs args) { hovers++; Tint(true); }
    void OnHoverExit(HoverExitEventArgs args) { hovers = Mathf.Max(0, hovers - 1); Tint(hovers > 0); }

    void Tint(bool on)
    {
        if (field == null || field.sharedMaterial == null) return;
        if (!on) { field.SetPropertyBlock(null); return; }
        Color c = field.sharedMaterial.GetColor(BaseColorId);
        block.SetColor(BaseColorId, new Color(Mathf.Min(1f, c.r * hoverTint.r + 0.08f), Mathf.Min(1f, c.g * hoverTint.g + 0.08f),
                                              Mathf.Min(1f, c.b * hoverTint.b + 0.08f), c.a));
        field.SetPropertyBlock(block);
    }
}
